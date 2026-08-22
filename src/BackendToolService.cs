using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QingYingDownloader
{
    public sealed class BackendToolService : IDisposable
    {
        private readonly object _sync = new object();
        private readonly SynchronizationContext _uiContext;
        private Process _process;
        private bool _running;
        private bool _cancelled;

        public BackendToolService()
        {
            _uiContext = SynchronizationContext.Current;
        }

        public event EventHandler<LogEventArgs> LogReceived;
        public event EventHandler StateChanged;
        public event EventHandler<ToolCompletedEventArgs> Completed;

        public bool IsRunning { get { return _running; } }

        public string SidecarPath
        {
            get
            {
                return Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "runtime",
                    "douyin-dl-sidecar",
                    "douyin-dl-sidecar.exe");
            }
        }

        public Task RunSearchAsync(
            string keyword,
            int maximum,
            string configPath,
            string outputDirectory)
        {
            string arguments = "--search " + DownloaderService.QuoteArgument(keyword) +
                               " --search-max " + Math.Max(1, maximum).ToString() +
                               " -c " + DownloaderService.QuoteArgument(configPath) +
                               " -p " + DownloaderService.QuoteArgument(outputDirectory);
            return RunAsync(arguments, outputDirectory, "search", false, configPath);
        }

        public Task RunHotBoardAsync(
            int maximum,
            string configPath,
            string outputDirectory)
        {
            string arguments = "--hot-board " + Math.Max(0, maximum).ToString() +
                               " -c " + DownloaderService.QuoteArgument(configPath) +
                               " -p " + DownloaderService.QuoteArgument(outputDirectory);
            return RunAsync(arguments, outputDirectory, "hot_board", false, configPath);
        }

        public Task RunServerAsync(
            int port,
            string configPath,
            string outputDirectory)
        {
            string arguments = "--serve --serve-host 127.0.0.1 --serve-port " +
                               Math.Max(1024, Math.Min(65535, port)).ToString() +
                               " -c " + DownloaderService.QuoteArgument(configPath) +
                               " -p " + DownloaderService.QuoteArgument(outputDirectory);
            return RunAsync(arguments, outputDirectory, string.Empty, true, configPath);
        }

        public void Cancel()
        {
            _cancelled = true;
            Process process;
            lock (_sync) process = _process;
            DownloaderService.KillProcessTreeSafe(process);
        }

        private async Task RunAsync(
            string arguments,
            string outputDirectory,
            string resultFolder,
            bool serverMode,
            string configPath)
        {
            if (_running) throw new InvalidOperationException("已有工具任务正在运行。");
            if (!File.Exists(SidecarPath))
                throw new FileNotFoundException("下载引擎不存在。", SidecarPath);

            _running = true;
            _cancelled = false;
            RaiseStateChanged();
            DateTime startedAt = DateTime.Now.AddSeconds(-2);
            int exitCode = -1;
            string lastError = string.Empty;
            try
            {
                exitCode = await Task.Run(delegate
                {
                    ProcessStartInfo startInfo = new ProcessStartInfo();
                    startInfo.FileName = SidecarPath;
                    startInfo.WorkingDirectory = Path.GetDirectoryName(configPath);
                    if (string.IsNullOrWhiteSpace(startInfo.WorkingDirectory) ||
                        !Directory.Exists(startInfo.WorkingDirectory))
                        startInfo.WorkingDirectory = Path.GetDirectoryName(SidecarPath);
                    startInfo.Arguments = arguments;
                    startInfo.UseShellExecute = false;
                    startInfo.CreateNoWindow = true;
                    startInfo.RedirectStandardOutput = true;
                    startInfo.RedirectStandardError = true;
                    startInfo.StandardOutputEncoding = Encoding.Default;
                    startInfo.StandardErrorEncoding = Encoding.Default;
                    ConfigureEnvironment(startInfo);

                    using (Process process = new Process())
                    {
                        process.StartInfo = startInfo;
                        process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs eventArgs)
                        {
                            EmitLog(eventArgs.Data);
                        };
                        process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs eventArgs)
                        {
                            if (!string.IsNullOrWhiteSpace(eventArgs.Data)) lastError = eventArgs.Data;
                            EmitLog(eventArgs.Data);
                        };
                        lock (_sync) _process = process;
                        try
                        {
                            if (!process.Start()) return -1;
                            process.BeginOutputReadLine();
                            process.BeginErrorReadLine();
                            process.WaitForExit();
                            process.WaitForExit();
                            return process.ExitCode;
                        }
                        finally
                        {
                            lock (_sync)
                            {
                                if (object.ReferenceEquals(_process, process)) _process = null;
                            }
                        }
                    }
                });
            }
            finally
            {
                _running = false;
                RaiseStateChanged();
            }

            string resultPath = FindLatestResult(outputDirectory, resultFolder, startedAt);
            bool success = _cancelled || exitCode == 0;
            string message;
            if (_cancelled)
                message = serverMode ? "本地 API 服务已停止" : "任务已取消";
            else if (exitCode == 0)
                message = serverMode ? "本地 API 服务已停止" : "任务完成";
            else
                message = string.IsNullOrWhiteSpace(lastError)
                    ? "工具任务失败，退出码 " + exitCode.ToString()
                    : OutputInterpreter.Clean(lastError);
            RaiseCompleted(new ToolCompletedEventArgs(success, message, resultPath, serverMode));
        }

        private static void ConfigureEnvironment(ProcessStartInfo startInfo)
        {
            startInfo.EnvironmentVariables["PYTHONUTF8"] = "0";
            startInfo.EnvironmentVariables["PYTHONIOENCODING"] = "gbk:replace";
            startInfo.EnvironmentVariables["NO_COLOR"] = "1";
            startInfo.EnvironmentVariables["FORCE_COLOR"] = "0";
            startInfo.EnvironmentVariables["TERM"] = "dumb";
            startInfo.EnvironmentVariables["COLUMNS"] = "120";
            startInfo.EnvironmentVariables["QINGYING_PLAIN_OUTPUT"] = "1";
            startInfo.EnvironmentVariables["QINGYING_GUEST_BROWSER"] = "1";
            startInfo.EnvironmentVariables["TTY_COMPATIBLE"] = "0";
            startInfo.EnvironmentVariables["TTY_INTERACTIVE"] = "0";
        }

        private static string FindLatestResult(string outputDirectory, string folder, DateTime startedAt)
        {
            if (string.IsNullOrWhiteSpace(folder)) return string.Empty;
            string root = Path.Combine(outputDirectory, folder);
            if (!Directory.Exists(root)) return string.Empty;
            string latest = string.Empty;
            DateTime latestTime = DateTime.MinValue;
            try
            {
                foreach (string file in Directory.EnumerateFiles(root, "*.jsonl", SearchOption.TopDirectoryOnly))
                {
                    DateTime changed = File.GetLastWriteTime(file);
                    if (changed >= startedAt && changed > latestTime)
                    {
                        latest = file;
                        latestTime = changed;
                    }
                }
            }
            catch { }
            return latest;
        }

        private void EmitLog(string message)
        {
            string clean = OutputInterpreter.Clean(message);
            if (clean.Length == 0) return;
            SendToUi(delegate
            {
                EventHandler<LogEventArgs> handler = LogReceived;
                if (handler != null) handler(this, new LogEventArgs(clean));
            });
        }

        private void RaiseStateChanged()
        {
            SendToUi(delegate
            {
                EventHandler handler = StateChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            });
        }

        private void RaiseCompleted(ToolCompletedEventArgs eventArgs)
        {
            SendToUi(delegate
            {
                EventHandler<ToolCompletedEventArgs> handler = Completed;
                if (handler != null) handler(this, eventArgs);
            });
        }

        private void SendToUi(Action action)
        {
            if (_uiContext == null) { action(); return; }
            _uiContext.Post(delegate(object state) { action(); }, null);
        }

        public void Dispose()
        {
            Cancel();
        }
    }

    public sealed class ToolCompletedEventArgs : EventArgs
    {
        public ToolCompletedEventArgs(bool success, string message, string resultPath, bool serverMode)
        {
            Success = success;
            Message = message ?? string.Empty;
            ResultPath = resultPath ?? string.Empty;
            ServerMode = serverMode;
        }

        public bool Success { get; private set; }
        public string Message { get; private set; }
        public string ResultPath { get; private set; }
        public bool ServerMode { get; private set; }
    }
}
