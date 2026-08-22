using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace QingYingDownloader
{
    public sealed class AppStateStore
    {
        private readonly string _appDataDirectory;
        private readonly string _statePath;
        private readonly string _securePath;

        public AppStateStore()
            : this(null)
        {
        }

        public AppStateStore(string directoryOverride)
        {
            if (string.IsNullOrWhiteSpace(directoryOverride))
            {
                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                _appDataDirectory = Path.Combine(roaming, "QingYingDownloader");
            }
            else
            {
                _appDataDirectory = Path.GetFullPath(directoryOverride);
            }
            _statePath = Path.Combine(_appDataDirectory, "state.json");
            _securePath = Path.Combine(_appDataDirectory, "secure.dat");
        }

        public string AppDataDirectory
        {
            get { return _appDataDirectory; }
        }

        public string RuntimeConfigPath
        {
            get { return Path.Combine(_appDataDirectory, "config.yml"); }
        }

        public AppState Load()
        {
            try
            {
                if (!File.Exists(_statePath)) return CreateDefault();
                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppState));
                using (FileStream stream = File.OpenRead(_statePath))
                {
                    AppState state = serializer.ReadObject(stream) as AppState;
                    if (state == null) return CreateDefault();
                    Normalize(state);
                    return state;
                }
            }
            catch
            {
                return CreateDefault();
            }
        }

        public void Save(AppState state)
        {
            Directory.CreateDirectory(_appDataDirectory);
            string temporaryPath = _statePath + ".tmp";
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppState));
            using (FileStream stream = File.Create(temporaryPath))
            {
                serializer.WriteObject(stream, state);
            }
            File.Copy(temporaryPath, _statePath, true);
            File.Delete(temporaryPath);
        }

        public SecureSettings LoadSecureSettings()
        {
            try
            {
                if (!File.Exists(_securePath)) return new SecureSettings();
                byte[] protectedBytes = File.ReadAllBytes(_securePath);
                byte[] plainBytes = ProtectedData.Unprotect(
                    protectedBytes,
                    null,
                    DataProtectionScope.CurrentUser);
                DataContractJsonSerializer serializer =
                    new DataContractJsonSerializer(typeof(SecureSettings));
                using (MemoryStream stream = new MemoryStream(plainBytes))
                {
                    SecureSettings settings = serializer.ReadObject(stream) as SecureSettings;
                    return settings ?? new SecureSettings();
                }
            }
            catch
            {
                return new SecureSettings();
            }
        }

        public void SaveSecureSettings(SecureSettings settings)
        {
            Directory.CreateDirectory(_appDataDirectory);
            DataContractJsonSerializer serializer =
                new DataContractJsonSerializer(typeof(SecureSettings));
            byte[] plainBytes;
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, settings ?? new SecureSettings());
                plainBytes = stream.ToArray();
            }
            byte[] protectedBytes = ProtectedData.Protect(
                plainBytes,
                null,
                DataProtectionScope.CurrentUser);
            string temporaryPath = _securePath + ".tmp";
            File.WriteAllBytes(temporaryPath, protectedBytes);
            File.Copy(temporaryPath, _securePath, true);
            File.Delete(temporaryPath);
        }

        public void WriteRuntimeConfig(DownloadOptions options)
        {
            Directory.CreateDirectory(_appDataDirectory);
            string databasePath = Path.Combine(_appDataDirectory, "download-history.db");
            AppState state = options.State ?? new AppState();
            SecureSettings secrets = options.Secrets ?? new SecureSettings();
            StringBuilder yaml = new StringBuilder();
            yaml.AppendLine("link: []");
            yaml.AppendLine("path: " + QuoteYaml(options.OutputDirectory));
            yaml.AppendLine("video: " + Bool(options.IncludeVideo));
            yaml.AppendLine("music: " + Bool(options.IncludeMusic));
            yaml.AppendLine("cover: " + Bool(options.IncludeCover));
            yaml.AppendLine("avatar: " + Bool(options.IncludeAvatar));
            yaml.AppendLine("json: " + Bool(options.IncludeMetadata));
            yaml.AppendLine("start_time: " + QuoteYaml(state.StartTime));
            yaml.AppendLine("end_time: " + QuoteYaml(state.EndTime));
            yaml.AppendLine("folderstyle: " + Bool(state.FolderStyle));
            yaml.AppendLine("group_by_mode: " + Bool(state.GroupByMode));
            yaml.AppendLine("filename_template: " + QuoteYaml(state.FileNameTemplate));
            yaml.AppendLine("folder_template: " + QuoteYaml(state.FolderTemplate));
            yaml.AppendLine("author_dir: " + QuoteYaml(state.AuthorDirectoryStyle));
            yaml.AppendLine("download_pinned: " + Bool(state.DownloadPinned));
            yaml.AppendLine("homepage_screenshot: " + Bool(state.HomepageScreenshot));
            yaml.AppendLine("mode:");
            AppendModes(yaml, state);
            yaml.AppendLine("number:");
            yaml.AppendLine("  post: " + NonNegative(state.LimitPost));
            yaml.AppendLine("  like: " + NonNegative(state.LimitLike));
            yaml.AppendLine("  allmix: " + NonNegative(state.LimitMix));
            yaml.AppendLine("  mix: " + NonNegative(state.LimitMix));
            yaml.AppendLine("  music: " + NonNegative(state.LimitMusic));
            yaml.AppendLine("  collect: " + NonNegative(state.LimitCollect));
            yaml.AppendLine("  collectmix: " + NonNegative(state.LimitCollectMix));
            yaml.AppendLine("increase:");
            yaml.AppendLine("  post: " + Bool(state.IncreasePost));
            yaml.AppendLine("  like: " + Bool(state.IncreaseLike));
            yaml.AppendLine("  allmix: " + Bool(state.IncreaseMix));
            yaml.AppendLine("  mix: " + Bool(state.IncreaseMix));
            yaml.AppendLine("  music: " + Bool(state.IncreaseMusic));
            yaml.AppendLine("thread: " + Clamp(state.ThreadCount, 1, 32));
            yaml.AppendLine("retry_times: " + Clamp(state.RetryTimes, 0, 10));
            yaml.AppendLine("rate_limit: " + Clamp(state.RateLimit, 1, 50));
            yaml.AppendLine("proxy: " + QuoteYaml(state.Proxy));
            yaml.AppendLine("video_quality: " + QuoteYaml(state.VideoQuality));
            yaml.AppendLine("database: true");
            yaml.AppendLine("database_path: " + QuoteYaml(databasePath));
            AppendCookies(yaml, secrets.AccountCookie);
            yaml.AppendLine("browser_fallback:");
            yaml.AppendLine("  enabled: " + Bool(state.BrowserFallbackEnabled));
            yaml.AppendLine("  headless: " + Bool(state.BrowserHeadless));
            yaml.AppendLine("  max_scrolls: " + Clamp(state.BrowserMaxScrolls, 1, 1000));
            yaml.AppendLine("  idle_rounds: " + Clamp(state.BrowserIdleRounds, 1, 50));
            yaml.AppendLine("  wait_timeout_seconds: " + Clamp(state.BrowserWaitTimeoutSeconds, 30, 3600));
            yaml.AppendLine("progress:");
            yaml.AppendLine("  quiet_logs: false");
            yaml.AppendLine("comments:");
            yaml.AppendLine("  enabled: " + Bool(state.CommentsEnabled));
            yaml.AppendLine("  include_replies: " + Bool(state.CommentsIncludeReplies));
            yaml.AppendLine("  max_comments: " + NonNegative(state.MaxComments));
            yaml.AppendLine("  page_size: " + Clamp(state.CommentPageSize, 1, 50));
            yaml.AppendLine("live:");
            yaml.AppendLine("  max_duration_seconds: " + NonNegative(state.LiveMaxDurationSeconds));
            yaml.AppendLine("  chunk_size: " + Clamp(state.LiveChunkSize, 4096, 1048576));
            yaml.AppendLine("  idle_timeout_seconds: " + Clamp(state.LiveIdleTimeoutSeconds, 5, 600));
            yaml.AppendLine("transcript:");
            yaml.AppendLine("  enabled: " + Bool(state.TranscriptEnabled));
            yaml.AppendLine("  model: " + QuoteYaml(state.TranscriptModel));
            yaml.AppendLine("  output_dir: " + QuoteYaml(state.TranscriptOutputDirectory));
            yaml.AppendLine("  response_formats:");
            if (state.TranscriptText) yaml.AppendLine("    - txt");
            if (state.TranscriptJson) yaml.AppendLine("    - json");
            if (!state.TranscriptText && !state.TranscriptJson) yaml.AppendLine("    - txt");
            yaml.AppendLine("  api_url: " + QuoteYaml(state.TranscriptApiUrl));
            yaml.AppendLine("  api_key_env: " + QuoteYaml(state.TranscriptApiKeyEnvironment));
            yaml.AppendLine("  api_key: " + QuoteYaml(secrets.TranscriptApiKey));
            yaml.AppendLine("  upload_audio_only: true");
            AppendNotifications(yaml, state, secrets);
            yaml.AppendLine("server:");
            yaml.AppendLine("  max_jobs: 500");
            yaml.AppendLine("  job_ttl_seconds: 86400");
            File.WriteAllText(RuntimeConfigPath, yaml.ToString(), new UTF8Encoding(false));
            options.ConfigPath = RuntimeConfigPath;
        }

        private static void AppendModes(StringBuilder yaml, AppState state)
        {
            bool accountOnly = state.ModeCollect || state.ModeCollectMix;
            if (accountOnly)
            {
                if (state.ModeCollect) yaml.AppendLine("  - collect");
                if (state.ModeCollectMix) yaml.AppendLine("  - collectmix");
                return;
            }
            bool any = false;
            if (state.ModePost) { yaml.AppendLine("  - post"); any = true; }
            if (state.ModeLike) { yaml.AppendLine("  - like"); any = true; }
            if (state.ModeMix) { yaml.AppendLine("  - mix"); any = true; }
            if (state.ModeMusic) { yaml.AppendLine("  - music"); any = true; }
            if (!any) yaml.AppendLine("  - post");
        }

        private static void AppendCookies(StringBuilder yaml, string rawCookie)
        {
            if (string.IsNullOrWhiteSpace(rawCookie))
            {
                yaml.AppendLine("cookies: {}");
                return;
            }
            yaml.AppendLine("cookies:");
            string[] parts = rawCookie.Split(';');
            int written = 0;
            foreach (string part in parts)
            {
                int separator = part.IndexOf('=');
                if (separator <= 0) continue;
                string key = part.Substring(0, separator).Trim();
                string value = part.Substring(separator + 1).Trim();
                if (!IsSafeCookieName(key)) continue;
                yaml.AppendLine("  " + key + ": " + QuoteYaml(value));
                written++;
            }
            if (written == 0)
                yaml.AppendLine("  ignored_invalid_cookie: ''");
        }

        private static bool IsSafeCookieName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            foreach (char character in value)
            {
                if ((character >= 'a' && character <= 'z') ||
                    (character >= 'A' && character <= 'Z') ||
                    (character >= '0' && character <= '9') ||
                    character == '_' || character == '-') continue;
                return false;
            }
            return true;
        }

        private static void AppendNotifications(
            StringBuilder yaml,
            AppState state,
            SecureSettings secrets)
        {
            bool bark = state.BarkEnabled && !string.IsNullOrWhiteSpace(secrets.BarkUrl);
            bool telegram = state.TelegramEnabled &&
                            !string.IsNullOrWhiteSpace(secrets.TelegramBotToken) &&
                            !string.IsNullOrWhiteSpace(state.TelegramChatId);
            bool webhook = state.WebhookEnabled && !string.IsNullOrWhiteSpace(secrets.WebhookUrl);
            yaml.AppendLine("notifications:");
            yaml.AppendLine("  enabled: " + Bool(state.NotificationsEnabled));
            yaml.AppendLine("  on_success: " + Bool(state.NotificationsOnSuccess));
            yaml.AppendLine("  on_failure: " + Bool(state.NotificationsOnFailure));
            if (!bark && !telegram && !webhook)
            {
                yaml.AppendLine("  providers: []");
                return;
            }
            yaml.AppendLine("  providers:");
            if (bark)
            {
                yaml.AppendLine("    - type: bark");
                yaml.AppendLine("      url: " + QuoteYaml(secrets.BarkUrl));
                yaml.AppendLine("      sound: " + QuoteYaml(state.BarkSound));
            }
            if (telegram)
            {
                yaml.AppendLine("    - type: telegram");
                yaml.AppendLine("      bot_token: " + QuoteYaml(secrets.TelegramBotToken));
                yaml.AppendLine("      chat_id: " + QuoteYaml(state.TelegramChatId));
            }
            if (webhook)
            {
                yaml.AppendLine("    - type: webhook");
                yaml.AppendLine("      url: " + QuoteYaml(secrets.WebhookUrl));
            }
        }

        private static AppState CreateDefault()
        {
            AppState state = new AppState();
            state.OutputDirectory = GetDefaultOutputDirectory();
            return state;
        }

        private static void Normalize(AppState state)
        {
            if (state.History == null) state.History = new List<DownloadRecord>();
            if (string.IsNullOrWhiteSpace(state.OutputDirectory))
                state.OutputDirectory = GetDefaultOutputDirectory();

            if (state.SchemaVersion < 2)
            {
                state.SchemaVersion = 2;
                state.IncludeVideo = true;
                state.ModePost = true;
                state.IncreasePost = true;
                state.IncreaseLike = true;
                state.IncreaseMix = true;
                state.IncreaseMusic = true;
                state.ThreadCount = 5;
                state.RetryTimes = 3;
                state.RateLimit = 2;
                state.VideoQuality = "original";
                state.FolderStyle = true;
                state.GroupByMode = true;
                state.FileNameTemplate = "{date}_{title}_{id}";
                state.FolderTemplate = "{date}_{title}_{id}";
                state.AuthorDirectoryStyle = "nickname";
                state.BrowserFallbackEnabled = true;
                state.BrowserHeadless = true;
                state.BrowserMaxScrolls = 240;
                state.BrowserIdleRounds = 8;
                state.BrowserWaitTimeoutSeconds = 600;
                state.CommentPageSize = 20;
                state.LiveChunkSize = 65536;
                state.LiveIdleTimeoutSeconds = 30;
                state.TranscriptModel = "gpt-4o-mini-transcribe";
                state.TranscriptApiUrl = "https://api.openai.com/v1/audio/transcriptions";
                state.TranscriptApiKeyEnvironment = "OPENAI_API_KEY";
                state.TranscriptText = true;
                state.TranscriptJson = true;
                state.NotificationsOnSuccess = true;
                state.NotificationsOnFailure = true;
                state.BarkSound = "bell";
                state.ApiPort = 8000;
            }

            if (state.SchemaVersion < 3)
            {
                state.SchemaVersion = 3;
                // 2.x used "highest", which means the highest transcoded
                // rendition. Version 3 defaults to the uploaded original and
                // falls back to that rendition when original probing fails.
                state.VideoQuality = "original";
            }

            if (string.IsNullOrWhiteSpace(state.Proxy)) state.Proxy = string.Empty;
            if (string.IsNullOrWhiteSpace(state.VideoQuality)) state.VideoQuality = "original";
            if (string.IsNullOrWhiteSpace(state.StartTime)) state.StartTime = string.Empty;
            if (string.IsNullOrWhiteSpace(state.EndTime)) state.EndTime = string.Empty;
            if (string.IsNullOrWhiteSpace(state.FileNameTemplate)) state.FileNameTemplate = "{date}_{title}_{id}";
            if (string.IsNullOrWhiteSpace(state.FolderTemplate)) state.FolderTemplate = "{date}_{title}_{id}";
            if (string.IsNullOrWhiteSpace(state.AuthorDirectoryStyle)) state.AuthorDirectoryStyle = "nickname";
            if (string.IsNullOrWhiteSpace(state.TranscriptModel)) state.TranscriptModel = "gpt-4o-mini-transcribe";
            if (string.IsNullOrWhiteSpace(state.TranscriptApiUrl))
                state.TranscriptApiUrl = "https://api.openai.com/v1/audio/transcriptions";
            if (string.IsNullOrWhiteSpace(state.TranscriptApiKeyEnvironment))
                state.TranscriptApiKeyEnvironment = "OPENAI_API_KEY";
            if (string.IsNullOrWhiteSpace(state.BarkSound)) state.BarkSound = "bell";
            if (state.ThreadCount < 1) state.ThreadCount = 5;
            if (state.RetryTimes < 0) state.RetryTimes = 3;
            if (state.RateLimit < 1) state.RateLimit = 2;
            if (state.BrowserMaxScrolls < 1) state.BrowserMaxScrolls = 240;
            if (state.BrowserIdleRounds < 1) state.BrowserIdleRounds = 8;
            if (state.BrowserWaitTimeoutSeconds < 30) state.BrowserWaitTimeoutSeconds = 600;
            if (state.CommentPageSize < 1) state.CommentPageSize = 20;
            if (state.LiveChunkSize < 4096) state.LiveChunkSize = 65536;
            if (state.LiveIdleTimeoutSeconds < 5) state.LiveIdleTimeoutSeconds = 30;
            if (state.ApiPort < 1024 || state.ApiPort > 65535) state.ApiPort = 8000;
        }

        private static string GetDefaultOutputDirectory()
        {
            string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (string.IsNullOrWhiteSpace(videos))
            {
                videos = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
            return Path.Combine(videos, "清影下载");
        }

        private static string QuoteYaml(string value)
        {
            string safe = (value ?? string.Empty)
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Replace("'", "''");
            return "'" + safe + "'";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static int NonNegative(int value)
        {
            return Math.Max(0, value);
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }
    }
}
