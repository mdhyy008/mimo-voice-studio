using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using MimoSpeaker.Controls;
using MimoSpeaker.Models;
using MimoSpeaker.Services;

namespace MimoSpeaker
{
    public class MainForm : Form
    {
        private const string AppTitle = "MIMO 声音工坊";
        private const int TextCharLimit = 8000;

        private Font _uiFont;
        private MainMenu _menu;
        private MenuItem _miSaveAs, _miOpenDir, _miApiKey, _miNewVoice, _miImport, _miDelete, _miRefresh;
        private SplitContainer _split;
        private ListView _voiceList;
        private ToolTip _voiceTip;
        private string _tipVoiceId;
        private bool _fillingVoice;
        private int _lastVoiceSel = -1;
        private Label _lblCurrent;
        private Button _btnGenerate, _btnSaveAs, _btnPreview;
        private TextBox _txtText;
        private UsageBar _charMeter;
        private Label _charCount;
        private ComboBox _cmbSpeed, _cmbPitch, _cmbMood;
        private StatusStrip _status;
        private ToolStripStatusLabel _statusLabel;
        private ToolStripProgressBar _progress;
        private Timer _tickTimer;
        private DateTime _genStart;

        private readonly MciPlayer _mci = new MciPlayer();
        private IconButton _btnPlayPause, _btnStop;
        private ProgressSlider _slider;
        private Label _time;
        private Timer _playTimer;
        private bool _playing, _paused;
        private bool _hasOutput;
        private AppConfig _config;
        private VoiceStore _store;
        private MimoClient _client;
        private string _lastOutputPath;
        private bool _busy;

        public MainForm()
        {
            _uiFont = ResolveFont();
            AppPaths.EnsureDirs();
            _config = AppConfig.Load();
            _config.Save();
            _store = new VoiceStore();
            _client = new MimoClient(_config.ApiKey);
            OutputHistory.Prune();

            BuildUi();
            FillVoiceList();
        }

        private static Font ResolveFont()
        {
            foreach (var name in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" })
            {
                try
                {
                    var f = new Font(name, 9F);
                    if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
                }
                catch { }
            }
            return SystemFonts.MessageBoxFont ?? new Font(FontFamily.GenericSansSerif, 9F);
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = AppTitle;
            Icon = AppIcons.App;
            Font = _uiFont;
            ClientSize = new Size(1100, 650);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(960, 560);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;

            BuildMenu();

            // 左侧：声音库
            var gbVoices = new GroupBox
            {
                Text = "声音库",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            _voiceList = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.FixedSingle
            };
            _voiceList.Columns.Add("声音", 340);
            _voiceList.Columns.Add("类型", 80);
            _voiceList.Columns.Add("描述", 200);
            _voiceList.OwnerDraw = true;
            _voiceList.DrawColumnHeader += (s, e) => e.DrawDefault = true;
            _voiceList.DrawSubItem += DrawVoiceSubItem;
            _voiceList.SelectedIndexChanged += (s, e) => OnVoiceSelectionChanged();
            _voiceList.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (_voiceList.GetItemAt(e.X, e.Y) != null) return;
                if (_voiceList.SelectedIndices.Count == 0 &&
                    _lastVoiceSel >= 0 && _lastVoiceSel < _voiceList.Items.Count)
                    _voiceList.Items[_lastVoiceSel].Selected = true;
            };
            _voiceList.DoubleClick += (s, e) => PreviewSelected();
            _voiceList.Resize += (s, e) =>
            {
                if (!IsHandleCreated) return;
                ScheduleFitVoiceColumns();
            };
            _voiceTip = new ToolTip
            {
                InitialDelay = 400,
                AutoPopDelay = 20000,
                ShowAlways = true
            };
            _voiceList.MouseMove += (s, e) => ShowVoiceTip(e);
            _voiceList.MouseLeave += (s, e) => HideVoiceTip();

            var voiceMenu = new ContextMenu();
            voiceMenu.MenuItems.AddRange(new MenuItem[]
            {
                new MenuItem("导出声音库(&E)…", (s, e) => ExportVoices()),
                new MenuItem("导入声音库(&I)…", (s, e) => ImportVoices())
            });
            _voiceList.ContextMenu = voiceMenu;

            gbVoices.Controls.Add(_voiceList);

            // 右侧容器
            var rightRoot = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8)
            };
            rightRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));

            var current = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(2, 0, 2, 0),
                Margin = new Padding(0)
            };
            current.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            current.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            current.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            current.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblCurTitle = new Label { Text = "当前声音", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };
            _lblCurrent = new Label
            {
                Text = "未选择",
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Font = new Font(_uiFont, FontStyle.Bold),
                Margin = new Padding(0, 0, 12, 0)
            };
            _btnPreview = new Button { Text = "试听", Enabled = false, Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            UiStyle.Button(_btnPreview, _uiFont);
            _btnPreview.Click += (s, e) => PreviewSelected();
            current.Controls.Add(lblCurTitle, 0, 0);
            current.Controls.Add(_lblCurrent, 1, 0);
            current.Controls.Add(_btnPreview, 2, 0);

            var gbSynth = new GroupBox
            {
                Text = "合成",
                Dock = DockStyle.Fill,
                Padding = new Padding(12)
            };
            var synth = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            synth.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            synth.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            synth.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            synth.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            var textHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 4)
            };
            textHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            textHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            textHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            textHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblText = new Label { Text = "目标文本", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };
            _charMeter = new UsageBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 8, 0) };
            _charCount = new Label
            {
                Text = "0 / " + TextCharLimit,
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0)
            };
            textHeader.Controls.Add(lblText, 0, 0);
            textHeader.Controls.Add(_charMeter, 1, 0);
            textHeader.Controls.Add(_charCount, 2, 0);

            _txtText = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                MaxLength = TextCharLimit,
                Margin = new Padding(0, 0, 0, 8)
            };
            _txtText.TextChanged += (s, e) => UpdateCharMeter();

            // 语速 / 语调 / 心情微调（与右侧按钮同一行，宽度不足时下拉框等比收窄，不会互相压盖）
            var tune = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                ColumnCount = 6,
                RowCount = 1,
                Margin = new Padding(0)
            };
            tune.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tune.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F));
            tune.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tune.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F));
            tune.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tune.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4F));
            tune.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblSpeed = new Label { Text = "语速", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };
            _cmbSpeed = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                MinimumSize = new Size(64, 0),
                Margin = new Padding(0, 0, 10, 0)
            };
            _cmbSpeed.Items.AddRange(new object[] { "很慢", "较慢", "稍慢", "正常", "稍快", "较快", "很快" });
            _cmbSpeed.SelectedItem = "正常";

            var lblPitch = new Label { Text = "语调", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };
            _cmbPitch = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                MinimumSize = new Size(64, 0),
                Margin = new Padding(0, 0, 10, 0)
            };
            _cmbPitch.Items.AddRange(new object[] { "很低沉", "较低", "稍低", "正常", "稍高", "较高", "高扬" });
            _cmbPitch.SelectedItem = "正常";

            var lblMood = new Label { Text = "心情", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };
            _cmbMood = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                MinimumSize = new Size(64, 0),
                Margin = new Padding(0, 0, 4, 0)
            };
            _cmbMood.Items.AddRange(new object[]
            {
                "默认", "开心", "兴奋", "温柔", "亲切", "悲伤", "失望", "生气", "严肃", "惊讶", "慵懒", "坚定", "害羞"
            });
            _cmbMood.SelectedItem = "默认";

            tune.Controls.Add(lblSpeed, 0, 0);
            tune.Controls.Add(_cmbSpeed, 1, 0);
            tune.Controls.Add(lblPitch, 2, 0);
            tune.Controls.Add(_cmbPitch, 3, 0);
            tune.Controls.Add(lblMood, 4, 0);
            tune.Controls.Add(_cmbMood, 5, 0);

            var bottomRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var btns = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(8, 0, 0, 0)
            };
            _btnSaveAs = new Button { Text = "另存为", Enabled = false, Margin = new Padding(0, 0, UiStyle.ButtonGap, 0) };
            _btnGenerate = new Button { Text = "生成", Margin = new Padding(0) };
            UiStyle.Button(_btnSaveAs, _uiFont);
            UiStyle.Button(_btnGenerate, _uiFont);
            _btnGenerate.Click += async (s, e) => await GenerateAsync();
            _btnSaveAs.Click += (s, e) => SaveLastAs();
            _btnSaveAs.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Right) CopyLastOutputToClipboard();
            };
            btns.Controls.Add(_btnSaveAs);
            btns.Controls.Add(_btnGenerate);

            bottomRow.Controls.Add(tune, 0, 0);
            bottomRow.Controls.Add(btns, 1, 0);

            synth.Controls.Add(textHeader, 0, 0);
            synth.Controls.Add(_txtText, 0, 1);
            synth.Controls.Add(bottomRow, 0, 2);
            gbSynth.Controls.Add(synth);

            rightRoot.Controls.Add(current, 0, 0);
            rightRoot.Controls.Add(gbSynth, 0, 1);

            // 底部：音乐播放器风格控制栏
            var playerBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(4, 4, 4, 4),
                Margin = new Padding(0)
            };
            playerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            playerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            playerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            playerBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // 时间贴在进度条正上方、右端对齐
            var sliderBox = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            sliderBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sliderBox.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            sliderBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _time = new Label
            {
                Text = "00:00 / 00:00",
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 0, 8, 0)
            };
            sliderBox.Controls.Add(_time, 0, 0);

            _btnPlayPause = new IconButton
            {
                Glyph = Glyph.Play,
                Circled = true,
                Size = new Size(56, 56),
                Enabled = false,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 12, 0)
            };
            _btnPlayPause.Click += (s, e) => TogglePlayPause();

            _slider = new ProgressSlider
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 1000,
                Enabled = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            _slider.SeekPreview += (s, e) => UpdateTimeLabel(_slider.Value, Math.Max(_mci.LengthMs, _slider.Maximum));
            _slider.SeekCommitted += (s, e) => CommitSeek(e);
            sliderBox.Controls.Add(_slider, 0, 1);

            _btnStop = new IconButton
            {
                Glyph = Glyph.Stop,
                Size = new Size(52, 52),
                Enabled = false,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 12, 0)
            };
            _btnStop.Click += (s, e) => StopPlayback();

            playerBar.Controls.Add(_btnPlayPause, 0, 0);
            playerBar.Controls.Add(sliderBox, 1, 0);
            playerBar.Controls.Add(_btnStop, 2, 0);
            rightRoot.Controls.Add(playerBar, 0, 2);

            _playTimer = new Timer { Interval = 120 };
            _playTimer.Tick += (s, e) => OnPlayTick();

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 440,
                Panel1MinSize = 360,
                FixedPanel = FixedPanel.Panel1,
                BorderStyle = BorderStyle.None
            };
            _split.Panel1.Controls.Add(gbVoices);
            _split.Panel2.Controls.Add(rightRoot);

            _status = new StatusStrip { SizingGrip = false };
            _statusLabel = new ToolStripStatusLabel("就绪")
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _progress = new ToolStripProgressBar
            {
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Alignment = ToolStripItemAlignment.Right,
                AutoSize = false,
                Size = new Size(180, 14),
                Visible = false,
                Margin = new Padding(6, 3, 6, 3)
            };
            _status.Items.Add(_statusLabel);
            _status.Items.Add(_progress);

            _tickTimer = new Timer { Interval = 500 };
            _tickTimer.Tick += (s, e) =>
            {
                if (_busy)
                    _statusLabel.Text = "生成中… " + (int)(DateTime.Now - _genStart).TotalSeconds + " 秒";
            };

            Controls.Add(_split);
            Controls.Add(_status);

            FormClosing += (s, e) =>
            {
                _playTimer?.Stop();
                _tickTimer?.Stop();
                _mci.Dispose();
            };

            ResumeLayout(false);
            PerformLayout();

            // 布局完成后再设分栏宽度，避免在容器宽度未确定时被裁剪
            _split.SplitterDistance = 440;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            // 适配不同分辨率：窗口不超出工作区，左右分栏保持 4:6
            var wa = Screen.FromControl(this).WorkingArea;
            int w = Math.Min(Width, wa.Width);
            int h = Math.Min(Height, wa.Height);
            if (w != Width || h != Height)
                SetBounds(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
            if (MinimumSize.Width > wa.Width || MinimumSize.Height > wa.Height)
                MinimumSize = new Size(Math.Min(MinimumSize.Width, wa.Width), Math.Min(MinimumSize.Height, wa.Height));

            try
            {
                int d = (int)(_split.Width * 0.4f);
                int max = _split.Width - _split.Panel2MinSize - _split.SplitterWidth;
                _split.SplitterDistance = Math.Max(_split.Panel1MinSize, Math.Min(d, max));
            }
            catch { }

            // 等布局彻底结束再按实际宽度校准列表列宽
            BeginInvoke(new Action(FitVoiceColumns));
        }

        private void BuildMenu()
        {
            _menu = new MainMenu();

            var file = new MenuItem("文件(&F)");
            _miSaveAs = new MenuItem("另存为最近语音(&S)", (s, e) => SaveLastAs()) { Shortcut = Shortcut.CtrlS };
            var miHistory = new MenuItem("生成历史(&G)", (s, e) => ShowHistory());
            _miOpenDir = new MenuItem("打开数据目录(&D)", (s, e) => OpenDataDir());
            _miApiKey = new MenuItem("设置 API Key(&K)", (s, e) => EditApiKey());
            var exit = new MenuItem("退出(&X)", (s, e) => Close());
            file.MenuItems.AddRange(new MenuItem[] { _miSaveAs, miHistory, new MenuItem("-"), _miOpenDir, _miApiKey, new MenuItem("-"), exit });

            var voice = new MenuItem("声音(&V)");
            _miNewVoice = new MenuItem("新建设计声音(&N)", (s, e) => NewDesignedVoice());
            _miImport = new MenuItem("导入本地音频克隆(&I)", (s, e) => ImportClone());
            _miDelete = new MenuItem("删除所选声音(&D)", (s, e) => DeleteVoice());
            _miRefresh = new MenuItem("刷新(&R)", (s, e) => ReloadVoices());
            voice.MenuItems.AddRange(new MenuItem[] { _miNewVoice, _miImport, new MenuItem("-"), _miDelete, new MenuItem("-"), _miRefresh });

            var help = new MenuItem("帮助(&H)");
            var doc = new MenuItem("使用说明(&U)", (s, e) => ShowHelpDoc());
            var about = new MenuItem("关于(&A)", (s, e) => ShowAbout());
            help.MenuItems.AddRange(new MenuItem[] { doc, about });

            _menu.MenuItems.AddRange(new MenuItem[] { file, voice, help });
            Menu = _menu;
        }

        // ---------- 声音列表 ----------

        private void FillVoiceList(string selectId = null)
        {
            _tipVoiceId = null;
            _fillingVoice = true;
            _voiceList.BeginUpdate();
            _voiceList.Items.Clear();
            foreach (var v in _store.All)
            {
                var item = new ListViewItem(v.DisplayName) { Tag = v };
                item.SubItems.Add(v.KindLabel);
                item.SubItems.Add(v.IsApiPreset || string.IsNullOrWhiteSpace(v.DesignPrompt) ? "" : v.DesignPrompt.Trim());
                _voiceList.Items.Add(item);
                if (selectId != null && v.Id == selectId)
                    item.Selected = true;
            }
            _voiceList.EndUpdate();

            if (selectId == null && _voiceList.Items.Count > 0)
                _voiceList.Items[0].Selected = true;

            _fillingVoice = false;
            _lastVoiceSel = _voiceList.SelectedIndices.Count > 0 ? _voiceList.SelectedIndices[0] : -1;

            FitVoiceColumns();
            UpdateSelectionUi();
        }

        /// <summary>选中变化：只记录当前选中项（点空白恢复由 MouseUp 处理，避免干扰正常切换）。</summary>
        private void OnVoiceSelectionChanged()
        {
            if (_fillingVoice) return;
            if (_voiceList.SelectedIndices.Count > 0)
                _lastVoiceSel = _voiceList.SelectedIndices[0];
            UpdateSelectionUi();
        }

        private static readonly Color VoiceRowLine = Color.FromArgb(228, 230, 234);

        private void DrawVoiceSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            bool last = e.ColumnIndex == _voiceList.Columns.Count - 1;
            var bg = e.Bounds;
            if (last) bg.Width = Math.Max(bg.Width, _voiceList.ClientSize.Width - e.Bounds.Left);

            using (var brush = new SolidBrush(e.Item.Selected ? SystemColors.Highlight : _voiceList.BackColor))
                e.Graphics.FillRectangle(brush, bg);

            Color fg = e.Item.Selected ? SystemColors.HighlightText : _voiceList.ForeColor;
            var rect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 8), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, _uiFont, rect, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            using (var pen = new Pen(VoiceRowLine))
                e.Graphics.DrawLine(pen, bg.Left, e.Bounds.Bottom - 1, bg.Right - 1, e.Bounds.Bottom - 1);
        }

        /// <summary>仅悬浮在「描述」列上显示完整描述（设计声音的提示词 / 预置声音的特征描述）。</summary>
        private void ShowVoiceTip(MouseEventArgs e)
        {
            var item = _voiceList.GetItemAt(e.X, e.Y);
            var v = item?.Tag as VoiceProfile;
            int descStart = _voiceList.Columns[0].Width + _voiceList.Columns[1].Width;
            bool inDesc = item != null && e.X >= descStart;

            if (!inDesc || v == null || v.IsApiPreset || string.IsNullOrWhiteSpace(v.DesignPrompt))
            {
                if (_tipVoiceId != null) HideVoiceTip();
                return;
            }
            if (v.Id == _tipVoiceId) return;

            _tipVoiceId = v.Id;
            _voiceTip.Hide(_voiceList);
            _voiceTip.Show(WrapTooltip(v.DesignPrompt.Trim(), 26), _voiceList, e.X + 18, e.Y + 22, 20000);
        }

        private void HideVoiceTip()
        {
            _tipVoiceId = null;
            _voiceTip.Hide(_voiceList);
        }

        private static string WrapTooltip(string text, int maxPerLine)
        {
            var sb = new StringBuilder();
            int lineLen = 0;
            foreach (char c in text)
            {
                sb.Append(c);
                lineLen++;
                if (lineLen >= maxPerLine && "，。；、,.; ".IndexOf(c) >= 0)
                {
                    sb.Append('\n');
                    lineLen = 0;
                }
            }
            return sb.ToString();
        }

        private bool _fitPending;

        /// <summary>列宽重排推迟到布局结束后执行，避免在 Resize 回调里重入。</summary>
        private void ScheduleFitVoiceColumns()
        {
            if (_fitPending) return;
            _fitPending = true;
            BeginInvoke(new Action(() =>
            {
                _fitPending = false;
                FitVoiceColumns();
            }));
        }

        /// <summary>名称列约 10 个字宽、超长省略；类型列按内容宽度；描述列占剩余宽度，超长省略并可悬浮查看。</summary>
        private void FitVoiceColumns()
        {
            if (!_voiceList.IsHandleCreated) return;
            if (_voiceList.Columns.Count < 3) return;

            var items = _voiceList.Items;
            int count = items.Count;
            if (count == 0) return;

            int sel = _voiceList.SelectedIndices.Count > 0 ? _voiceList.SelectedIndices[0] : -1;

            int typeW, nameW;
            using (var g = _voiceList.CreateGraphics())
            {
                nameW = (int)Math.Ceiling(g.MeasureString("声音声音声音声音声音", _uiFont).Width);
                typeW = (int)Math.Ceiling(g.MeasureString("类型", _uiFont).Width);
                for (int i = 0; i < count; i++)
                {
                    var it = items[i];
                    if (it != null && it.SubItems.Count > 1)
                        typeW = Math.Max(typeW, (int)Math.Ceiling(g.MeasureString(it.SubItems[1].Text, _uiFont).Width));
                }
            }
            nameW += 16;
            typeW += 16;

            int avail = Math.Max(0, _voiceList.ClientSize.Width - 4);
            int descW = Math.Max(0, avail - nameW - typeW);
            _voiceList.Columns[0].Width = nameW;
            _voiceList.Columns[1].Width = typeW;
            _voiceList.Columns[2].Width = descW;

            if (sel >= 0 && _voiceList.SelectedIndices.Count == 0)
            {
                _voiceList.Items[sel].Selected = true;
                UpdateSelectionUi();
            }
        }

        private VoiceProfile SelectedVoice()
        {
            if (_voiceList.SelectedItems.Count == 0) return null;
            return _voiceList.SelectedItems[0].Tag as VoiceProfile;
        }

        private void UpdateSelectionUi()
        {
            var v = SelectedVoice();
            _lblCurrent.Text = v != null ? v.DisplayName : "未选择";
            _btnPreview.Enabled = !_busy && v != null;
            _miDelete.Enabled = v != null && !v.IsPreset;
        }

        // ---------- 合成 ----------

        private void UpdateCharMeter()
        {
            if (_charMeter == null || _txtText == null) return;
            int n = _txtText.TextLength;
            _charMeter.Value = n / (float)TextCharLimit;
            _charCount.Text = n + " / " + TextCharLimit;
            _charCount.ForeColor = n > TextCharLimit ? Color.FromArgb(214, 66, 60) : SystemColors.GrayText;
        }

        private async System.Threading.Tasks.Task GenerateAsync()
        {
            if (_busy) return;
            var voice = SelectedVoice();
            if (voice == null)
            {
                MessageBox.Show(this, "请先在左侧选择声音。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var text = _txtText.Text.Trim();
            if (text.Length == 0)
            {
                MessageBox.Show(this, "请输入目标文本。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtText.Focus();
                return;
            }
            if (text.Length > TextCharLimit)
            {
                MessageBox.Show(this, "文本超过 " + TextCharLimit + " 字上限，请删减后再生成。",
                    AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtText.Focus();
                return;
            }
            var style = BuildStyle();

            // 生成开始：停掉正在播放的音频，生成期间禁止播放
            StopPlayback();
            SetBusy(true, "生成中…");
            bool ok = false;
            try
            {
                byte[] wav = await SynthesizeAsync(voice, text, style);

                Directory.CreateDirectory(AppPaths.OutputDir);
                var fileName = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + SafeName(voice.Name) + ".wav";
                var path = Path.Combine(AppPaths.OutputDir, fileName);
                File.WriteAllBytes(path, wav);
                _lastOutputPath = path;
                OutputHistory.Prune();

                _btnSaveAs.Enabled = true;
                ok = true;
                SetStatus("已生成");
            }
            catch (Exception ex)
            {
                SetStatus("生成失败");
                MessageBox.Show(this, ex.Message, "生成失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                SetBusy(false, null);
                if (ok) LoadPlayer(_lastOutputPath);
            }
        }

        /// <summary>把语速/语调选项换算成自然语言风格指令（接口无数值参数）。</summary>
        private string BuildStyle()
        {
            var parts = new List<string>();

            var speed = _cmbSpeed.SelectedItem as string;
            if (!string.IsNullOrEmpty(speed) && speed != "正常")
                parts.Add("语速" + speed);

            var pitch = _cmbPitch.SelectedItem as string;
            if (!string.IsNullOrEmpty(pitch) && pitch != "正常")
                parts.Add("语调" + pitch);

            var mood = _cmbMood.SelectedItem as string;
            if (!string.IsNullOrEmpty(mood) && mood != "默认")
                parts.Add("心情" + mood);

            if (parts.Count == 0) return string.Empty;
            return "请用" + string.Join("、", parts) + "的方式朗读。";
        }

        private async System.Threading.Tasks.Task<byte[]> SynthesizeAsync(VoiceProfile voice, string text, string style)
        {
            // 优先用该声音自身的参考样本做音色复刻；预置声音样本缺失时退回预置音色直合成。
            try
            {
                var sample = _store.ReadSample(voice);
                var mime = VoiceStore.MimeOf(voice.SampleFile);
                return await _client.CloneAsync(text, style, sample, mime);
            }
            catch (FileNotFoundException)
            {
                if (voice.IsPreset && !string.IsNullOrEmpty(voice.PresetVoiceId))
                    return await _client.PresetAsync(text, style, voice.PresetVoiceId);
                throw;
            }
        }

        private void SaveLastAs()
        {
            if (string.IsNullOrEmpty(_lastOutputPath) || !File.Exists(_lastOutputPath))
            {
                MessageBox.Show(this, "还没有可保存的语音。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var name = Path.GetFileNameWithoutExtension(_lastOutputPath);
            var dur = WavInfo.Duration(_lastOutputPath);
            if (dur.HasValue) name += "_" + ShortDuration(dur.Value);

            using (var dlg = new SaveFileDialog
            {
                Filter = "WAV 音频 (*.wav)|*.wav",
                FileName = name + ".wav",
                InitialDirectory = AppPaths.OutputDir
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    File.Copy(_lastOutputPath, dlg.FileName, true);
                    SetStatus("已保存");
                }
            }
        }

        private void CopyLastOutputToClipboard()
        {
            if (string.IsNullOrEmpty(_lastOutputPath) || !File.Exists(_lastOutputPath))
            {
                MessageBox.Show(this, "还没有可复制的语音。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                var data = new DataObject();
                data.SetData(DataFormats.FileDrop, new[] { _lastOutputPath });
                Clipboard.SetDataObject(data, true);
                SetStatus("已复制声音文件");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "复制失败：" + ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ---------- 声音操作 ----------

        private void PreviewSelected()
        {
            var v = SelectedVoice();
            if (v == null) return;
            PlayWithPlayer(_store.SamplePath(v));
        }

        private void NewDesignedVoice()
        {
            using (var dlg = new DesignVoiceDialog(_client))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    var v = _store.AddDesigned(dlg.VoiceName, string.Empty, dlg.Prompt, dlg.PreviewWav, dlg.Language);
                    FillVoiceList(v.Id);
                    SetStatus("已新增声音");
                }
            }
        }

        private void ImportClone()
        {
            using (var dlg = new CloneImportDialog())
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    var v = _store.AddCloned(dlg.VoiceName, dlg.Style, dlg.SourcePath, dlg.Language);
                    FillVoiceList(v.Id);
                    SetStatus("已新增声音");
                }
            }
        }

        private void DeleteVoice()
        {
            var v = SelectedVoice();
            if (v == null) return;
            if (v.IsPreset)
            {
                MessageBox.Show(this, "预置声音不能删除。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "确定删除声音「" + v.Name + "」？", AppTitle,
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            _store.Remove(v);
            FillVoiceList();
            SetStatus("已删除");
        }

        private void ReloadVoices()
        {
            _store = new VoiceStore();
            FillVoiceList();
            SetStatus("已刷新");
        }

        private void ExportVoices()
        {
            if (!_store.UserVoices.Any())
            {
                MessageBox.Show(this, "声音库里还没有可导出的自定义声音。", AppTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dlg = new SaveFileDialog
            {
                Filter = "声音库包 (*.mvoice)|*.mvoice",
                FileName = "MimoVoice_" + DateTime.Now.ToString("yyyyMMdd") + ".mvoice"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int n = _store.ExportUserVoices(dlg.FileName);
                    SetStatus("已导出 " + n + " 个声音");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "导出失败：" + ex.Message, AppTitle,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ImportVoices()
        {
            using (var dlg = new OpenFileDialog
            {
                Filter = "声音库包 (*.mvoice;*.zip)|*.mvoice;*.zip"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int n = _store.ImportVoices(dlg.FileName);
                    FillVoiceList();
                    SetStatus("已导入 " + n + " 个声音");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "导入失败：" + ex.Message, AppTitle,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        // ---------- 其他菜单 ----------

        private void EditApiKey()
        {
            using (var dlg = new ApiKeyDialog(_config.ApiKey))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _config.ApiKey = dlg.ApiKey;
                    _config.Save();
                    _client = new MimoClient(_config.ApiKey);
                    SetStatus("API Key 已保存");
                }
            }
        }

        private void ShowHistory()
        {
            using (var dlg = new HistoryDialog())
                dlg.ShowDialog(this);
        }

        private void OpenDataDir()
        {
            try { Process.Start("explorer.exe", AppPaths.DataDir); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, AppTitle); }
        }

        private void ShowHelpDoc()
        {
            var sb = new StringBuilder();
            sb.AppendLine("1. 在左侧选择声音，双击可试听参考样本。");
            sb.AppendLine("2. 在「目标文本」填入要合成的文字，可按需调整语速、语调、心情。");
            sb.AppendLine("3. 点击「生成」，生成后载入播放栏，按播放键试听，可「另存为」。");
            sb.AppendLine("4. 底部播放栏播放/暂停、停止，拖动进度条定位；「当前声音」右侧可试听声音样本。");
            sb.AppendLine("5. 文件 → 生成历史：查看最近 50 条生成记录（超出自动清理最早的）。");
            sb.AppendLine();
            sb.AppendLine("新增声音：");
            sb.AppendLine("· 声音 → 新建设计声音：用文字描述音色，生成后保存。");
            sb.AppendLine("· 声音 → 导入本地音频克隆：选一段 wav/mp3（≤10MB）作为音色样本。");
            MessageBox.Show(this, sb.ToString(), "使用说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowAbout()
        {
            var ver = typeof(MainForm).Assembly.GetName().Version;
            var text = AppTitle + "  " + ver + "\n\n开发者：明灯花月夜\n网址：mdhyy.cn";
            MessageBox.Show(this, text, "关于", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------- 播放器 ----------

        /// <summary>把音频载入播放器但不自动播放，等待用户按播放。</summary>
        private void LoadPlayer(string path)
        {
            try
            {
                _mci.Open(path);
                _hasOutput = true;
                _playing = false;
                _paused = false;
                FitPlayGlyph();

                _slider.Maximum = Math.Max(1, _mci.LengthMs);
                _slider.Value = 0;
                RefreshPlayerControls();

                UpdateTimeLabel(0, _mci.LengthMs);
                _playTimer.Stop();
            }
            catch (Exception ex)
            {
                SetStatus("无法载入音频：" + ex.Message);
            }
        }

        private void PlayWithPlayer(string path)
        {
            try
            {
                _mci.Open(path);
                _mci.Play();
                _playing = true;
                _paused = false;
                FitPlayGlyph();

                _slider.Maximum = Math.Max(1, _mci.LengthMs);
                _slider.Value = 0;
                RefreshPlayerControls();

                UpdateTimeLabel(0, _mci.LengthMs);
                _playTimer.Start();
                SetStatus("播放中");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法播放：" + ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void TogglePlayPause()
        {
            if (!_mci.IsOpened) return;

            if (_playing)
            {
                _mci.Pause();
                _playing = false;
                _paused = true;
                _playTimer.Stop();
                SetStatus("已暂停");
            }
            else if (_paused)
            {
                _mci.Resume();
                _playing = true;
                _paused = false;
                _playTimer.Start();
                SetStatus("播放中");
            }
            else
            {
                // 停止状态：从头播放
                TrySeek(0);
                _slider.Value = 0;
                _mci.Play();
                _playing = true;
                _paused = false;
                _playTimer.Start();
                UpdateTimeLabel(0, _mci.LengthMs);
                SetStatus("播放中");
            }
            FitPlayGlyph();
        }

        private void StopPlayback()
        {
            _mci.Stop();
            TrySeek(0);
            _playTimer.Stop();
            _playing = false;
            _paused = false;
            FitPlayGlyph();

            _slider.Value = 0;
            UpdateTimeLabel(0, _mci.LengthMs);
            RefreshPlayerControls();
            SetStatus("已停止");
        }

        private void OnPlayTick()
        {
            if (!_mci.IsOpened)
            {
                _playTimer.Stop();
                return;
            }
            if (_slider.IsDragging) return;

            int len = Math.Max(1, _mci.LengthMs);
            int pos = _mci.PositionMs;
            string mode = _mci.Mode;

            if ((mode == "stopped" || mode == "not ready") && pos >= len - 80)
            {
                _playTimer.Stop();
                _playing = false;
                _paused = false;
                FitPlayGlyph();
                TrySeek(0);
                _slider.Value = 0;
                UpdateTimeLabel(0, len);
                RefreshPlayerControls();
                SetStatus("播放结束");
                return;
            }

            _slider.Value = Math.Min(pos, len);
            UpdateTimeLabel(pos, len);
        }

        private void CommitSeek(int value)
        {
            if (!_mci.IsOpened) return;

            bool wasPlaying = _playing;
            _mci.Stop();
            TrySeek(value);
            if (wasPlaying)
            {
                _mci.Play();
                _playing = true;
            }
            else
            {
                _playing = false;
            }
            _paused = false;
            FitPlayGlyph();

            _slider.Value = value;
            UpdateTimeLabel(value, _mci.LengthMs);
        }

        private void TrySeek(int ms)
        {
            try { _mci.Seek(ms); } catch { }
        }

        private void FitPlayGlyph()
        {
            _btnPlayPause.Glyph = _playing ? Glyph.Pause : Glyph.Play;
        }

        /// <summary>未生成、无音频播过之前禁用播放/停止/进度条；试听期间允许操作。</summary>
        private void RefreshPlayerControls()
        {
            bool canPlay = !_busy && _mci.IsOpened && (_hasOutput || _playing || _paused);
            _btnPlayPause.Enabled = canPlay;
            _btnStop.Enabled = canPlay;
            _slider.Enabled = canPlay;
        }

        private void UpdateTimeLabel(int posMs, int lenMs)
        {
            _time.Text = FormatMs(posMs) + " / " + FormatMs(lenMs);
        }

        private static string FormatMs(int ms)
        {
            if (ms < 0) ms = 0;
            int total = ms / 1000;
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        /// <summary>文件名用的短时长：5s / 1m05s。</summary>
        private static string ShortDuration(TimeSpan t)
        {
            int total = (int)Math.Round(t.TotalSeconds);
            if (total < 60) return Math.Max(0, total) + "s";
            return (total / 60) + "m" + (total % 60).ToString("00") + "s";
        }

        private void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _btnGenerate.Enabled = !busy;
            _miNewVoice.Enabled = !busy;
            _miImport.Enabled = !busy;
            _miDelete.Enabled = !busy && SelectedVoice() != null && !SelectedVoice().IsPreset;
            _btnPreview.Enabled = !busy && SelectedVoice() != null;
            _cmbSpeed.Enabled = !busy;
            _cmbPitch.Enabled = !busy;
            _cmbMood.Enabled = !busy;

            // 生成期间禁止播放；未生成时播放控件保持禁用
            RefreshPlayerControls();

            _progress.Visible = busy;
            if (busy)
            {
                _genStart = DateTime.Now;
                _tickTimer.Start();
            }
            else
            {
                _tickTimer.Stop();
            }

            if (status != null) SetStatus(status);
        }

        private void SetStatus(string text)
        {
            _statusLabel.Text = text;
        }

        private static string SafeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "voice";
            var invalid = Path.GetInvalidFileNameChars();
            var chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
            return new string(chars);
        }
    }
}
