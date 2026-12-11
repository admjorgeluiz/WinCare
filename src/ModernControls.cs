using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OtimizadorWindows
{
    public static class UiDraw
    {
        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static void ApplyDarkScrollbars(Control ctrl)
        {
            try
            {
                if (ctrl != null && ctrl.IsHandleCreated)
                    SetWindowTheme(ctrl.Handle, "DarkMode_Explorer", null);
                else if (ctrl != null)
                    ctrl.HandleCreated += delegate { try { SetWindowTheme(ctrl.Handle, "DarkMode_Explorer", null); } catch { } };
            }
            catch { }
        }

        public static Icon CreateAppIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedRect(new RectangleF(1, 1, 29, 29), 8))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(56, 189, 248), Color.FromArgb(14, 165, 233), 45f))
                {
                    g.FillPath(brush, path);
                }
                // Raio estilizado branco no centro
                PointF[] bolt = new PointF[]
                {
                    new PointF(18, 6),
                    new PointF(10, 17),
                    new PointF(15, 17),
                    new PointF(13, 26),
                    new PointF(22, 14),
                    new PointF(17, 14)
                };
                using (var b = new SolidBrush(Color.White))
                {
                    g.FillPolygon(b, bolt);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            if (radius <= 0f)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public Color AccentTopColor { get; set; }

        public RoundedPanel()
        {
            CornerRadius = 12;
            FillColor = Color.FromArgb(26, 30, 44);
            BorderColor = Color.FromArgb(44, 50, 72);
            AccentTopColor = Color.Transparent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, CornerRadius))
            using (SolidBrush brush = new SolidBrush(FillColor))
            using (Pen pen = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(brush, path);
                if (AccentTopColor != Color.Transparent)
                {
                    e.Graphics.SetClip(path);
                    using (SolidBrush ab = new SolidBrush(AccentTopColor))
                        e.Graphics.FillRectangle(ab, 0, 0, Width, 3);
                    e.Graphics.ResetClip();
                }
                e.Graphics.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }
    }

    public class ModernTextBox : Control
    {
        private readonly TextBox inner;
        private bool isFocused;

        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public Color FocusBorderColor { get; set; }
        public int CornerRadius { get; set; }

        public override string Text
        {
            get { return inner.Text; }
            set { inner.Text = value; }
        }

        public ModernTextBox()
        {
            CornerRadius = 8;
            FillColor = Color.FromArgb(20, 23, 35);
            BorderColor = Color.FromArgb(50, 58, 82);
            FocusBorderColor = Color.FromArgb(56, 189, 248);
            Size = new Size(180, 32);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;

            inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = FillColor,
                ForeColor = Color.FromArgb(242, 245, 252),
                Font = new Font("Segoe UI", 9.3f),
                Location = new Point(10, 7),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            inner.GotFocus += delegate { isFocused = true; Invalidate(); };
            inner.LostFocus += delegate { isFocused = false; Invalidate(); };
            Controls.Add(inner);
            Cursor = Cursors.IBeam;
            Click += delegate { inner.Focus(); };
            MouseDown += delegate { inner.Focus(); };
            GotFocus += delegate { inner.Focus(); };
            Resize += delegate { inner.Width = Math.Max(20, Width - 20); inner.Top = (Height - inner.Height) / 2; };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, CornerRadius))
            using (SolidBrush brush = new SolidBrush(FillColor))
            using (Pen pen = new Pen(isFocused ? FocusBorderColor : BorderColor, isFocused ? 1.4f : 1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    public class ModernBadge : Control
    {
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }

        public ModernBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            FillColor = Color.FromArgb(20, 48, 38);
            BorderColor = Color.FromArgb(34, 197, 94);
            ForeColor = Color.FromArgb(74, 222, 128);
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Size = new Size(160, 26);
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float r = Height / 2f - 1f;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, r))
            using (SolidBrush b = new SolidBrush(FillColor))
            using (Pen p = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(p, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class ModernButton : Control
    {
        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressColor { get; set; }
        public string Glyph { get; set; }

        private bool isHover;
        private bool isPress;

        public ModernButton()
        {
            CornerRadius = 9;
            Glyph = "";
            FillColor = Color.FromArgb(56, 189, 248);
            HoverColor = Color.FromArgb(90, 205, 252);
            PressColor = Color.FromArgb(14, 165, 233);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9.3f, FontStyle.Bold);
            Size = new Size(160, 38);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) isHover = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { isHover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { isHover = false; isPress = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { isPress = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { isPress = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = !Enabled ? Color.FromArgb(48, 54, 72) : (isPress ? PressColor : (isHover ? HoverColor : FillColor));
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, CornerRadius))
            using (SolidBrush brush = new SolidBrush(c))
            {
                e.Graphics.FillPath(brush, path);
            }

            Color fg = Enabled ? ForeColor : Color.FromArgb(140, 148, 170);
            if (!string.IsNullOrEmpty(Glyph))
            {
                Size textSize = TextRenderer.MeasureText(Text, Font);
                int iconW = 18;
                int gap = 6;
                int totalW = iconW + gap + textSize.Width;
                int startX = Math.Max(8, (Width - totalW) / 2);

                using (var gf = new Font("Segoe MDL2 Assets", 10f))
                {
                    TextRenderer.DrawText(e.Graphics, Glyph, gf, new Rectangle(startX, 0, iconW, Height), fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(startX + iconW + gap, 0, Width - (startX + iconW + gap) - 6, Height), fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class ModernNavButton : Control
    {
        public bool Active { get; set; }
        public string Glyph { get; set; }
        public Color ActiveBg { get; set; }
        public Color HoverBg { get; set; }
        public Color AccentColor { get; set; }
        public Color MutedFore { get; set; }

        private bool isHover;

        public ModernNavButton()
        {
            Glyph = "";
            ActiveBg = Color.FromArgb(34, 40, 58);
            HoverBg = Color.FromArgb(29, 34, 49);
            AccentColor = Color.FromArgb(56, 189, 248);
            MutedFore = Color.FromArgb(148, 158, 182);
            ForeColor = Color.FromArgb(242, 245, 252);
            Font = new Font("Segoe UI", 9.6f, FontStyle.Regular);
            Size = new Size(204, 44);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) isHover = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { isHover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { isHover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (Active || isHover)
            {
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath path = UiDraw.RoundedRect(rect, 9))
                using (SolidBrush b = new SolidBrush(Active ? ActiveBg : HoverBg))
                {
                    e.Graphics.FillPath(b, path);
                }
            }

            if (Active)
            {
                RectangleF pill = new RectangleF(4f, 11f, 3.5f, Height - 22f);
                using (GraphicsPath p = UiDraw.RoundedRect(pill, 2f))
                using (SolidBrush b = new SolidBrush(AccentColor))
                {
                    e.Graphics.FillPath(b, p);
                }
            }

            int textX = 16;
            if (!string.IsNullOrEmpty(Glyph))
            {
                using (var gf = new Font("Segoe MDL2 Assets", 11f))
                {
                    TextRenderer.DrawText(
                        e.Graphics, Glyph, gf, new Rectangle(14, 0, 26, Height),
                        Active ? AccentColor : MutedFore,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                textX = 44;
            }

            using (Font f = new Font(Font.FontFamily, Font.Size, Active ? FontStyle.Bold : FontStyle.Regular))
            {
                Rectangle textRect = new Rectangle(textX, 0, Width - textX - 8, Height);
                TextRenderer.DrawText(
                    e.Graphics, Text, f, textRect,
                    Active ? ForeColor : MutedFore,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class ModernToggleRow : Control
    {
        public bool Checked { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public Color AccentColor { get; set; }

        private bool isHover;

        public ModernToggleRow()
        {
            Checked = true;
            Title = "";
            Subtitle = "";
            AccentColor = Color.FromArgb(56, 189, 248);
            Height = 40;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) isHover = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { isHover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { isHover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            Invalidate();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            if (isHover)
            {
                using (var p = UiDraw.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), 8))
                using (var b = new SolidBrush(Color.FromArgb(34, 40, 58)))
                {
                    e.Graphics.FillPath(b, p);
                }
            }

            // Toggle pill a esquerda
            int tw = 38, th = 20;
            int tx = 10, ty = (Height - th) / 2;
            RectangleF track = new RectangleF(tx, ty, tw, th);
            using (var tp = UiDraw.RoundedRect(track, th / 2f))
            using (var tb = new SolidBrush(Checked ? AccentColor : Color.FromArgb(58, 65, 86)))
            {
                e.Graphics.FillPath(tb, tp);
            }

            float knobSize = 14f;
            float kx = Checked ? (tx + tw - knobSize - 3f) : (tx + 3f);
            float ky = ty + 3f;
            using (var kb = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(kb, kx, ky, knobSize, knobSize);
            }

            // Titulo e subtitulo
            int textX = tx + tw + 14;
            using (var tf = new Font("Segoe UI", 9.3f, FontStyle.Bold))
            using (var sf = new Font("Segoe UI", 8.2f, FontStyle.Regular))
            {
                TextRenderer.DrawText(
                    e.Graphics, Title, tf, new Rectangle(textX, 3, Width - textX - 8, 19),
                    Color.FromArgb(240, 243, 250),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                TextRenderer.DrawText(
                    e.Graphics, Subtitle, sf, new Rectangle(textX, 20, Width - textX - 8, 17),
                    Color.FromArgb(145, 155, 180),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class ModernProgressBar : Control
    {
        private int val;
        private int max = 100;

        public int Maximum
        {
            get { return max; }
            set { max = value < 1 ? 1 : value; Invalidate(); }
        }

        public int Value
        {
            get { return val; }
            set { val = value < 0 ? 0 : (value > max ? max : value); Invalidate(); }
        }

        public ModernProgressBar()
        {
            Size = new Size(300, 12);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float r = Height / 2f - 1f;
            RectangleF bgRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath bgPath = UiDraw.RoundedRect(bgRect, r))
            using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(32, 37, 54)))
            {
                e.Graphics.FillPath(bgBrush, bgPath);
            }

            if (val > 0 && max > 0)
            {
                float w = (float)val / max * (Width - 2f);
                if (w < Height) w = Height;
                RectangleF fillRect = new RectangleF(0.5f, 0.5f, w, Height - 1.5f);
                using (GraphicsPath fillPath = UiDraw.RoundedRect(fillRect, r))
                using (LinearGradientBrush grad = new LinearGradientBrush(fillRect, Color.FromArgb(56, 189, 248), Color.FromArgb(34, 197, 94), 0f))
                {
                    e.Graphics.FillPath(grad, fillPath);
                }
            }
        }
    }
}
