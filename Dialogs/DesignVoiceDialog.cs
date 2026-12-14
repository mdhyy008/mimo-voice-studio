using System;
using System.Drawing;
using System.Windows.Forms;
using MimoSpeaker.Services;

namespace MimoSpeaker
{
    /// <summary>用文字描述设计一个声音：调 voicedesign 生成试听，保存为声音样本。</summary>
    public class DesignVoiceDialog : Form
    {
        private readonly MimoClient _client;
        private readonly AudioPlayer _player = new AudioPlayer();

        private TextBox _txtName, _txtPrompt, _txtSample;
        private Button _btnPreview, _btnSave, _btnStop;
        private Label _status;
        private ProgressBar _progress;
        private byte[] _previewWav;
        private bool _busy;

        public string VoiceName { get; private set; }
        public string Prompt { get; private set; }
        public byte[] PreviewWav => _previewWav;
        public string Language => "zh";

        public DesignVoiceDialog(MimoClient client)
        {
            _client = client;
            BuildUi();
        }

        private void BuildUi()
        {
            Text = "新建设计声音";
            Icon = AppIcons.App;
            Font = new Font("Microsoft YaHei UI", 9F);
            ClientSize = new Size(640, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                Padding = new Padding(UiStyle.DialogPadding)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 26));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.ButtonHeight));

            var lblName = new Label { Text = "名称", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 6, 0) };
            _txtName = new TextBox { Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 8) };

            var lblPrompt = new Label { Text = "音色描述", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Left, Margin = new Padding(0, 6, 6, 0) };
            _txtPrompt = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                Margin = new Padding(0, 4, 0, 10)
            };

            var lblSample = new Label { Text = "试听文本", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Left, Margin = new Padding(0, 6, 6, 0) };
            _txtSample = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                Text = "你好，我是你的专属声音助手，很高兴为你服务。",
                Margin = new Padding(0, 4, 0, 10)
            };

            _btnPreview = new Button { Text = "生成试听" };
            _btnStop = new Button { Text = "停止", Enabled = false };
            _btnSave = new Button { Text = "保存", Enabled = false };
            var btnCancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
            _btnPreview.Click += async (s, e) => await PreviewAsync();
            _btnStop.Click += (s, e) => { _player.Stop(); _btnStop.Enabled = false; };
            _btnSave.Click += (s, e) => SaveVoice();
            CancelButton = btnCancel;
            UiStyle.Button(_btnPreview);
            UiStyle.Button(_btnStop);
            UiStyle.Button(_btnSave);
            UiStyle.Button(btnCancel);
            _btnPreview.Margin = new Padding(0, 0, UiStyle.ButtonGap, 0);
            _btnStop.Margin = new Padding(0, 0, UiStyle.ButtonGap, 0);
            _btnSave.Margin = new Padding(0, 0, UiStyle.ButtonGap, 0);
            btnCancel.Margin = new Padding(0);
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0)
            };
            buttons.Controls.AddRange(new Control[] { _btnPreview, _btnStop, _btnSave, btnCancel });

            _progress = new ProgressBar
            {
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Width = 160,
                Height = 14,
                Visible = false,
                Margin = new Padding(0, 0, 10, 0)
            };
            _status = new Label { Text = "", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0) };
            var statusRow = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0)
            };
            statusRow.Controls.AddRange(new Control[] { _progress, _status });

            root.Controls.Add(lblName, 0, 0);
            root.Controls.Add(_txtName, 1, 0);
            root.Controls.Add(lblPrompt, 0, 1);
            root.Controls.Add(_txtPrompt, 1, 1);
            root.Controls.Add(lblSample, 0, 2);
            root.Controls.Add(_txtSample, 1, 2);
            root.Controls.Add(statusRow, 0, 3);
            root.Controls.Add(buttons, 1, 3);

            Controls.Add(root);

            float scale = UiMetrics.Scale;
            if (scale != 1f) Scale(new SizeF(scale, scale));

            FormClosing += (s, e) => _player.Dispose();
        }

        private async System.Threading.Tasks.Task PreviewAsync()
        {
            if (_busy) return;
            var prompt = _txtPrompt.Text.Trim();
            if (prompt.Length == 0)
            {
                MessageBox.Show(this, "请填写音色描述。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtPrompt.Focus();
                return;
            }

            SetBusy(true, "生成中…");
            try
            {
                var sample = _txtSample.Text.Trim();
                var wav = await _client.DesignAsync(prompt, sample);
                _previewWav = wav;
                _player.PlayBytes(wav);
                _btnStop.Enabled = true;
                _btnSave.Enabled = true;
                _status.Text = "试听已生成";
            }
            catch (Exception ex)
            {
                _status.Text = "生成失败";
                MessageBox.Show(this, ex.Message, "生成失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        private void SaveVoice()
        {
            var name = _txtName.Text.Trim();
            if (name.Length == 0)
            {
                MessageBox.Show(this, "请填写声音名称。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtName.Focus();
                return;
            }
            if (_previewWav == null)
            {
                MessageBox.Show(this, "请先生成试听。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            VoiceName = name;
            Prompt = _txtPrompt.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        }

        private void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _btnPreview.Enabled = !busy;
            _txtPrompt.Enabled = !busy;
            _txtSample.Enabled = !busy;
            _progress.Visible = busy;
            if (status != null) _status.Text = status;
        }
    }
}
