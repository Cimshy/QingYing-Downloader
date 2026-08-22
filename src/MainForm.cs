using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingYingDownloader
{
    public sealed class MainForm : Form
    {
        private static readonly Color Background = Color.FromArgb(248, 247, 244);
        private static readonly Color Surface = Color.White;
        private static readonly Color Primary = Color.FromArgb(206, 54, 44);
        private static readonly Color PrimaryDark = Color.FromArgb(164, 39, 33);
        private static readonly Color Success = Color.FromArgb(25, 125, 112);
        private static readonly Color Danger = Color.FromArgb(190, 38, 45);
        private static readonly Color TextPrimary = Color.FromArgb(33, 37, 41);
        private static readonly Color TextMuted = Color.FromArgb(112, 117, 122);
        private static readonly Color Border = Color.FromArgb(229, 225, 217);

        private readonly BindingList<DownloadTask> _tasks = new BindingList<DownloadTask>();
        private readonly BindingList<DownloadRecord> _history;
        private readonly BindingList<SearchResultItem> _searchResults =
            new BindingList<SearchResultItem>();
        private readonly HashSet<string> _recordedTaskIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly AppStateStore _stateStore = new AppStateStore();
        private readonly DownloaderService _downloader;
        private readonly BackendToolService _toolService;
        private readonly AppState _state;
        private readonly SecureSettings _secrets;

        private RichTextBox _linkInput;
        private TextBox _pathText;
        private CheckBox _coverCheck;
        private CheckBox _musicCheck;
        private CheckBox _metadataCheck;
        private Button _addButton;
        private Button _startButton;
        private Button _cancelButton;
        private Button _retryButton;
        private Button _clearButton;
        private DataGridView _taskGrid;
        private DataGridView _historyGrid;
        private TextBox _logBox;
        private Label _queueSummary;
        private Label _runtimeBadge;
        private SettingsPanel _settingsPanel;
        private TabControl _mainTabs;
        private TextBox _searchText;
        private NumericUpDown _searchMaximum;
        private NumericUpDown _hotMaximum;
        private NumericUpDown _apiPort;
        private Button _searchButton;
        private Button _hotButton;
        private Button _apiStartButton;
        private Button _apiStopButton;
        private Button _openToolResultButton;
        private Label _toolStatus;
        private TextBox _toolLog;
        private DataGridView _searchResultGrid;
        private Label _searchResultSummary;
        private Button _downloadSearchSelectionButton;
        private Control _apiPanel;
        private Control _toolLogPanel;
        private string _latestToolResult = string.Empty;
        private int _searchResultGeneration;

        public MainForm()
        {
            _state = _stateStore.Load();
            _secrets = _stateStore.LoadSecureSettings();
            _history = new BindingList<DownloadRecord>(_state.History);
            foreach (DownloadRecord record in _state.History)
            {
                if (!string.IsNullOrEmpty(record.Id)) _recordedTaskIds.Add(record.Id);
            }

            InitializeWindow();
            BuildInterface();

            _downloader = new DownloaderService();
            _downloader.TaskUpdated += OnTaskUpdated;
            _downloader.LogReceived += OnLogReceived;
            _downloader.QueueStateChanged += OnQueueStateChanged;

            _toolService = new BackendToolService();
            _toolService.LogReceived += OnToolLogReceived;
            _toolService.StateChanged += OnToolStateChanged;
            _toolService.Completed += OnToolCompleted;

            ApplySavedState();
            UpdateRuntimeBadge();
            UpdateQueueSummary();
        }

        private void InitializeWindow()
        {
            Text = "清影下载器";
            BackColor = Background;
            ForeColor = TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1040, 720);
            Size = new Size(1220, 860);
            FormClosing += OnFormClosing;
        }

        private void BuildInterface()
        {
            Controls.Add(BuildTabs());
            Controls.Add(BuildHeader());
        }

        private Control BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 98;
            header.BackColor = Color.FromArgb(38, 35, 33);
            header.Padding = new Padding(28, 16, 28, 14);

            Label mark = new Label();
            mark.Text = "清";
            mark.ForeColor = Color.White;
            mark.BackColor = Primary;
            mark.Font = new Font("Microsoft YaHei UI", 21F, FontStyle.Bold);
            mark.TextAlign = ContentAlignment.MiddleCenter;
            mark.Size = new Size(58, 58);
            mark.Location = new Point(28, 18);

            Label title = new Label();
            title.Text = "清影下载器";
            title.ForeColor = Color.White;
            title.Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(102, 17);

            Label subtitle = new Label();
            subtitle.Text = "公开内容免登录 · 本地批量处理 · 视频 / 图文 / 主页 / 合集 / 直播";
            subtitle.ForeColor = Color.FromArgb(205, 198, 188);
            subtitle.Font = new Font("Microsoft YaHei UI", 9.5F);
            subtitle.AutoSize = true;
            subtitle.Location = new Point(105, 56);

            _runtimeBadge = new Label();
            _runtimeBadge.AutoSize = false;
            _runtimeBadge.Size = new Size(150, 30);
            _runtimeBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _runtimeBadge.Location = new Point(ClientSize.Width - 178, 30);
            _runtimeBadge.TextAlign = ContentAlignment.MiddleCenter;
            _runtimeBadge.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            header.Resize += delegate
            {
                _runtimeBadge.Left = header.ClientSize.Width - _runtimeBadge.Width - 28;
            };

            header.Controls.Add(mark);
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            header.Controls.Add(_runtimeBadge);
            return header;
        }

        private Control BuildTabs()
        {
            TabControl tabs = new TabControl();
            _mainTabs = tabs;
            tabs.Dock = DockStyle.Fill;
            tabs.Padding = new Point(22, 8);
            tabs.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(136, 38);
            tabs.DrawItem += delegate(object sender, DrawItemEventArgs eventArgs)
            {
                bool selected = eventArgs.Index == tabs.SelectedIndex;
                Rectangle bounds = eventArgs.Bounds;
                using (SolidBrush background = new SolidBrush(selected ? Color.White : Color.FromArgb(241, 238, 232)))
                    eventArgs.Graphics.FillRectangle(background, bounds);
                Color color = selected ? Primary : TextMuted;
                TextRenderer.DrawText(
                    eventArgs.Graphics,
                    tabs.TabPages[eventArgs.Index].Text,
                    tabs.Font,
                    bounds,
                    color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                if (selected)
                {
                    using (SolidBrush accent = new SolidBrush(Primary))
                        eventArgs.Graphics.FillRectangle(accent, bounds.Left + 18, bounds.Bottom - 3, bounds.Width - 36, 3);
                }
            };

            TabPage downloadPage = new TabPage("下载任务");
            downloadPage.BackColor = Background;
            downloadPage.Padding = new Padding(18);
            downloadPage.Controls.Add(BuildDownloadLayout());

            TabPage discoveryPage = new TabPage("发现与服务");
            discoveryPage.BackColor = Background;
            discoveryPage.Padding = new Padding(18);
            discoveryPage.Controls.Add(BuildDiscoveryLayout());

            TabPage servicePage = new TabPage("本地服务");
            servicePage.BackColor = Background;
            servicePage.Padding = new Padding(18);
            servicePage.Controls.Add(BuildServiceLayout());

            TabPage historyPage = new TabPage("下载历史");
            historyPage.BackColor = Background;
            historyPage.Padding = new Padding(18);
            historyPage.Controls.Add(BuildHistoryLayout());

            TabPage settingsPage = new TabPage("下载设置");
            settingsPage.BackColor = Background;
            settingsPage.Padding = new Padding(12);
            _settingsPanel = new SettingsPanel();
            _settingsPanel.SaveRequested += OnSaveSettings;
            settingsPage.Controls.Add(_settingsPanel);

            TabPage aboutPage = new TabPage("关于");
            aboutPage.BackColor = Background;
            aboutPage.Padding = new Padding(28);
            aboutPage.Controls.Add(BuildAboutPanel());

            tabs.TabPages.Add(downloadPage);
            tabs.TabPages.Add(discoveryPage);
            tabs.TabPages.Add(servicePage);
            tabs.TabPages.Add(historyPage);
            tabs.TabPages.Add(settingsPage);
            tabs.TabPages.Add(aboutPage);
            return tabs;
        }

        private Control BuildDownloadLayout()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 5;
            layout.BackColor = Background;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 168F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112F));

            layout.Controls.Add(BuildInputPanel(), 0, 0);
            layout.Controls.Add(BuildSettingsPanel(), 0, 1);
            layout.Controls.Add(BuildToolbar(), 0, 2);
            layout.Controls.Add(BuildTaskGrid(), 0, 3);
            layout.Controls.Add(BuildLogPanel(), 0, 4);
            return layout;
        }

        private Control BuildDiscoveryLayout()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.BackColor = Background;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 198F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Panel discovery = CreateCard();
            discovery.Margin = new Padding(0, 0, 0, 12);

            Label title = new Label();
            title.Text = "热榜与关键词搜索";
            title.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            title.ForeColor = TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(22, 18);

            Label subtitle = new Label();
            subtitle.Text = "结果直接显示在下方；官方匿名搜索受限时使用公开网页索引，可多选原画下载";
            subtitle.ForeColor = TextMuted;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(24, 50);

            Label keywordLabel = new Label();
            keywordLabel.Text = "搜索关键词";
            keywordLabel.Location = new Point(24, 92);
            keywordLabel.Size = new Size(82, 28);
            keywordLabel.TextAlign = ContentAlignment.MiddleLeft;

            _searchText = new TextBox();
            _searchText.Location = new Point(112, 91);
            _searchText.Size = new Size(360, 28);
            _searchText.BorderStyle = BorderStyle.FixedSingle;

            _searchMaximum = new NumericUpDown();
            _searchMaximum.Location = new Point(482, 91);
            _searchMaximum.Size = new Size(82, 28);
            _searchMaximum.Minimum = 1;
            _searchMaximum.Maximum = 1000;
            _searchMaximum.Value = 50;

            _searchButton = CreateButton("开始搜索", Primary, Color.White, 106);
            _searchButton.Location = new Point(576, 87);
            _searchButton.Click += OnRunSearch;

            Label hotLabel = new Label();
            hotLabel.Text = "热榜条数";
            hotLabel.Location = new Point(24, 145);
            hotLabel.Size = new Size(82, 28);
            hotLabel.TextAlign = ContentAlignment.MiddleLeft;

            _hotMaximum = new NumericUpDown();
            _hotMaximum.Location = new Point(112, 145);
            _hotMaximum.Size = new Size(100, 28);
            _hotMaximum.Minimum = 0;
            _hotMaximum.Maximum = 500;
            _hotMaximum.Value = 30;

            _hotButton = CreateButton("导出热榜", Color.FromArgb(245, 232, 219), PrimaryDark, 106);
            _hotButton.Location = new Point(224, 141);
            _hotButton.Click += OnRunHotBoard;

            _openToolResultButton = CreateButton("打开最新结果", Color.FromArgb(228, 241, 237), Success, 126);
            _openToolResultButton.Location = new Point(342, 141);
            _openToolResultButton.Enabled = false;
            _openToolResultButton.Click += delegate
            {
                if (!string.IsNullOrWhiteSpace(_latestToolResult))
                    OpenDirectory(Path.GetDirectoryName(_latestToolResult));
            };

            _toolStatus = new Label();
            _toolStatus.Text = "就绪";
            _toolStatus.ForeColor = TextMuted;
            _toolStatus.TextAlign = ContentAlignment.MiddleRight;
            _toolStatus.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _toolStatus.Location = new Point(discovery.Width - 320, 143);
            _toolStatus.Size = new Size(292, 28);
            discovery.Resize += delegate
            {
                _toolStatus.Left = discovery.ClientSize.Width - _toolStatus.Width - 22;
            };

            discovery.Controls.Add(title);
            discovery.Controls.Add(subtitle);
            discovery.Controls.Add(keywordLabel);
            discovery.Controls.Add(_searchText);
            discovery.Controls.Add(_searchMaximum);
            discovery.Controls.Add(_searchButton);
            discovery.Controls.Add(hotLabel);
            discovery.Controls.Add(_hotMaximum);
            discovery.Controls.Add(_hotButton);
            discovery.Controls.Add(_openToolResultButton);
            discovery.Controls.Add(_toolStatus);

            Panel api = CreateCard();
            api.Margin = new Padding(0, 0, 0, 12);

            Label apiTitle = new Label();
            apiTitle.Text = "本地 REST API 服务";
            apiTitle.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            apiTitle.ForeColor = TextPrimary;
            apiTitle.AutoSize = true;
            apiTitle.Location = new Point(22, 18);

            Label apiHint = new Label();
            apiHint.Text = "仅监听本机 127.0.0.1，可供自动化工具提交下载任务和查询状态";
            apiHint.ForeColor = TextMuted;
            apiHint.AutoSize = true;
            apiHint.Location = new Point(24, 49);

            Label portLabel = new Label();
            portLabel.Text = "端口";
            portLabel.Location = new Point(24, 92);
            portLabel.Size = new Size(45, 28);
            portLabel.TextAlign = ContentAlignment.MiddleLeft;

            _apiPort = new NumericUpDown();
            _apiPort.Location = new Point(76, 92);
            _apiPort.Size = new Size(100, 28);
            _apiPort.Minimum = 1024;
            _apiPort.Maximum = 65535;
            _apiPort.Value = 8000;

            _apiStartButton = CreateButton("启动服务", Primary, Color.White, 106);
            _apiStartButton.Location = new Point(190, 88);
            _apiStartButton.Click += OnStartApiServer;

            _apiStopButton = CreateButton("停止服务", Color.FromArgb(250, 225, 225), Danger, 106);
            _apiStopButton.Location = new Point(308, 88);
            _apiStopButton.Enabled = false;
            _apiStopButton.Click += delegate { if (_toolService != null) _toolService.Cancel(); };

            Label endpoints = new Label();
            endpoints.Text = "接口：/api/v1/download  ·  /api/v1/jobs  ·  /api/v1/health";
            endpoints.ForeColor = TextMuted;
            endpoints.AutoSize = true;
            endpoints.Location = new Point(440, 96);

            api.Controls.Add(apiTitle);
            api.Controls.Add(apiHint);
            api.Controls.Add(portLabel);
            api.Controls.Add(_apiPort);
            api.Controls.Add(_apiStartButton);
            api.Controls.Add(_apiStopButton);
            api.Controls.Add(endpoints);

            Panel log = CreateCard();
            log.Padding = new Padding(16, 12, 16, 12);
            Label logTitle = new Label();
            logTitle.Text = "工具运行记录";
            logTitle.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            logTitle.ForeColor = TextMuted;
            logTitle.Dock = DockStyle.Top;
            logTitle.Height = 28;
            _toolLog = new TextBox();
            _toolLog.Multiline = true;
            _toolLog.ReadOnly = true;
            _toolLog.ScrollBars = ScrollBars.Vertical;
            _toolLog.BorderStyle = BorderStyle.None;
            _toolLog.BackColor = Color.FromArgb(252, 251, 249);
            _toolLog.Font = new Font("Microsoft YaHei UI", 8.5F);
            _toolLog.Dock = DockStyle.Fill;
            log.Controls.Add(_toolLog);
            log.Controls.Add(logTitle);

            _apiPanel = api;
            _toolLogPanel = log;

            layout.Controls.Add(discovery, 0, 0);
            layout.Controls.Add(BuildSearchResultsPanel(), 0, 1);
            return layout;
        }

        private Control BuildServiceLayout()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.BackColor = Background;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 148F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            if (_apiPanel != null) layout.Controls.Add(_apiPanel, 0, 0);
            if (_toolLogPanel != null) layout.Controls.Add(_toolLogPanel, 0, 1);
            return layout;
        }

        private Control BuildSearchResultsPanel()
        {
            Panel panel = CreateCard();
            panel.Margin = new Padding(0, 0, 0, 12);
            panel.Padding = new Padding(14);

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 48;

            Label title = new Label();
            title.Text = "搜索结果";
            title.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            title.ForeColor = TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(2, 8);

            _searchResultSummary = new Label();
            _searchResultSummary.Text = "输入关键词开始搜索";
            _searchResultSummary.ForeColor = TextMuted;
            _searchResultSummary.AutoSize = true;
            _searchResultSummary.Location = new Point(94, 12);

            Button selectAll = CreateButton("全选", Color.FromArgb(245, 232, 219), PrimaryDark, 72);
            selectAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            selectAll.Location = new Point(toolbar.Width - 304, 2);
            selectAll.Click += delegate { SetAllSearchResultsSelected(true); };

            Button clearSelection = CreateButton("取消全选", Color.FromArgb(226, 232, 240), TextPrimary, 92);
            clearSelection.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clearSelection.Location = new Point(toolbar.Width - 222, 2);
            clearSelection.Click += delegate { SetAllSearchResultsSelected(false); };

            _downloadSearchSelectionButton = CreateButton("下载选中", Primary, Color.White, 112);
            _downloadSearchSelectionButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _downloadSearchSelectionButton.Location = new Point(toolbar.Width - 120, 2);
            _downloadSearchSelectionButton.Enabled = false;
            _downloadSearchSelectionButton.Click += OnDownloadSelectedSearchResults;

            toolbar.Resize += delegate
            {
                selectAll.Left = toolbar.ClientSize.Width - 304;
                clearSelection.Left = toolbar.ClientSize.Width - 222;
                _downloadSearchSelectionButton.Left = toolbar.ClientSize.Width - 120;
            };

            toolbar.Controls.Add(title);
            toolbar.Controls.Add(_searchResultSummary);
            toolbar.Controls.Add(selectAll);
            toolbar.Controls.Add(clearSelection);
            toolbar.Controls.Add(_downloadSearchSelectionButton);

            _searchResultGrid = CreateGrid();
            _searchResultGrid.ReadOnly = false;
            _searchResultGrid.MultiSelect = false;
            _searchResultGrid.RowTemplate.Height = 70;
            _searchResultGrid.DataSource = _searchResults;
            _searchResultGrid.CurrentCellDirtyStateChanged += delegate
            {
                if (_searchResultGrid.IsCurrentCellDirty)
                    _searchResultGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _searchResultGrid.CellValueChanged += delegate { UpdateSearchResultSummary(); };

            DataGridViewCheckBoxColumn selected = new DataGridViewCheckBoxColumn();
            selected.DataPropertyName = "Selected";
            selected.HeaderText = "选择";
            selected.Width = 54;
            selected.ReadOnly = false;
            selected.SortMode = DataGridViewColumnSortMode.NotSortable;
            _searchResultGrid.Columns.Add(selected);

            DataGridViewImageColumn cover = new DataGridViewImageColumn();
            cover.DataPropertyName = "Cover";
            cover.HeaderText = "封面";
            cover.Width = 100;
            cover.ReadOnly = true;
            cover.ImageLayout = DataGridViewImageCellLayout.Zoom;
            cover.DefaultCellStyle.NullValue = null;
            cover.SortMode = DataGridViewColumnSortMode.NotSortable;
            _searchResultGrid.Columns.Add(cover);

            DataGridViewTextBoxColumn resultTitle = CreateTextColumn("Title", "作品标题", 320);
            resultTitle.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            resultTitle.ReadOnly = true;
            _searchResultGrid.Columns.Add(resultTitle);

            DataGridViewTextBoxColumn author = CreateTextColumn("Author", "作者", 130);
            author.ReadOnly = true;
            _searchResultGrid.Columns.Add(author);
            DataGridViewTextBoxColumn published = CreateTextColumn("PublishedText", "发布时间", 104);
            published.ReadOnly = true;
            _searchResultGrid.Columns.Add(published);
            DataGridViewTextBoxColumn likes = CreateTextColumn("LikesText", "点赞", 72);
            likes.ReadOnly = true;
            _searchResultGrid.Columns.Add(likes);
            DataGridViewTextBoxColumn duration = CreateTextColumn("DurationText", "时长", 68);
            duration.ReadOnly = true;
            _searchResultGrid.Columns.Add(duration);

            panel.Controls.Add(_searchResultGrid);
            panel.Controls.Add(toolbar);
            return panel;
        }

        private Control BuildInputPanel()
        {
            Panel panel = CreateCard();
            panel.Margin = new Padding(0, 0, 0, 10);

            Label title = new Label();
            title.Text = "批量粘贴抖音分享链接";
            title.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            title.ForeColor = TextPrimary;
            title.Location = new Point(20, 15);
            title.AutoSize = true;

            Label hint = new Label();
            hint.Text = "可粘贴多段分享文案或一行一个链接；支持作品、主页、合集，并自动去重";
            hint.ForeColor = TextMuted;
            hint.Location = new Point(20, 43);
            hint.AutoSize = true;

            _linkInput = new RichTextBox();
            _linkInput.BorderStyle = BorderStyle.FixedSingle;
            _linkInput.Font = new Font("Microsoft YaHei UI", 10F);
            _linkInput.BackColor = Color.FromArgb(248, 250, 252);
            _linkInput.ForeColor = TextPrimary;
            _linkInput.Location = new Point(20, 70);
            _linkInput.Size = new Size(panel.Width - 238, 66);
            _linkInput.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _linkInput.DetectUrls = false;

            Button paste = CreateButton("粘贴", Primary, Color.White, 82);
            paste.Location = new Point(panel.Width - 202, 70);
            paste.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            paste.Click += delegate
            {
                try { if (Clipboard.ContainsText()) _linkInput.Text = Clipboard.GetText(); }
                catch (Exception exception) { ShowWarning(exception.Message); }
            };

            Button clear = CreateButton("清空", Color.FromArgb(226, 232, 240), TextPrimary, 82);
            clear.Location = new Point(panel.Width - 106, 70);
            clear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clear.Click += delegate { _linkInput.Clear(); };

            _addButton = CreateButton("批量加入队列", Success, Color.White, 178);
            _addButton.Location = new Point(panel.Width - 202, 108);
            _addButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _addButton.Click += OnAddTasks;

            panel.Controls.Add(title);
            panel.Controls.Add(hint);
            panel.Controls.Add(_linkInput);
            panel.Controls.Add(paste);
            panel.Controls.Add(clear);
            panel.Controls.Add(_addButton);
            return panel;
        }

        private Control BuildSettingsPanel()
        {
            Panel panel = CreateCard();
            panel.Margin = new Padding(0, 0, 0, 10);

            Label pathLabel = new Label();
            pathLabel.Text = "保存到";
            pathLabel.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            pathLabel.Location = new Point(18, 20);
            pathLabel.AutoSize = true;

            _pathText = new TextBox();
            _pathText.ReadOnly = true;
            _pathText.BackColor = Color.FromArgb(248, 250, 252);
            _pathText.BorderStyle = BorderStyle.FixedSingle;
            _pathText.Location = new Point(76, 17);
            _pathText.Size = new Size(360, 28);
            _pathText.Anchor = AnchorStyles.Left | AnchorStyles.Top;

            Button choose = CreateButton("选择目录", Color.FromArgb(226, 232, 240), TextPrimary, 94);
            choose.Location = new Point(447, 14);
            choose.Click += OnChooseDirectory;

            _coverCheck = CreateCheckBox("下载封面", 565);
            _musicCheck = CreateCheckBox("下载原声", 675);
            _metadataCheck = CreateCheckBox("保存作品信息", 785);

            panel.Controls.Add(pathLabel);
            panel.Controls.Add(_pathText);
            panel.Controls.Add(choose);
            panel.Controls.Add(_coverCheck);
            panel.Controls.Add(_musicCheck);
            panel.Controls.Add(_metadataCheck);
            return panel;
        }

        private Control BuildToolbar()
        {
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.BackColor = Background;

            _startButton = CreateButton("开始批量下载", Primary, Color.White, 132);
            _startButton.Location = new Point(0, 5);
            _startButton.Click += OnStartQueue;

            _cancelButton = CreateButton("停止当前", Color.FromArgb(254, 226, 226), Danger, 100);
            _cancelButton.Location = new Point(142, 5);
            _cancelButton.Enabled = false;
            _cancelButton.Click += delegate { _downloader.CancelCurrent(); };

            _retryButton = CreateButton("重试选中", Color.FromArgb(224, 231, 255), PrimaryDark, 100);
            _retryButton.Location = new Point(252, 5);
            _retryButton.Click += OnRetrySelected;

            _clearButton = CreateButton("清理已完成", Color.FromArgb(226, 232, 240), TextPrimary, 112);
            _clearButton.Location = new Point(362, 5);
            _clearButton.Click += OnClearCompleted;

            Button openFolder = CreateButton("打开下载目录", Color.FromArgb(220, 252, 231), Success, 126);
            openFolder.Location = new Point(484, 5);
            openFolder.Click += delegate { OpenDirectory(_pathText.Text); };

            _queueSummary = new Label();
            _queueSummary.ForeColor = TextMuted;
            _queueSummary.TextAlign = ContentAlignment.MiddleRight;
            _queueSummary.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _queueSummary.Size = new Size(300, 36);
            _queueSummary.Location = new Point(toolbar.Width - 300, 5);
            toolbar.Resize += delegate { _queueSummary.Left = toolbar.ClientSize.Width - _queueSummary.Width; };

            toolbar.Controls.Add(_startButton);
            toolbar.Controls.Add(_cancelButton);
            toolbar.Controls.Add(_retryButton);
            toolbar.Controls.Add(_clearButton);
            toolbar.Controls.Add(openFolder);
            toolbar.Controls.Add(_queueSummary);
            return toolbar;
        }

        private Control BuildTaskGrid()
        {
            _taskGrid = CreateGrid();
            _taskGrid.DataSource = _tasks;
            _taskGrid.Columns.Add(CreateTextColumn("StatusText", "状态", 82));
            _taskGrid.Columns.Add(CreateTextColumn("ProgressText", "进度", 68));
            DataGridViewTextBoxColumn link = CreateTextColumn("Url", "链接", 340);
            link.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _taskGrid.Columns.Add(link);
            _taskGrid.Columns.Add(CreateTextColumn("Message", "结果", 260));
            _taskGrid.CellFormatting += OnTaskCellFormatting;
            return _taskGrid;
        }

        private Control BuildLogPanel()
        {
            Panel panel = CreateCard();
            panel.Margin = new Padding(0, 10, 0, 0);

            Label title = new Label();
            title.Text = "运行日志";
            title.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            title.ForeColor = TextMuted;
            title.Dock = DockStyle.Top;
            title.Height = 26;

            _logBox = new TextBox();
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.BorderStyle = BorderStyle.None;
            _logBox.BackColor = Color.FromArgb(248, 250, 252);
            _logBox.ForeColor = Color.FromArgb(71, 85, 105);
            _logBox.Font = new Font("Consolas", 8.5F);
            _logBox.Dock = DockStyle.Fill;

            panel.Padding = new Padding(14, 10, 14, 10);
            panel.Controls.Add(_logBox);
            panel.Controls.Add(title);
            return panel;
        }

        private Control BuildHistoryLayout()
        {
            Panel panel = CreateCard();
            panel.Dock = DockStyle.Fill;
            panel.Padding = new Padding(14);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 56;

            Label title = new Label();
            title.Text = "最近下载记录";
            title.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            title.ForeColor = TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(0, 4);

            Label hint = new Label();
            hint.Text = "记录只保存在本机，最多保留 200 条";
            hint.ForeColor = TextMuted;
            hint.AutoSize = true;
            hint.Location = new Point(2, 32);

            Button openFolder = CreateButton("打开下载目录", Color.FromArgb(220, 252, 231), Success, 126);
            openFolder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openFolder.Location = new Point(top.Width - 126, 7);
            openFolder.Click += delegate { OpenDirectory(_pathText.Text); };
            top.Resize += delegate { openFolder.Left = top.ClientSize.Width - openFolder.Width; };

            top.Controls.Add(title);
            top.Controls.Add(hint);
            top.Controls.Add(openFolder);

            _historyGrid = CreateGrid();
            _historyGrid.Dock = DockStyle.Fill;
            _historyGrid.DataSource = _history;
            _historyGrid.Columns.Add(CreateTextColumn("FinishedAt", "完成时间", 145));
            _historyGrid.Columns.Add(CreateTextColumn("Status", "状态", 78));
            DataGridViewTextBoxColumn historyLink = CreateTextColumn("Url", "链接", 360);
            historyLink.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _historyGrid.Columns.Add(historyLink);
            _historyGrid.Columns.Add(CreateTextColumn("Message", "结果", 280));
            _historyGrid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs eventArgs)
            {
                if (eventArgs.RowIndex < 0) return;
                DownloadRecord record = _historyGrid.Rows[eventArgs.RowIndex].DataBoundItem as DownloadRecord;
                if (record != null) OpenDirectory(record.OutputPath);
            };

            panel.Controls.Add(_historyGrid);
            panel.Controls.Add(top);
            return panel;
        }

        private Control BuildAboutPanel()
        {
            Panel panel = CreateCard();
            panel.Dock = DockStyle.Top;
            panel.Height = 470;
            panel.Padding = new Padding(30);

            Label title = new Label();
            title.Text = "清影下载器 2.1.1";
            title.Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold);
            title.ForeColor = TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(30, 28);

            Label body = new Label();
            body.Text =
                "一个面向 Windows 的本地抖音资源下载客户端。\r\n\r\n" +
                "核心特点\r\n" +
                "• 多段文案或多行链接一键批量下载、自动去重\r\n" +
                "• 视频、图文、主页、合集、音乐和直播录制\r\n" +
                "• 原画 / 多档画质、评论采集、时间与数量过滤\r\n" +
                "• 无需登录抖音，匿名访问凭据自动更新\r\n" +
                "• 热榜、关键词搜索、转写、完成通知和本地 REST API\r\n" +
                "• 并发重试、代理、增量下载、数据库去重和下载历史\r\n" +
                "• 所有解析和下载均在本机执行，不上传链接或登录信息\r\n\r\n" +
                "本项目参考并复用了 jiji262/douyin-downloader 的 MIT 后端。\r\n" +
                "仅用于下载自己发布或已获授权的内容；平台规则变化可能造成暂时失效。";
            body.Font = new Font("Microsoft YaHei UI", 10F);
            body.ForeColor = TextMuted;
            body.AutoSize = true;
            body.Location = new Point(32, 82);

            LinkLabel source = new LinkLabel();
            source.Text = "打开参考项目 GitHub 页面";
            source.LinkColor = Primary;
            source.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            source.AutoSize = true;
            source.Location = new Point(32, 410);
            source.LinkClicked += delegate
            {
                try { Process.Start("https://github.com/jiji262/douyin-downloader"); }
                catch (Exception exception) { ShowWarning(exception.Message); }
            };

            panel.Controls.Add(title);
            panel.Controls.Add(body);
            panel.Controls.Add(source);
            return panel;
        }

        private void ApplySavedState()
        {
            _pathText.Text = _state.OutputDirectory;
            _coverCheck.Checked = _state.IncludeCover;
            _musicCheck.Checked = _state.IncludeMusic;
            _metadataCheck.Checked = _state.IncludeMetadata;
            if (_settingsPanel != null) _settingsPanel.Apply(_state, _secrets);
            if (_apiPort != null)
            {
                decimal port = Math.Max(_apiPort.Minimum, Math.Min(_apiPort.Maximum, _state.ApiPort));
                _apiPort.Value = port;
            }
        }

        private void OnSaveSettings(object sender, EventArgs eventArgs)
        {
            string validationMessage;
            if (!_settingsPanel.ValidateSettings(out validationMessage))
            {
                ShowWarning(validationMessage);
                return;
            }

            _settingsPanel.CaptureState(_state, _secrets);
            _coverCheck.Checked = _state.IncludeCover;
            _musicCheck.Checked = _state.IncludeMusic;
            _metadataCheck.Checked = _state.IncludeMetadata;
            SaveState();
            try
            {
                _stateStore.SaveSecureSettings(_secrets);
                DownloadOptions options = CreateDownloadOptions();
                _stateStore.WriteRuntimeConfig(options);
                ShowWarning("设置已保存并应用。公开内容仍然使用免登录匿名模式。");
            }
            catch (Exception exception)
            {
                ShowWarning("设置保存失败：" + exception.Message);
            }
        }

        private void OnAddTasks(object sender, EventArgs eventArgs)
        {
            AddTasksFromInput(true);
        }

        private int AddTasksFromInput(bool showWarning)
        {
            IList<string> links = LinkParser.Extract(_linkInput.Text);
            if (links.Count == 0)
            {
                if (showWarning && LinkParser.ContainsDouyinAddress(_linkInput.Text))
                {
                    ShowWarning(
                        "这个地址是抖音首页或普通页面，不是可下载的作品、用户主页或合集。\r\n\r\n" +
                        "请打开目标页面，点“分享 → 复制链接”，再把完整分享文字粘贴进来。");
                }
                else if (showWarning)
                {
                    ShowWarning("没有识别到抖音链接。批量下载时请一行粘贴一个链接，或直接粘贴多段分享文案。");
                }
                return 0;
            }

            HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DownloadTask task in _tasks) existing.Add(task.Url);

            int added = 0;
            foreach (string link in links)
            {
                if (!existing.Add(link)) continue;
                _tasks.Add(new DownloadTask(link));
                added++;
            }

            _linkInput.Clear();
            UpdateQueueSummary();
            AppendLog("已批量识别 " + links.Count.ToString() + " 条链接，新增 " +
                      added.ToString() + " 个任务，重复链接已跳过。");
            return added;
        }

        private async void OnStartQueue(object sender, EventArgs eventArgs)
        {
            if (_downloader.IsRunning) return;

            if (_toolService != null && _toolService.IsRunning)
            {
                ShowWarning("发现工具或本地 API 正在运行，请先停止后再开始界面下载任务。");
                return;
            }

            // 粘贴多条链接后可以直接开始，无需再点一次“加入队列”。
            if (!string.IsNullOrWhiteSpace(_linkInput.Text))
                AddTasksFromInput(true);

            if (!_downloader.RuntimeAvailable)
            {
                MessageBox.Show(
                    "没有找到本地下载引擎。请运行 build.ps1 重新构建完整版本，或重新解压程序包。",
                    "下载引擎缺失",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            bool hasWaiting = false;
            foreach (DownloadTask task in _tasks)
            {
                if (task.Status == DownloadStatus.Waiting) hasWaiting = true;
            }
            if (!hasWaiting)
            {
                ShowWarning("没有等待下载的任务。请粘贴一个或多个抖音分享链接后重试。");
                return;
            }

            try
            {
                Directory.CreateDirectory(_pathText.Text);
                SaveState();

                DownloadOptions options = CreateDownloadOptions();
                _stateStore.WriteRuntimeConfig(options);

                List<DownloadTask> snapshot = new List<DownloadTask>();
                foreach (DownloadTask task in _tasks) snapshot.Add(task);
                await _downloader.StartQueueAsync(snapshot, options);
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    "无法开始下载：\r\n\r\n" + exception.Message,
                    "清影下载器",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private DownloadOptions CreateDownloadOptions()
        {
            _state.OutputDirectory = _pathText.Text;
            _state.IncludeCover = _coverCheck.Checked;
            _state.IncludeMusic = _musicCheck.Checked;
            _state.IncludeMetadata = _metadataCheck.Checked;
            DownloadOptions options = new DownloadOptions();
            options.OutputDirectory = _pathText.Text;
            options.IncludeVideo = _state.IncludeVideo;
            options.IncludeCover = _state.IncludeCover;
            options.IncludeMusic = _state.IncludeMusic;
            options.IncludeAvatar = _state.IncludeAvatar;
            options.IncludeMetadata = _state.IncludeMetadata;
            options.State = _state;
            options.Secrets = _secrets;
            return options;
        }

        private bool PrepareToolRun()
        {
            if (_downloader.IsRunning)
            {
                ShowWarning("下载队列正在运行，请等待结束后再使用发现工具或本地 API。");
                return false;
            }
            if (_toolService.IsRunning)
            {
                ShowWarning("已有发现工具或本地 API 正在运行。");
                return false;
            }
            try
            {
                Directory.CreateDirectory(_pathText.Text);
                SaveState();
                _stateStore.SaveSecureSettings(_secrets);
                DownloadOptions options = CreateDownloadOptions();
                _stateStore.WriteRuntimeConfig(options);
                return true;
            }
            catch (Exception exception)
            {
                ShowWarning("无法准备工具任务：" + exception.Message);
                return false;
            }
        }

        private async void OnRunSearch(object sender, EventArgs eventArgs)
        {
            string keyword = _searchText.Text.Trim();
            if (keyword.Length == 0)
            {
                ShowWarning("请输入搜索关键词。");
                return;
            }
            if (!PrepareToolRun()) return;
            ClearSearchResults();
            _searchResultSummary.Text = "正在搜索“" + keyword + "”…";
            _toolStatus.Text = "正在搜索“" + keyword + "”…";
            try
            {
                await _toolService.RunSearchAsync(
                    keyword,
                    (int)_searchMaximum.Value,
                    _stateStore.RuntimeConfigPath,
                    _pathText.Text);
            }
            catch (Exception exception)
            {
                _searchResultSummary.Text = "搜索失败，请查看运行记录";
                _toolStatus.Text = "搜索失败";
                ShowWarning(exception.Message);
            }
        }

        private async void OnRunHotBoard(object sender, EventArgs eventArgs)
        {
            if (!PrepareToolRun()) return;
            _toolStatus.Text = "正在获取抖音热榜…";
            try
            {
                await _toolService.RunHotBoardAsync(
                    (int)_hotMaximum.Value,
                    _stateStore.RuntimeConfigPath,
                    _pathText.Text);
            }
            catch (Exception exception)
            {
                _toolStatus.Text = "热榜导出失败";
                ShowWarning(exception.Message);
            }
        }

        private async void OnStartApiServer(object sender, EventArgs eventArgs)
        {
            if (!PrepareToolRun()) return;
            _state.ApiPort = (int)_apiPort.Value;
            SaveState();
            _toolStatus.Text = "本地 API 正在启动：http://127.0.0.1:" + _state.ApiPort.ToString();
            try
            {
                await _toolService.RunServerAsync(
                    _state.ApiPort,
                    _stateStore.RuntimeConfigPath,
                    _pathText.Text);
            }
            catch (Exception exception)
            {
                _toolStatus.Text = "本地 API 启动失败";
                ShowWarning(exception.Message);
            }
        }

        private void OnToolLogReceived(object sender, LogEventArgs eventArgs)
        {
            if (_toolLog == null || string.IsNullOrWhiteSpace(eventArgs.Message)) return;
            _toolLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " +
                                eventArgs.Message.Trim() + Environment.NewLine);
            _toolLog.SelectionStart = _toolLog.TextLength;
            _toolLog.ScrollToCaret();
        }

        private void OnToolStateChanged(object sender, EventArgs eventArgs)
        {
            bool running = _toolService.IsRunning;
            _searchButton.Enabled = !running;
            _hotButton.Enabled = !running;
            _apiStartButton.Enabled = !running;
            _apiStopButton.Enabled = running;
            UpdateSearchResultSummary();
        }

        private async void OnToolCompleted(object sender, ToolCompletedEventArgs eventArgs)
        {
            _toolStatus.Text = eventArgs.Message;
            if (!string.IsNullOrWhiteSpace(eventArgs.ResultPath))
            {
                _latestToolResult = eventArgs.ResultPath;
                _openToolResultButton.Enabled = true;
                if (IsSearchResultPath(eventArgs.ResultPath))
                {
                    _toolStatus.Text = "正在读取搜索结果…";
                    try
                    {
                        await LoadSearchResultsAsync(eventArgs.ResultPath);
                        _toolStatus.Text = "搜索完成，共 " + _searchResults.Count.ToString() + " 条";
                    }
                    catch (Exception exception)
                    {
                        ClearSearchResults();
                        _searchResultSummary.Text = "结果读取失败";
                        _toolStatus.Text = "搜索结果读取失败";
                        ShowWarning("搜索已经完成，但结果列表无法显示：" + exception.Message);
                    }
                }
                else
                {
                    _toolStatus.Text = "已生成：" + Path.GetFileName(eventArgs.ResultPath);
                }
            }
        }

        private static bool IsSearchResultPath(string path)
        {
            try
            {
                DirectoryInfo directory = Directory.GetParent(path);
                return directory != null &&
                    directory.Name.Equals("search", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private async Task LoadSearchResultsAsync(string path)
        {
            IList<SearchResultItem> parsed = await Task.Run(delegate
            {
                return SearchResultParser.LoadJsonLines(path);
            });

            ClearSearchResults();
            foreach (SearchResultItem item in parsed) _searchResults.Add(item);
            UpdateSearchResultSummary();
            int generation = _searchResultGeneration;
            List<SearchResultItem> snapshot = new List<SearchResultItem>(parsed);
            ObserveBackgroundTask(LoadSearchThumbnailsAsync(snapshot, generation));
        }

        private static void ObserveBackgroundTask(Task task)
        {
            if (task == null) return;
            task.ContinueWith(
                delegate(Task completed) { GC.KeepAlive(completed.Exception); },
                TaskContinuationOptions.OnlyOnFaulted);
        }

        private void ClearSearchResults()
        {
            _searchResultGeneration++;
            foreach (SearchResultItem item in _searchResults) item.Cover = null;
            _searchResults.Clear();
            if (_downloadSearchSelectionButton != null)
                _downloadSearchSelectionButton.Enabled = false;
        }

        private void SetAllSearchResultsSelected(bool selected)
        {
            if (_searchResultGrid != null) _searchResultGrid.EndEdit();
            foreach (SearchResultItem item in _searchResults) item.Selected = selected;
            if (_searchResultGrid != null) _searchResultGrid.Refresh();
            UpdateSearchResultSummary();
        }

        private int GetSelectedSearchResultCount()
        {
            int count = 0;
            foreach (SearchResultItem item in _searchResults)
                if (item.Selected) count++;
            return count;
        }

        private void UpdateSearchResultSummary()
        {
            if (_searchResultSummary == null) return;
            int selected = GetSelectedSearchResultCount();
            _searchResultSummary.Text = "共 " + _searchResults.Count.ToString() +
                " 条 · 已选 " + selected.ToString() + " 条";
            if (_downloadSearchSelectionButton != null)
            {
                bool busy = (_downloader != null && _downloader.IsRunning) ||
                            (_toolService != null && _toolService.IsRunning);
                _downloadSearchSelectionButton.Enabled = selected > 0 && !busy;
            }
        }

        private void OnDownloadSelectedSearchResults(object sender, EventArgs eventArgs)
        {
            if (_searchResultGrid != null) _searchResultGrid.EndEdit();
            if (_downloader.IsRunning || _toolService.IsRunning)
            {
                ShowWarning("请等待当前任务结束后再下载搜索结果。");
                return;
            }

            HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DownloadTask task in _tasks) existing.Add(task.Url);
            int selectedCount = 0;
            int added = 0;
            foreach (SearchResultItem item in _searchResults)
            {
                if (!item.Selected) continue;
                selectedCount++;
                if (!LinkParser.IsSupported(item.DownloadUrl) || !existing.Add(item.DownloadUrl))
                    continue;
                _tasks.Add(new DownloadTask(item.DownloadUrl));
                added++;
            }

            if (selectedCount == 0)
            {
                ShowWarning("请先勾选要下载的搜索结果。");
                return;
            }
            if (added == 0)
            {
                ShowWarning("选中的作品已经在下载队列中，无需重复添加。");
                return;
            }

            if (_mainTabs != null) _mainTabs.SelectedIndex = 0;
            UpdateQueueSummary();
            AppendLog("从搜索结果中选择 " + selectedCount.ToString() +
                " 条，新增 " + added.ToString() + " 个原画下载任务。");
            OnStartQueue(sender, eventArgs);
        }

        private async Task LoadSearchThumbnailsAsync(
            IList<SearchResultItem> items,
            int generation)
        {
            using (SemaphoreSlim throttle = new SemaphoreSlim(4))
            {
                List<Task> tasks = new List<Task>();
                foreach (SearchResultItem item in items)
                    tasks.Add(LoadSearchThumbnailAsync(item, generation, throttle));
                await Task.WhenAll(tasks);
            }
        }

        private async Task LoadSearchThumbnailAsync(
            SearchResultItem item,
            int generation,
            SemaphoreSlim throttle)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.CoverUrl)) return;
            await throttle.WaitAsync();
            Image image = null;
            try
            {
                image = await Task.Run(delegate { return DownloadThumbnail(item.CoverUrl); });
            }
            catch { }
            finally
            {
                throttle.Release();
            }

            if (image == null) return;
            if (generation != _searchResultGeneration || IsDisposed || Disposing)
            {
                image.Dispose();
                return;
            }
            item.Cover = image;
        }

        private static Image DownloadThumbnail(string rawUrl)
        {
            try
            {
                string url = rawUrl.StartsWith("//", StringComparison.Ordinal)
                    ? "https:" + rawUrl
                    : rawUrl;
                HttpWebRequest request = WebRequest.Create(url) as HttpWebRequest;
                if (request == null) return null;
                request.Method = "GET";
                request.Timeout = 6500;
                request.ReadWriteTimeout = 6500;
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
                request.Referer = "https://www.douyin.com/";
                using (WebResponse response = request.GetResponse())
                using (Stream input = response.GetResponseStream())
                using (MemoryStream data = new MemoryStream())
                {
                    if (input == null) return null;
                    byte[] buffer = new byte[16384];
                    int total = 0;
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        total += read;
                        if (total > 6 * 1024 * 1024) return null;
                        data.Write(buffer, 0, read);
                    }
                    data.Position = 0;
                    using (Image decoded = Image.FromStream(data))
                        return new Bitmap(decoded);
                }
            }
            catch { return null; }
        }

        private void OnChooseDirectory(object sender, EventArgs eventArgs)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择抖音作品保存目录";
                dialog.SelectedPath = Directory.Exists(_pathText.Text) ? _pathText.Text : string.Empty;
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _pathText.Text = dialog.SelectedPath;
                    SaveState();
                }
            }
        }

        private void OnRetrySelected(object sender, EventArgs eventArgs)
        {
            if (_taskGrid.SelectedRows.Count == 0)
            {
                ShowWarning("请先在任务列表中选中失败或已取消的任务。");
                return;
            }

            foreach (DataGridViewRow row in _taskGrid.SelectedRows)
            {
                DownloadTask task = row.DataBoundItem as DownloadTask;
                if (task == null) continue;
                if (task.Status != DownloadStatus.Failed && task.Status != DownloadStatus.Cancelled) continue;
                task.Status = DownloadStatus.Waiting;
                task.Progress = 0;
                task.Message = "等待重试";
            }
            UpdateQueueSummary();
        }

        private void OnClearCompleted(object sender, EventArgs eventArgs)
        {
            if (_downloader.IsRunning)
            {
                ShowWarning("请等待当前队列结束后再清理任务。");
                return;
            }
            for (int index = _tasks.Count - 1; index >= 0; index--)
            {
                DownloadStatus status = _tasks[index].Status;
                if (status == DownloadStatus.Success || status == DownloadStatus.Cancelled)
                    _tasks.RemoveAt(index);
            }
            UpdateQueueSummary();
        }

        private void OnTaskUpdated(object sender, TaskUpdatedEventArgs eventArgs)
        {
            DownloadTask task = eventArgs.Task;
            if (task.Status == DownloadStatus.Success ||
                task.Status == DownloadStatus.Failed ||
                task.Status == DownloadStatus.Cancelled)
            {
                RecordHistory(task);
            }
            _taskGrid.Refresh();
            UpdateQueueSummary();
        }

        private void OnLogReceived(object sender, LogEventArgs eventArgs)
        {
            AppendLog(eventArgs.Message);
        }

        private void OnQueueStateChanged(object sender, EventArgs eventArgs)
        {
            bool running = _downloader.IsRunning;
            _startButton.Enabled = !running;
            _cancelButton.Enabled = running;
            _retryButton.Enabled = !running;
            _clearButton.Enabled = !running;
            _addButton.Enabled = !running;
            UpdateQueueSummary();
            UpdateSearchResultSummary();
        }

        private void RecordHistory(DownloadTask task)
        {
            if (!_recordedTaskIds.Add(task.Id)) return;
            DownloadRecord record = new DownloadRecord();
            record.Id = task.Id;
            record.Url = task.Url;
            record.FinishedAt = DateTime.Now;
            record.Status = task.StatusText;
            record.Message = task.Message;
            record.OutputPath = task.OutputPath.Length > 0 ? task.OutputPath : _pathText.Text;
            _history.Insert(0, record);
            while (_history.Count > 200) _history.RemoveAt(_history.Count - 1);
            SaveState();
        }

        private void SaveState()
        {
            _state.SchemaVersion = 3;
            _state.OutputDirectory = _pathText == null || string.IsNullOrWhiteSpace(_pathText.Text)
                ? _state.OutputDirectory
                : _pathText.Text;
            if (_coverCheck != null) _state.IncludeCover = _coverCheck.Checked;
            if (_musicCheck != null) _state.IncludeMusic = _musicCheck.Checked;
            if (_metadataCheck != null) _state.IncludeMetadata = _metadataCheck.Checked;
            if (_apiPort != null) _state.ApiPort = (int)_apiPort.Value;
            _state.History = new List<DownloadRecord>();
            foreach (DownloadRecord record in _history) _state.History.Add(record);
            try { _stateStore.Save(_state); }
            catch (Exception exception) { AppendLog("保存本地设置失败：" + exception.Message); }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs eventArgs)
        {
            bool downloadRunning = _downloader != null && _downloader.IsRunning;
            bool toolRunning = _toolService != null && _toolService.IsRunning;
            if (downloadRunning || toolRunning)
            {
                DialogResult result = MessageBox.Show(
                    "仍有下载、发现工具或本地 API 正在运行。确定停止并退出吗？",
                    "确认退出",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (result != DialogResult.Yes)
                {
                    eventArgs.Cancel = true;
                    return;
                }
                if (downloadRunning) _downloader.StopAll();
                if (toolRunning) _toolService.Cancel();
            }
            SaveState();
            try { _stateStore.SaveSecureSettings(_secrets); }
            catch { }
            ClearSearchResults();
            if (_downloader != null) _downloader.Dispose();
            if (_toolService != null) _toolService.Dispose();
        }

        private void UpdateRuntimeBadge()
        {
            bool ready = _downloader != null && _downloader.RuntimeAvailable;
            _runtimeBadge.Text = ready ? "● 下载引擎就绪" : "● 下载引擎缺失";
            _runtimeBadge.ForeColor = ready ? Color.FromArgb(167, 243, 208) : Color.FromArgb(254, 202, 202);
            _runtimeBadge.BackColor = ready ? Color.FromArgb(6, 78, 59) : Color.FromArgb(127, 29, 29);
        }

        private void UpdateQueueSummary()
        {
            if (_queueSummary == null) return;
            int waiting = 0;
            int running = 0;
            int success = 0;
            int failed = 0;
            foreach (DownloadTask task in _tasks)
            {
                if (task.Status == DownloadStatus.Waiting) waiting++;
                else if (task.Status == DownloadStatus.Running) running++;
                else if (task.Status == DownloadStatus.Success) success++;
                else if (task.Status == DownloadStatus.Failed) failed++;
            }
            _queueSummary.Text = "等待 " + waiting.ToString() + "  ·  下载中 " + running.ToString() +
                                 "  ·  完成 " + success.ToString() + "  ·  失败 " + failed.ToString();
        }

        private void AppendLog(string message)
        {
            if (_logBox == null || string.IsNullOrWhiteSpace(message)) return;
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message.Trim();
            _logBox.AppendText(line + Environment.NewLine);
            if (_logBox.Lines.Length > 240)
            {
                string[] lines = _logBox.Lines;
                int keep = Math.Min(180, lines.Length);
                string[] tail = new string[keep];
                Array.Copy(lines, lines.Length - keep, tail, 0, keep);
                _logBox.Lines = tail;
            }
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        private static Panel CreateCard()
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = Surface;
            panel.Padding = new Padding(18);
            return panel;
        }

        private static Button CreateButton(string text, Color backColor, Color foreColor, int width)
        {
            Button button = new Button();
            button.Text = text;
            button.Size = new Size(width, 36);
            button.BackColor = backColor;
            button.ForeColor = foreColor;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            return button;
        }

        private static CheckBox CreateCheckBox(string text, int left)
        {
            CheckBox checkBox = new CheckBox();
            checkBox.Text = text;
            checkBox.ForeColor = TextPrimary;
            checkBox.AutoSize = true;
            checkBox.Location = new Point(left, 21);
            checkBox.Cursor = Cursors.Hand;
            return checkBox;
        }

        private static DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Border;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.MultiSelect = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 40;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersHeight = 40;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = TextPrimary;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            grid.DefaultCellStyle.SelectionForeColor = TextPrimary;
            grid.DefaultCellStyle.Padding = new Padding(5, 0, 5, 0);
            return grid;
        }

        private static DataGridViewTextBoxColumn CreateTextColumn(string property, string title, int width)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.DataPropertyName = property;
            column.HeaderText = title;
            column.Width = width;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            return column;
        }

        private static void OnTaskCellFormatting(object sender, DataGridViewCellFormattingEventArgs eventArgs)
        {
            DataGridView grid = sender as DataGridView;
            if (grid == null || eventArgs.RowIndex < 0) return;
            DownloadTask task = grid.Rows[eventArgs.RowIndex].DataBoundItem as DownloadTask;
            if (task == null || eventArgs.ColumnIndex != 0) return;
            if (task.Status == DownloadStatus.Success) eventArgs.CellStyle.ForeColor = Success;
            else if (task.Status == DownloadStatus.Failed) eventArgs.CellStyle.ForeColor = Danger;
            else if (task.Status == DownloadStatus.Running) eventArgs.CellStyle.ForeColor = Primary;
            eventArgs.CellStyle.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
        }

        private void OpenDirectory(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception exception)
            {
                ShowWarning("无法打开目录：" + exception.Message);
            }
        }

        private void ShowWarning(string message)
        {
            MessageBox.Show(this, message, "清影下载器", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
