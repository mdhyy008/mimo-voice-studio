using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MimoSpeaker.Controls
{
    /// <summary>细长圆角进度条，用于文本长度占用；超过 1 显示红色。</summary>
    public class UsageBar : Control
    {
        private float _value;

        public float Value
        {
            get { return _value; }
            set
            {
                if (Math.Abs(_value - value) > 0.0001f)
                {
                    _value = value;
                    Invalidate();
                }
            }
        }

        public UsageBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Height = 8;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = g.DpiX / 96f;
            int h = Math.Max(4, (int)Math.Round(6 * s));
            int y = (Height - h) / 2;

            using (var track = new SolidBrush(Color.FromArgb(228, 230, 234)))
                g.FillPath(track, Pill(0, y, Width - 1, h));

            float frac = Math.Max(0f, Math.Min(1f, _value));
            if (frac > 0f)
            {
                int w = Math.Max(h, (int)Math.Round((Width - 1) * frac));
                var color = _value > 1.0001f ? Color.FromArgb(214, 66, 60) : Color.FromArgb(0, 120, 215);
                using (var fill = new SolidBrush(color))
                    g.FillPath(fill, Pill(0, y, w, h));
            }
        }

        private static GraphicsPath Pill(int x, int y, int w, int h)
        {
            float d = Math.Min(h, w);
            var p = new GraphicsPath();
            p.AddArc(x, y, d, h, 90, 180);
            p.AddArc(x + w - d, y, d, h, 270, 180);
            p.CloseFigure();
            return p;
        }
    }
}
