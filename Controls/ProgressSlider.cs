using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MimoSpeaker.Controls
{
    /// <summary>自绘进度条：圆角轨道 + 已播放填充 + 圆形滑块，支持点击/拖动定位。</summary>
    public class ProgressSlider : Control
    {
        private const int KnobDesign = 26;
        private const int TrackDesign = 16;

        private int _min, _max = 1000, _val;
        private bool _drag;
        private float _scale = 1f;
        private Color _accent = Color.FromArgb(58, 123, 213);

        public ProgressSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 44;
            Cursor = Cursors.Hand;
        }

        public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }

        public int Maximum
        {
            get { return _max; }
            set { _max = Math.Max(value, _min + 1); Invalidate(); }
        }

        public int Value
        {
            get { return _val; }
            set
            {
                _val = Math.Max(_min, Math.Min(_max, value));
                Invalidate();
            }
        }

        public Color Accent { get { return _accent; } set { _accent = value; Invalidate(); } }

        /// <summary>当前是否正在拖动（用于让定时器暂停刷新）。</summary>
        public bool IsDragging { get { return _drag; } }

        /// <summary>拖动过程中实时回报（用于更新文字时间）。</summary>
        public event EventHandler<int> SeekPreview;

        /// <summary>松手时回报，执行真正的定位。</summary>
        public event EventHandler<int> SeekCommitted;

        private int KnobPx => Math.Max(10, (int)Math.Round(KnobDesign * _scale));

        private int TrackPx => Math.Max(6, (int)Math.Round(TrackDesign * _scale));

        private Rectangle TrackRect()
        {
            int knob = KnobPx;
            int th = TrackPx;
            int pad = knob / 2 + (int)Math.Round(2 * _scale);
            return new Rectangle(pad, (Height - th) / 2, Math.Max(1, Width - pad * 2), th);
        }

        private int ValueFromX(int x)
        {
            var tr = TrackRect();
            float ratio = (x - tr.Left) / (float)Math.Max(1, tr.Width);
            ratio = Math.Max(0f, Math.Min(1f, ratio));
            return _min + (int)(ratio * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            _scale = g.DpiX / 96f;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int th = TrackPx;
            int knobSize = KnobPx;
            var tr = TrackRect();

            Color trackColor = Enabled ? Color.FromArgb(216, 219, 224) : Color.FromArgb(226, 228, 232);
            using (var path = Rounded(tr, th))
            using (var b = new SolidBrush(trackColor))
                g.FillPath(b, path);

            float ratio = (_max - _min) <= 0 ? 0 : (_val - _min) / (float)(_max - _min);
            int knobX = tr.Left + (int)(tr.Width * ratio);

            var filled = new Rectangle(tr.Left, tr.Top, Math.Max(0, knobX - tr.Left), tr.Height);
            if (filled.Width > 0)
            {
                using (var path = Rounded(filled, th))
                using (var b = new SolidBrush(Enabled ? _accent : Color.FromArgb(200, 200, 200)))
                    g.FillPath(b, path);
            }

            var knob = new Rectangle(knobX - knobSize / 2, Height / 2 - knobSize / 2, knobSize, knobSize);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, knob);
            using (var p = new Pen(Enabled ? _accent : Color.FromArgb(200, 200, 200), Math.Max(1.5f, 2f * _scale)))
                g.DrawEllipse(p, knob);
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0) { path.AddRectangle(r); return path; }
            int d = Math.Min(radius, Math.Min(r.Width, r.Height));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _drag = true;
                SetFromMouse(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag && Enabled) SetFromMouse(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_drag)
            {
                _drag = false;
                if (Enabled) SeekCommitted?.Invoke(this, _val);
            }
            base.OnMouseUp(e);
        }

        private void SetFromMouse(int x)
        {
            int v = ValueFromX(x);
            if (v == _val) { Invalidate(); return; }
            _val = v;
            Invalidate();
            SeekPreview?.Invoke(this, v);
        }
    }
}
