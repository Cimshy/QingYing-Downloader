using System;
using System.Text.RegularExpressions;

namespace QingYingDownloader
{
    public sealed class OutputSignal
    {
        public int Progress { get; set; }
        public string Status { get; set; }
        public bool IsError { get; set; }
        public string CleanLine { get; set; }
        public bool HasTotalCount { get; set; }
        public bool HasSuccessCount { get; set; }
        public bool HasFailedCount { get; set; }
        public bool HasSkippedCount { get; set; }
        public bool HasCollectionLimit { get; set; }
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public int SkippedCount { get; set; }
        public int CollectedCount { get; set; }
        public int ProfileCount { get; set; }
    }

    public static class OutputInterpreter
    {
        private static readonly Regex AnsiPattern = new Regex(
            @"\x1B(?:[@-Z\\-_]|\[[0-?]*[ -/]*[@-~])",
            RegexOptions.Compiled);

        private static readonly Regex PercentPattern = new Regex(
            @"(?<!\d)(\d{1,3}(?:\.\d+)?)\s*%",
            RegexOptions.Compiled);

        private static readonly Regex SuccessPattern = new Regex(
            @"成功\s*(\d+)", RegexOptions.Compiled);

        private static readonly Regex TotalPattern = new Regex(
            @"总(?:计|数)?\s*(\d+)", RegexOptions.Compiled);

        private static readonly Regex FailedPattern = new Regex(
            @"失败\s*(\d+)", RegexOptions.Compiled);

        private static readonly Regex SkippedPattern = new Regex(
            @"跳过\s*(\d+)", RegexOptions.Compiled);

        private static readonly Regex MachineResultPattern = new Regex(
            @"^QINGYING_RESULT\s+total=(\d+)\s+success=(\d+)\s+failed=(\d+)\s+skipped=(\d+)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex EnglishTablePattern = new Regex(
            @"^[|\u2502]\s*(Total|Success|Failed|Skipped)\s*[|\u2502]\s*(\d+)\s*[|\u2502]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex CollectionLimitPattern = new Regex(
            @"^QINGYING_COLLECTION_LIMIT\s+fetched=(\d+)\s+profile=(\d+)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static OutputSignal Interpret(string line, int currentProgress)
        {
            OutputSignal signal = new OutputSignal();
            string clean = Clean(line);
            signal.CleanLine = clean;
            signal.Progress = currentProgress;
            signal.Status = string.Empty;

            if (clean.Length == 0) return signal;

            Match machineResult = MachineResultPattern.Match(clean);
            if (machineResult.Success)
            {
                signal.HasTotalCount = true;
                signal.HasSuccessCount = true;
                signal.HasFailedCount = true;
                signal.HasSkippedCount = true;
                signal.TotalCount = int.Parse(machineResult.Groups[1].Value);
                signal.SuccessCount = int.Parse(machineResult.Groups[2].Value);
                signal.FailedCount = int.Parse(machineResult.Groups[3].Value);
                signal.SkippedCount = int.Parse(machineResult.Groups[4].Value);
                signal.Progress = Math.Max(signal.Progress, 99);
                signal.Status = "正在整理批量结果";
            }

            Match collectionLimit = CollectionLimitPattern.Match(clean);
            if (collectionLimit.Success)
            {
                signal.HasCollectionLimit = true;
                signal.CollectedCount = int.Parse(collectionLimit.Groups[1].Value);
                signal.ProfileCount = int.Parse(collectionLimit.Groups[2].Value);
            }

            Match percent = PercentPattern.Match(clean);
            if (percent.Success)
            {
                double numeric;
                if (double.TryParse(percent.Groups[1].Value, out numeric))
                {
                    signal.Progress = Math.Max(currentProgress, Math.Min(99, (int)Math.Round(numeric)));
                    signal.Status = "正在下载文件";
                }
            }

            if (ContainsAny(clean, "解析链接", "URL type", "URL 类型", "短链"))
            {
                signal.Progress = Math.Max(signal.Progress, 15);
                signal.Status = "正在解析链接";
            }
            if (ContainsAny(clean, "创建下载器", "获取详情", "video detail", "API request"))
            {
                signal.Progress = Math.Max(signal.Progress, 30);
                signal.Status = "正在获取作品信息";
            }
            if (ContainsAny(clean, "执行下载", "下载作品", "Downloading", "下载文件"))
            {
                signal.Progress = Math.Max(signal.Progress, 55);
                signal.Status = "正在下载资源";
            }
            if (ContainsAny(clean, "记录历史", "写入数据库", "Overall Summary", "Overall"))
            {
                signal.Progress = Math.Max(signal.Progress, 92);
                signal.Status = "正在整理文件";
            }

            Match total = TotalPattern.Match(clean);
            if (total.Success)
            {
                int totalCount;
                if (int.TryParse(total.Groups[1].Value, out totalCount))
                {
                    signal.HasTotalCount = true;
                    signal.TotalCount = totalCount;
                }
            }
            Match success = SuccessPattern.Match(clean);
            if (success.Success)
            {
                int successCount;
                if (int.TryParse(success.Groups[1].Value, out successCount))
                {
                    signal.HasSuccessCount = true;
                    signal.SuccessCount = successCount;
                }
            }
            Match failed = FailedPattern.Match(clean);
            if (failed.Success)
            {
                int failedCount;
                if (int.TryParse(failed.Groups[1].Value, out failedCount))
                {
                    signal.HasFailedCount = true;
                    signal.FailedCount = failedCount;
                }
            }
            Match skipped = SkippedPattern.Match(clean);
            if (skipped.Success)
            {
                int skippedCount;
                if (int.TryParse(skipped.Groups[1].Value, out skippedCount))
                {
                    signal.HasSkippedCount = true;
                    signal.SkippedCount = skippedCount;
                }
            }

            Match englishRow = EnglishTablePattern.Match(clean);
            if (englishRow.Success)
            {
                int count;
                if (int.TryParse(englishRow.Groups[2].Value, out count))
                {
                    string metric = englishRow.Groups[1].Value;
                    if (metric.Equals("Total", StringComparison.OrdinalIgnoreCase))
                    {
                        signal.HasTotalCount = true;
                        signal.TotalCount = count;
                    }
                    else if (metric.Equals("Success", StringComparison.OrdinalIgnoreCase))
                    {
                        signal.HasSuccessCount = true;
                        signal.SuccessCount = count;
                    }
                    else if (metric.Equals("Failed", StringComparison.OrdinalIgnoreCase))
                    {
                        signal.HasFailedCount = true;
                        signal.FailedCount = count;
                    }
                    else if (metric.Equals("Skipped", StringComparison.OrdinalIgnoreCase))
                    {
                        signal.HasSkippedCount = true;
                        signal.SkippedCount = count;
                    }
                }
            }

            signal.IsError = ContainsAny(clean, "ERROR", "Traceback", "下载失败", "Download failed", "链接无效");
            return signal;
        }

        public static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string result = AnsiPattern.Replace(value, string.Empty);
            result = result.Replace("\r", string.Empty).Trim();
            return result;
        }

        private static bool ContainsAny(string value, params string[] needles)
        {
            foreach (string needle in needles)
            {
                if (value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }
}
