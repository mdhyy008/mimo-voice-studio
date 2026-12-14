using System.Drawing;
using System.Windows.Forms;
using MimoSpeaker.Services;

namespace MimoSpeaker
{
    public class ApiKeyDialog : Form
    {
        private TextBox _txtKey;
        private Label _status;
        private Button _btnTest;

        public string ApiKey { get; private set; }

        public ApiKeyDialog(string current)
        {
            Text = "设置 API Key";
            Icon = AppIcons.App;
            Font = new Font("Microsoft YaHei UI", 9F);
            ClientSize = new Size(520, 132);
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
                RowCount = 3,
                Padding = new Padding(UiStyle.DialogPadding)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.ButtonHeight));

            var lbl = new Label { Text = "API Key", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 6, 0) };
            _txtKey = new TextBox
            {
                Dock = DockStyle.Top,
                Text = current,
                UseSystemPasswordChar = true,
                Margin = new Padding(0, 6, 0, 0)
            };

            _status = new Label
            {
                Text = "",
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 4, 0, 4)
            };

            var btnClear = new Button { Text = "清除" };
            var btnCancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
            var btnOk = new Button { Text = "确定", DialogResult = DialogResult.OK };
            _btnTest = new Button { Text = "测试" };
            btnClear.Click += (s, e) => { _txtKey.Clear(); _txtKey.Focus(); };
            _btnTest.Click += async (s, e) => await TestKeyAsync();
            var buttons = UiStyle.ActionBar(btnOk, btnCancel, btnClear, _btnTest);
            AcceptButton = btnOk;
            CancelButton = btnCancel;

            root.Controls.Add(lbl, 0, 0);
            root.Controls.Add(_txtKey, 1, 0);
            root.Controls.Add(_status, 0, 1);
            root.SetColumnSpan(_status, 2);
            root.Controls.Add(buttons, 1, 2);

            Controls.Add(root);

            float s = UiMetrics.Scale;
            if (s != 1f) Scale(new SizeF(s, s));

            FormClosing += (s2, e) =>
            {
                if (DialogResult == DialogResult.OK)
                    ApiKey = _txtKey.Text.Trim();
            };
        }

        private async System.Threading.Tasks.Task TestKeyAsync()
        {
            var key = _txtKey.Text.Trim();
            if (key.Length == 0)
            {
                _status.ForeColor = Color.FromArgb(200, 40, 40);
                _status.Text = "请先填写 API Key";
                _txtKey.Focus();
                return;
            }

            _btnTest.Enabled = false;
            _status.ForeColor = SystemColors.GrayText;
            _status.Text = "正在测试…";
            try
            {
                await new MimoClient(key).TestAsync();
                _status.ForeColor = Color.FromArgb(0, 128, 64);
                _status.Text = "连接正常，API Key 可用";
            }
            catch (MimoException ex)
            {
                _status.ForeColor = Color.FromArgb(200, 40, 40);
                _status.Text = ex.Message;
            }
            catch (System.Exception ex)
            {
                _status.ForeColor = Color.FromArgb(200, 40, 40);
                _status.Text = "测试失败：" + ex.Message;
            }
            finally
            {
                _btnTest.Enabled = true;
            }
        }
    }
}
