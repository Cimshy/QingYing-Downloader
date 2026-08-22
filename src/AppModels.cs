using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.Serialization;

namespace QingYingDownloader
{
    public enum DownloadStatus
    {
        Waiting = 0,
        Running = 1,
        Success = 2,
        Failed = 3,
        Cancelled = 4
    }

    public sealed class DownloadTask : INotifyPropertyChanged
    {
        private DownloadStatus _status;
        private int _progress;
        private string _message;
        private string _outputPath;

        public DownloadTask(string url)
        {
            Id = Guid.NewGuid().ToString("N");
            Url = url;
            CreatedAt = DateTime.Now;
            _status = DownloadStatus.Waiting;
            _progress = 0;
            _message = "等待开始";
            _outputPath = string.Empty;
        }

        public string Id { get; private set; }
        public string Url { get; private set; }
        public DateTime CreatedAt { get; private set; }

        public DownloadStatus Status
        {
            get { return _status; }
            set
            {
                if (_status == value) return;
                _status = value;
                OnPropertyChanged("Status");
                OnPropertyChanged("StatusText");
            }
        }

        public int Progress
        {
            get { return _progress; }
            set
            {
                int normalized = Math.Max(0, Math.Min(100, value));
                if (_progress == normalized) return;
                _progress = normalized;
                OnPropertyChanged("Progress");
                OnPropertyChanged("ProgressText");
            }
        }

        public string Message
        {
            get { return _message; }
            set
            {
                string normalized = value ?? string.Empty;
                if (_message == normalized) return;
                _message = normalized;
                OnPropertyChanged("Message");
            }
        }

        public string OutputPath
        {
            get { return _outputPath; }
            set
            {
                string normalized = value ?? string.Empty;
                if (_outputPath == normalized) return;
                _outputPath = normalized;
                OnPropertyChanged("OutputPath");
            }
        }

        public string StatusText
        {
            get
            {
                switch (_status)
                {
                    case DownloadStatus.Running: return "下载中";
                    case DownloadStatus.Success: return "已完成";
                    case DownloadStatus.Failed: return "失败";
                    case DownloadStatus.Cancelled: return "已取消";
                    default: return "等待中";
                }
            }
        }

        public string ProgressText
        {
            get { return _progress.ToString() + "%"; }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    [DataContract]
    public sealed class DownloadRecord
    {
        [DataMember(Order = 1)]
        public string Id { get; set; }

        [DataMember(Order = 2)]
        public string Url { get; set; }

        [DataMember(Order = 3)]
        public DateTime FinishedAt { get; set; }

        [DataMember(Order = 4)]
        public string Status { get; set; }

        [DataMember(Order = 5)]
        public string Message { get; set; }

        [DataMember(Order = 6)]
        public string OutputPath { get; set; }
    }

    [DataContract]
    public sealed class AppState
    {
        public AppState()
        {
            SchemaVersion = 3;
            OutputDirectory = string.Empty;
            IncludeVideo = true;
            IncludeCover = true;
            IncludeMusic = false;
            IncludeAvatar = false;
            IncludeMetadata = true;
            ModePost = true;
            ModeLike = false;
            ModeMix = false;
            ModeMusic = false;
            ModeCollect = false;
            ModeCollectMix = false;
            LimitPost = 0;
            LimitLike = 0;
            LimitMix = 0;
            LimitMusic = 0;
            LimitCollect = 0;
            LimitCollectMix = 0;
            IncreasePost = true;
            IncreaseLike = true;
            IncreaseMix = true;
            IncreaseMusic = true;
            ThreadCount = 5;
            RetryTimes = 3;
            RateLimit = 2;
            Proxy = string.Empty;
            VideoQuality = "original";
            StartTime = string.Empty;
            EndTime = string.Empty;
            FolderStyle = true;
            GroupByMode = true;
            FileNameTemplate = "{date}_{title}_{id}";
            FolderTemplate = "{date}_{title}_{id}";
            AuthorDirectoryStyle = "nickname";
            BrowserFallbackEnabled = true;
            BrowserHeadless = true;
            BrowserMaxScrolls = 240;
            BrowserIdleRounds = 8;
            BrowserWaitTimeoutSeconds = 600;
            CommentPageSize = 20;
            LiveChunkSize = 65536;
            LiveIdleTimeoutSeconds = 30;
            TranscriptModel = "gpt-4o-mini-transcribe";
            TranscriptOutputDirectory = string.Empty;
            TranscriptApiUrl = "https://api.openai.com/v1/audio/transcriptions";
            TranscriptApiKeyEnvironment = "OPENAI_API_KEY";
            TranscriptText = true;
            TranscriptJson = true;
            NotificationsOnSuccess = true;
            NotificationsOnFailure = true;
            BarkSound = "bell";
            TelegramChatId = string.Empty;
            ApiPort = 8000;
            History = new List<DownloadRecord>();
        }

        [DataMember(Order = 0)]
        public int SchemaVersion { get; set; }

        [DataMember(Order = 1)]
        public string OutputDirectory { get; set; }

        [DataMember(Order = 2)]
        public bool IncludeCover { get; set; }

        [DataMember(Order = 3)]
        public bool IncludeMusic { get; set; }

        [DataMember(Order = 4)]
        public bool IncludeMetadata { get; set; }

        [DataMember(Order = 5)]
        public List<DownloadRecord> History { get; set; }

        [DataMember(Order = 6)] public bool IncludeVideo { get; set; }
        [DataMember(Order = 7)] public bool IncludeAvatar { get; set; }
        [DataMember(Order = 8)] public bool ModePost { get; set; }
        [DataMember(Order = 9)] public bool ModeLike { get; set; }
        [DataMember(Order = 10)] public bool ModeMix { get; set; }
        [DataMember(Order = 11)] public bool ModeMusic { get; set; }
        [DataMember(Order = 12)] public bool ModeCollect { get; set; }
        [DataMember(Order = 13)] public bool ModeCollectMix { get; set; }
        [DataMember(Order = 14)] public int LimitPost { get; set; }
        [DataMember(Order = 15)] public int LimitLike { get; set; }
        [DataMember(Order = 16)] public int LimitMix { get; set; }
        [DataMember(Order = 17)] public int LimitMusic { get; set; }
        [DataMember(Order = 18)] public int LimitCollect { get; set; }
        [DataMember(Order = 19)] public int LimitCollectMix { get; set; }
        [DataMember(Order = 20)] public bool IncreasePost { get; set; }
        [DataMember(Order = 21)] public bool IncreaseLike { get; set; }
        [DataMember(Order = 22)] public bool IncreaseMix { get; set; }
        [DataMember(Order = 23)] public bool IncreaseMusic { get; set; }
        [DataMember(Order = 24)] public int ThreadCount { get; set; }
        [DataMember(Order = 25)] public int RetryTimes { get; set; }
        [DataMember(Order = 26)] public int RateLimit { get; set; }
        [DataMember(Order = 27)] public string Proxy { get; set; }
        [DataMember(Order = 28)] public string VideoQuality { get; set; }
        [DataMember(Order = 29)] public string StartTime { get; set; }
        [DataMember(Order = 30)] public string EndTime { get; set; }
        [DataMember(Order = 31)] public bool FolderStyle { get; set; }
        [DataMember(Order = 32)] public bool GroupByMode { get; set; }
        [DataMember(Order = 33)] public string FileNameTemplate { get; set; }
        [DataMember(Order = 34)] public string FolderTemplate { get; set; }
        [DataMember(Order = 35)] public string AuthorDirectoryStyle { get; set; }
        [DataMember(Order = 36)] public bool DownloadPinned { get; set; }
        [DataMember(Order = 37)] public bool HomepageScreenshot { get; set; }
        [DataMember(Order = 38)] public bool BrowserFallbackEnabled { get; set; }
        [DataMember(Order = 39)] public bool BrowserHeadless { get; set; }
        [DataMember(Order = 40)] public int BrowserMaxScrolls { get; set; }
        [DataMember(Order = 41)] public int BrowserIdleRounds { get; set; }
        [DataMember(Order = 42)] public int BrowserWaitTimeoutSeconds { get; set; }
        [DataMember(Order = 43)] public bool CommentsEnabled { get; set; }
        [DataMember(Order = 44)] public bool CommentsIncludeReplies { get; set; }
        [DataMember(Order = 45)] public int MaxComments { get; set; }
        [DataMember(Order = 46)] public int CommentPageSize { get; set; }
        [DataMember(Order = 47)] public int LiveMaxDurationSeconds { get; set; }
        [DataMember(Order = 48)] public int LiveChunkSize { get; set; }
        [DataMember(Order = 49)] public int LiveIdleTimeoutSeconds { get; set; }
        [DataMember(Order = 50)] public bool TranscriptEnabled { get; set; }
        [DataMember(Order = 51)] public string TranscriptModel { get; set; }
        [DataMember(Order = 52)] public string TranscriptOutputDirectory { get; set; }
        [DataMember(Order = 53)] public string TranscriptApiUrl { get; set; }
        [DataMember(Order = 54)] public string TranscriptApiKeyEnvironment { get; set; }
        [DataMember(Order = 55)] public bool TranscriptText { get; set; }
        [DataMember(Order = 56)] public bool TranscriptJson { get; set; }
        [DataMember(Order = 57)] public bool NotificationsEnabled { get; set; }
        [DataMember(Order = 58)] public bool NotificationsOnSuccess { get; set; }
        [DataMember(Order = 59)] public bool NotificationsOnFailure { get; set; }
        [DataMember(Order = 60)] public bool BarkEnabled { get; set; }
        [DataMember(Order = 61)] public string BarkSound { get; set; }
        [DataMember(Order = 62)] public bool TelegramEnabled { get; set; }
        [DataMember(Order = 63)] public string TelegramChatId { get; set; }
        [DataMember(Order = 64)] public bool WebhookEnabled { get; set; }
        [DataMember(Order = 65)] public int ApiPort { get; set; }
    }

    [DataContract]
    public sealed class SecureSettings
    {
        public SecureSettings()
        {
            AccountCookie = string.Empty;
            TranscriptApiKey = string.Empty;
            BarkUrl = string.Empty;
            TelegramBotToken = string.Empty;
            WebhookUrl = string.Empty;
        }

        [DataMember(Order = 1)] public string AccountCookie { get; set; }
        [DataMember(Order = 2)] public string TranscriptApiKey { get; set; }
        [DataMember(Order = 3)] public string BarkUrl { get; set; }
        [DataMember(Order = 4)] public string TelegramBotToken { get; set; }
        [DataMember(Order = 5)] public string WebhookUrl { get; set; }
    }

    public sealed class DownloadOptions
    {
        public string OutputDirectory { get; set; }
        public bool IncludeVideo { get; set; }
        public bool IncludeCover { get; set; }
        public bool IncludeMusic { get; set; }
        public bool IncludeAvatar { get; set; }
        public bool IncludeMetadata { get; set; }
        public string ConfigPath { get; set; }
        public AppState State { get; set; }
        public SecureSettings Secrets { get; set; }
    }

    public sealed class TaskUpdatedEventArgs : EventArgs
    {
        public TaskUpdatedEventArgs(DownloadTask task)
        {
            Task = task;
        }

        public DownloadTask Task { get; private set; }
    }

    public sealed class LogEventArgs : EventArgs
    {
        public LogEventArgs(string message)
        {
            Message = message;
        }

        public string Message { get; private set; }
    }
}
