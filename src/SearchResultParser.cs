using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace QingYingDownloader
{
    public sealed class SearchResultItem : INotifyPropertyChanged
    {
        private bool _selected;
        private Image _cover;

        public string AwemeId { get; set; }
        public string Title { get; set; }
        public string Author { get; set; }
        public string PublishedText { get; set; }
        public string LikesText { get; set; }
        public string DurationText { get; set; }
        public string CoverUrl { get; set; }
        public string DownloadUrl { get; set; }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                OnPropertyChanged("Selected");
            }
        }

        public Image Cover
        {
            get { return _cover; }
            set
            {
                if (object.ReferenceEquals(_cover, value)) return;
                Image old = _cover;
                _cover = value;
                OnPropertyChanged("Cover");
                if (old != null) old.Dispose();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public static class SearchResultParser
    {
        public static IList<SearchResultItem> LoadJsonLines(string path)
        {
            List<SearchResultItem> results = new List<SearchResultItem>();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return results;

            DataContractJsonSerializer serializer =
                new DataContractJsonSerializer(typeof(SearchAwemeDocument));
            foreach (string rawLine in File.ReadLines(path, Encoding.UTF8))
            {
                string line = rawLine == null ? string.Empty : rawLine.Trim();
                if (line.Length == 0) continue;
                try
                {
                    SearchAwemeDocument document;
                    using (MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(line)))
                    {
                        document = serializer.ReadObject(stream) as SearchAwemeDocument;
                    }
                    SearchResultItem item = Convert(document);
                    if (item != null) results.Add(item);
                }
                catch
                {
                    // A single malformed search row must not hide valid results.
                }
            }
            return results;
        }

        private static SearchResultItem Convert(SearchAwemeDocument document)
        {
            if (document == null || string.IsNullOrWhiteSpace(document.AwemeId)) return null;
            SearchResultItem item = new SearchResultItem();
            item.AwemeId = document.AwemeId.Trim();
            item.Title = NormalizeText(document.Description);
            if (item.Title.Length == 0) item.Title = "无标题作品";
            item.Author = document.Author == null
                ? "未知作者"
                : NormalizeText(document.Author.Nickname);
            if (item.Author.Length == 0) item.Author = "未知作者";
            item.PublishedText = FormatPublishedAt(document.CreateTime);
            item.LikesText = FormatCount(document.Statistics == null ? 0 : document.Statistics.DiggCount);
            item.DurationText = FormatDuration(document.Video == null ? 0 : document.Video.Duration);
            item.CoverUrl = FindCover(document);
            bool isGallery = document.Images != null || document.ImagePostInfo != null ||
                document.AwemeType == 2 || document.AwemeType == 68 || document.AwemeType == 150;
            item.DownloadUrl = "https://www.douyin.com/" +
                (isGallery ? "note/" : "video/") + item.AwemeId;
            item.Selected = false;
            return item;
        }

        private static string NormalizeText(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string[] parts = value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        private static string FormatPublishedAt(long seconds)
        {
            if (seconds <= 0) return "-";
            try
            {
                DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                return epoch.AddSeconds(seconds).ToLocalTime().ToString("yyyy-MM-dd");
            }
            catch { return "-"; }
        }

        private static string FormatCount(long value)
        {
            if (value < 10000) return Math.Max(0, value).ToString();
            return (value / 10000D).ToString("0.#") + "万";
        }

        private static string FormatDuration(long milliseconds)
        {
            if (milliseconds <= 0) return "-";
            long totalSeconds = (long)Math.Ceiling(milliseconds / 1000D);
            return (totalSeconds / 60).ToString("00") + ":" +
                   (totalSeconds % 60).ToString("00");
        }

        private static string FindCover(SearchAwemeDocument document)
        {
            if (document.Video != null)
            {
                string url = FirstUrl(document.Video.OriginCover);
                if (url.Length > 0) return url;
                url = FirstUrl(document.Video.Cover);
                if (url.Length > 0) return url;
                url = FirstUrl(document.Video.DynamicCover);
                if (url.Length > 0) return url;
            }
            List<GalleryImage> images = document.Images;
            if ((images == null || images.Count == 0) && document.ImagePostInfo != null)
                images = document.ImagePostInfo.Images;
            if (images != null)
            {
                foreach (GalleryImage image in images)
                {
                    if (image == null) continue;
                    string url = FirstUrl(image.OriginImage);
                    if (url.Length > 0) return url;
                    url = FirstUrl(image.DisplayImage);
                    if (url.Length > 0) return url;
                    if (image.UrlList != null && image.UrlList.Count > 0)
                        return image.UrlList[0] ?? string.Empty;
                }
            }
            return string.Empty;
        }

        private static string FirstUrl(MediaAddress address)
        {
            if (address == null || address.UrlList == null) return string.Empty;
            foreach (string url in address.UrlList)
            {
                if (!string.IsNullOrWhiteSpace(url)) return url;
            }
            return string.Empty;
        }

        [DataContract]
        private sealed class SearchAwemeDocument
        {
            [DataMember(Name = "aweme_id")] public string AwemeId { get; set; }
            [DataMember(Name = "desc")] public string Description { get; set; }
            [DataMember(Name = "create_time")] public long CreateTime { get; set; }
            [DataMember(Name = "aweme_type")] public long AwemeType { get; set; }
            [DataMember(Name = "author")] public SearchAuthor Author { get; set; }
            [DataMember(Name = "statistics")] public SearchStatistics Statistics { get; set; }
            [DataMember(Name = "video")] public SearchVideo Video { get; set; }
            [DataMember(Name = "images")] public List<GalleryImage> Images { get; set; }
            [DataMember(Name = "image_post_info")] public SearchImagePostInfo ImagePostInfo { get; set; }
        }

        [DataContract]
        private sealed class SearchImagePostInfo
        {
            [DataMember(Name = "images")] public List<GalleryImage> Images { get; set; }
        }

        [DataContract]
        private sealed class SearchAuthor
        {
            [DataMember(Name = "nickname")] public string Nickname { get; set; }
        }

        [DataContract]
        private sealed class SearchStatistics
        {
            [DataMember(Name = "digg_count")] public long DiggCount { get; set; }
        }

        [DataContract]
        private sealed class SearchVideo
        {
            [DataMember(Name = "duration")] public long Duration { get; set; }
            [DataMember(Name = "origin_cover")] public MediaAddress OriginCover { get; set; }
            [DataMember(Name = "cover")] public MediaAddress Cover { get; set; }
            [DataMember(Name = "dynamic_cover")] public MediaAddress DynamicCover { get; set; }
        }

        [DataContract]
        private sealed class GalleryImage
        {
            [DataMember(Name = "url_list")] public List<string> UrlList { get; set; }
            [DataMember(Name = "origin_image")] public MediaAddress OriginImage { get; set; }
            [DataMember(Name = "display_image")] public MediaAddress DisplayImage { get; set; }
        }

        [DataContract]
        private sealed class MediaAddress
        {
            [DataMember(Name = "url_list")] public List<string> UrlList { get; set; }
        }
    }
}
