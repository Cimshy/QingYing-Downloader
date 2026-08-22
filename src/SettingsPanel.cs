using System;
using System.Drawing;
using System.Windows.Forms;

namespace QingYingDownloader
{
    public sealed class SettingsPanel : UserControl
    {
        private static readonly Color Background = Color.FromArgb(248, 247, 244);
        private static readonly Color Surface = Color.White;
        private static readonly Color Accent = Color.FromArgb(206, 54, 44);
        private static readonly Color TextPrimary = Color.FromArgb(33, 37, 41);
        private static readonly Color TextMuted = Color.FromArgb(112, 117, 122);

        private CheckBox _video;
        private CheckBox _cover;
        private CheckBox _musicAsset;
        private CheckBox _avatar;
        private CheckBox _metadata;

        private CheckBox _modePost;
        private CheckBox _modeLike;
        private CheckBox _modeMix;
        private CheckBox _modeMusic;
        private CheckBox _modeCollect;
        private CheckBox _modeCollectMix;
        private NumericUpDown _limitPost;
        private NumericUpDown _limitLike;
        private NumericUpDown _limitMix;
        private NumericUpDown _limitMusic;
        private NumericUpDown _limitCollect;
        private NumericUpDown _limitCollectMix;
        private CheckBox _increasePost;
        private CheckBox _increaseLike;
        private CheckBox _increaseMix;
        private CheckBox _increaseMusic;
        private DateTimePicker _startDate;
        private DateTimePicker _endDate;

        private ComboBox _quality;
        private CheckBox _folderStyle;
        private CheckBox _groupByMode;
        private CheckBox _downloadPinned;
        private CheckBox _homepageScreenshot;
        private ComboBox _authorStyle;
        private TextBox _fileTemplate;
        private TextBox _folderTemplate;

        private NumericUpDown _threads;
        private NumericUpDown _retries;
        private NumericUpDown _rateLimit;
        private TextBox _proxy;
        private CheckBox _browserFallback;
        private CheckBox _browserHeadless;
        private NumericUpDown _browserScrolls;
        private NumericUpDown _browserIdle;
        private NumericUpDown _browserWait;
        private NumericUpDown _liveDuration;
        private NumericUpDown _liveChunk;
        private NumericUpDown _liveIdle;

        private CheckBox _comments;
        private CheckBox _commentReplies;
        private NumericUpDown _maxComments;
        private NumericUpDown _commentPageSize;
        private CheckBox _transcript;
        private TextBox _transcriptModel;
        private TextBox _transcriptDirectory;
        private TextBox _transcriptApiUrl;
        private TextBox _transcriptApiEnv;
        private TextBox _transcriptApiKey;
        private CheckBox _transcriptText;
        private CheckBox _transcriptJson;
        private CheckBox _notifications;
        private CheckBox _notifySuccess;
        private CheckBox _notifyFailure;
        private CheckBox _barkEnabled;
        private TextBox _barkUrl;
        private TextBox _barkSound;
        private CheckBox _telegramEnabled;
        private TextBox _telegramToken;
        private TextBox _telegramChatId;
        private CheckBox _webhookEnabled;
        private TextBox _webhookUrl;
        private TextBox _accountCookie;

        public SettingsPanel()
        {
            Dock = DockStyle.Fill;
            BackColor = Background;
            Font = new Font("Microsoft YaHei UI", 9F);
            BuildInterface();
        }

        public event EventHandler SaveRequested;

        public void Apply(AppState state, SecureSettings secrets)
        {
            _video.Checked = state.IncludeVideo;
            _cover.Checked = state.IncludeCover;
            _musicAsset.Checked = state.IncludeMusic;
            _avatar.Checked = state.IncludeAvatar;
            _metadata.Checked = state.IncludeMetadata;
            _modePost.Checked = state.ModePost;
            _modeLike.Checked = state.ModeLike;
            _modeMix.Checked = state.ModeMix;
            _modeMusic.Checked = state.ModeMusic;
            _modeCollect.Checked = state.ModeCollect;
            _modeCollectMix.Checked = state.ModeCollectMix;
            SetNumber(_limitPost, state.LimitPost);
            SetNumber(_limitLike, state.LimitLike);
            SetNumber(_limitMix, state.LimitMix);
            SetNumber(_limitMusic, state.LimitMusic);
            SetNumber(_limitCollect, state.LimitCollect);
            SetNumber(_limitCollectMix, state.LimitCollectMix);
            _increasePost.Checked = state.IncreasePost;
            _increaseLike.Checked = state.IncreaseLike;
            _increaseMix.Checked = state.IncreaseMix;
            _increaseMusic.Checked = state.IncreaseMusic;
            SetDate(_startDate, state.StartTime);
            SetDate(_endDate, state.EndTime);
            SelectValue(_quality, state.VideoQuality);
            _folderStyle.Checked = state.FolderStyle;
            _groupByMode.Checked = state.GroupByMode;
            _downloadPinned.Checked = state.DownloadPinned;
            _homepageScreenshot.Checked = state.HomepageScreenshot;
            SelectValue(_authorStyle, state.AuthorDirectoryStyle);
            _fileTemplate.Text = state.FileNameTemplate;
            _folderTemplate.Text = state.FolderTemplate;
            SetNumber(_threads, state.ThreadCount);
            SetNumber(_retries, state.RetryTimes);
            SetNumber(_rateLimit, state.RateLimit);
            _proxy.Text = state.Proxy;
            _browserFallback.Checked = state.BrowserFallbackEnabled;
            _browserHeadless.Checked = state.BrowserHeadless;
            SetNumber(_browserScrolls, state.BrowserMaxScrolls);
            SetNumber(_browserIdle, state.BrowserIdleRounds);
            SetNumber(_browserWait, state.BrowserWaitTimeoutSeconds);
            SetNumber(_liveDuration, state.LiveMaxDurationSeconds);
            SetNumber(_liveChunk, state.LiveChunkSize);
            SetNumber(_liveIdle, state.LiveIdleTimeoutSeconds);
            _comments.Checked = state.CommentsEnabled;
            _commentReplies.Checked = state.CommentsIncludeReplies;
            SetNumber(_maxComments, state.MaxComments);
            SetNumber(_commentPageSize, state.CommentPageSize);
            _transcript.Checked = state.TranscriptEnabled;
            _transcriptModel.Text = state.TranscriptModel;
            _transcriptDirectory.Text = state.TranscriptOutputDirectory;
            _transcriptApiUrl.Text = state.TranscriptApiUrl;
            _transcriptApiEnv.Text = state.TranscriptApiKeyEnvironment;
            _transcriptText.Checked = state.TranscriptText;
            _transcriptJson.Checked = state.TranscriptJson;
            _notifications.Checked = state.NotificationsEnabled;
            _notifySuccess.Checked = state.NotificationsOnSuccess;
            _notifyFailure.Checked = state.NotificationsOnFailure;
            _barkEnabled.Checked = state.BarkEnabled;
            _barkSound.Text = state.BarkSound;
            _telegramEnabled.Checked = state.TelegramEnabled;
            _telegramChatId.Text = state.TelegramChatId;
            _webhookEnabled.Checked = state.WebhookEnabled;

            secrets = secrets ?? new SecureSettings();
            _accountCookie.Text = secrets.AccountCookie;
            _transcriptApiKey.Text = secrets.TranscriptApiKey;
            _barkUrl.Text = secrets.BarkUrl;
            _telegramToken.Text = secrets.TelegramBotToken;
            _webhookUrl.Text = secrets.WebhookUrl;
        }

        public void CaptureState(AppState state, SecureSettings secrets)
        {
            state.IncludeVideo = _video.Checked;
            state.IncludeCover = _cover.Checked;
            state.IncludeMusic = _musicAsset.Checked;
            state.IncludeAvatar = _avatar.Checked;
            state.IncludeMetadata = _metadata.Checked;
            state.ModePost = _modePost.Checked;
            state.ModeLike = _modeLike.Checked;
            state.ModeMix = _modeMix.Checked;
            state.ModeMusic = _modeMusic.Checked;
            state.ModeCollect = _modeCollect.Checked;
            state.ModeCollectMix = _modeCollectMix.Checked;
            state.LimitPost = (int)_limitPost.Value;
            state.LimitLike = (int)_limitLike.Value;
            state.LimitMix = (int)_limitMix.Value;
            state.LimitMusic = (int)_limitMusic.Value;
            state.LimitCollect = (int)_limitCollect.Value;
            state.LimitCollectMix = (int)_limitCollectMix.Value;
            state.IncreasePost = _increasePost.Checked;
            state.IncreaseLike = _increaseLike.Checked;
            state.IncreaseMix = _increaseMix.Checked;
            state.IncreaseMusic = _increaseMusic.Checked;
            state.StartTime = GetDate(_startDate);
            state.EndTime = GetDate(_endDate);
            state.VideoQuality = SelectedValue(_quality, "original");
            state.FolderStyle = _folderStyle.Checked;
            state.GroupByMode = _groupByMode.Checked;
            state.DownloadPinned = _downloadPinned.Checked;
            state.HomepageScreenshot = _homepageScreenshot.Checked;
            state.AuthorDirectoryStyle = SelectedValue(_authorStyle, "nickname");
            state.FileNameTemplate = _fileTemplate.Text.Trim();
            state.FolderTemplate = _folderTemplate.Text.Trim();
            state.ThreadCount = (int)_threads.Value;
            state.RetryTimes = (int)_retries.Value;
            state.RateLimit = (int)_rateLimit.Value;
            state.Proxy = _proxy.Text.Trim();
            state.BrowserFallbackEnabled = _browserFallback.Checked;
            state.BrowserHeadless = _browserHeadless.Checked;
            state.BrowserMaxScrolls = (int)_browserScrolls.Value;
            state.BrowserIdleRounds = (int)_browserIdle.Value;
            state.BrowserWaitTimeoutSeconds = (int)_browserWait.Value;
            state.LiveMaxDurationSeconds = (int)_liveDuration.Value;
            state.LiveChunkSize = (int)_liveChunk.Value;
            state.LiveIdleTimeoutSeconds = (int)_liveIdle.Value;
            state.CommentsEnabled = _comments.Checked;
            state.CommentsIncludeReplies = _commentReplies.Checked;
            state.MaxComments = (int)_maxComments.Value;
            state.CommentPageSize = (int)_commentPageSize.Value;
            state.TranscriptEnabled = _transcript.Checked;
            state.TranscriptModel = _transcriptModel.Text.Trim();
            state.TranscriptOutputDirectory = _transcriptDirectory.Text.Trim();
            state.TranscriptApiUrl = _transcriptApiUrl.Text.Trim();
            state.TranscriptApiKeyEnvironment = _transcriptApiEnv.Text.Trim();
            state.TranscriptText = _transcriptText.Checked;
            state.TranscriptJson = _transcriptJson.Checked;
            state.NotificationsEnabled = _notifications.Checked;
            state.NotificationsOnSuccess = _notifySuccess.Checked;
            state.NotificationsOnFailure = _notifyFailure.Checked;
            state.BarkEnabled = _barkEnabled.Checked;
            state.BarkSound = _barkSound.Text.Trim();
            state.TelegramEnabled = _telegramEnabled.Checked;
            state.TelegramChatId = _telegramChatId.Text.Trim();
            state.WebhookEnabled = _webhookEnabled.Checked;

            secrets.AccountCookie = _accountCookie.Text.Trim();
            secrets.TranscriptApiKey = _transcriptApiKey.Text.Trim();
            secrets.BarkUrl = _barkUrl.Text.Trim();
            secrets.TelegramBotToken = _telegramToken.Text.Trim();
            secrets.WebhookUrl = _webhookUrl.Text.Trim();
        }

        public bool ValidateSettings(out string message)
        {
            if (!_video.Checked && !_cover.Checked && !_musicAsset.Checked &&
                !_avatar.Checked && !_metadata.Checked)
            {
                message = "请至少选择一种要保存的内容。";
                return false;
            }

            bool ordinaryMode = _modePost.Checked || _modeLike.Checked ||
                                _modeMix.Checked || _modeMusic.Checked;
            bool accountMode = _modeCollect.Checked || _modeCollectMix.Checked;
            if (!ordinaryMode && !accountMode)
            {
                message = "请至少选择一种主页下载范围。";
                return false;
            }
            if (ordinaryMode && accountMode)
            {
                message = "“本人收藏/收藏合集”必须单独使用，不能与作品、喜欢、合集或音乐同时选择。";
                return false;
            }
            if (accountMode && string.IsNullOrWhiteSpace(_accountCookie.Text))
            {
                message = "本人收藏功能需要账号 Cookie；普通公开内容仍然无需登录。";
                return false;
            }
            if (_startDate.Checked && _endDate.Checked && _startDate.Value.Date > _endDate.Value.Date)
            {
                message = "开始日期不能晚于结束日期。";
                return false;
            }
            if (!_fileTemplate.Text.Contains("{id}") || !_folderTemplate.Text.Contains("{id}"))
            {
                message = "文件名和文件夹模板都必须包含 {id}，以防止作品重名覆盖。";
                return false;
            }
            if (_transcript.Checked && !_transcriptText.Checked && !_transcriptJson.Checked)
            {
                message = "开启视频转写后，请至少选择 TXT 或 JSON 一种输出格式。";
                return false;
            }
            if (_notifications.Checked && !_barkEnabled.Checked &&
                !_telegramEnabled.Checked && !_webhookEnabled.Checked)
            {
                message = "开启完成通知后，请至少启用一种通知方式。";
                return false;
            }
            message = string.Empty;
            return true;
        }

        private void BuildInterface()
        {
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 62;
            footer.BackColor = Surface;
            footer.Padding = new Padding(18, 12, 18, 10);

            Label hint = new Label();
            hint.Text = "设置保存在本机；公开内容默认无需登录";
            hint.ForeColor = TextMuted;
            hint.AutoSize = true;
            hint.Location = new Point(18, 22);

            Button save = new Button();
            save.Text = "保存并应用设置";
            save.BackColor = Accent;
            save.ForeColor = Color.White;
            save.FlatStyle = FlatStyle.Flat;
            save.FlatAppearance.BorderSize = 0;
            save.Size = new Size(150, 36);
            save.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            save.Location = new Point(Width - 168, 13);
            footer.Resize += delegate { save.Left = footer.ClientSize.Width - save.Width - 18; };
            save.Click += delegate
            {
                EventHandler handler = SaveRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };
            footer.Controls.Add(hint);
            footer.Controls.Add(save);

            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            tabs.Padding = new Point(16, 6);
            tabs.TabPages.Add(BuildDownloadRangePage());
            tabs.TabPages.Add(BuildSaveRulesPage());
            tabs.TabPages.Add(BuildNetworkPage());
            tabs.TabPages.Add(BuildExtensionPage());

            Controls.Add(tabs);
            Controls.Add(footer);
        }

        private TabPage BuildDownloadRangePage()
        {
            TabPage page = CreatePage("下载范围");
            Panel assets = CreateCard(page, "保存内容", "可只保存视频，也可附带封面、原声、头像和作品信息", 18, 18, 190);
            _video = AddCheck(assets, "视频 / 图文原图", 24, 76);
            _cover = AddCheck(assets, "封面", 190, 76);
            _musicAsset = AddCheck(assets, "作品原声", 310, 76);
            _avatar = AddCheck(assets, "作者头像", 455, 76);
            _metadata = AddCheck(assets, "JSON 作品信息", 600, 76);
            AddInfo(assets, "上游会优先选择无水印资源，并对视频文件执行完整性校验。", 24, 124);

            Panel modes = CreateCard(page, "主页批量范围", "仅用户主页链接使用；数量 0 表示不限，增量表示跳过本地已有作品", 18, 224, 280);
            AddModeRow(modes, "发布作品", 72, out _modePost, out _limitPost, out _increasePost, true);
            AddModeRow(modes, "喜欢作品", 108, out _modeLike, out _limitLike, out _increaseLike, true);
            AddModeRow(modes, "作者合集", 144, out _modeMix, out _limitMix, out _increaseMix, true);
            AddModeRow(modes, "作者音乐", 180, out _modeMusic, out _limitMusic, out _increaseMusic, true);
            AddModeRow(modes, "本人收藏", 216, out _modeCollect, out _limitCollect, out _increasePost, false);
            AddModeRow(modes, "本人收藏合集", 252, out _modeCollectMix, out _limitCollectMix, out _increaseLike, false);

            // The final two rows do not support incremental mode upstream. Restore the
            // actual post/like controls overwritten by the helper's unused out values.
            _increasePost = FindCheck(modes, "发布作品增量");
            _increaseLike = FindCheck(modes, "喜欢作品增量");

            Panel dates = CreateCard(page, "发布时间过滤", "留空表示不限制日期", 18, 522, 150);
            AddLabel(dates, "开始日期", 24, 76, 70);
            _startDate = AddDate(dates, 100, 70);
            AddLabel(dates, "结束日期", 360, 76, 70);
            _endDate = AddDate(dates, 436, 70);
            return page;
        }

        private TabPage BuildSaveRulesPage()
        {
            TabPage page = CreatePage("保存与画质");
            Panel quality = CreateCard(page, "视频画质", "默认优先上传原画；探测失败时自动使用最高转码档", 18, 18, 150);
            AddLabel(quality, "选择画质", 24, 78, 80);
            _quality = AddCombo(quality, 110, 72, 260);
            AddItem(_quality, "原画（默认·最清晰）", "original");
            AddItem(_quality, "最高转码（速度优先）", "highest");
            AddItem(_quality, "最低可用（省流量）", "lowest");
            foreach (string resolution in new string[] { "1440p", "1080p", "720p", "540p", "480p", "360p" })
                AddItem(_quality, resolution, resolution);

            Panel layout = CreateCard(page, "目录结构", "控制作者目录、模式分组和主页附加内容", 18, 186, 190);
            _folderStyle = AddCheck(layout, "每个作品建立单独文件夹", 24, 76);
            _groupByMode = AddCheck(layout, "按 post / like / mix 等模式分组", 270, 76);
            _downloadPinned = AddCheck(layout, "包含主页置顶作品", 24, 118);
            _homepageScreenshot = AddCheck(layout, "保存作者主页首屏截图", 270, 118);
            AddLabel(layout, "作者目录", 560, 80, 70);
            _authorStyle = AddCombo(layout, 640, 74, 240);
            AddItem(_authorStyle, "仅昵称（直观）", "nickname");
            AddItem(_authorStyle, "仅用户 ID（稳定）", "sec_uid");
            AddItem(_authorStyle, "昵称 + 用户 ID（推荐重度用户）", "nickname_uid");

            Panel naming = CreateCard(page, "命名模板", "可用 {id} {title} {author} {date} {type} {mode} 等变量，必须包含 {id}", 18, 394, 210);
            AddLabel(naming, "文件名", 24, 78, 70);
            _fileTemplate = AddText(naming, 100, 72, 600, false);
            AddLabel(naming, "文件夹", 24, 126, 70);
            _folderTemplate = AddText(naming, 100, 120, 600, false);
            return page;
        }

        private TabPage BuildNetworkPage()
        {
            TabPage page = CreatePage("性能与网络");
            Panel performance = CreateCard(page, "下载性能", "并发过高容易触发平台限流，推荐保持默认值", 18, 18, 150);
            AddLabel(performance, "并发数", 24, 78, 60);
            _threads = AddNumber(performance, 90, 72, 1, 32, 5, 90);
            AddLabel(performance, "重试次数", 220, 78, 70);
            _retries = AddNumber(performance, 298, 72, 0, 10, 3, 90);
            AddLabel(performance, "每秒请求", 430, 78, 70);
            _rateLimit = AddNumber(performance, 508, 72, 1, 50, 2, 90);
            AddLabel(performance, "代理", 630, 78, 40);
            _proxy = AddText(performance, 676, 72, 250, false);

            Panel browser = CreateCard(page, "浏览器兜底", "主页翻页受限时自动启用；匿名临时会话不会读取现有浏览器资料", 18, 186, 190);
            _browserFallback = AddCheck(browser, "启用浏览器兜底", 24, 76);
            _browserHeadless = AddCheck(browser, "后台运行（无窗口）", 210, 76);
            AddLabel(browser, "最大滚动", 24, 126, 70);
            _browserScrolls = AddNumber(browser, 100, 120, 1, 1000, 240, 90);
            AddLabel(browser, "空闲轮次", 230, 126, 70);
            _browserIdle = AddNumber(browser, 306, 120, 1, 50, 8, 90);
            AddLabel(browser, "等待秒数", 436, 126, 70);
            _browserWait = AddNumber(browser, 512, 120, 30, 3600, 600, 100);

            Panel live = CreateCard(page, "直播录制（实验性）", "粘贴直播间链接即可录制；时长 0 表示录到主播下播", 18, 394, 170);
            AddLabel(live, "最长秒数", 24, 88, 70);
            _liveDuration = AddNumber(live, 100, 82, 0, 86400, 0, 110);
            AddLabel(live, "分块字节", 250, 88, 70);
            _liveChunk = AddNumber(live, 326, 82, 4096, 1048576, 65536, 120);
            AddLabel(live, "空闲超时", 500, 88, 70);
            _liveIdle = AddNumber(live, 576, 82, 5, 600, 30, 100);
            return page;
        }

        private TabPage BuildExtensionPage()
        {
            TabPage page = CreatePage("扩展功能");
            Panel comments = CreateCard(page, "评论采集", "每个作品旁生成 comments.json；二级回复会增加请求量", 18, 18, 150);
            _comments = AddCheck(comments, "采集评论", 24, 76);
            _commentReplies = AddCheck(comments, "包含二级回复", 160, 76);
            AddLabel(comments, "最多评论", 330, 80, 70);
            _maxComments = AddNumber(comments, 406, 74, 0, 100000, 0, 100);
            AddLabel(comments, "每页", 550, 80, 45);
            _commentPageSize = AddNumber(comments, 600, 74, 1, 50, 20, 90);

            Panel transcript = CreateCard(page, "视频转写", "调用兼容 OpenAI Transcriptions 的接口；密钥在本机加密保存", 18, 186, 300);
            _transcript = AddCheck(transcript, "启用转写", 24, 76);
            _transcriptText = AddCheck(transcript, "TXT", 150, 76);
            _transcriptJson = AddCheck(transcript, "JSON", 230, 76);
            AddLabel(transcript, "模型", 24, 122, 70);
            _transcriptModel = AddText(transcript, 100, 116, 220, false);
            AddLabel(transcript, "输出目录", 350, 122, 70);
            _transcriptDirectory = AddText(transcript, 426, 116, 390, false);
            AddLabel(transcript, "接口地址", 24, 170, 70);
            _transcriptApiUrl = AddText(transcript, 100, 164, 716, false);
            AddLabel(transcript, "密钥环境变量", 24, 218, 90);
            _transcriptApiEnv = AddText(transcript, 120, 212, 200, false);
            AddLabel(transcript, "API 密钥", 350, 218, 70);
            _transcriptApiKey = AddText(transcript, 426, 212, 390, true);

            Panel notify = CreateCard(page, "完成通知", "支持 Bark、Telegram 和企业微信/飞书/钉钉 Webhook", 18, 504, 330);
            _notifications = AddCheck(notify, "启用通知", 24, 76);
            _notifySuccess = AddCheck(notify, "成功时", 150, 76);
            _notifyFailure = AddCheck(notify, "失败时", 260, 76);
            _barkEnabled = AddCheck(notify, "Bark", 24, 122);
            _barkUrl = AddText(notify, 120, 116, 520, true);
            _barkSound = AddText(notify, 660, 116, 120, false);
            _telegramEnabled = AddCheck(notify, "Telegram", 24, 170);
            _telegramToken = AddText(notify, 120, 164, 360, true);
            _telegramChatId = AddText(notify, 500, 164, 280, false);
            _webhookEnabled = AddCheck(notify, "Webhook", 24, 218);
            _webhookUrl = AddText(notify, 120, 212, 660, true);
            AddInfo(notify, "依次填写 Bark URL / 声音、Telegram Token / Chat ID、Webhook URL。", 24, 270);

            Panel account = CreateCard(page, "账号增强（可选）", "公开内容无需登录；仅“本人收藏/收藏合集”等账号私有数据需要手动 Cookie", 18, 852, 150);
            AddLabel(account, "Cookie", 24, 82, 70);
            _accountCookie = AddText(account, 100, 76, 680, true);
            return page;
        }

        private static TabPage CreatePage(string title)
        {
            TabPage page = new TabPage(title);
            page.BackColor = Background;
            page.AutoScroll = true;
            return page;
        }

        private static Panel CreateCard(Control page, string title, string subtitle, int left, int top, int height)
        {
            Panel card = new Panel();
            card.BackColor = Surface;
            card.BorderStyle = BorderStyle.FixedSingle;
            card.Location = new Point(left, top);
            card.Size = new Size(page.ClientSize.Width - 38, height);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            page.Controls.Add(card);
            Label heading = AddLabel(card, title, 22, 18, 500);
            heading.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            heading.ForeColor = TextPrimary;
            Label description = AddLabel(card, subtitle, 22, 46, 850);
            description.ForeColor = TextMuted;
            return card;
        }

        private static Label AddLabel(Control parent, string text, int left, int top, int width)
        {
            Label label = new Label();
            label.Text = text;
            label.Location = new Point(left, top);
            label.Size = new Size(width, 24);
            label.TextAlign = ContentAlignment.MiddleLeft;
            parent.Controls.Add(label);
            return label;
        }

        private static void AddInfo(Control parent, string text, int left, int top)
        {
            Label label = AddLabel(parent, text, left, top, 850);
            label.ForeColor = TextMuted;
        }

        private static CheckBox AddCheck(Control parent, string text, int left, int top)
        {
            CheckBox check = new CheckBox();
            check.Text = text;
            check.AutoSize = true;
            check.Location = new Point(left, top);
            check.ForeColor = TextPrimary;
            parent.Controls.Add(check);
            return check;
        }

        private void AddModeRow(
            Control parent,
            string title,
            int top,
            out CheckBox enabled,
            out NumericUpDown limit,
            out CheckBox increase,
            bool supportsIncrease)
        {
            enabled = AddCheck(parent, title, 24, top);
            AddLabel(parent, "数量", 230, top - 4, 45);
            limit = AddNumber(parent, 280, top - 7, 0, 100000, 0, 100);
            increase = AddCheck(parent, supportsIncrease ? title + "增量" : "不支持增量", 430, top);
            increase.Enabled = supportsIncrease;
            if (!supportsIncrease) increase.ForeColor = TextMuted;
        }

        private static CheckBox FindCheck(Control parent, string text)
        {
            foreach (Control control in parent.Controls)
            {
                CheckBox check = control as CheckBox;
                if (check != null && check.Text == text) return check;
            }
            return new CheckBox();
        }

        private static NumericUpDown AddNumber(
            Control parent,
            int left,
            int top,
            decimal minimum,
            decimal maximum,
            decimal value,
            int width)
        {
            NumericUpDown number = new NumericUpDown();
            number.Location = new Point(left, top);
            number.Size = new Size(width, 28);
            number.Minimum = minimum;
            number.Maximum = maximum;
            number.Value = Math.Max(minimum, Math.Min(maximum, value));
            number.BorderStyle = BorderStyle.FixedSingle;
            parent.Controls.Add(number);
            return number;
        }

        private static TextBox AddText(Control parent, int left, int top, int width, bool secret)
        {
            TextBox text = new TextBox();
            text.Location = new Point(left, top);
            text.Size = new Size(width, 28);
            text.BorderStyle = BorderStyle.FixedSingle;
            text.BackColor = Color.FromArgb(252, 252, 251);
            text.UseSystemPasswordChar = secret;
            parent.Controls.Add(text);
            return text;
        }

        private static ComboBox AddCombo(Control parent, int left, int top, int width)
        {
            ComboBox combo = new ComboBox();
            combo.Location = new Point(left, top);
            combo.Size = new Size(width, 30);
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            parent.Controls.Add(combo);
            return combo;
        }

        private static DateTimePicker AddDate(Control parent, int left, int top)
        {
            DateTimePicker picker = new DateTimePicker();
            picker.Location = new Point(left, top);
            picker.Size = new Size(200, 28);
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "yyyy-MM-dd";
            picker.ShowCheckBox = true;
            picker.Checked = false;
            parent.Controls.Add(picker);
            return picker;
        }

        private static void AddItem(ComboBox combo, string text, string value)
        {
            combo.Items.Add(new ChoiceItem(text, value));
            if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
        }

        private static void SelectValue(ComboBox combo, string value)
        {
            for (int index = 0; index < combo.Items.Count; index++)
            {
                ChoiceItem item = combo.Items[index] as ChoiceItem;
                if (item != null && string.Equals(item.Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedIndex = index;
                    return;
                }
            }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private static string SelectedValue(ComboBox combo, string fallback)
        {
            ChoiceItem item = combo.SelectedItem as ChoiceItem;
            return item == null ? fallback : item.Value;
        }

        private static void SetNumber(NumericUpDown control, int value)
        {
            decimal normalized = Math.Max(control.Minimum, Math.Min(control.Maximum, value));
            control.Value = normalized;
        }

        private static void SetDate(DateTimePicker picker, string value)
        {
            DateTime parsed;
            if (DateTime.TryParse(value, out parsed))
            {
                picker.Value = parsed;
                picker.Checked = true;
            }
            else
            {
                picker.Checked = false;
            }
        }

        private static string GetDate(DateTimePicker picker)
        {
            return picker.Checked ? picker.Value.ToString("yyyy-MM-dd") : string.Empty;
        }

        private sealed class ChoiceItem
        {
            public ChoiceItem(string text, string value)
            {
                Text = text;
                Value = value;
            }

            public string Text { get; private set; }
            public string Value { get; private set; }
            public override string ToString() { return Text; }
        }
    }
}
