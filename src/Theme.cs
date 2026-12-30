using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LiteTranslate
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(255, 255, 255);
        public static readonly Color Surface = Color.FromArgb(248, 250, 252);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Faint = Color.FromArgb(148, 163, 184);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentPressed = Color.FromArgb(30, 64, 175);
        public static readonly Color AccentSoft = Color.FromArgb(239, 246, 255);
        public static readonly Color Success = Color.FromArgb(5, 150, 105);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color Soft = Color.FromArgb(241, 245, 249);
        public static readonly Color SoftHover = Color.FromArgb(226, 232, 240);
        public static readonly Color SoftPressed = Color.FromArgb(203, 213, 225);
        public static readonly Color DisabledFill = Color.FromArgb(241, 245, 249);
        public static readonly Color DisabledText = Color.FromArgb(148, 163, 184);

        // Logical (96-DPI) pixels are multiplied by this factor. The manifest is
        // system-DPI aware, so the window starts crisp at 100%, 125%, 150% etc.
        public static float Scale = 1f;

        public static int S(float value)
        {
            return (int)Math.Round(value * Scale);
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }
}
