using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LiteTranslate
{
    public sealed class TranslationResult
    {
        public string Text;
        public string SourceLang;
        public string TargetLang;
        public string EngineUsed;
    }

    public sealed class TranslationException : Exception
    {
        public TranslationException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Free, key-less machine translation. Google's public web endpoint is tried
    /// first, with MyMemory as a fallback. No login, API key, or local model.
    /// </summary>
    public static class Translator
    {
        public const int MaxInputLength = 10000;

        private const string GoogleClients5Endpoint = "https://clients5.google.com/translate_a/t";
        private const string GoogleLegacyEndpoint = "https://translate.googleapis.com/translate_a/single";
        private const string MyMemoryEndpoint = "https://api.mymemory.translated.net/get";

        private static readonly HttpClient Http;

        static Translator()
        {
            try
            {
                // TLS 1.2 is required by both endpoints. This also works on .NET 4.5-4.8.
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            }
            catch
            {
            }

            HttpClientHandler handler = new HttpClientHandler();
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            Http = new HttpClient(handler);
            Http.Timeout = TimeSpan.FromSeconds(20);
            Http.DefaultRequestHeaders.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 LiteTranslate/1.0");
        }

        public static TranslationResult Translate(string rawText, EngineMode engine, DirectionMode direction)
        {
            string text = (rawText ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (text.Length == 0) throw new TranslationException("请先输入要翻译的文字。", null);
            if (text.Length > MaxInputLength)
            {
                throw new TranslationException("内容太长，最多 " + MaxInputLength + " 个字符。", null);
            }

            if (engine == EngineMode.Google)
            {
                try
                {
                    return TranslateGoogle(text, direction);
                }
                catch (Exception ex)
                {
                    Log.Write("google", ex);
                    throw new TranslationException("Google 翻译失败，请检查网络，或在托盘菜单改用“自动”。", ex);
                }
            }

            if (engine == EngineMode.MyMemory)
            {
                try
                {
                    return TranslateMyMemory(text, direction);
                }
                catch (Exception ex)
                {
                    Log.Write("mymemory", ex);
                    throw new TranslationException("MyMemory 翻译失败，可能已达免费额度，请在托盘菜单改用“自动”。", ex);
                }
            }

            try
            {
                return TranslateGoogle(text, direction);
            }
            catch (Exception ex)
            {
                Log.Write("auto/google", ex);
            }

            try
            {
                return TranslateMyMemory(text, direction);
            }
            catch (Exception ex)
            {
                Log.Write("auto/mymemory", ex);
                throw new TranslationException("翻译失败：网络不可用或翻译接口暂不可用，请稍后重试。", ex);
            }
        }

        private sealed class GoogleReply
        {
            public string Text;
            public string Detected;
        }

        private static TranslationResult TranslateGoogle(string text, DirectionMode direction)
        {
            List<string> chunks = SplitForGoogle(text);
            if (chunks.Count == 0) throw new InvalidOperationException("Nothing to translate.");

            string source;
            string target;
            string detected;
            StringBuilder result = new StringBuilder();
            GoogleReply first;

            if (direction == DirectionMode.EnToZh)
            {
                source = "en";
                target = "zh-CN";
                detected = "en";
                first = null;
            }
            else if (direction == DirectionMode.ZhToEn)
            {
                source = "zh-CN";
                target = "en";
                detected = "zh-CN";
                first = null;
            }
            else
            {
                // Let the service detect the language, but start from a sensible local guess.
                string localGuess = DetectLanguage(text);
                target = localGuess == "zh-CN" ? "en" : "zh-CN";
                first = RequestGoogle(chunks[0], "auto", target);
                detected = string.IsNullOrEmpty(first.Detected) ? localGuess : first.Detected;
                if (SameLanguage(detected, target))
                {
                    // The guess was wrong for mixed text; flip the target and do it again.
                    target = target == "zh-CN" ? "en" : "zh-CN";
                    first = RequestGoogle(chunks[0], "auto", target);
                    detected = string.IsNullOrEmpty(first.Detected) ? detected : first.Detected;
                }
                source = detected;
            }

            for (int i = 0; i < chunks.Count; i++)
            {
                GoogleReply reply;
                if (i == 0 && direction == DirectionMode.Auto)
                {
                    reply = first;
                }
                else
                {
                    reply = RequestGoogle(chunks[i], source, target);
                }

                if (i > 0) result.Append('\n');
                result.Append(reply.Text.Trim());
            }

            if (result.Length == 0) throw new InvalidOperationException("Empty translation result.");

            TranslationResult final = new TranslationResult();
            final.Text = result.ToString();
            final.SourceLang = source;
            final.TargetLang = target;
            final.EngineUsed = "Google";
            return final;
        }

        private static GoogleReply RequestGoogle(string text, string sl, string tl)
        {
            Exception primaryError = null;
            try
            {
                return RequestGoogleClients5(text, sl, tl);
            }
            catch (Exception ex)
            {
                primaryError = ex;
            }

            try
            {
                return RequestGoogleLegacy(text, sl, tl);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Google endpoints failed. clients5: " + primaryError.Message + " | legacy: " + ex.Message, ex);
            }
        }

        private static GoogleReply RequestGoogleClients5(string text, string sl, string tl)
        {
            // clients5 accepts the same form POST as the older gtx endpoint, but
            // has been much less prone to HTTP 429 in practice. Its response has
            // two shapes: [["译文","en"]] when sl=auto and ["译文"] for a fixed sl.
            string url = GoogleClients5Endpoint + "?client=dict-chrome-ex&sl=" + Uri.EscapeDataString(sl)
                + "&tl=" + Uri.EscapeDataString(tl);

            using (FormUrlEncodedContent body = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("q", text)
            }))
            using (HttpResponseMessage response = Http.PostAsync(url, body).GetAwaiter().GetResult())
            {
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException("clients5 HTTP " + (int)response.StatusCode + ": " + Truncate(json, 200));
                }
                return ParseGoogleClients5Reply(json, sl);
            }
        }

        private static GoogleReply ParseGoogleClients5Reply(string json, string sl)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            object decoded = serializer.DeserializeObject(json);
            object[] root = decoded as object[];
            if (root == null || root.Length == 0) throw new InvalidOperationException("Unexpected clients5 response.");

            GoogleReply reply = new GoogleReply();
            object[] pair = root[0] as object[];
            if (pair != null)
            {
                if (pair.Length > 0 && pair[0] != null) reply.Text = Convert.ToString(pair[0]);
                if (root.Length > 1 && root[1] != null) reply.Detected = Convert.ToString(root[1]);
                else if (pair.Length > 1 && pair[1] != null) reply.Detected = Convert.ToString(pair[1]);
            }
            else
            {
                StringBuilder sb = new StringBuilder();
                foreach (object item in root)
                {
                    if (item is string) sb.Append((string)item);
                    else
                    {
                        object[] segment = item as object[];
                        if (segment != null && segment.Length > 0 && segment[0] != null) sb.Append(Convert.ToString(segment[0]));
                    }
                }
                reply.Text = sb.ToString();
            }

            if (reply.Detected == null && sl != "auto") reply.Detected = sl;
            if (string.IsNullOrEmpty(reply.Text)) throw new InvalidOperationException("Empty clients5 result.");
            return reply;
        }

        private static GoogleReply RequestGoogleLegacy(string text, string sl, string tl)
        {
            string url = GoogleLegacyEndpoint + "?client=gtx&sl=" + Uri.EscapeDataString(sl)
                + "&tl=" + Uri.EscapeDataString(tl) + "&dt=t&ie=UTF-8&oe=UTF-8";

            using (FormUrlEncodedContent body = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("q", text)
            }))
            using (HttpResponseMessage response = Http.PostAsync(url, body).GetAwaiter().GetResult())
            {
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException("legacy HTTP " + (int)response.StatusCode + ": " + Truncate(json, 200));
                }
                return ParseGoogleLegacyReply(json);
            }
        }

        private static GoogleReply ParseGoogleLegacyReply(string json)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            object decoded = serializer.DeserializeObject(json);
            object[] root = decoded as object[];
            if (root == null || root.Length == 0) throw new InvalidOperationException("Unexpected Google response.");

            object[] segments = root[0] as object[];
            if (segments == null) throw new InvalidOperationException("Unexpected Google response (segments).");

            StringBuilder sb = new StringBuilder();
            foreach (object segmentObject in segments)
            {
                object[] segment = segmentObject as object[];
                if (segment != null && segment.Length > 0 && segment[0] != null)
                {
                    sb.Append(Convert.ToString(segment[0]));
                }
            }

            GoogleReply reply = new GoogleReply();
            reply.Text = sb.ToString();
            reply.Detected = (root.Length > 2 && root[2] != null) ? Convert.ToString(root[2]) : null;
            if (reply.Text.Length == 0) throw new InvalidOperationException("Empty Google segment.");
            return reply;
        }

        private static TranslationResult TranslateMyMemory(string text, DirectionMode direction)
        {
            string source;
            string target;
            if (direction == DirectionMode.EnToZh)
            {
                source = "en";
                target = "zh-CN";
            }
            else if (direction == DirectionMode.ZhToEn)
            {
                source = "zh-CN";
                target = "en";
            }
            else
            {
                source = DetectLanguage(text);
                target = source == "zh-CN" ? "en" : "zh-CN";
            }

            // MyMemory documents a 500-byte query limit; stay comfortably below it.
            List<string> chunks = SplitText(text, 450, 400);
            StringBuilder result = new StringBuilder();
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;

            for (int i = 0; i < chunks.Count; i++)
            {
                string url = MyMemoryEndpoint + "?q=" + Uri.EscapeDataString(chunks[i])
                    + "&langpair=" + Uri.EscapeDataString(source + "|" + target);
                using (HttpResponseMessage response = Http.GetAsync(url).GetAwaiter().GetResult())
                {
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException("MyMemory HTTP " + (int)response.StatusCode + ": " + Truncate(json, 200));
                    }

                    Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                    if (root == null) throw new InvalidOperationException("Unexpected MyMemory response.");

                    object statusObject;
                    if (root.TryGetValue("responseStatus", out statusObject) && statusObject != null)
                    {
                        if (Convert.ToInt32(statusObject) != 200)
                        {
                            throw new InvalidOperationException("MyMemory status " + Convert.ToString(statusObject));
                        }
                    }

                    object quotaObject;
                    if (root.TryGetValue("quotaFinished", out quotaObject) && quotaObject is bool && (bool)quotaObject)
                    {
                        throw new InvalidOperationException("MyMemory daily quota finished.");
                    }

                    object dataObject;
                    if (!root.TryGetValue("responseData", out dataObject)) throw new InvalidOperationException("MyMemory responseData missing.");
                    Dictionary<string, object> data = dataObject as Dictionary<string, object>;
                    if (data == null) throw new InvalidOperationException("MyMemory responseData malformed.");

                    object translatedObject;
                    string translated = data.TryGetValue("translatedText", out translatedObject) && translatedObject != null
                        ? WebUtility.HtmlDecode(Convert.ToString(translatedObject)) : null;

                    if (string.IsNullOrWhiteSpace(translated)) throw new InvalidOperationException("Empty MyMemory result.");
                    if (translated.IndexOf("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase) >= 0
                        || translated.IndexOf("PLEASE SELECT TWO DISTINCT LANGUAGES", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new InvalidOperationException("MyMemory rejected the request: " + Truncate(translated, 160));
                    }

                    if (i > 0) result.Append('\n');
                    result.Append(translated.Trim());
                }
            }

            if (result.Length == 0) throw new InvalidOperationException("Empty translation result.");

            TranslationResult final = new TranslationResult();
            final.Text = result.ToString();
            final.SourceLang = source;
            final.TargetLang = target;
            final.EngineUsed = "MyMemory";
            return final;
        }

        /// <summary>Very small ZH/EN script heuristic, used only to choose a starting target.</summary>
        public static string DetectLanguage(string text)
        {
            int han = 0;
            int latin = 0;
            foreach (char c in text ?? string.Empty)
            {
                if ((c >= '\u4E00' && c <= '\u9FFF') || (c >= '\u3400' && c <= '\u4DBF')) han++;
                else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) latin++;
            }
            if (han == 0 && latin == 0) return "en";
            if (han == 0) return "en";
            if (latin == 0) return "zh-CN";
            // Chinese carries more meaning per character, so even a modest number
            // of Han characters next to a few Latin letters usually means Chinese.
            return (han * 3 >= latin) ? "zh-CN" : "en";
        }

        private static bool SameLanguage(string a, string b)
        {
            string x = (a ?? string.Empty).ToLowerInvariant();
            string y = (b ?? string.Empty).ToLowerInvariant();
            if (x.StartsWith("zh") && y.StartsWith("zh")) return true;
            return x == y;
        }

        private static List<string> SplitForGoogle(string text)
        {
            // The web endpoint accepts long text, but sending sane chunks keeps a
            // single bad paragraph from failing the whole document.
            return SplitText(text, 2400, 0);
        }

        /// <summary>Splits text at line/sentence boundaries and never exceeds the limits.</summary>
        private static List<string> SplitText(string text, int maxChars, int maxBytes)
        {
            List<string> chunks = new List<string>();
            StringBuilder current = new StringBuilder();
            string[] lines = text.Split('\n');

            foreach (string rawLine in lines)
            {
                if (rawLine.Length == 0)
                {
                    if (current.Length > 0) current.Append('\n');
                    continue;
                }

                List<string> pieces = SplitLongLine(rawLine, maxChars, maxBytes);
                foreach (string piece in pieces)
                {
                    if (piece.Length == 0) continue;
                    if (current.Length > 0 && Exceeds(current.ToString() + "\n" + piece, maxChars, maxBytes))
                    {
                        chunks.Add(current.ToString().Trim());
                        current.Length = 0;
                    }
                    if (current.Length > 0) current.Append('\n');
                    current.Append(piece);
                }
            }

            if (current.Length > 0) chunks.Add(current.ToString().Trim());
            if (chunks.Count == 0) chunks.Add(text);
            return chunks;
        }

        private static bool Exceeds(string value, int maxChars, int maxBytes)
        {
            if (value.Length > maxChars) return true;
            if (maxBytes > 0 && Encoding.UTF8.GetByteCount(value) > maxBytes) return true;
            return false;
        }

        private static List<string> SplitLongLine(string line, int maxChars, int maxBytes)
        {
            List<string> pieces = new List<string>();
            int start = 0;
            while (start < line.Length)
            {
                int len = Math.Min(maxChars, line.Length - start);
                if (maxBytes > 0)
                {
                    while (len > 1 && Encoding.UTF8.GetByteCount(line.Substring(start, len)) > maxBytes) len--;
                }

                if (start + len < line.Length)
                {
                    int minCut = Math.Max(1, len / 2);
                    int cut = -1;
                    for (int i = len - 1; i >= minCut; i--)
                    {
                        char c = line[start + i];
                        if (c == '.' || c == '!' || c == '?' || c == ';' || c == '\u3002' || c == '\uFF01'
                            || c == '\uFF1F' || c == '\uFF1B' || c == '\uFF0C' || c == ',')
                        {
                            cut = i + 1;
                            break;
                        }
                    }
                    if (cut < 0)
                    {
                        for (int i = len - 1; i >= minCut; i--)
                        {
                            if (char.IsWhiteSpace(line[start + i]))
                            {
                                cut = i + 1;
                                break;
                            }
                        }
                    }
                    if (cut > 0) len = cut;
                }

                string piece = line.Substring(start, len).Trim();
                if (piece.Length > 0) pieces.Add(piece);
                start += len;
            }
            return pieces;
        }

        private static string Truncate(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= max ? value : value.Substring(0, max) + "...";
        }
    }
}
