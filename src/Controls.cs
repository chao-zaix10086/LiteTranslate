using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LiteTranslate
{
    /// <summary>
    /// Multiline TextBox without a visible scrollbar whose mouse wheel still scrolls
    /// the view vertically. The native Edit control ignores WM_MOUSEWHEEL when it
    /// has no scrollbar, so we translate wheel notches into EM_LINESCROLL.
    /// </summary>
    internal sealed class WheelTextBox : TextBox
    {
        private int wheelRemainder;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEWHEEL)
            {
                int delta = unchecked((short)((long)m.WParam.ToInt64() >> 16));
                wheelRemainder += delta;
                int notches = wheelRemainder / 120;
                if (notches != 0)
                {
                    wheelRemainder -= notches * 120;
                    int linesPerNotch = SystemInformation.MouseWheelScrollLines;
                    if (linesPerNotch <= 0) linesPerNotch = 3;
                    // Wheel up (positive delta) scrolls toward the beginning of the text.
                    int lines = -notches * linesPerNotch;
                    Native.SendMessage(Handle, Native.EM_LINESCROLL, IntPtr.Zero, new IntPtr(lines));
                }
                return;
            }
            base.WndProc(ref m);
        }
    }

    internal sealed class RoundedPanel : Panel
    {
        public int Radius = 12;
        public Color FillColor = Theme.Surface;
        public Color BorderColor = Theme.Border;
        public float BorderWidth = 1f;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Painted in OnPaint so the rounded shape has no square flash.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, Theme.S(Radius)))
            using (SolidBrush fill = new SolidBrush(FillColor))
            {
                g.FillPath(fill, path);
                if (BorderWidth > 0f && BorderColor.A > 0)
                {
                    using (Pen pen = new Pen(BorderColor, BorderWidth))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }
        }
    }

    internal sealed class RoundedButton : Button
    {
        public Color FillColor = Theme.Bg;
        public Color HoverColor = Theme.Surface;
        public Color PressedColor = Theme.SoftHover;
        public Color TextColor = Theme.Text;
        public Color BorderColor = Color.Transparent;
        public float BorderWidth = 1f;
        public int Radius = 8;

        private bool hovered;
        private bool pressed;

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Theme.Bg;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular, GraphicsUnit.Point);
            TabStop = true;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Handled in OnPaint.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = (Parent != null && Parent.BackColor.A == 255) ? Parent.BackColor : Theme.Bg;
            g.Clear(parentBg);

            Color fill;
            Color text;
            if (!Enabled)
            {
                fill = Theme.DisabledFill;
                text = Theme.DisabledText;
            }
            else
            {
                fill = pressed ? PressedColor : (hovered ? HoverColor : FillColor);
                text = TextColor;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, Theme.S(Radius)))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (Enabled && BorderColor.A > 0)
                {
                    using (Pen pen = new Pen(BorderColor, BorderWidth))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(
                g, Text, Font, new Rectangle(0, 0, Width, Height), text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left) pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }
}
