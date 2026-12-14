using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MimoSpeaker.Services;

namespace MimoSpeaker
{
    /// <summary>生成历史：查看最近 50 条合成结果，可播放或定位文件。</summary>
    public class HistoryDialog : Form
    {
        private readonly MciPlayer _mci = new MciPlayer();
        private ListView _list;
        private Button _btnPlay, _btnStop, _btnOpen, _btnClose;

        public HistoryDialog()
        {
            BuildUi();
            LoadList();
        }

        private void BuildUi()
        {
            Text = "生成历史";
            Icon = AppIcons.App;
            Font = new Font("Microsoft YaHei UI", 9F);
            ClientSize = new Size(560, 420);
            MinimumSize = new Size(440, 300);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(UiStyle.DialogPadding)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.ButtonGap + 1));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.ButtonHeight));

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.FixedSingle
            };
            _list.Columns.Add("时间", 160);
            _list.Columns.Add("声音", 220);
            _list.Columns.Add("大小", 80);
            _list.DoubleClick += (s, e) => PlaySelected();

            _btnClose = new Button { Text = "关闭", DialogResult = DialogResult.Cancel };
            _btnOpen = new Button { Text = "打开位置" };
            _btnStop = new Button { Text = "停止", Enabled = false };
            _btnPlay = new Button { Text = "播放" };
            _btnPlay.Click += (s, e) => PlaySelected();
            _btnStop.Click += (s, e) => { _mci.Stop(); _btnStop.Enabled = false; _btnPlay.Enabled = true; };
            _btnOpen.Click += (s, e) => OpenSelected();
            var buttons = UiStyle.ActionBar(_btnClose, _btnOpen, _btnStop, _btnPlay);

            root.Controls.Add(_list, 0, 0);
            root.Controls.Add(buttons, 0, 2);
            Controls.Add(root);
            CancelButton = _btnClose;

            float s = UiMetrics.Scale;
            if (s != 1f)
            {
                Scale(new SizeF(s, s));
                foreach (ColumnHeader col in _list.Columns)
                    col.Width = (int)(col.Width * s);
            }

            FormClosing += (s, e) => _mci.Dispose();
        }

        private void LoadList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var f in OutputHistory.Recent(OutputHistory.MaxKeep))
            {
                var item = new ListViewItem(f.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")) { Tag = f.FullName };
                item.SubItems.Add(VoiceOf(f.Name));
                item.SubItems.Add(FormatSize(f.Length));
                _list.Items.Add(item);
            }
            _list.EndUpdate();

            if (_list.Items.Count > 0) _list.Items[0].Selected = true;
        }

        private string SelectedPath()
        {
            if (_list.SelectedItems.Count == 0) return null;
            return _list.SelectedItems[0].Tag as string;
        }

        private void PlaySelected()
        {
            var path = SelectedPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                _mci.Open(path);
                _mci.Play();
                _btnStop.Enabled = true;
                _btnPlay.Enabled = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法播放：" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenSelected()
        {
            var path = SelectedPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try { Process.Start("explorer.exe", "/select,\"" + path + "\""); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        }

        private static string VoiceOf(string fileName)
        {
            var name = Path.GetFileNameWithoutExtension(fileName);
            var parts = name.Split('_');
            return parts.Length >= 3 ? string.Join("_", parts.Skip(2)) : name;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }
    }
}
