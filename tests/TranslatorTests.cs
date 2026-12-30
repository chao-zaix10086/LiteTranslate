using System;
using System.Diagnostics;
using System.Text;
using LiteTranslate;

namespace LiteTranslateTests
{
    internal static class TranslatorTests
    {
        private static int failures;

        private static int Main()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            Console.WriteLine("LiteTranslate translator self-test");

            Run("auto EN -> ZH", "Hello, world! This is a lightweight translator test.", EngineMode.Auto, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "zh-CN" && ContainsHan(r.Text); });

            Run("auto ZH -> EN", "你好，世界！这是一个轻量翻译测试。", EngineMode.Auto, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "en" && ContainsLatin(r.Text) && !ContainsHan(r.Text); });

            Run("auto mixed ZH with API", "请检查 API 接口是否正常。", EngineMode.Auto, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "en" && ContainsLatin(r.Text) && !ContainsHan(r.Text); });

            Run("explicit EN -> ZH", "The weather is nice today.", EngineMode.Google, DirectionMode.EnToZh,
                delegate(TranslationResult r) { return r.TargetLang == "zh-CN" && ContainsHan(r.Text); });

            Run("explicit ZH -> EN", "今天天气很好，我们去散步吧。", EngineMode.Google, DirectionMode.ZhToEn,
                delegate(TranslationResult r) { return r.TargetLang == "en" && ContainsLatin(r.Text) && !ContainsHan(r.Text); });

            Run("Google multi-line", "First line.\nSecond line.\nThird line.", EngineMode.Google, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "zh-CN" && ContainsHan(r.Text) && r.Text.IndexOf('\n') >= 0; });

            Run("MyMemory EN -> ZH", "Hello, world! This is a lightweight translator test.", EngineMode.MyMemory, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "zh-CN" && ContainsHan(r.Text); });

            Run("MyMemory ZH -> EN", "你好，世界！这是一个轻量翻译测试。", EngineMode.MyMemory, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "en" && ContainsLatin(r.Text) && !ContainsHan(r.Text); });

            StringBuilder longText = new StringBuilder();
            for (int i = 0; i < 30; i++)
            {
                longText.Append("Paragraph ").Append(i + 1).Append(": The quick brown fox jumps over the lazy dog, and then it walks back home. ");
            }
            Run("Google long text (chunked)", longText.ToString(), EngineMode.Google, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "zh-CN" && ContainsHan(r.Text) && r.Text.Length > 200; });

            StringBuilder medium = new StringBuilder();
            for (int i = 0; i < 20; i++)
            {
                medium.Append("Hello world. This is a simple test of the fallback translator. ");
            }
            Run("MyMemory long text (byte chunks)", medium.ToString(), EngineMode.MyMemory, DirectionMode.Auto,
                delegate(TranslationResult r) { return r.TargetLang == "zh-CN" && ContainsHan(r.Text) && r.Text.Length > 100; });

            try
            {
                Translator.Translate(new string('a', Translator.MaxInputLength + 1), EngineMode.Auto, DirectionMode.Auto);
                Console.WriteLine("FAIL | over-length rejected | no exception");
                failures++;
            }
            catch (TranslationException)
            {
                Console.WriteLine("PASS | over-length rejected");
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL | over-length rejected | " + ex.GetType().Name);
                failures++;
            }

            Console.WriteLine(failures == 0 ? "ALL PASSED" : (failures + " FAILED"));
            return failures == 0 ? 0 : 1;
        }

        private static void Run(string name, string text, EngineMode engine, DirectionMode direction, Func<TranslationResult, bool> check)
        {
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                TranslationResult result = Translator.Translate(text, engine, direction);
                sw.Stop();
                bool ok = result != null && !string.IsNullOrEmpty(result.Text) && check(result);
                string preview = result == null ? "(null)" : result.Text.Replace("\r", "").Replace("\n", " / ");
                if (preview.Length > 130) preview = preview.Substring(0, 130) + "...";
                Console.WriteLine((ok ? "PASS" : "FAIL") + " | " + name + " | " + result.SourceLang + " -> " + result.TargetLang
                    + " | " + result.EngineUsed + " | " + sw.ElapsedMilliseconds + "ms | " + preview);
                if (!ok) failures++;
            }
            catch (Exception ex)
            {
                sw.Stop();
                Console.WriteLine("FAIL | " + name + " | " + sw.ElapsedMilliseconds + "ms | " + ex.GetType().Name + ": " + ex.Message);
                if (ex.InnerException != null) Console.WriteLine("       inner: " + ex.InnerException.Message);
                failures++;
            }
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
