using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MizanurTechInstaller
{
    // রং বদলাতে চাইলে শুধু এই জায়গায়
    internal static class Theme
    {
        public static readonly Color Purple = Color.FromArgb(58, 16, 110);    // গাঢ় বেগুনি
        public static readonly Color Blue = Color.FromArgb(12, 40, 92);       // গাঢ় নীল
        public static readonly Color Dark = Color.FromArgb(24, 14, 50);
        public static readonly Color Accent = Color.FromArgb(124, 58, 237);
        public static readonly Color Accent2 = Color.FromArgb(37, 99, 235);
        public static readonly Color Green = Color.FromArgb(22, 135, 80);
        public static readonly Color Card = Color.FromArgb(250, 249, 255);
        public static readonly Color Disabled = Color.FromArgb(217, 214, 230);
        public static readonly Color SoftText = Color.FromArgb(222, 214, 250);

        public static void Gradient(Graphics g, Rectangle area, Color from, Color to, float angle)
        {
            if (area.Width <= 0 || area.Height <= 0) return;
            using (var brush = new LinearGradientBrush(area, from, to, angle)) g.FillRectangle(brush, area);
        }

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // কার্ডগুলোর পেছনের গ্র্যাডিয়েন্ট
    internal class GradientFlowPanel : FlowLayoutPanel
    {
        public GradientFlowPanel() { DoubleBuffered = true; ResizeRedraw = true; }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x02000000;   // WS_EX_COMPOSITED: স্ক্রল করলে কাঁপবে না
                return p;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Theme.Gradient(e.Graphics, ClientRectangle, Theme.Purple, Theme.Blue, 45F);
        }

        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(true); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(true); }
    }

    // গোল কোণার আলাদা কার্ড, ওপরে রঙিন দাগ
    internal class CardPanel : Panel
    {
        public CardPanel() { DoubleBuffered = true; BackColor = Theme.Card; }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            using (var path = Theme.Rounded(new Rectangle(0, 0, Width, Height), 14)) Region = new Region(path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Theme.Gradient(e.Graphics, new Rectangle(0, 0, Width, 6), Theme.Accent, Theme.Accent2, 0F);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 14))
            using (var pen = new Pen(Color.FromArgb(180, 160, 235), 2F))
                e.Graphics.DrawPath(pen, path);
        }
    }

    // পুরো চওড়া ব্যানার। ছবি থাকলে পুরো জায়গা ভরে, না থাকলে গ্র্যাডিয়েন্ট ও নাম
    internal class BannerPanel : Panel
    {
        private Image _cover;
        private string _title = "", _subtitle = "";

        public BannerPanel() { DoubleBuffered = true; ResizeRedraw = true; }

        public void Show(string title, string subtitle)
        {
            _title = title ?? "";
            _subtitle = subtitle ?? "";
            SetCover(null);
        }

        public void SetCover(Image image)
        {
            var old = _cover;
            _cover = image;
            if (old != null) old.Dispose();
            Invalidate(true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (_cover != null)
            {
                float scale = Math.Max((float)Width / _cover.Width, (float)Height / _cover.Height);
                float w = _cover.Width * scale, h = _cover.Height * scale;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_cover, (Width - w) / 2, (Height - h) / 2, w, h);
                return;
            }

            Theme.Gradient(g, ClientRectangle, Theme.Accent, Theme.Blue, 20F);
            using (var big = new Font(Font.FontFamily, 26F, FontStyle.Bold))
            using (var small = new Font(Font.FontFamily, 12F))
            using (var soft = new SolidBrush(Theme.SoftText))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(_title, big, Brushes.White, new RectangleF(0, Height / 2 - 62, Width, 66), center);
                g.DrawString(_subtitle, small, soft, new RectangleF(0, Height / 2 + 4, Width, 30), center);
            }
        }
    }
}
