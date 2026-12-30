using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("轻译 LiteTranslate")]
[assembly: AssemblyDescription("轻便的中英双向翻译悬浮窗")]
[assembly: AssemblyCompany("LiteTranslate")]
[assembly: AssemblyProduct("轻译 LiteTranslate")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace LiteTranslate
{
    internal sealed class TrayAppContext : ApplicationContext
    {
        public TrayAppContext(MainForm form)
        {
            form.FormClosed += delegate { ExitThread(); };
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\LiteTranslate_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "轻译已经在运行。\n按 Alt+Q 呼出窗口，或查看系统托盘图标。",
                        "轻译 LiteTranslate",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    Log.Write("ui-thread", e.Exception);
                };

                float dpi = 0f;
                try
                {
                    // GetDpiForSystem is available on Windows 10 1607+ and Windows 11.
                    dpi = Native.GetDpiForSystem();
                }
                catch
                {
                    dpi = 0f;
                }
                if (dpi <= 0f)
                {
                    try
                    {
                        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                        {
                            dpi = screen.DpiX;
                        }
                    }
                    catch
                    {
                        dpi = 96f;
                    }
                }
                Theme.Scale = Math.Max(1f, dpi / 96f);

                AppConfig config = AppConfig.Load();
                MainForm form = new MainForm(config);
                form.ShowWindow(false);
                form.PromptForShortcutIfNeeded();
                Application.Run(new TrayAppContext(form));
                GC.KeepAlive(mutex);
            }
        }
    }
}
