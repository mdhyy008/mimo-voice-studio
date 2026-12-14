using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MimoSpeaker.Services
{
    public class MimoException : Exception
    {
        public MimoException(string message) : base(message) { }
    }

    /// <summary>封装小米 MiMo 语音接口（OpenAI 兼容的 chat/completions）。</summary>
    public class MimoClient
    {
        private const string ApiBase = "https://api.xiaomimimo.com/v1/";
        private const string Endpoint = ApiBase + "chat/completions";

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        private readonly string _apiKey;

        public MimoClient(string apiKey)
        {
            _apiKey = apiKey;
        }

        /// <summary>测试 API Key 是否可用：先查 models，网关不支持该接口时用一次最小合成兜底。</summary>
        public async Task TestAsync()
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, ApiBase + "models"))
            {
                request.Headers.TryAddWithoutValidation("api-key", _apiKey);
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _apiKey);

                HttpResponseMessage response;
                try
                {
                    response = await Http.SendAsync(request).ConfigureAwait(false);
                }
                catch (TaskCanceledException)
                {
                    throw new MimoException("请求超时，请检查网络");
                }
                catch (HttpRequestException ex)
                {
                    throw new MimoException("网络错误：" + ex.Message);
                }

                using (response)
                {
                    if (response.IsSuccessStatusCode) return;
                    if (response.StatusCode == HttpStatusCode.Unauthorized ||
                        response.StatusCode == HttpStatusCode.Forbidden)
                        throw new MimoException("API Key 无效或无访问权限");
                }
            }

            // 部分网关没有 /models 接口，用一次最小合成确认 Key 真正可用
            await PresetAsync("你好", "", "冰糖");
        }

        /// <summary>用参考音频复刻音色后合成（mimo-v2.5-tts-voiceclone）。</summary>
        public Task<byte[]> CloneAsync(string text, string style, byte[] sample, string mime, string format = "wav")
        {
            var voice = "data:" + mime + ";base64," + Convert.ToBase64String(sample);
            var audio = new Dictionary<string, object>
            {
                { "format", format },
                { "voice", voice }
            };
            var payload = new Dictionary<string, object>
            {
                { "model", "mimo-v2.5-tts-voiceclone" },
                { "messages", BuildMessages(style, text) },
                { "audio", audio }
            };
            return PostAsync(payload);
        }

        /// <summary>预置音色合成（mimo-v2.5-tts）。</summary>
        public Task<byte[]> PresetAsync(string text, string style, string voiceId, string format = "wav")
        {
            var audio = new Dictionary<string, object>
            {
                { "format", format },
                { "voice", voiceId }
            };
            var payload = new Dictionary<string, object>
            {
                { "model", "mimo-v2.5-tts" },
                { "messages", BuildMessages(style, text) },
                { "audio", audio }
            };
            return PostAsync(payload);
        }

        /// <summary>文本描述设计音色并生成试听（mimo-v2.5-tts-voicedesign）。</summary>
        public Task<byte[]> DesignAsync(string designPrompt, string sampleText, string format = "wav")
        {
            var messages = new List<object>
            {
                new Dictionary<string, object> { { "role", "user" }, { "content", designPrompt } }
            };
            var audio = new Dictionary<string, object> { { "format", format } };

            if (!string.IsNullOrWhiteSpace(sampleText))
            {
                messages.Add(new Dictionary<string, object> { { "role", "assistant" }, { "content", sampleText } });
            }
            else
            {
                audio["optimize_text_preview"] = true;
            }

            var payload = new Dictionary<string, object>
            {
                { "model", "mimo-v2.5-tts-voicedesign" },
                { "messages", messages },
                { "audio", audio }
            };
            return PostAsync(payload);
        }

        private static object[] BuildMessages(string style, string text)
        {
            return new object[]
            {
                new Dictionary<string, object> { { "role", "user" }, { "content", style ?? "" } },
                new Dictionary<string, object> { { "role", "assistant" }, { "content", text ?? "" } }
            };
        }

        private async Task<byte[]> PostAsync(Dictionary<string, object> payload)
        {
            var json = Json.Serialize(payload);
            using (var request = new HttpRequestMessage(HttpMethod.Post, Endpoint))
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                request.Headers.TryAddWithoutValidation("api-key", _apiKey);
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _apiKey);

                HttpResponseMessage response;
                try
                {
                    response = await Http.SendAsync(request).ConfigureAwait(false);
                }
                catch (TaskCanceledException)
                {
                    throw new MimoException("请求超时，请稍后重试");
                }
                catch (HttpRequestException ex)
                {
                    throw new MimoException("网络错误：" + ex.Message);
                }

                using (response)
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                    if (!response.IsSuccessStatusCode)
                        throw new MimoException(ExtractError(body) ?? ("接口返回 HTTP " + (int)response.StatusCode));

                    var root = Json.DeserializeObject(body) as Dictionary<string, object>;
                    if (root != null && root.ContainsKey("error") && root["error"] != null)
                        throw new MimoException(ExtractError(body) ?? "接口返回错误");

                    var choices = root != null && root.ContainsKey("choices") ? root["choices"] as object[] : null;
                    if (choices == null || choices.Length == 0)
                        throw new MimoException("接口未返回音频");

                    var choice = choices[0] as Dictionary<string, object>;
                    var message = choice != null && choice.ContainsKey("message")
                        ? choice["message"] as Dictionary<string, object>
                        : null;
                    var audio = message != null && message.ContainsKey("audio")
                        ? message["audio"] as Dictionary<string, object>
                        : null;
                    var data = audio != null && audio.ContainsKey("data") ? audio["data"] as string : null;

                    if (string.IsNullOrEmpty(data))
                        throw new MimoException("接口未返回音频数据");

                    return Convert.FromBase64String(data);
                }
            }
        }

        private static string ExtractError(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try
            {
                var root = Json.DeserializeObject(body) as Dictionary<string, object>;
                if (root != null && root.ContainsKey("error"))
                {
                    var err = root["error"] as Dictionary<string, object>;
                    if (err != null && err.ContainsKey("message"))
                        return err["message"] as string;
                    if (root["error"] is string s) return s;
                }
            }
            catch { }
            return body.Length > 300 ? body.Substring(0, 300) : body;
        }
    }
}
