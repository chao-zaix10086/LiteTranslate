using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using LiteTranslate;
using Microsoft.Win32;

namespace LiteTranslateUiTests
{
    internal static class UiTests
    {
        private static int failures;
        private static MainForm form;
        private static string buildDir;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [STAThread]
        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            Console.WriteLine("LiteTranslate UI self-test");

            buildDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shots");
            Directory.CreateDirectory(buildDir);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            float dpi = 0f;
            try { dpi = Native.GetDpiForSystem(); } catch { }
            Theme.Scale = Math.Max(1f, dpi / 96f);
            Console.WriteLine("DPI=" + dpi + " scale=" + Theme.Scale.ToString("0.00"));

            string runKeyValueBefore = ReadRunValue();
            AppConfig cfg = AppConfig.Load();
            cfg.TopMost = true;
            cfg.Engine = EngineMode.Auto;
            cfg.Direction = DirectionMode.Auto;
            cfg.HasPosition = false;
            form = new MainForm(cfg);
            form.ShowWindow(false);
            Pump(350);

            Check("window visible", form.Visible);
            Check("DPI-scaled width ~= 550 at 125%", Math.Abs(form.Width - Theme.S(440)) <= 2, "width=" + form.Width + " expected=" + Theme.S(440));
            Check("DPI-scaled height ~= 475 at 125%", Math.Abs(form.Height - Theme.S(380)) <= 2, "height=" + form.Height + " expected=" + Theme.S(380));

            TextBox input = (TextBox)Field("inputBox");
            TextBox output = (TextBox)Field("outputBox");
            Label status = (Label)Field("statusLabel");
            RoundedButton btnTranslate = (RoundedButton)Field("btnTranslate");
            RoundedButton btnCopy = (RoundedButton)Field("btnCopy");
            RoundedButton btnClear = (RoundedButton)Field("btnClear");
            RoundedButton btnPin = (RoundedButton)Field("btnPin");
            RoundedButton btnAuto = (RoundedButton)Field("btnAuto");
            RoundedButton btnEnZh = (RoundedButton)Field("btnEnZh");
            RoundedButton btnZhEn = (RoundedButton)Field("btnZhEn");
            Label inputHint = (Label)Field("inputHint");
            Label outputHint = (Label)Field("outputHint");
            RoundedPanel inputPanel = (RoundedPanel)Field("inputPanel");
            RoundedPanel outputPanel = (RoundedPanel)Field("outputPanel");

            Check("input box is focused after showing window", input.Focused, "Focused=" + input.Focused);
            Check("focused empty input hides placeholder so the caret is visible", !inputHint.Visible,
                "hintVisible=" + inputHint.Visible);
            Check("copy disabled while output empty", !btnCopy.Enabled);
            Check("initial status", status.Text == "就绪", "status=" + status.Text);

            // Bounds sanity: nothing sticks out of the window at 125%.
            Check("all top-level visible controls inside client", AllControlsInside(form));

            // Hotkey registered and footer mentions it.
            bool hotkeyRegistered = (bool)Field("hotkeyRegistered");
            string hotkeyText = (string)Field("hotkeyText");
            Label footer = (Label)Field("footerLabel");
            Check("global hotkey registered", hotkeyRegistered, "hotkey=" + hotkeyText);
            Check("footer shows hotkey", footer.Text.Contains(hotkeyText ?? "###"), "footer=" + footer.Text);

            // Placeholder only returns when the input is empty AND unfocused; clicking it focuses and exposes the caret.
            form.ShowWindow(false);
            Pump(120);
            output.Focus();
            Pump(80);
            Check("unfocused empty input shows placeholder", !input.Focused && inputHint.Visible,
                "inFocused=" + input.Focused + " hintVisible=" + inputHint.Visible);
            MethodInfo labelMouseDown = typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic);
            labelMouseDown.Invoke(inputHint, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 6, 6, 0) });
            Pump(100);
            Check("clicking empty input placeholder focuses input and hides placeholder",
                input.Focused && !inputHint.Visible, "inFocused=" + input.Focused + " hintVisible=" + inputHint.Visible);
            Check("focused input shows blue focus border",
                inputPanel.BorderColor == Color.FromArgb(147, 197, 253), "border=" + inputPanel.BorderColor);

            TakeShot("ui-empty.png");

            // Tray menu exists and does not offer any autostart feature.
            NotifyIcon tray = (NotifyIcon)Field("tray");
            ContextMenuStrip trayMenu = (ContextMenuStrip)Field("trayMenu");
            Check("tray icon visible while running", tray != null && tray.Visible);
            Check("tray menu has explicit show/hide items", trayMenu.Items.Count >= 2
                && trayMenu.Items[0].Text == "显示窗口" && trayMenu.Items[1].Text == "隐藏窗口");
            Check("tray menu offers creating a desktop shortcut", trayMenu.Items.Count >= 4
                && trayMenu.Items[3].Text == "创建桌面快捷方式");
            Check("tray menu has no autostart entry", !MenuContains(trayMenu, "自启") && !MenuContains(trayMenu, "开机"));
            Check("no autostart registry value was written", ReadRunValue() == runKeyValueBefore, "Run\\LiteTranslate=" + ReadRunValue());

            // Shortcut creation is tested in a temp directory so the real Desktop is never touched.
            string tempShortcutDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shortcut-test");
            string tempShortcut = Path.Combine(tempShortcutDir, "轻译.lnk");
            try
            {
                if (Directory.Exists(tempShortcutDir)) Directory.Delete(tempShortcutDir, true);
                string shortcutError;
                bool created = MainForm.CreateShortcutFile(tempShortcut, Application.ExecutablePath, out shortcutError);
                Check("shortcut file can be created", created && File.Exists(tempShortcut), "error=" + shortcutError);
                string target = MainForm.GetShortcutTarget(tempShortcut);
                Check("shortcut points to the running exe", string.Equals(Path.GetFullPath(target ?? string.Empty),
                    Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase), "target=" + target);
            }
            catch (Exception ex)
            {
                Fail("shortcut test exception: " + ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(tempShortcutDir)) Directory.Delete(tempShortcutDir, true); } catch { }
            }

            // Translation 1: English -> Chinese via button.
            input.Text = "Hello, world! This is a lightweight translator test.";
            Pump(60);
            btnTranslate.PerformClick();
            bool completed = WaitTranslationComplete(30000);
            Check("EN->ZH completed via button", completed, "status=" + status.Text);
            Check("EN->ZH output contains Chinese", ContainsHan(output.Text), "out=" + Preview(output.Text));
            Check("EN->ZH status reports direction", status.Text.Contains("英文 → 中文"), "status=" + status.Text);
            Check("copy enabled after result", btnCopy.Enabled);
            Check("output is read-only", output.ReadOnly);
            TakeShot("ui-en-zh.png");

            // Copy button.
            try
            {
                btnCopy.PerformClick();
                Pump(80);
                Check("copy button copies translation", Clipboard.GetText() == output.Text, "status=" + status.Text);
                Check("copy status", status.Text == "已复制译文", "status=" + status.Text);
            }
            catch (Exception ex)
            {
                Fail("copy button exception: " + ex.Message);
            }

            // Clear.
            btnClear.PerformClick();
            Pump(80);
            Check("clear empties input and output", input.Text.Length == 0 && output.Text.Length == 0, "in=" + input.Text.Length + " out=" + output.Text.Length);
            Check("output placeholder returns after clear", outputHint.Visible);
            Check("focused empty input stays free of placeholder after clear", !inputHint.Visible && input.Focused,
                "inFocused=" + input.Focused + " hintVisible=" + inputHint.Visible);
            output.Focus();
            Pump(80);
            Check("empty input placeholder returns when it loses focus", inputHint.Visible && !input.Focused,
                "inFocused=" + input.Focused + " hintVisible=" + inputHint.Visible);

            // Translation 2: Chinese -> English via Ctrl+Enter shortcut.
            input.Text = "你好，世界！这是一个轻量翻译测试。";
            Pump(60);
            InvokeProcessCmdKey(Keys.Control | Keys.Enter);
            completed = WaitTranslationComplete(30000);
            Check("ZH->EN completed via Ctrl+Enter", completed, "status=" + status.Text);
            Check("ZH->EN output is English", ContainsLatin(output.Text) && !ContainsHan(output.Text), "out=" + Preview(output.Text));
            Check("ZH->EN status reports direction", status.Text.Contains("中文 → 英文"), "status=" + status.Text);
            TakeShot("ui-zh-en.png");

            // Explicit direction buttons.
            btnEnZh.PerformClick();
            Pump(60);
            Check("explicit EN->ZH mode selected", status.Text.Contains("英文 → 中文"), "status=" + status.Text);
            input.Text = "Good morning, how are you?";
            btnTranslate.PerformClick();
            completed = WaitTranslationComplete(30000);
            Check("explicit EN->ZH works", completed && status.Text.Contains("英文 → 中文"), "status=" + status.Text + " out=" + Preview(output.Text));

            btnZhEn.PerformClick();
            Pump(60);
            Check("explicit ZH->EN mode selected", status.Text.Contains("中文 → 英文"), "status=" + status.Text);
            input.Text = "今天天气很好，我们去散步吧。";
            btnTranslate.PerformClick();
            completed = WaitTranslationComplete(30000);
            Check("explicit ZH->EN works", completed && status.Text.Contains("中文 → 英文"), "status=" + status.Text + " out=" + Preview(output.Text));

            // Empty input guard.
            btnClear.PerformClick();
            Pump(40);
            btnTranslate.PerformClick();
            Pump(80);
            Check("empty input shows hint", status.Text.Contains("请先"), "status=" + status.Text);

            // Pin toggle.
            bool pinnedBefore = form.TopMost;
            btnPin.PerformClick();
            Pump(60);
            Check("pin toggle changes TopMost", form.TopMost == !pinnedBefore, "TopMost=" + form.TopMost);
            btnPin.PerformClick();
            Pump(60);
            Check("pin toggle restores TopMost", form.TopMost == pinnedBefore, "TopMost=" + form.TopMost);

            // Engine menu switches setting (no translation needed here).
            ToolStripMenuItem[] engineItems = (ToolStripMenuItem[])Field("engineItems");
            engineItems[1].PerformClick();
            Pump(40);
            Check("engine menu selects Google", cfg.Engine == EngineMode.Google, "engine=" + cfg.Engine);
            engineItems[2].PerformClick();
            Pump(40);
            Check("engine menu selects MyMemory", cfg.Engine == EngineMode.MyMemory, "engine=" + cfg.Engine);
            engineItems[0].PerformClick();
            Pump(40);
            Check("engine menu returns to Auto", cfg.Engine == EngineMode.Auto, "engine=" + cfg.Engine);

            // Esc hides; a single left click on the tray icon brings it back.
            InvokeProcessCmdKey(Keys.Escape);
            Pump(100);
            Check("Esc hides window", !form.Visible);

            MethodInfo trayClick = typeof(MainForm).GetMethod("TrayMouseClick", BindingFlags.Instance | BindingFlags.NonPublic);
            trayClick.Invoke(form, new object[] { tray, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            Pump(80);
            Check("single left click on tray shows hidden window", form.Visible);

            // Clicking the tray icon again while the window is visible must hide it,
            // regardless of which window currently has the foreground.
            Pump(320);
            trayClick.Invoke(form, new object[] { tray, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            Pump(100);
            Check("single left click on tray hides visible window", !form.Visible);

            Pump(320);
            trayClick.Invoke(form, new object[] { tray, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            Pump(100);
            Check("single left click on tray shows window again", form.Visible);
            Pump(300);

            // A quick double-click must still toggle only once (otherwise the second click would hide it again).
            InvokeProcessCmdKey(Keys.Escape);
            Pump(100);
            trayClick.Invoke(form, new object[] { tray, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            Pump(40);
            trayClick.Invoke(form, new object[] { tray, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            Pump(150);
            Check("quick double click on tray toggles only once and shows window", form.Visible);
            Pump(250);

            // A right click should not go through the left-click toggle path.
            InvokeProcessCmdKey(Keys.Escape);
            Pump(100);
            trayClick.Invoke(form, new object[] { tray, new MouseEventArgs(MouseButtons.Right, 1, 0, 0, 0) });
            Pump(300);
            Check("right click does not toggle window via left-click path", !form.Visible);

            // WM_HOTKEY brings it back as well.
            Native.SendMessage(form.Handle, Native.WM_HOTKEY, new IntPtr(0x4C54), IntPtr.Zero);
            Pump(150);
            Check("hotkey message shows hidden window", form.Visible);

            // Free resizing: show/hide and hit-test plumbing, adaptive layout, persistence.
            Check("minimum size is 440x380 logical pixels", form.MinimumSize == new Size(Theme.S(440), Theme.S(380)),
                "MinimumSize=" + form.MinimumSize);
            Check("window has WS_THICKFRAME for native edge resizing", (GetWindowLong(form.Handle, -16) & 0x00040000) != 0);
            Check("hit-test at bottom-right returns HTBOTTOMRIGHT", HitTestAt(form, form.Width - 2, form.Height - 2) == 17,
                "got " + HitTestAt(form, form.Width - 2, form.Height - 2));
            Check("hit-test at left edge returns HTLEFT", HitTestAt(form, 1, form.Height / 2) == 10,
                "got " + HitTestAt(form, 1, form.Height / 2));
            Check("hit-test in center returns HTCLIENT", HitTestAt(form, form.Width / 2, form.Height / 2) == 1,
                "got " + HitTestAt(form, form.Width / 2, form.Height / 2));

            int inputWidthBefore = input.Width;
            int inputHeightBefore = input.Height;
            int outputHeightBefore = output.Height;
            int outputWidthBefore = output.Width;
            form.Size = new Size(Theme.S(820), Theme.S(680));
            form.Location = new Point(Theme.S(60), Theme.S(40));
            Pump(200);
            Check("window can be enlarged", form.Width == Theme.S(820) && form.Height == Theme.S(680),
                "size=" + form.Size);
            Check("input box widens and grows taller", input.Width > inputWidthBefore && input.Height > inputHeightBefore,
                "before=" + inputWidthBefore + "x" + inputHeightBefore + " after=" + input.Width + "x" + input.Height);
            Check("output box grows too", output.Width > outputWidthBefore && output.Height > outputHeightBefore,
                "before=" + outputWidthBefore + "x" + outputHeightBefore + " after=" + output.Width + "x" + output.Height);
            Check("panels stay ordered and inside window after enlarging", inputPanel.Top < outputPanel.Top
                && AllControlsInside(form), "inputPanel=" + inputPanel.Bounds + " outputPanel=" + outputPanel.Bounds);
            Check("enlarged size is recorded in config", cfg.WindowWidth >= 810 && cfg.WindowHeight >= 670,
                "cfg=" + cfg.WindowWidth + "x" + cfg.WindowHeight);

            btnAuto.PerformClick();
            Pump(50);
            input.Text = "A lightweight translation window should stay out of your way. "
                + "Paste a paragraph here and press Ctrl+Enter to translate it. "
                + "You can drag any edge or corner to make the window larger, and both text areas grow with it.";
            btnTranslate.PerformClick();
            completed = WaitTranslationComplete(30000);
            Check("translation still works after enlarging", completed && ContainsHan(output.Text), "status=" + status.Text);
            TakeShot("ui-large.png");

            // Mouse wheel must scroll the first (input) box even though it has no visible scrollbar.
            StringBuilder manyLines = new StringBuilder();
            for (int i = 1; i <= 45; i++)
            {
                manyLines.Append("Line ").Append(i).Append(" - the quick brown fox jumps over the lazy dog.\r\n");
            }
            input.Text = manyLines.ToString();
            input.Focus();
            input.Select(0, 0);
            input.ScrollToCaret();
            Pump(120);
            int firstBefore = FirstVisibleLine(input);
            SendWheelTo(input, -120);
            Pump(80);
            int firstAfterDown = FirstVisibleLine(input);
            Check("mouse wheel down scrolls the input box", firstAfterDown > firstBefore,
                "before=" + firstBefore + " after=" + firstAfterDown);
            SendWheelTo(input, 120);
            Pump(80);
            int firstAfterUp = FirstVisibleLine(input);
            Check("mouse wheel up scrolls the input box back", firstAfterUp < firstAfterDown,
                "afterDown=" + firstAfterDown + " afterUp=" + firstAfterUp);

            // Settings round-trip.
            string savedDirection = cfg.Direction.ToString();
            cfg.ShortcutPrompted = true;
            cfg.Save();
            AppConfig reloaded = AppConfig.Load();
            Check("config round-trip direction", reloaded.Direction.ToString() == savedDirection, "direction=" + reloaded.Direction);
            Check("config round-trip shortcut prompt flag", reloaded.ShortcutPrompted, "ShortcutPrompted=" + reloaded.ShortcutPrompted);
            Check("config round-trip window size", Math.Abs(reloaded.WindowWidth - cfg.WindowWidth) < 0.01
                && Math.Abs(reloaded.WindowHeight - cfg.WindowHeight) < 0.01,
                "reloaded=" + reloaded.WindowWidth + "x" + reloaded.WindowHeight + " cfg=" + cfg.WindowWidth + "x" + cfg.WindowHeight);
            Check("config file has no autostart key", !File.ReadAllText(AppConfig.ConfigPath).Contains("utostart") && !File.ReadAllText(AppConfig.ConfigPath).Contains("Run"));

            // Closing the form via the X path hides; ExitApplication really exits.
            form.Close();
            Pump(100);
            Check("close button path hides instead of exiting", !form.IsDisposed);
            InvokePrivate("ExitApplication");
            Pump(200);
            Check("ExitApplication disposes the form", form.IsDisposed);
            Check("no autostart registry value after exit", ReadRunValue() == runKeyValueBefore, "Run\\LiteTranslate=" + ReadRunValue());

            Console.WriteLine(failures == 0 ? "ALL PASSED" : (failures + " FAILED"));
            return failures == 0 ? 0 : 1;
        }

        private static bool WaitTranslationComplete(int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            bool sawBusy = false;
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                Application.DoEvents();
                bool busy = (bool)Field("busy");
                if (busy) sawBusy = true;
                Label status = (Label)Field("statusLabel");
                if (!busy && (sawBusy || status.Text.StartsWith("已翻译") || status.Text.Contains("失败") || status.Text.Contains("太长") || status.Text.Contains("请先")))
                {
                    return true;
                }
                Thread.Sleep(20);
            }
            return false;
        }

        private static void InvokeProcessCmdKey(Keys keys)
        {
            MethodInfo method = typeof(MainForm).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic);
            object[] args = new object[] { new Message(), keys };
            method.Invoke(form, args);
        }

        private static int HitTestAt(Form f, int clientX, int clientY)
        {
            Point screen = f.PointToScreen(new Point(clientX, clientY));
            int lParam = ((screen.Y & 0xFFFF) << 16) | (screen.X & 0xFFFF);
            return Native.SendMessage(f.Handle, Native.WM_NCHITTEST, IntPtr.Zero, new IntPtr(lParam)).ToInt32();
        }

        private static int FirstVisibleLine(Control c)
        {
            return Native.SendMessage(c.Handle, Native.EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero).ToInt32();
        }

        private static void SendWheelTo(Control c, int delta)
        {
            int wParam = (delta & 0xFFFF) << 16;
            Point p = c.PointToScreen(new Point(c.Width / 2, c.Height / 2));
            int lParam = ((p.Y & 0xFFFF) << 16) | (p.X & 0xFFFF);
            Native.SendMessage(c.Handle, Native.WM_MOUSEWHEEL, new IntPtr(wParam), new IntPtr(lParam));
        }

        private static void TakeShot(string name)
        {
            try
            {
                Application.DoEvents();
                Thread.Sleep(140);
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.CopyFromScreen(form.Left, form.Top, 0, 0, form.Size);
                    }
                    string path = Path.Combine(buildDir, name);
                    bitmap.Save(path, ImageFormat.Png);
                    Console.WriteLine("SHOT " + path);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("SHOT FAILED " + name + ": " + ex.Message);
                failures++;
            }
        }

        private static bool AllControlsInside(Form f)
        {
            bool ok = true;
            foreach (Control c in f.Controls)
            {
                if (!c.Visible) continue;
                if (c.Left < 0 || c.Top < 0 || c.Right > f.ClientSize.Width || c.Bottom > f.ClientSize.Height)
                {
                    Console.WriteLine("  out of bounds: " + c.GetType().Name + " " + c.Bounds + " client=" + f.ClientSize);
                    ok = false;
                }
            }
            return ok;
        }

        private static bool MenuContains(ContextMenuStrip menu, string needle)
        {
            foreach (ToolStripItem item in menu.Items)
            {
                if (item.Text != null && item.Text.Contains(needle)) return true;
                ToolStripMenuItem sub = item as ToolStripMenuItem;
                if (sub != null && sub.HasDropDownItems)
                {
                    foreach (ToolStripItem child in sub.DropDownItems)
                    {
                        if (child.Text != null && child.Text.Contains(needle)) return true;
                    }
                }
            }
            return false;
        }

        private static string ReadRunValue()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return null;
                    object value = key.GetValue("LiteTranslate");
                    return value == null ? null : value.ToString();
                }
            }
            catch
            {
                return null;
            }
        }

        private static void Pump(int ms)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static object Field(string name)
        {
            FieldInfo field = typeof(MainForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new InvalidOperationException("Missing field: " + name);
            return field.GetValue(form);
        }

        private static void InvokePrivate(string name)
        {
            MethodInfo method = typeof(MainForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) throw new InvalidOperationException("Missing method: " + name);
            method.Invoke(form, null);
        }

        private static void Check(string name, bool condition, string detail)
        {
            if (condition)
            {
                Console.WriteLine("PASS | " + name);
            }
            else
            {
                Console.WriteLine("FAIL | " + name + " | " + detail);
                failures++;
            }
        }

        private static void Check(string name, bool condition)
        {
            Check(name, condition, string.Empty);
        }

        private static void Fail(string name)
        {
            Console.WriteLine("FAIL | " + name);
            failures++;
        }

        private static string Preview(string text)
        {
            if (text == null) return "(null)";
            string one = text.Replace("\r", "").Replace("\n", " / ");
            return one.Length > 100 ? one.Substring(0, 100) + "..." : one;
        }

        private static bool ContainsHan(string text)
        {
            foreach (char c in text) if (c >= '\u4E00' && c <= '\u9FFF') return true;
            return false;
        }

        private static bool ContainsLatin(string text)
        {
            foreach (char c in text) if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) return true;
            return false;
        }
    }
}
