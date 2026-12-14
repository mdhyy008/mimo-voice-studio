using System;
using System.Drawing;
using System.Windows.Forms;

namespace MimoSpeaker
{
    /// <summary>统一按钮与弹窗间距规范（96 DPI 设计单位，随 DPI 缩放）。</summary>
    internal static class UiStyle
    {
        public const int ButtonHeight = 30;
        public const int ButtonMinWidth = 84;
        public const int ButtonGap = 8;
        public const int DialogPadding = 12;

        public static void Button(Button b, Font font = null)
        {
            b.AutoSize = false;
            b.Height = ButtonHeight;
            var f = font ?? b.Font;
            int textW = TextRenderer.MeasureText(b.Text, f).Width;
            b.Width = Math.Max(ButtonMinWidth, textW + 24);
        }

        /// <summary>右下角操作栏：按钮统一尺寸、从右往左排（第一个参数最靠右）。</summary>
        public static FlowLayoutPanel ActionBar(params Button[] buttons)
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Padding(0)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                Button(buttons[i]);
                buttons[i].Margin = new Padding(i == buttons.Length - 1 ? 0 : ButtonGap, 0, 0, 0);
                bar.Controls.Add(buttons[i]);
            }
            return bar;
        }
    }
}
