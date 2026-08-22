using System;
using System.Collections.Generic;
using System.IO;

namespace QingYingDownloader.IntegrationTests
{
    internal static class IntegrationRunner
    {
        private static void Main(string[] arguments)
        {
            if (arguments.Length != 2)
            {
                Console.Error.WriteLine("Usage: IntegrationRunner <sidecar> <test-root>");
                Environment.Exit(2);
            }

            string sidecar = Path.GetFullPath(arguments[0]);
            string root = Path.GetFullPath(arguments[1]);
            string output = Path.Combine(root, "downloads");
            Directory.CreateDirectory(root);

            AppState state = new AppState();
            state.OutputDirectory = output;
            state.IncludeVideo = true;
            state.IncludeCover = false;
            state.IncludeMusic = false;
            state.IncludeAvatar = false;
            state.IncludeMetadata = true;
            state.ThreadCount = 2;
            state.RetryTimes = 2;
            state.VideoQuality = "original";

            SecureSettings secrets = new SecureSettings();
            DownloadOptions options = new DownloadOptions();
            options.OutputDirectory = output;
            options.IncludeVideo = true;
            options.IncludeCover = false;
            options.IncludeMusic = false;
            options.IncludeAvatar = false;
            options.IncludeMetadata = true;
            options.State = state;
            options.Secrets = secrets;

            AppStateStore store = new AppStateStore(root);
            store.WriteRuntimeConfig(options);

            List<DownloadTask> tasks = new List<DownloadTask>();
            tasks.Add(new DownloadTask("https://v.douyin.com/i3u_7FE77Yw/"));
            tasks.Add(new DownloadTask("https://www.douyin.com/video/7667785103741044451"));

            using (DownloaderService downloader = new DownloaderService(sidecar))
            {
                downloader.LogReceived += delegate(object sender, LogEventArgs eventArgs)
                {
                    if (eventArgs.Message.IndexOf("Overall Summary", StringComparison.OrdinalIgnoreCase) >= 0)
                        Console.WriteLine(eventArgs.Message);
                };
                downloader.StartQueueAsync(tasks, options).GetAwaiter().GetResult();
            }

            int succeeded = 0;
            foreach (DownloadTask task in tasks)
            {
                Console.WriteLine(task.StatusText + " | " + task.Message + " | " + task.Url);
                if (task.Status == DownloadStatus.Success) succeeded++;
            }
            string[] videos = Directory.Exists(output)
                ? Directory.GetFiles(output, "*.mp4", SearchOption.AllDirectories)
                : new string[0];
            Console.WriteLine("INTEGRATION_TASKS=" + tasks.Count.ToString());
            Console.WriteLine("INTEGRATION_SUCCEEDED=" + succeeded.ToString());
            Console.WriteLine("INTEGRATION_VIDEOS=" + videos.Length.ToString());
            if (succeeded != tasks.Count || videos.Length < 1) Environment.Exit(1);
        }
    }
}
