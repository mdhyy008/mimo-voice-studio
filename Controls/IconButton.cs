using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MimoSpeaker.Controls
{
    public enum Glyph { Play, Pause, Stop, Listen }

    /// <summary>自绘图标按钮（圆角/圆形底 + 矢量图标），不使用文字或系统图标。</summary>
    public class IconButton : Control
    {
        private bool _hover, _down;
        private Glyph _glyph = Glyph.Play;
        private bool _circled;
        private Color _accent = Color.FromArgb(58, 123, 213);
        private Color _iconColor = Color.FromArgb(72, 72, 72);

        public IconButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(36, 36);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            TabStop = false;
        }

        public Glyph Glyph { get { return _glyph; } set { _glyph = value; Invalidate(); } }
        public bool Circled { get { return _circled; } set { _circled = value; Invalidate(); } }
        public Color Accent { get { return _accent; } set { _accent = value; Invalidate(); } }
        public Color IconColor { get { return _iconColor; } set { _iconColor = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            int w = Width, h = Height;
            int d = Math.Min(w, h) - 4;
            var circle = new Rectangle((w - d) / 2, (h - d) / 2, d, d);

            Color icon = Enabled ? _iconColor : Color.FromArgb(192, 192, 192);

            if (_circled)
            {
                Color bg = Enabled ? _accent : Color.FromArgb(212, 212, 212);
                if (_down && Enabled) bg = Darken(bg, 0.84f);
                else if (_hover && Enabled) bg = Lighten(bg, 0.10f);
                using (var b = new SolidBrush(bg)) g.FillEllipse(b, circle);
                icon = Enabled ? Color.White : Color.FromArgb(244, 244, 244);
            }
            else if (_hover && Enabled)
            {
                using (var b = new SolidBrush(Color.FromArgb(_down ? 40 : 20, 0, 0, 0)))
                    g.FillEllipse(b, circle);
            }

            DrawGlyph(g, icon, w / 2f, h / 2f, d / 28f);
        }

        private void DrawGlyph(Graphics g, Color color, float cx, float cy, float k)
        {
            using (var b = new SolidBrush(color))
            {
                switch (_glyph)
                {
                    case Glyph.Play:
                        g.FillPolygon(b, new[]
                        {
                            new PointF(cx - 5 * k, cy - 8 * k),
                            new PointF(cx - 5 * k, cy + 8 * k),
                            new PointF(cx + 8 * k, cy)
                        });
                        break;
                    case Glyph.Pause:
                        g.FillRectangle(b, cx - 6 * k, cy - 8 * k, 4 * k, 16 * k);
                        g.FillRectangle(b, cx + 2 * k, cy - 8 * k, 4 * k, 16 * k);
                        break;
                    case Glyph.Stop:
                        using (var path = RoundSquare(cx - 6 * k, cy - 6 * k, 12 * k, 12 * k, 2 * k))
                            g.FillPath(b, path);
                        break;
                    case Glyph.Listen:
                        g.FillRectangle(b, cx - 7 * k, cy - 4 * k, 3 * k, 8 * k);
                        g.FillRectangle(b, cx - 2 * k, cy - 9 * k, 3 * k, 18 * k);
                        g.FillRectangle(b, cx + 3 * k, cy - 6 * k, 3 * k, 12 * k);
                        break;
                }
            }
        }

        private static GraphicsPath RoundSquare(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            p.AddArc(x, y, r * 2, r * 2, 180, 90);
            p.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            p.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            p.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static Color Lighten(Color c, float f)
        {
            return Color.FromArgb(c.A,
                Math.Min(255, (int)(c.R + (255 - c.R) * f)),
                Math.Min(255, (int)(c.G + (255 - c.G) * f)),
                Math.Min(255, (int)(c.B + (255 - c.B) * f)));
        }

        private static Color Darken(Color c, float f)
        {
            return Color.FromArgb(c.A, (int)(c.R * f), (int)(c.G * f), (int)(c.B * f));
        }
    }
}
