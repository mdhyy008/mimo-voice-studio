using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MimoSpeaker
{
    /// <summary>导入一段本地 wav/mp3 作为音色样本（用于复刻）。</summary>
    public class CloneImportDialog : Form
    {
        private const long MaxBytes = 10L * 1024 * 1024;

        private TextBox _txtName, _txtStyle, _txtPath;

        public string VoiceName { get; private set; }
        public string Style { get; private set; }
        public string SourcePath { get; private set; }
        public string Language => "zh";

        public CloneImportDialog()
        {
            BuildUi();
        }

        private void BuildUi()
        {
            Text = "导入本地音频克隆";
            Icon = AppIcons.App;
            Font = new Font("Microsoft YaHei UI", 9F);
            ClientSize = new Size(580, 210);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 5,
                Padding = new Padding(UiStyle.DialogPadding)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.ButtonHeight));

            var lblName = new Label { Text = "名称", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 6, 0) };
            _txtName = new TextBox { Dock = DockStyle.Top, Margin = new Padding(0, 6, 0, 10) };

            var lblStyle = new Label { Text = "风格", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 6, 0) };
            _txtStyle = new TextBox { Dock = DockStyle.Top, Margin = new Padding(0, 6, 0, 10) };

            var lblPath = new Label { Text = "音频文件", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 6, 0) };
            _txtPath = new TextBox { Dock = DockStyle.Top, ReadOnly = true, Margin = new Padding(0, 6, 8, 10) };
            var btnBrowse = new Button { Text = "浏览", Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 10) };
            UiStyle.Button(btnBrowse);
            btnBrowse.Click += (s, e) => Browse();

            var btnOk = new Button { Text = "确定", DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
            AcceptButton = btnOk;
            CancelButton = btnCancel;
            btnOk.Click += (s, e) =>
            {
                if (!ValidateInput())
                {
                    DialogResult = DialogResult.None;
                }
            };
            var buttons = UiStyle.ActionBar(btnOk, btnCancel);

            root.Controls.Add(lblName, 0, 0);
            root.Controls.Add(_txtName, 1, 0);
            root.SetColumnSpan(_txtName, 2);
            root.Controls.Add(lblStyle, 0, 1);
            root.Controls.Add(_txtStyle, 1, 1);
            root.SetColumnSpan(_txtStyle, 2);
            root.Controls.Add(lblPath, 0, 2);
            root.Controls.Add(_txtPath, 1, 2);
            root.Controls.Add(btnBrowse, 2, 2);
            root.Controls.Add(buttons, 1, 4);
            root.SetColumnSpan(buttons, 2);

            Controls.Add(root);

            float s = UiMetrics.Scale;
            if (s != 1f) Scale(new SizeF(s, s));
        }

        private void Browse()
        {
            using (var dlg = new OpenFileDialog
            {
                Filter = "音频文件 (*.wav;*.mp3)|*.wav;*.mp3|所有文件 (*.*)|*.*"
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    _txtPath.Text = dlg.FileName;
            }
        }

        private bool ValidateInput()
        {
            var name = _txtName.Text.Trim();
            if (name.Length == 0)
            {
                MessageBox.Show(this, "请填写声音名称。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtName.Focus();
                return false;
            }

            var path = _txtPath.Text.Trim();
            if (path.Length == 0 || !File.Exists(path))
            {
                MessageBox.Show(this, "请选择音频文件。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".wav" && ext != ".mp3")
            {
                MessageBox.Show(this, "仅支持 wav 或 mp3 格式。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            var size = new FileInfo(path).Length;
            if (size > MaxBytes)
            {
                MessageBox.Show(this, "音频文件不能超过 10MB。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            VoiceName = name;
            Style = _txtStyle.Text.Trim();
            SourcePath = path;
            return true;
        }
    }
}
