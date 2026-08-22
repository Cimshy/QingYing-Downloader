using System;
using System.Collections.Generic;
using System.IO;

namespace QingYingDownloader.Tests
{
    internal static class TestRunner
    {
        private static int _failures;

        private static void Main()
        {
            TestShareTextExtraction();
            TestBareShortLinkExtraction();
            TestRejectsUntrustedHosts();
            TestRejectsDouyinHomepage();
            TestAcceptsConcreteTargets();
            TestBatchShareTextExtraction();
            TestAcceptsGalleryAndLiveTargets();
            TestOutputProgressParsing();
            TestOutputSummaryParsing();
            TestMachineOutputSummaryParsing();
            TestEnglishTableSummaryParsing();
            TestCollectionLimitParsing();
            TestOriginalQualityDefaultAndMigration();
            TestRuntimeConfigGeneration();
            TestFullConfigGeneration();
            TestSecureSettingsRoundTrip();
            TestSearchResultParsing();

            if (_failures > 0)
            {
                Console.Error.WriteLine("FAILED: " + _failures.ToString() + " test(s)");
                Environment.Exit(1);
            }
            Console.WriteLine("PASS: 17 tests");
        }

        private static void TestShareTextExtraction()
        {
            string text = "8.88 复制打开抖音 https://v.douyin.com/AbC123/ 看视频。\n" +
                          "重复：https://v.douyin.com/AbC123/";
            IList<string> links = LinkParser.Extract(text);
            AssertEqual(1, links.Count, "share text should deduplicate links");
            AssertTrue(links[0].StartsWith("https://v.douyin.com/", StringComparison.Ordinal),
                "short link should normalize to HTTPS");
        }

        private static void TestBareShortLinkExtraction()
        {
            IList<string> links = LinkParser.Extract("v.douyin.com/XyZ987/");
            AssertEqual(1, links.Count, "bare short link should be accepted");
        }

        private static void TestRejectsUntrustedHosts()
        {
            IList<string> links = LinkParser.Extract(
                "https://douyin.com.example.org/video/1 https://evil.example/video/2");
            AssertEqual(0, links.Count, "lookalike hosts must be rejected");
        }

        private static void TestRejectsDouyinHomepage()
        {
            IList<string> links = LinkParser.Extract(
                "https://www.douyin.com/?recommend=1 https://www.douyin.com/");
            AssertEqual(0, links.Count, "Douyin homepage must not enter the download queue");
            AssertTrue(LinkParser.ContainsDouyinAddress("https://www.douyin.com/?recommend=1"),
                "homepage should still be recognized for a helpful error message");
        }

        private static void TestAcceptsConcreteTargets()
        {
            IList<string> links = LinkParser.Extract(
                "https://www.douyin.com/video/7531234567890123456 " +
                "https://www.iesdouyin.com/share/slides/7531234567890123457 " +
                "https://www.douyin.com/?modal_id=7531234567890123458");
            AssertEqual(3, links.Count, "concrete video, slides, and modal links should be accepted");
        }

        private static void TestBatchShareTextExtraction()
        {
            string text =
                "第一条 https://v.douyin.com/BatchA1/\r\n" +
                "第二条 https://www.douyin.com/video/7531234567890123456\r\n" +
                "第三条 https://www.douyin.com/user/MS4wLjABAAAA-example\r\n" +
                "重复 https://v.douyin.com/BatchA1/";
            IList<string> links = LinkParser.Extract(text);
            AssertEqual(3, links.Count, "batch input should extract and deduplicate mixed target links");
        }

        private static void TestAcceptsGalleryAndLiveTargets()
        {
            IList<string> links = LinkParser.Extract(
                "https://www.douyin.com/gallery/7531234567890123456 " +
                "https://live.douyin.com/123456789 " +
                "https://www.douyin.com/follow/live/987654321");
            AssertEqual(3, links.Count, "gallery and both live URL forms should be accepted");
        }

        private static void TestOutputProgressParsing()
        {
            OutputSignal signal = OutputInterpreter.Interpret("[download] 42.8% of 10MiB", 15);
            AssertEqual(43, signal.Progress, "download percentage should be rounded");
        }

        private static void TestOutputSummaryParsing()
        {
            OutputSignal signal = OutputInterpreter.Interpret("成功 2 / 失败 0 / 跳过 1", 80);
            AssertEqual(2, signal.SuccessCount, "success count should be parsed");
            AssertEqual(0, signal.FailedCount, "failed count should be parsed");
            AssertEqual(1, signal.SkippedCount, "skipped count should be parsed");
        }

        private static void TestMachineOutputSummaryParsing()
        {
            OutputSignal signal = OutputInterpreter.Interpret(
                "QINGYING_RESULT total=16 success=14 failed=1 skipped=1", 92);
            AssertTrue(signal.HasTotalCount, "machine summary should be detected");
            AssertEqual(16, signal.TotalCount, "machine total count should be parsed");
            AssertEqual(14, signal.SuccessCount, "machine success count should be parsed");
            AssertEqual(1, signal.FailedCount, "machine failed count should be parsed");
            AssertEqual(1, signal.SkippedCount, "machine skipped count should be parsed");
        }

        private static void TestEnglishTableSummaryParsing()
        {
            OutputSignal signal = OutputInterpreter.Interpret("│ Success │ 16 │", 92);
            AssertTrue(signal.HasSuccessCount, "English table summary should be detected");
            AssertEqual(16, signal.SuccessCount, "English table success should be parsed");
        }

        private static void TestCollectionLimitParsing()
        {
            OutputSignal signal = OutputInterpreter.Interpret(
                "QINGYING_COLLECTION_LIMIT fetched=16 profile=21", 92);
            AssertTrue(signal.HasCollectionLimit, "collection limit should be detected");
            AssertEqual(16, signal.CollectedCount, "collected count should be parsed");
            AssertEqual(21, signal.ProfileCount, "profile count should be parsed");
        }

        private static void TestRuntimeConfigGeneration()
        {
            string root = Path.Combine(Path.GetTempPath(), "QingYingTests-" + Guid.NewGuid().ToString("N"));
            try
            {
                AppStateStore store = new AppStateStore(root);
                DownloadOptions options = new DownloadOptions();
                options.OutputDirectory = Path.Combine(root, "a'b");
                options.IncludeCover = true;
                options.IncludeMusic = false;
                options.IncludeMetadata = true;
                store.WriteRuntimeConfig(options);

                AssertTrue(File.Exists(options.ConfigPath), "runtime config should be written");
                string yaml = File.ReadAllText(options.ConfigPath);
                AssertTrue(yaml.IndexOf("a''b", StringComparison.Ordinal) >= 0,
                    "single quotes in YAML paths should be escaped");
                AssertTrue(yaml.IndexOf("database: true", StringComparison.Ordinal) >= 0,
                    "runtime config should enable database deduplication");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestOriginalQualityDefaultAndMigration()
        {
            AppState defaults = new AppState();
            AssertTrue(defaults.VideoQuality == "original",
                "new installs should default to uploaded original quality");

            string root = Path.Combine(Path.GetTempPath(), "QingYingQuality-" + Guid.NewGuid().ToString("N"));
            try
            {
                AppStateStore store = new AppStateStore(root);
                AppState oldState = new AppState();
                oldState.SchemaVersion = 2;
                oldState.VideoQuality = "highest";
                store.Save(oldState);

                AppState migrated = store.Load();
                AssertEqual(3, migrated.SchemaVersion, "quality migration should bump schema");
                AssertTrue(migrated.VideoQuality == "original",
                    "existing installs should migrate from transcoded highest to original");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestFullConfigGeneration()
        {
            string root = Path.Combine(Path.GetTempPath(), "QingYingFullConfig-" + Guid.NewGuid().ToString("N"));
            try
            {
                AppStateStore store = new AppStateStore(root);
                AppState state = new AppState();
                state.ModePost = false;
                state.ModeMix = true;
                state.LimitMix = 25;
                state.IncreaseMix = false;
                state.VideoQuality = "1080p";
                state.CommentsEnabled = true;
                state.CommentsIncludeReplies = true;
                state.MaxComments = 88;
                state.LiveMaxDurationSeconds = 3600;
                state.NotificationsEnabled = true;
                state.WebhookEnabled = true;

                SecureSettings secrets = new SecureSettings();
                secrets.WebhookUrl = "https://example.invalid/hook";
                DownloadOptions options = new DownloadOptions();
                options.OutputDirectory = Path.Combine(root, "output");
                options.IncludeVideo = true;
                options.IncludeMetadata = true;
                options.State = state;
                options.Secrets = secrets;
                store.WriteRuntimeConfig(options);

                string yaml = File.ReadAllText(options.ConfigPath);
                AssertTrue(yaml.IndexOf("  - mix", StringComparison.Ordinal) >= 0,
                    "mix mode should be written");
                AssertTrue(yaml.IndexOf("video_quality: '1080p'", StringComparison.Ordinal) >= 0,
                    "video quality should be written");
                AssertTrue(yaml.IndexOf("max_comments: 88", StringComparison.Ordinal) >= 0,
                    "comment settings should be written");
                AssertTrue(yaml.IndexOf("max_duration_seconds: 3600", StringComparison.Ordinal) >= 0,
                    "live settings should be written");
                AssertTrue(yaml.IndexOf("type: webhook", StringComparison.Ordinal) >= 0,
                    "notification provider should be written");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestSecureSettingsRoundTrip()
        {
            string root = Path.Combine(Path.GetTempPath(), "QingYingSecure-" + Guid.NewGuid().ToString("N"));
            try
            {
                AppStateStore store = new AppStateStore(root);
                SecureSettings settings = new SecureSettings();
                settings.AccountCookie = "ttwid=test-value";
                settings.TranscriptApiKey = "test-key";
                store.SaveSecureSettings(settings);
                SecureSettings loaded = store.LoadSecureSettings();
                AssertTrue(loaded.AccountCookie == settings.AccountCookie,
                    "encrypted account cookie should round-trip for the current user");
                AssertTrue(loaded.TranscriptApiKey == settings.TranscriptApiKey,
                    "encrypted transcript key should round-trip for the current user");
                string encryptedPath = Path.Combine(root, "secure.dat");
                string raw = Convert.ToBase64String(File.ReadAllBytes(encryptedPath));
                AssertTrue(raw.IndexOf("test-key", StringComparison.Ordinal) < 0,
                    "secure settings file must not contain plaintext secrets");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestSearchResultParsing()
        {
            string root = Path.Combine(Path.GetTempPath(), "QingYingSearch-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "result.jsonl");
            try
            {
                string valid = "{\"aweme_id\":\"7671234567890123456\",\"aweme_type\":0," +
                    "\"desc\":\"测试\\n标题\",\"create_time\":1700000000," +
                    "\"author\":{\"nickname\":\"作者甲\"}," +
                    "\"statistics\":{\"digg_count\":12500}," +
                    "\"video\":{\"duration\":65000,\"origin_cover\":{" +
                    "\"url_list\":[\"https://cdn.example/cover.jpg\"]}}}";
                File.WriteAllText(path, valid + Environment.NewLine + "{not-json", System.Text.Encoding.UTF8);
                IList<SearchResultItem> results = SearchResultParser.LoadJsonLines(path);
                AssertEqual(1, results.Count, "valid search rows should load while malformed rows are skipped");
                SearchResultItem item = results[0];
                AssertTrue(item.Title == "测试 标题", "search title should be normalized");
                AssertTrue(item.Author == "作者甲", "search author should be shown");
                AssertTrue(item.LikesText == "1.3万", "search likes should use Chinese compact formatting");
                AssertTrue(item.DurationText == "01:05", "search duration should be formatted");
                AssertTrue(item.CoverUrl == "https://cdn.example/cover.jpg", "search cover should be parsed");
                AssertTrue(item.DownloadUrl == "https://www.douyin.com/video/7671234567890123456",
                    "video search rows should produce canonical download links");

                string gallery = "{\"aweme_id\":\"7671234567890123457\",\"aweme_type\":68," +
                    "\"image_post_info\":{\"images\":[{\"display_image\":{" +
                    "\"url_list\":[\"https://cdn.example/gallery.jpg\"]}}]}}";
                File.WriteAllText(path, gallery, System.Text.Encoding.UTF8);
                results = SearchResultParser.LoadJsonLines(path);
                AssertEqual(1, results.Count, "gallery search row should load");
                AssertTrue(results[0].DownloadUrl == "https://www.douyin.com/note/7671234567890123457",
                    "gallery search rows should produce canonical note links");
                AssertTrue(results[0].CoverUrl == "https://cdn.example/gallery.jpg",
                    "nested gallery cover should be parsed");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (condition) return;
            _failures++;
            Console.Error.WriteLine("FAIL: " + message);
        }

        private static void AssertEqual(int expected, int actual, string message)
        {
            if (expected == actual) return;
            _failures++;
            Console.Error.WriteLine(
                "FAIL: " + message + " (expected " + expected.ToString() +
                ", actual " + actual.ToString() + ")");
        }
    }
}
