using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace QingYingDownloader
{
    public static class LinkParser
    {
        private static readonly Regex LinkPattern = new Regex(
            @"(?i)(?:https?://)?(?:(?:www|v|s|live)\.)?(?:douyin\.com|iesdouyin\.com)(?:/[^\s<>\""']*)?(?:\?[^\s<>\""']*)?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex ModalIdPattern = new Regex(
            @"(?i)(?:^|[?&])modal_id=\d+(?:&|$)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly char[] TrailingPunctuation = new char[]
        {
            '.', ',', ';', ':', '!', '?', ')', ']', '}', '>',
            '。', '，', '；', '：', '！', '？', '）', '】', '》', '」', '』'
        };

        public static IList<string> Extract(string input)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(input)) return result;

            MatchCollection matches = LinkPattern.Matches(input);
            foreach (Match match in matches)
            {
                string candidate = match.Value.Trim().TrimEnd(TrailingPunctuation);
                if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    candidate = "https://" + candidate;
                }

                Uri uri;
                if (!Uri.TryCreate(candidate, UriKind.Absolute, out uri)) continue;
                if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) continue;
                if (!IsAllowedHost(uri.Host)) continue;
                if (!IsDownloadTarget(uri)) continue;

                UriBuilder normalized = new UriBuilder(uri);
                normalized.Scheme = Uri.UriSchemeHttps;
                normalized.Port = -1;
                string value = normalized.Uri.AbsoluteUri;
                if (seen.Add(value)) result.Add(value);
            }

            return result;
        }

        public static bool IsSupported(string value)
        {
            return Extract(value).Count == 1;
        }

        public static bool ContainsDouyinAddress(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            MatchCollection matches = LinkPattern.Matches(input);
            foreach (Match match in matches)
            {
                string candidate = match.Value.Trim().TrimEnd(TrailingPunctuation);
                if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    candidate = "https://" + candidate;
                }

                Uri uri;
                if (Uri.TryCreate(candidate, UriKind.Absolute, out uri) && IsAllowedHost(uri.Host))
                    return true;
            }
            return false;
        }

        private static bool IsDownloadTarget(Uri uri)
        {
            string host = uri.Host.TrimEnd('.').ToLowerInvariant();
            string path = uri.AbsolutePath.Trim('/');

            // 抖音“分享 → 复制链接”生成的短链，路径中的代码会跳转到具体内容。
            if (host == "v.douyin.com" || host == "s.douyin.com")
                return path.Length > 0;

            // 直播间既可能是 live.douyin.com/{room_id}，也可能使用
            // www.douyin.com/follow/live/{room_id} 形式。
            if (host == "live.douyin.com") return path.Length > 0;

            // 浏览器播放页有时把作品编号放在 modal_id 查询参数中。
            if (ModalIdPattern.IsMatch(uri.Query)) return true;

            if (path.Length == 0) return false;
            string[] segments = path.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return false;

            string first = segments[0].ToLowerInvariant();
            if (first == "video" || first == "note" || first == "gallery" || first == "user" ||
                first == "collection" || first == "mix" || first == "music")
            {
                return segments.Length >= 2 && segments[1].Length > 0;
            }

            if (first == "share" && segments.Length >= 3)
            {
                string kind = segments[1].ToLowerInvariant();
                return kind == "video" || kind == "note" || kind == "slides";
            }

            if (first == "follow" && segments.Length >= 3 &&
                string.Equals(segments[1], "live", StringComparison.OrdinalIgnoreCase))
                return segments[2].Length > 0;

            return false;
        }

        private static bool IsAllowedHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string normalized = host.TrimEnd('.').ToLowerInvariant();
            return normalized == "douyin.com" ||
                   normalized.EndsWith(".douyin.com", StringComparison.Ordinal) ||
                   normalized == "iesdouyin.com" ||
                   normalized.EndsWith(".iesdouyin.com", StringComparison.Ordinal);
        }
    }
}
