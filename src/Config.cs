using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiteTranslate
{
    public enum EngineMode
    {
        Auto = 0,
        Google = 1,
        MyMemory = 2
    }

    public enum DirectionMode
    {
        Auto = 0,
        EnToZh = 1,
        ZhToEn = 2
    }

    internal static class Log
    {
        public static void Write(string context, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(AppConfig.DataDir);
                string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "] "
                    + context + ": " + (ex == null ? "(null)" : ex.ToString()) + "\r\n";
                File.AppendAllText(Path.Combine(AppConfig.DataDir, "error.log"), line, Encoding.UTF8);
            }
            catch
            {
                // Logging must never take the app down.
            }
        }
    }

    internal sealed class AppConfig
    {
        public bool TopMost = true;
        public EngineMode Engine = EngineMode.Auto;
        public DirectionMode Direction = DirectionMode.Auto;
        public bool HasPosition = false;
        public int Left = 0;
        public int Top = 0;
        public double WindowWidth = 440.0;
        public double WindowHeight = 380.0;
        public bool ShortcutPrompted = false;

        public static string DataDir
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "LiteTranslate");
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(DataDir, "settings.ini"); }
        }

        public static AppConfig Load()
        {
            AppConfig cfg = new AppConfig();
            try
            {
                if (!File.Exists(ConfigPath)) return cfg;
                string[] lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    if (key == "topmost") cfg.TopMost = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (key == "engine")
                    {
                        if (val.Equals("google", StringComparison.OrdinalIgnoreCase)) cfg.Engine = EngineMode.Google;
                        else if (val.Equals("mymemory", StringComparison.OrdinalIgnoreCase)) cfg.Engine = EngineMode.MyMemory;
                        else cfg.Engine = EngineMode.Auto;
                    }
                    else if (key == "direction")
                    {
                        if (val.Equals("en-zh", StringComparison.OrdinalIgnoreCase)) cfg.Direction = DirectionMode.EnToZh;
                        else if (val.Equals("zh-en", StringComparison.OrdinalIgnoreCase)) cfg.Direction = DirectionMode.ZhToEn;
                        else cfg.Direction = DirectionMode.Auto;
                    }
                    else if (key == "left" || key == "top")
                    {
                        int n;
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                        {
                            if (key == "left") cfg.Left = n; else cfg.Top = n;
                        }
                    }
                    else if (key == "hasposition")
                    {
                        cfg.HasPosition = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase));
                    }
                    else if (key == "windowwidth" || key == "windowheight")
                    {
                        double d;
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d > 0)
                        {
                            if (key == "windowwidth") cfg.WindowWidth = d;
                            else cfg.WindowHeight = d;
                        }
                    }
                    else if (key == "shortcutprompted")
                    {
                        cfg.ShortcutPrompted = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("config-load", ex);
            }
            return cfg;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                List<string> lines = new List<string>();
                lines.Add("# LiteTranslate settings");
                lines.Add("TopMost=" + (TopMost ? "1" : "0"));
                lines.Add("Engine=" + (Engine == EngineMode.Google ? "google" : (Engine == EngineMode.MyMemory ? "mymemory" : "auto")));
                lines.Add("Direction=" + (Direction == DirectionMode.EnToZh ? "en-zh" : (Direction == DirectionMode.ZhToEn ? "zh-en" : "auto")));
                lines.Add("HasPosition=" + (HasPosition ? "1" : "0"));
                lines.Add("Left=" + Left.ToString(CultureInfo.InvariantCulture));
                lines.Add("Top=" + Top.ToString(CultureInfo.InvariantCulture));
                lines.Add("WindowWidth=" + WindowWidth.ToString("0.##", CultureInfo.InvariantCulture));
                lines.Add("WindowHeight=" + WindowHeight.ToString("0.##", CultureInfo.InvariantCulture));
                lines.Add("ShortcutPrompted=" + (ShortcutPrompted ? "1" : "0"));
                File.WriteAllLines(ConfigPath, lines.ToArray(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Log.Write("config-save", ex);
            }
        }
    }
}
