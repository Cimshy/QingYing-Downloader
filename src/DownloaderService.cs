using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QingYingDownloader
{
    public sealed class DownloaderService : IDisposable
    {
        private readonly object _processLock = new object();
        private readonly SynchronizationContext _uiContext;
        private Process _currentProcess;
        private bool _isRunning;
        private bool _cancelCurrent;
        private bool _stopAll;
        private readonly string _sidecarPathOverride;

        public DownloaderService()
            : this(null)
        {
        }

        internal DownloaderService(string sidecarPathOverride)
        {
            _sidecarPathOverride = sidecarPathOverride;
            _uiContext = SynchronizationContext.Current;
        }

        public event EventHandler<TaskUpdatedEventArgs> TaskUpdated;
        public event EventHandler<LogEventArgs> LogReceived;
        public event EventHandler QueueStateChanged;

        public bool IsRunning
        {
            get { return _isRunning; }
        }

        public string SidecarPath
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_sidecarPathOverride))
                    return Path.GetFullPath(_sidecarPathOverride);
                return Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "runtime",
                    "douyin-dl-sidecar",
                    "douyin-dl-sidecar.exe");
            }
        }

        public bool RuntimeAvailable
        {
            get { return File.Exists(SidecarPath); }
        }

        public async Task StartQueueAsync(IList<DownloadTask> tasks, DownloadOptions options)
        {
            if (_isRunning) return;
            if (!RuntimeAvailable)
            {
                throw new FileNotFoundException("下载引擎不存在，请重新构建或解压完整程序包。", SidecarPath);
            }

            _isRunning = true;
            _stopAll = false;
            RaiseQueueStateChanged();
            try
            {
                foreach (DownloadTask task in tasks)
                {
                    if (_stopAll) break;
                    if (task.Status != DownloadStatus.Waiting) continue;
                    _cancelCurrent = false;
                    await RunOneAsync(task, options);
                }
            }
            finally
            {
                _isRunning = false;
                RaiseQueueStateChanged();
            }
        }

        public void CancelCurrent()
        {
            _cancelCurrent = true;
            Process process = null;
            lock (_processLock)
            {
                process = _currentProcess;
            }
            KillProcessTreeSafe(process);
        }

        public void StopAll()
        {
            _stopAll = true;
            CancelCurrent();
        }

        private async Task RunOneAsync(DownloadTask task, DownloadOptions options)
        {
            if (!LinkParser.IsSupported(task.Url))
            {
                UpdateTask(task, delegate
                {
                    task.Status = DownloadStatus.Failed;
                    task.Message = "这不是具体作品链接。请打开视频或图文后，点“分享 → 复制链接”。";
                });
                EmitLog("已阻止无效地址：" + task.Url);
                return;
            }

            UpdateTask(task, delegate
            {
                task.Status = DownloadStatus.Running;
                task.Progress = 4;
                task.Message = "正在启动本地下载引擎";
            });

            EmitLog("开始处理：" + task.Url);
            DateTime startedAt = DateTime.Now.AddSeconds(-2);
            RunObservation observation = new RunObservation();

            int exitCode = await Task.Run(delegate
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = SidecarPath;
                startInfo.WorkingDirectory = Path.GetDirectoryName(options.ConfigPath);
                startInfo.Arguments = BuildArguments(task.Url, options);
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
                startInfo.RedirectStandardOutput = true;
                startInfo.RedirectStandardError = true;
                // The packaged Python console follows the current Windows ANSI code page.
                // Decode with the same code page so Chinese progress text remains readable.
                startInfo.StandardOutputEncoding = Encoding.Default;
                startInfo.StandardErrorEncoding = Encoding.Default;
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

                using (Process process = new Process())
                {
                    process.StartInfo = startInfo;
                    process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs eventArgs)
                    {
                        HandleOutput(task, eventArgs.Data, observation, false);
                    };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs eventArgs)
                    {
                        HandleOutput(task, eventArgs.Data, observation, true);
                    };

                    lock (_processLock)
                    {
                        _currentProcess = process;
                    }

                    try
                    {
                        if (!process.Start()) return -1;
                        process.BeginOutputReadLine();
                        process.BeginErrorReadLine();
                        process.WaitForExit();
                        process.WaitForExit();
                        return process.ExitCode;
                    }
                    catch (Exception exception)
                    {
                        lock (observation.Sync)
                        {
                            observation.LastError = exception.Message;
                        }
                        return -1;
                    }
                    finally
                    {
                        lock (_processLock)
                        {
                            if (object.ReferenceEquals(_currentProcess, process)) _currentProcess = null;
                        }
                    }
                }
            });

            if (_cancelCurrent || _stopAll)
            {
                UpdateTask(task, delegate
                {
                    task.Status = DownloadStatus.Cancelled;
                    task.Message = "任务已取消；已下载的临时数据由下载引擎安全处理";
                });
                EmitLog("已取消：" + task.Url);
                return;
            }

            bool hasRecentMedia = HasRecentMedia(options.OutputDirectory, startedAt);
            bool reportedSuccess;
            bool hasSummary;
            int totalCount;
            int successCount;
            int failedCount;
            int skippedCount;
            int collectedCount;
            int profileCount;
            string errorMessage;
            lock (observation.Sync)
            {
                hasSummary = observation.HasSummary;
                totalCount = observation.TotalCount;
                successCount = observation.SuccessCount;
                failedCount = observation.FailedCount;
                skippedCount = observation.SkippedCount;
                collectedCount = observation.CollectedCount;
                profileCount = observation.ProfileCount;
                reportedSuccess = observation.SuccessCount > 0 || observation.SkippedCount > 0;
                errorMessage = observation.LastError;
            }

            if (exitCode == 0 && (reportedSuccess || (!hasSummary && hasRecentMedia)))
            {
                string completedMessage;
                if (hasSummary && (totalCount > 1 || failedCount > 0))
                {
                    completedMessage = (failedCount > 0 ? "部分完成" : "批量完成") +
                        "：共 " + totalCount.ToString() +
                        "，成功 " + successCount.ToString() +
                        "，跳过 " + skippedCount.ToString() +
                        "，失败 " + failedCount.ToString();
                }
                else if (hasSummary && successCount == 0 && skippedCount > 0)
                {
                    completedMessage = "已存在相同作品，自动跳过";
                }
                else
                {
                    completedMessage = "下载完成";
                }
                if (profileCount > collectedCount && collectedCount > 0)
                {
                    completedMessage += "；主页另有 " +
                        (profileCount - collectedCount).ToString() +
                        " 条受抖音访问限制，匿名状态无法获取";
                }
                UpdateTask(task, delegate
                {
                    task.Status = DownloadStatus.Success;
                    task.Progress = 100;
                    task.OutputPath = options.OutputDirectory;
                    task.Message = completedMessage;
                });
                EmitLog("完成：" + completedMessage + " · " + task.Url);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(errorMessage))
                {
                    errorMessage = exitCode == 0
                        ? "没有生成文件。链接可能失效、作品不可见，或匿名访问暂时受限。"
                        : "下载引擎退出码：" + exitCode.ToString();
                }
                else if (errorMessage.IndexOf("Failed to execute script 'run'", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    errorMessage = "下载引擎无法解析该链接。请重新点“分享 → 复制链接”；私密或仅好友可见的作品不支持。";
                }
                else if (errorMessage.IndexOf("Empty 200 response", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         errorMessage.IndexOf("Failed to get video detail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         errorMessage.IndexOf("anti-bot", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    errorMessage = "匿名访问校验暂时失败。请稍后重试；无需登录抖音。";
                }
                string finalError = Limit(errorMessage, 240);
                UpdateTask(task, delegate
                {
                    task.Status = DownloadStatus.Failed;
                    task.Message = finalError;
                });
                EmitLog("失败：" + finalError);
            }
        }

        private void HandleOutput(
            DownloadTask task,
            string line,
            RunObservation observation,
            bool fromError)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            OutputSignal signal;
            lock (observation.Sync)
            {
                signal = OutputInterpreter.Interpret(line, observation.Progress);
                observation.Progress = signal.Progress;
                if (signal.HasTotalCount)
                {
                    observation.TotalCount = signal.TotalCount;
                    observation.HasSummary = true;
                }
                if (signal.HasSuccessCount)
                {
                    observation.SuccessCount = signal.SuccessCount;
                    observation.HasSummary = true;
                }
                if (signal.HasFailedCount)
                {
                    observation.FailedCount = signal.FailedCount;
                    observation.HasSummary = true;
                }
                if (signal.HasSkippedCount)
                {
                    observation.SkippedCount = signal.SkippedCount;
                    observation.HasSummary = true;
                }
                if (signal.HasCollectionLimit)
                {
                    observation.CollectedCount = signal.CollectedCount;
                    observation.ProfileCount = signal.ProfileCount;
                }
                if (fromError || signal.IsError)
                    observation.LastError = signal.CleanLine;
            }

            if (signal.CleanLine.Length > 0) EmitLog(signal.CleanLine);
            if (signal.Progress > 0 || signal.Status.Length > 0)
            {
                UpdateTask(task, delegate
                {
                    if (signal.Progress > task.Progress) task.Progress = signal.Progress;
                    if (signal.Status.Length > 0) task.Message = signal.Status;
                });
            }
        }

        private static string BuildArguments(string url, DownloadOptions options)
        {
            StringBuilder arguments = new StringBuilder();
            arguments.Append("-u ").Append(QuoteArgument(url));
            arguments.Append(" -c ").Append(QuoteArgument(options.ConfigPath));
            arguments.Append(" -p ").Append(QuoteArgument(options.OutputDirectory));
            int threads = options.State == null ? 5 : options.State.ThreadCount;
            arguments.Append(" -t ").Append(Math.Max(1, Math.Min(32, threads)).ToString());
            return arguments.ToString();
        }

        internal static string QuoteArgument(string value)
        {
            if (value == null) return "\"\"";
            if (value.Length > 0 && value.IndexOfAny(new char[] { ' ', '\t', '\n', '\v', '"' }) < 0)
                return value;

            StringBuilder quoted = new StringBuilder();
            quoted.Append('"');
            int backslashes = 0;
            foreach (char character in value)
            {
                if (character == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (character == '"')
                {
                    quoted.Append('\\', backslashes * 2 + 1);
                    quoted.Append('"');
                    backslashes = 0;
                    continue;
                }
                quoted.Append('\\', backslashes);
                backslashes = 0;
                quoted.Append(character);
            }
            quoted.Append('\\', backslashes * 2);
            quoted.Append('"');
            return quoted.ToString();
        }

        private static bool HasRecentMedia(string root, DateTime startedAt)
        {
            if (!Directory.Exists(root)) return false;
            HashSet<string> mediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".mp4", ".mov", ".mkv", ".flv", ".jpg", ".jpeg", ".png",
                ".webp", ".gif", ".mp3", ".m4a", ".aac", ".flac"
            };
            try
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    if (!mediaExtensions.Contains(Path.GetExtension(file))) continue;
                    if (File.GetLastWriteTime(file) >= startedAt) return true;
                }
            }
            catch
            {
                return false;
            }
            return false;
        }

        private void UpdateTask(DownloadTask task, Action update)
        {
            SendToUi(delegate
            {
                update();
                EventHandler<TaskUpdatedEventArgs> handler = TaskUpdated;
                if (handler != null) handler(this, new TaskUpdatedEventArgs(task));
            });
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

        private void RaiseQueueStateChanged()
        {
            SendToUi(delegate
            {
                EventHandler handler = QueueStateChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            });
        }

        private void SendToUi(Action action)
        {
            if (_uiContext == null)
            {
                action();
                return;
            }
            _uiContext.Post(delegate(object state) { action(); }, null);
        }

        internal static void KillProcessTreeSafe(Process process)
        {
            if (process == null) return;
            try
            {
                if (process.HasExited) return;
                ProcessStartInfo killInfo = new ProcessStartInfo();
                killInfo.FileName = Path.Combine(Environment.SystemDirectory, "taskkill.exe");
                killInfo.Arguments = "/PID " + process.Id.ToString() + " /T /F";
                killInfo.UseShellExecute = false;
                killInfo.CreateNoWindow = true;
                using (Process killer = Process.Start(killInfo))
                {
                    if (killer != null) killer.WaitForExit(5000);
                }
            }
            catch
            {
                try { process.Kill(); }
                catch { }
            }
        }

        private static string Limit(string value, int maximum)
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? "未知错误" : value.Trim();
            return normalized.Length <= maximum ? normalized : normalized.Substring(0, maximum) + "…";
        }

        public void Dispose()
        {
            StopAll();
        }

        private sealed class RunObservation
        {
            public readonly object Sync = new object();
            public int Progress;
            public bool HasSummary;
            public int TotalCount;
            public int SuccessCount;
            public int FailedCount;
            public int SkippedCount;
            public int CollectedCount;
            public int ProfileCount;
            public string LastError;
        }
    }
}
