using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LiteTranslate
{
    internal sealed class MainForm : Form, IMessageFilter
    {
        private const int HotkeyId = 0x4C54;

        private readonly AppConfig config;
        private readonly Icon appIcon;

        private NotifyIcon tray;
        private ContextMenuStrip trayMenu;
        private DateTime lastTrayClickUtc = DateTime.MinValue;
        private ToolStripMenuItem engineMenu;
        private ToolStripMenuItem[] engineItems;
        private ToolTip tip;

        private PictureBox logoBox;
        private Label titleLabel;
        private Label subLabel;
        private RoundedButton btnPin;
        private RoundedButton btnHide;
        private RoundedButton btnClose;
        private RoundedButton btnAuto;
        private RoundedButton btnEnZh;
        private RoundedButton btnZhEn;
        private RoundedButton btnClear;
        private RoundedButton btnCopy;
        private RoundedButton btnTranslate;
        private RoundedPanel inputPanel;
        private RoundedPanel outputPanel;
        private TextBox inputBox;
        private TextBox outputBox;
        private Label inputHint;
        private Label outputHint;
        private Label statusLabel;
        private Label footerLabel;

        private bool busy;
        private bool exiting;
        private IntPtr lastForeground = IntPtr.Zero;
        private bool hotkeyRegistered;
        private string hotkeyText;
        private bool roundedByDwm;

        public MainForm(AppConfig cfg)
        {
            config = cfg;
            appIcon = LoadAppIcon();

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            Text = "轻译 LiteTranslate";
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            if (appIcon != null) Icon = appIcon;

            InitializeControls();
            Application.AddMessageFilter(this);
            MinimumSize = new Size(Theme.S(440), Theme.S(380));
            ApplyInitialBounds();
            TopMost = config.TopMost;
            ApplyDirectionStyles();
            ApplyPinStyle();
            InitializeTray();
            LayoutControls();
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (stream != null) return new Icon(stream);
                }
            }
            catch
            {
            }
            return SystemIcons.Application;
        }

        private void InitializeControls()
        {
            Font titleFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
            Font subFont = new Font("Microsoft YaHei UI", 8f, FontStyle.Regular, GraphicsUnit.Point);
            Font bodyFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            Font statusFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            Font footerFont = new Font("Microsoft YaHei UI", 8f, FontStyle.Regular, GraphicsUnit.Point);

            logoBox = new PictureBox();
            logoBox.BackColor = Theme.Bg;
            logoBox.SizeMode = PictureBoxSizeMode.Zoom;
            try { logoBox.Image = appIcon.ToBitmap(); } catch { }
            logoBox.MouseDown += HeaderMouseDown;

            titleLabel = MakeAutoLabel("轻译", titleFont, Theme.Text);
            titleLabel.MouseDown += HeaderMouseDown;

            subLabel = MakeAutoLabel("EN ↔ 中文", subFont, Theme.Faint);
            subLabel.MouseDown += HeaderMouseDown;

            btnPin = new RoundedButton();
            btnPin.Text = "置顶";
            btnPin.Radius = 8;
            btnPin.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular, GraphicsUnit.Point);
            btnPin.Click += delegate { TogglePin(); };

            btnHide = new RoundedButton();
            btnHide.Text = "−";
            btnHide.Radius = 8;
            btnHide.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Point);
            btnHide.Click += delegate { HideWindow(); };
            StyleIconButton(btnHide);

            btnClose = new RoundedButton();
            btnClose.Text = "×";
            btnClose.Radius = 8;
            btnClose.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Point);
            btnClose.Click += delegate { HideWindow(); };
            StyleIconButton(btnClose);

            btnAuto = MakeSegmentButton("自动", DirectionMode.Auto);
            btnEnZh = MakeSegmentButton("英 → 中", DirectionMode.EnToZh);
            btnZhEn = MakeSegmentButton("中 → 英", DirectionMode.ZhToEn);

            btnClear = new RoundedButton();
            btnClear.Text = "清空";
            btnClear.Radius = 8;
            btnClear.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            btnClear.FillColor = Theme.Bg;
            btnClear.HoverColor = Theme.Surface;
            btnClear.PressedColor = Theme.SoftHover;
            btnClear.TextColor = Theme.Muted;
            btnClear.Click += delegate { ClearAll(); };

            inputPanel = new RoundedPanel();
            inputPanel.Radius = 12;
            inputPanel.FillColor = Theme.Surface;
            inputPanel.BorderColor = Theme.Border;

            inputBox = new WheelTextBox();
            inputBox.Multiline = true;
            inputBox.BorderStyle = BorderStyle.None;
            inputBox.ScrollBars = ScrollBars.None;
            inputBox.AcceptsReturn = true;
            inputBox.AcceptsTab = false;
            inputBox.WordWrap = true;
            inputBox.MaxLength = 20000;
            inputBox.Font = bodyFont;
            inputBox.ForeColor = Theme.Text;
            inputBox.BackColor = Theme.Surface;
            inputBox.HideSelection = false;
            inputBox.TextChanged += delegate
            {
                inputHint.Visible = inputBox.TextLength == 0 && !inputBox.Focused;
            };
            inputBox.GotFocus += delegate
            {
                // Never cover the native caret with the placeholder overlay.
                inputHint.Visible = false;
                inputPanel.BorderColor = Color.FromArgb(147, 197, 253);
                inputPanel.Invalidate();
            };
            inputBox.LostFocus += delegate
            {
                inputHint.Visible = inputBox.TextLength == 0;
                inputPanel.BorderColor = Theme.Border;
                inputPanel.Invalidate();
            };
            inputPanel.Controls.Add(inputBox);

            inputHint = new Label();
            inputHint.Text = "粘贴或输入要翻译的文字…";
            inputHint.Font = bodyFont;
            inputHint.ForeColor = Theme.Faint;
            inputHint.BackColor = Theme.Surface;
            inputHint.AutoSize = false;
            inputHint.UseMnemonic = false;
            inputHint.Cursor = Cursors.IBeam;
            inputHint.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) inputBox.Focus();
            };
            inputPanel.Controls.Add(inputHint);
            inputHint.BringToFront();

            outputPanel = new RoundedPanel();
            outputPanel.Radius = 12;
            outputPanel.FillColor = Theme.Surface;
            outputPanel.BorderColor = Color.FromArgb(219, 234, 254);

            outputBox = new TextBox();
            outputBox.Multiline = true;
            outputBox.ReadOnly = true;
            outputBox.BorderStyle = BorderStyle.None;
            outputBox.ScrollBars = ScrollBars.Vertical;
            outputBox.WordWrap = true;
            outputBox.Font = bodyFont;
            outputBox.ForeColor = Theme.Text;
            outputBox.BackColor = Theme.Surface;
            outputBox.HideSelection = false;
            outputBox.TabStop = true;
            outputBox.TextChanged += delegate
            {
                outputHint.Visible = outputBox.TextLength == 0;
                btnCopy.Enabled = outputBox.TextLength > 0 && !busy;
            };
            outputPanel.Controls.Add(outputBox);

            outputHint = new Label();
            outputHint.Text = "译文会显示在这里";
            outputHint.Font = bodyFont;
            outputHint.ForeColor = Theme.Faint;
            outputHint.BackColor = Theme.Surface;
            outputHint.AutoSize = false;
            outputHint.UseMnemonic = false;
            outputHint.Cursor = Cursors.Default;
            outputPanel.Controls.Add(outputHint);
            outputHint.BringToFront();

            statusLabel = new Label();
            statusLabel.Text = "就绪";
            statusLabel.Font = statusFont;
            statusLabel.ForeColor = Theme.Muted;
            statusLabel.BackColor = Theme.Bg;
            statusLabel.AutoSize = false;
            statusLabel.AutoEllipsis = true;
            statusLabel.UseMnemonic = false;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;

            btnCopy = new RoundedButton();
            btnCopy.Text = "复制";
            btnCopy.Radius = 9;
            btnCopy.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            btnCopy.FillColor = Theme.Bg;
            btnCopy.HoverColor = Theme.Surface;
            btnCopy.PressedColor = Theme.Soft;
            btnCopy.TextColor = Color.FromArgb(51, 65, 85);
            btnCopy.BorderColor = Color.FromArgb(203, 213, 225);
            btnCopy.Enabled = false;
            btnCopy.Click += delegate { CopyResult(); };

            btnTranslate = new RoundedButton();
            btnTranslate.Text = "翻译";
            btnTranslate.Radius = 10;
            btnTranslate.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
            btnTranslate.FillColor = Theme.Accent;
            btnTranslate.HoverColor = Theme.AccentHover;
            btnTranslate.PressedColor = Theme.AccentPressed;
            btnTranslate.TextColor = Color.White;
            btnTranslate.Click += delegate { BeginTranslate(); };

            footerLabel = new Label();
            footerLabel.Font = footerFont;
            footerLabel.ForeColor = Theme.Faint;
            footerLabel.BackColor = Theme.Bg;
            footerLabel.AutoSize = false;
            footerLabel.TextAlign = ContentAlignment.MiddleCenter;
            footerLabel.UseMnemonic = false;
            UpdateFooter();

            tip = new ToolTip();
            tip.AutoPopDelay = 5000;
            tip.InitialDelay = 350;
            tip.ReshowDelay = 100;
            tip.ShowAlways = true;
            tip.SetToolTip(btnPin, "切换窗口置顶");
            tip.SetToolTip(btnHide, "隐藏到托盘（Esc）");
            tip.SetToolTip(btnClose, "隐藏到托盘；退出请用托盘菜单");
            tip.SetToolTip(btnClear, "清空输入和译文");
            tip.SetToolTip(btnCopy, "复制译文到剪贴板");
            tip.SetToolTip(btnTranslate, "翻译（Ctrl+Enter）");
            tip.SetToolTip(btnAuto, "自动识别英文 / 中文并互译");
            tip.SetToolTip(btnEnZh, "英文翻译成中文");
            tip.SetToolTip(btnZhEn, "中文翻译成英文");

            Controls.Add(logoBox);
            Controls.Add(titleLabel);
            Controls.Add(subLabel);
            Controls.Add(btnPin);
            Controls.Add(btnHide);
            Controls.Add(btnClose);
            Controls.Add(btnAuto);
            Controls.Add(btnEnZh);
            Controls.Add(btnZhEn);
            Controls.Add(btnClear);
            Controls.Add(inputPanel);
            Controls.Add(outputPanel);
            Controls.Add(statusLabel);
            Controls.Add(btnCopy);
            Controls.Add(btnTranslate);
            Controls.Add(footerLabel);

            MouseDown += HeaderMouseDown;
        }

        private static Label MakeAutoLabel(string text, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Theme.Bg;
            label.AutoSize = true;
            label.UseMnemonic = false;
            return label;
        }

        private RoundedButton MakeSegmentButton(string text, DirectionMode mode)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Radius = 9;
            button.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular, GraphicsUnit.Point);
            button.Click += delegate { SetDirection(mode); };
            return button;
        }

        private void LayoutControls()
        {
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            int pad = Theme.S(16);

            int headerY = Theme.S(8);
            int headerH = Theme.S(30);
            int gap = Theme.S(2);
            int closeW = Theme.S(30);
            int hideW = Theme.S(30);
            int pinW = Theme.S(50);
            int x = W - pad;
            btnClose.SetBounds(x - closeW, headerY, closeW, headerH);
            x -= closeW + gap;
            btnHide.SetBounds(x - hideW, headerY, hideW, headerH);
            x -= hideW + gap;
            btnPin.SetBounds(x - pinW, headerY, pinW, headerH);

            logoBox.SetBounds(pad, Theme.S(14), Theme.S(18), Theme.S(18));
            titleLabel.Location = new Point(pad + Theme.S(24), Theme.S(12));
            subLabel.Location = new Point(titleLabel.Right + Theme.S(8), Theme.S(15));

            int dirY = Theme.S(44);
            int dirH = Theme.S(28);
            int dirX = pad;
            int wAuto = Theme.S(72);
            int wDir = Theme.S(96);
            int dirGap = Theme.S(6);
            btnAuto.SetBounds(dirX, dirY, wAuto, dirH);
            dirX += wAuto + dirGap;
            btnEnZh.SetBounds(dirX, dirY, wDir, dirH);
            dirX += wDir + dirGap;
            btnZhEn.SetBounds(dirX, dirY, wDir, dirH);

            int clearW = Theme.S(52);
            btnClear.SetBounds(W - pad - clearW, dirY, clearW, dirH);

            int inputY = Theme.S(80);
            int actionH = Theme.S(34);
            int vgap = Theme.S(8);
            int footerArea = Theme.S(36);
            // Extra vertical room is shared by the input and output panels, so
            // enlarging the window lets long source text and its translation
            // both stay visible without scrolling as much.
            int flexible = H - inputY - actionH - footerArea - vgap * 2;
            if (flexible < Theme.S(200)) flexible = Theme.S(200);
            int inputMin = Theme.S(88);
            int outputMin = Theme.S(110);
            int inputH = (int)Math.Round(flexible * 0.42);
            if (inputH < inputMin) inputH = inputMin;
            if (inputH > flexible - outputMin) inputH = Math.Max(inputMin, flexible - outputMin);

            inputPanel.SetBounds(pad, inputY, W - pad * 2, inputH);
            int innerPadX = Theme.S(12);
            int innerPadY = Theme.S(9);
            Rectangle inputRect = new Rectangle(innerPadX, innerPadY, inputPanel.Width - innerPadX * 2, inputPanel.Height - innerPadY * 2);
            inputBox.Bounds = inputRect;
            inputHint.Bounds = inputRect;

            int actionY = inputY + inputH + vgap;
            int translateW = Theme.S(96);
            int copyW = Theme.S(64);
            int actionGap = Theme.S(8);
            btnTranslate.SetBounds(W - pad - translateW, actionY, translateW, actionH);
            btnCopy.SetBounds(btnTranslate.Left - actionGap - copyW, actionY, copyW, actionH);
            statusLabel.SetBounds(pad, actionY, Math.Max(Theme.S(40), btnCopy.Left - pad - actionGap), actionH);

            int footerH = Theme.S(18);
            footerLabel.SetBounds(pad, H - Theme.S(24), W - pad * 2 - Theme.S(18), footerH);

            int outputY = actionY + actionH + vgap;
            int outputH = Math.Max(Theme.S(40), H - outputY - footerArea);
            outputPanel.SetBounds(pad, outputY, W - pad * 2, outputH);
            Rectangle outputRect = new Rectangle(innerPadX, innerPadY, outputPanel.Width - innerPadX * 2, outputPanel.Height - innerPadY * 2);
            outputBox.Bounds = outputRect;
            outputHint.Bounds = outputRect;
        }

        private void ApplyInitialBounds()
        {
            double logicalW = config.WindowWidth;
            double logicalH = config.WindowHeight;
            if (logicalW < 440.0) logicalW = 440.0;
            if (logicalH < 380.0) logicalH = 380.0;

            int w = Math.Max(Theme.S(440), (int)Math.Round(logicalW * Theme.Scale));
            int h = Math.Max(Theme.S(380), (int)Math.Round(logicalH * Theme.Scale));
            Rectangle virtualScreen = SystemInformation.VirtualScreen;
            if (w > virtualScreen.Width) w = virtualScreen.Width;
            if (h > virtualScreen.Height) h = virtualScreen.Height;
            Size = new Size(w, h);

            bool placed = false;
            if (config.HasPosition)
            {
                Point probe = new Point(config.Left + Math.Min(Width / 2, Theme.S(100)),
                    config.Top + Math.Min(Height / 2, Theme.S(100)));
                Screen screen = Screen.FromPoint(probe);
                Rectangle wa = screen.WorkingArea;
                Rectangle desired = new Rectangle(config.Left, config.Top, Width, Height);
                Rectangle intersection = Rectangle.Intersect(desired, wa);
                if (intersection.Width >= Theme.S(120) && intersection.Height >= Theme.S(80))
                {
                    int x = Math.Min(Math.Max(config.Left, wa.Left), Math.Max(wa.Left, wa.Right - Width));
                    int y = Math.Min(Math.Max(config.Top, wa.Top), Math.Max(wa.Top, wa.Bottom - Height));
                    Location = new Point(x, y);
                    placed = true;
                }
            }
            if (!placed) PlaceDefault();
        }

        private void PlaceDefault()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int x = wa.Right - Width - Theme.S(24);
            int y = wa.Top + Theme.S(24);
            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;
            Location = new Point(x, y);
            config.HasPosition = true;
            config.Left = x;
            config.Top = y;
        }

        private void SavePosition()
        {
            config.HasPosition = true;
            config.Left = Left;
            config.Top = Top;
            config.WindowWidth = Math.Round(Width / (double)Theme.Scale, 2);
            config.WindowHeight = Math.Round(Height / (double)Theme.Scale, 2);
            config.TopMost = TopMost;
            config.Save();
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, new IntPtr(Native.HTCAPTION), IntPtr.Zero);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x00040000; // WS_THICKFRAME: enables native edge/corner resizing for the borderless window
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.Bg);
            RectangleF rect = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f);
            using (GraphicsPath path = Theme.RoundRect(rect, Theme.S(12)))
            using (Pen pen = new Pen(Theme.Border, 1f))
            {
                e.Graphics.DrawPath(pen, path);
            }

            // Small diagonal grip at the bottom-right hints that the window can
            // be resized by dragging its edges or corners.
            int gx = ClientSize.Width - Theme.S(7);
            int gy = ClientSize.Height - Theme.S(7);
            using (Pen gripPen = new Pen(Color.FromArgb(170, Theme.Faint), 1.4f))
            {
                gripPen.StartCap = LineCap.Round;
                gripPen.EndCap = LineCap.Round;
                for (int i = 0; i < 3; i++)
                {
                    int off = Theme.S(4 + i * 3);
                    e.Graphics.DrawLine(gripPen, gx - off, gy, gx, gy - off);
                }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWindowChrome();
            RegisterHotkeys();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (hotkeyRegistered)
            {
                try { Native.UnregisterHotKey(Handle, HotkeyId); } catch { }
                hotkeyRegistered = false;
            }
            base.OnHandleDestroyed(e);
        }

        private void ApplyWindowChrome()
        {
            roundedByDwm = false;
            try
            {
                int preference = 2; // DWMWCP_ROUND
                int hr = Native.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
                roundedByDwm = (hr == 0);
            }
            catch
            {
            }

            if (!roundedByDwm)
            {
                UpdateRoundedRegion();
            }
        }

        private void UpdateRoundedRegion()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), Theme.S(12)))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (footerLabel == null) return;
            LayoutControls();
            if (config != null)
            {
                config.WindowWidth = Math.Round(Math.Max(440.0, Width / (double)Theme.Scale), 2);
                config.WindowHeight = Math.Round(Math.Max(380.0, Height / (double)Theme.Scale), 2);
            }
            if (IsHandleCreated && !roundedByDwm) UpdateRoundedRegion();
            Invalidate();
        }

        private int HitTestResize(IntPtr lParam)
        {
            int raw = lParam.ToInt32();
            int screenX = unchecked((short)(raw & 0xFFFF));
            int screenY = unchecked((short)((raw >> 16) & 0xFFFF));
            Point p = PointToClient(new Point(screenX, screenY));
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            int edge = Theme.S(6);
            int corner = Theme.S(13);

            bool left = p.X <= edge;
            bool right = p.X >= W - edge;
            bool top = p.Y <= edge;
            bool bottom = p.Y >= H - edge;
            bool leftCorner = p.X <= corner;
            bool rightCorner = p.X >= W - corner;
            bool topCorner = p.Y <= corner;
            bool bottomCorner = p.Y >= H - corner;

            if (leftCorner && topCorner) return Native.HTTOPLEFT;
            if (rightCorner && topCorner) return Native.HTTOPRIGHT;
            if (leftCorner && bottomCorner) return Native.HTBOTTOMLEFT;
            if (rightCorner && bottomCorner) return Native.HTBOTTOMRIGHT;
            if (left) return Native.HTLEFT;
            if (right) return Native.HTRIGHT;
            if (top) return Native.HTTOP;
            if (bottom) return Native.HTBOTTOM;
            return Native.HTCLIENT;
        }

        private void RegisterHotkeys()
        {
            hotkeyRegistered = false;
            hotkeyText = null;

            uint[][] candidates = new uint[][]
            {
                new uint[] { Native.MOD_ALT, (uint)Keys.Q },
                new uint[] { Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.Q },
                new uint[] { Native.MOD_CONTROL | Native.MOD_SHIFT, (uint)Keys.Q },
                new uint[] { Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.T }
            };
            string[] labels = new string[] { "Alt+Q", "Ctrl+Alt+Q", "Ctrl+Shift+Q", "Ctrl+Alt+T" };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (Native.RegisterHotKey(Handle, HotkeyId, candidates[i][0] | Native.MOD_NOREPEAT, candidates[i][1]))
                {
                    hotkeyRegistered = true;
                    hotkeyText = labels[i];
                    break;
                }
            }
            UpdateFooter();
        }

        private void UpdateFooter()
        {
            if (footerLabel == null) return;
            if (!string.IsNullOrEmpty(hotkeyText))
            {
                footerLabel.Text = hotkeyText + " 呼出/隐藏  ·  Ctrl+Enter 翻译  ·  Esc 隐藏";
            }
            else
            {
                footerLabel.Text = "热键被占用，请用托盘图标  ·  Ctrl+Enter 翻译";
            }
        }

        /// <summary>
        /// Route mouse-wheel messages to whichever text area is under the cursor,
        /// even when the other text area currently owns keyboard focus.
        /// </summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != Native.WM_MOUSEWHEEL || !Visible || !ContainsFocus) return false;
            Point cursor = Cursor.Position;
            if (inputBox != null && inputBox.IsHandleCreated
                && inputBox.RectangleToScreen(inputBox.ClientRectangle).Contains(cursor))
            {
                Native.SendMessage(inputBox.Handle, Native.WM_MOUSEWHEEL, m.WParam, m.LParam);
                return true;
            }
            if (outputBox != null && outputBox.IsHandleCreated
                && outputBox.RectangleToScreen(outputBox.ClientRectangle).Contains(cursor))
            {
                Native.SendMessage(outputBox.Handle, Native.WM_MOUSEWHEEL, m.WParam, m.LParam);
                return true;
            }
            return false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                ToggleWindow();
                return;
            }
            if (m.Msg == Native.WM_NCHITTEST)
            {
                int hit = HitTestResize(m.LParam);
                if (hit != Native.HTCLIENT)
                {
                    m.Result = new IntPtr(hit);
                    return;
                }
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter))
            {
                if (!busy) BeginTranslate();
                return true;
            }
            if (keyData == Keys.Escape)
            {
                HideWindow();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void ShowWindow(bool selectInput)
        {
            if (!Visible)
            {
                IntPtr fg = Native.GetForegroundWindow();
                if (fg != IntPtr.Zero && fg != Handle) lastForeground = fg;
                Show();
            }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            TopMost = config.TopMost;
            Activate();
            BringToFront();
            try { Native.SetForegroundWindow(Handle); } catch { }
            inputBox.Focus();
            if (selectInput && inputBox.TextLength > 0)
            {
                inputBox.SelectAll();
            }
            else
            {
                inputBox.SelectionStart = inputBox.TextLength;
                inputBox.ScrollToCaret();
            }
        }

        private void HideWindow()
        {
            if (!Visible) return;
            SavePosition();
            Hide();
            if (lastForeground != IntPtr.Zero && Native.IsWindow(lastForeground))
            {
                try { Native.SetForegroundWindow(lastForeground); } catch { }
            }
            lastForeground = IntPtr.Zero;
        }

        private void ToggleWindow()
        {
            if (Visible && Native.GetForegroundWindow() == Handle)
            {
                HideWindow();
            }
            else
            {
                ShowWindow(true);
            }
        }

        private void InitializeTray()
        {
            trayMenu = new ContextMenuStrip();
            ToolStripMenuItem showItem = new ToolStripMenuItem("显示窗口");
            showItem.Font = new Font(showItem.Font, FontStyle.Bold);
            showItem.Click += delegate { ShowWindow(true); };

            ToolStripMenuItem hideItem = new ToolStripMenuItem("隐藏窗口");
            hideItem.Click += delegate { HideWindow(); };

            ToolStripMenuItem resetItem = new ToolStripMenuItem("重置窗口位置和大小");
            resetItem.Click += delegate
            {
                Size = new Size(Theme.S(440), Theme.S(380));
                config.WindowWidth = 440.0;
                config.WindowHeight = 380.0;
                PlaceDefault();
                config.Save();
                if (!Visible) ShowWindow(false);
                LayoutControls();
                SetStatus("窗口位置和大小已重置", Theme.Muted);
            };

            ToolStripMenuItem shortcutItem = new ToolStripMenuItem("创建桌面快捷方式");
            shortcutItem.Click += delegate { CreateShortcutFromTray(); };

            engineMenu = new ToolStripMenuItem("翻译引擎");
            engineItems = new ToolStripMenuItem[3];
            string[] labels = new string[] { "自动（Google → MyMemory）", "Google", "MyMemory" };
            for (int i = 0; i < 3; i++)
            {
                engineItems[i] = CreateEngineItem(labels[i], (EngineMode)i);
                engineMenu.DropDownItems.Add(engineItems[i]);
            }

            ToolStripMenuItem quitItem = new ToolStripMenuItem("退出");
            quitItem.Click += delegate { ExitApplication(); };

            trayMenu.Items.Add(showItem);
            trayMenu.Items.Add(hideItem);
            trayMenu.Items.Add(resetItem);
            trayMenu.Items.Add(shortcutItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(engineMenu);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(quitItem);

            tray = new NotifyIcon();
            tray.Icon = appIcon;
            tray.Text = "轻译 LiteTranslate（左键显示/隐藏）";
            tray.ContextMenuStrip = trayMenu;
            tray.Visible = true;
            tray.MouseClick += TrayMouseClick;
            UpdateEngineChecks();
        }

        private void TrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            // React immediately to a single click. A second click that arrives
            // within the double-click window is ignored, so a quick double-click
            // still toggles the window only once.
            DateTime now = DateTime.UtcNow;
            if ((now - lastTrayClickUtc).TotalMilliseconds < 350) return;
            lastTrayClickUtc = now;
            ToggleTrayWindow();
        }

        private void ToggleTrayWindow()
        {
            // A tray click is a pure visibility toggle. Do not depend on which
            // window is foreground: clicking the notification area normally
            // changes the foreground window before this handler runs.
            if (Visible) HideWindow();
            else ShowWindow(true);
        }

        internal static string DesktopShortcutPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "轻译.lnk");
            }
        }

        internal static bool CreateShortcutFile(string shortcutPath, string exePath, out string error)
        {
            error = null;
            object shell = null;
            object shortcut = null;
            try
            {
                string directory = Path.GetDirectoryName(shortcutPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    error = "系统不支持 WScript.Shell";
                    return false;
                }
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type shortcutType = shortcut.GetType();
                shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
                shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(exePath) ?? string.Empty });
                shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "轻译 - 中英双向翻译悬浮窗" });
                shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, new object[0]);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Log.Write("create-shortcut", ex);
                return false;
            }
            finally
            {
                if (shortcut != null)
                {
                    try { Marshal.FinalReleaseComObject(shortcut); } catch { }
                }
                if (shell != null)
                {
                    try { Marshal.FinalReleaseComObject(shell); } catch { }
                }
            }
        }

        internal static string GetShortcutTarget(string shortcutPath)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                if (!File.Exists(shortcutPath)) return null;
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return null;
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                object target = shortcut.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null);
                return Convert.ToString(target);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (shortcut != null)
                {
                    try { Marshal.FinalReleaseComObject(shortcut); } catch { }
                }
                if (shell != null)
                {
                    try { Marshal.FinalReleaseComObject(shell); } catch { }
                }
            }
        }

        internal bool DesktopShortcutIsCurrent()
        {
            try
            {
                string target = GetShortcutTarget(DesktopShortcutPath);
                if (string.IsNullOrEmpty(target)) return false;
                return string.Equals(Path.GetFullPath(target), Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Called once on a normal first launch. The shortcut is only created after
        /// the user explicitly says yes (or via the tray menu); nothing is silent.
        /// </summary>
        public void PromptForShortcutIfNeeded()
        {
            if (config.ShortcutPrompted) return;
            if (DesktopShortcutIsCurrent())
            {
                config.ShortcutPrompted = true;
                config.Save();
                return;
            }

            DialogResult choice = MessageBox.Show(
                this,
                "要在桌面创建一个「轻译」快捷方式吗？\n\n只会创建桌面快捷方式，不会开机自启；以后也可以在托盘右键菜单里随时创建。",
                "轻译 LiteTranslate",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1);

            if (choice == DialogResult.Yes)
            {
                string error;
                if (!CreateShortcutFile(DesktopShortcutPath, Application.ExecutablePath, out error))
                {
                    MessageBox.Show(this, "创建桌面快捷方式失败：\n" + (error ?? "未知错误"),
                        "轻译 LiteTranslate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            config.ShortcutPrompted = true;
            config.Save();
        }

        private void CreateShortcutFromTray()
        {
            string error;
            if (CreateShortcutFile(DesktopShortcutPath, Application.ExecutablePath, out error))
            {
                config.ShortcutPrompted = true;
                config.Save();
                SetStatus("已创建桌面快捷方式「轻译」", Theme.Success);
                try { tray.ShowBalloonTip(2200, "轻译", "已创建桌面快捷方式「轻译」", ToolTipIcon.Info); } catch { }
            }
            else
            {
                if (!Visible) ShowWindow(false);
                SetStatus("创建快捷方式失败：" + (error ?? "未知错误"), Theme.Danger);
            }
        }

        private ToolStripMenuItem CreateEngineItem(string text, EngineMode mode)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += delegate { SetEngine(mode); };
            return item;
        }

        private void UpdateEngineChecks()
        {
            if (engineItems == null) return;
            for (int i = 0; i < engineItems.Length; i++)
            {
                engineItems[i].Checked = ((int)config.Engine == i);
            }
        }

        private void SetEngine(EngineMode mode)
        {
            config.Engine = mode;
            config.Save();
            UpdateEngineChecks();
            SetStatus("翻译引擎：" + EngineName(mode), Theme.Muted);
        }

        private static string EngineName(EngineMode mode)
        {
            if (mode == EngineMode.Google) return "Google";
            if (mode == EngineMode.MyMemory) return "MyMemory";
            return "自动";
        }

        private void SetDirection(DirectionMode direction)
        {
            config.Direction = direction;
            config.Save();
            ApplyDirectionStyles();
            if (direction == DirectionMode.Auto) SetStatus("就绪 · 自动识别中英文", Theme.Muted);
            else if (direction == DirectionMode.EnToZh) SetStatus("就绪 · 英文 → 中文", Theme.Muted);
            else SetStatus("就绪 · 中文 → 英文", Theme.Muted);
        }

        private void ApplyDirectionStyles()
        {
            StyleSegment(btnAuto, config.Direction == DirectionMode.Auto);
            StyleSegment(btnEnZh, config.Direction == DirectionMode.EnToZh);
            StyleSegment(btnZhEn, config.Direction == DirectionMode.ZhToEn);
        }

        private static void StyleSegment(RoundedButton button, bool selected)
        {
            if (selected)
            {
                button.FillColor = Theme.Accent;
                button.HoverColor = Theme.AccentHover;
                button.PressedColor = Theme.AccentPressed;
                button.TextColor = Color.White;
            }
            else
            {
                button.FillColor = Theme.Soft;
                button.HoverColor = Theme.SoftHover;
                button.PressedColor = Theme.SoftPressed;
                button.TextColor = Color.FromArgb(71, 85, 105);
            }
            button.Invalidate();
        }

        private void ApplyPinStyle()
        {
            if (config.TopMost)
            {
                btnPin.FillColor = Theme.AccentSoft;
                btnPin.HoverColor = Color.FromArgb(219, 234, 254);
                btnPin.PressedColor = Color.FromArgb(191, 219, 254);
                btnPin.TextColor = Theme.Accent;
            }
            else
            {
                btnPin.FillColor = Theme.Bg;
                btnPin.HoverColor = Theme.Surface;
                btnPin.PressedColor = Theme.SoftHover;
                btnPin.TextColor = Theme.Muted;
            }
            btnPin.Invalidate();
        }

        private void TogglePin()
        {
            config.TopMost = !config.TopMost;
            TopMost = config.TopMost;
            ApplyPinStyle();
            config.Save();
        }

        private void StyleIconButton(RoundedButton button)
        {
            button.FillColor = Theme.Bg;
            button.HoverColor = Theme.Surface;
            button.PressedColor = Theme.SoftHover;
            button.TextColor = Theme.Muted;
        }

        private void ClearAll()
        {
            inputBox.Text = string.Empty;
            outputBox.Text = string.Empty;
            SetStatus(config.Direction == DirectionMode.Auto ? "就绪 · 自动识别中英文"
                : (config.Direction == DirectionMode.EnToZh ? "就绪 · 英文 → 中文" : "就绪 · 中文 → 英文"), Theme.Muted);
            inputBox.Focus();
        }

        private void CopyResult()
        {
            if (outputBox.TextLength == 0) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Clipboard.SetText(outputBox.Text);
                    SetStatus("已复制译文", Theme.Success);
                    return;
                }
                catch (ExternalException)
                {
                    System.Threading.Thread.Sleep(35);
                }
                catch (Exception ex)
                {
                    Log.Write("clipboard", ex);
                    break;
                }
            }
            SetStatus("复制失败：剪贴板被其他程序占用", Theme.Danger);
        }

        private void SetStatus(string text, Color color)
        {
            statusLabel.Text = text;
            statusLabel.ForeColor = color;
            if (tip != null)
            {
                tip.SetToolTip(statusLabel, text != null && text.Length > 20 ? text : string.Empty);
            }
        }

        private void BeginTranslate()
        {
            if (busy) return;
            string text = inputBox.Text.Trim();
            if (text.Length == 0)
            {
                SetStatus("请先粘贴或输入要翻译的文字", Theme.Muted);
                inputBox.Focus();
                return;
            }
            if (text.Length > Translator.MaxInputLength)
            {
                SetStatus("内容太长，最多 " + Translator.MaxInputLength + " 个字符", Theme.Danger);
                inputBox.Focus();
                return;
            }

            string captured = inputBox.Text;
            EngineMode engine = config.Engine;
            DirectionMode direction = config.Direction;

            busy = true;
            btnTranslate.Enabled = false;
            btnTranslate.Text = "翻译中…";
            btnCopy.Enabled = false;
            SetStatus("正在翻译…", Theme.Muted);

            Task.Run(new Action(delegate
            {
                TranslationResult result = null;
                Exception error = null;
                try
                {
                    result = Translator.Translate(captured, engine, direction);
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                PostToUi(delegate
                {
                    OnTranslated(captured, result, error);
                });
            }));
        }

        private void PostToUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void OnTranslated(string captured, TranslationResult result, Exception error)
        {
            busy = false;
            btnTranslate.Enabled = true;
            btnTranslate.Text = "翻译";
            btnCopy.Enabled = outputBox.TextLength > 0;

            if (!string.Equals(inputBox.Text.Trim(), captured.Trim(), StringComparison.Ordinal))
            {
                SetStatus("输入已更改，请重新翻译", Theme.Muted);
                return;
            }

            if (error != null)
            {
                TranslationException known = error as TranslationException;
                if (known == null) Log.Write("translate", error);
                string message = known != null ? known.Message : "翻译失败：网络或接口异常，请稍后重试。";
                SetStatus(message, Theme.Danger);
                return;
            }

            if (result == null || string.IsNullOrEmpty(result.Text))
            {
                SetStatus("翻译失败：接口没有返回内容", Theme.Danger);
                return;
            }

            outputBox.Text = result.Text;
            outputBox.SelectionStart = 0;
            outputBox.SelectionLength = 0;
            outputBox.ScrollToCaret();
            btnCopy.Enabled = true;
            SetStatus("已翻译 · " + LangLabel(result.SourceLang) + " → " + LangLabel(result.TargetLang), Theme.Success);
        }

        private static string LangLabel(string code)
        {
            string value = (code ?? string.Empty).ToLowerInvariant();
            if (value.StartsWith("zh")) return "中文";
            if (value.StartsWith("en")) return "英文";
            if (value.StartsWith("ja")) return "日文";
            if (value.StartsWith("ko")) return "韩文";
            if (value.Length == 0) return "未知";
            return value.ToUpperInvariant();
        }

        private void ExitApplication()
        {
            exiting = true;
            SavePosition();
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideWindow();
                return;
            }
            SavePosition();
            if (tray != null) tray.Visible = false;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Application.RemoveMessageFilter(this);
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
                tray = null;
            }
            if (trayMenu != null)
            {
                trayMenu.Dispose();
                trayMenu = null;
            }
            if (tip != null)
            {
                tip.Dispose();
                tip = null;
            }
            base.OnFormClosed(e);
        }
    }
}
