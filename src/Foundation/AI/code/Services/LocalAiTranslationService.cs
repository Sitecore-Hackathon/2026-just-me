using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Sitecore.Configuration;
using Sitecore.Diagnostics;

namespace Foundation.AI.Services
{
    public class LocalAiTranslationService : ITranslationService
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private const string OllamaUrl = "http://localhost:11434/api/generate";
        private const string ModelName = "translategemma:4b";

        private const string PromptTemplate = @"You are a professional {source_lang} ({source_code}) to {target_lang} ({target_code}) translator for a global corporate website.

Your goal is to accurately convey the meaning and nuances of the original {source_lang} text while producing natural, professional {target_lang} suitable for corporate content.

CRITICAL RULES — FOLLOW WITHOUT EXCEPTION:
1. Output ONLY the translated text. Nothing else. No explanations. No notes. No brackets. No labels like [TRANSLATION].
2. The entire output must be 100% in the {target_lang} language.
3. Translate every single word accurately. Never leave any source words (English, Chinese, Russian, etc.) untranslated.
4. Preserve all HTML tags, Sitecore tokens ($name$), special characters, and formatting exactly as they appear.

Please translate the following {source_lang} text into {target_lang}:";

        private const string LogName = "Sitecore.AI";

        public async Task<string> TranslateAsync(string text, string targetLanguageName, string targetLanguageCode, string sourceLanguageName, string sourceLanguageCode)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            try
            {
                Log.Info($"AI Translation: Starting translation to '{targetLanguageName}' ({targetLanguageCode})", LogName);

                string finalPrompt = PromptTemplate
                    .Replace("{source_lang}", sourceLanguageName)
                    .Replace("{source_code}", sourceLanguageCode)
                    .Replace("{target_lang}", targetLanguageName)
                    .Replace("{target_code}", targetLanguageCode)
                    + "\n\n\n" + text;

                var payload = new
                {
                    model = ModelName,
                    prompt = finalPrompt,
                    stream = false,
                    options = new
                    {
                        temperature = 0.0
                    }
                };

                var jsonPayload = JsonConvert.SerializeObject(payload);
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(OllamaUrl, content).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var ollamaResult = JsonConvert.DeserializeObject<OllamaResponse>(responseString);

                    if (ollamaResult != null && !string.IsNullOrEmpty(ollamaResult.Response))
                    {
                        Log.Info($"AI Translation: Successfully translated to '{targetLanguageName}'", LogName);
                        return ollamaResult.Response.Trim();
                    }
                }

                Log.Error($"AI Translation Failed: Ollama returned {response.StatusCode}. Content: {await response.Content.ReadAsStringAsync()}", LogName);
            }
            catch (Exception ex)
            {
                Log.Error($"AI Translation Error: {ex.Message}", ex, LogName);
            }

            return text; // Return original text as safe fallback
        }

        public async Task<IDictionary<string, string>> TranslateBatchAsync(IDictionary<string, string> fields, string targetLanguageName, string targetLanguageCode, string sourceLanguageName, string sourceLanguageCode)
        {
            if (fields == null || !fields.Any()) return fields;

            try
            {
                Log.Info($"AI Translation [Local Batch]: Starting batch translation of {fields.Count} fields to '{targetLanguageName}'", LogName);

                var batchPromptTemplate = Settings.GetSetting("AI.Translation.BatchPrompt", "You are a professional Sitecore content translator. Translate the following JSON object values from {source_lang} ({source_code}) to {target_lang} ({target_code}). Output ONLY the translated JSON object. Preserve HTML tags and Sitecore tokens like $name. Result MUST be a valid JSON dictionary.");

                string systemPrompt = batchPromptTemplate
                    .Replace("{source_lang}", sourceLanguageName)
                    .Replace("{source_code}", sourceLanguageCode)
                    .Replace("{target_lang}", targetLanguageName)
                    .Replace("{target_code}", targetLanguageCode);

                var jsonInput = JsonConvert.SerializeObject(fields);
                var fullPrompt = systemPrompt + "\n\nJSON TO TRANSLATE:\n" + jsonInput;

                var payload = new
                {
                    model = ModelName,
                    prompt = fullPrompt,
                    stream = false,
                    format = "json",
                    options = new
                    {
                        temperature = 0.0
                    }
                };

                var jsonPayload = JsonConvert.SerializeObject(payload);
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(OllamaUrl, content).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var ollamaResult = JsonConvert.DeserializeObject<OllamaResponse>(responseString);

                    if (ollamaResult != null && !string.IsNullOrEmpty(ollamaResult.Response))
                    {
                        Log.Info($"AI Translation [Local Batch]: Successfully translated {fields.Count} fields", LogName);
                        return JsonConvert.DeserializeObject<Dictionary<string, string>>(ollamaResult.Response.Trim());
                    }
                }

                Log.Error($"AI Translation [Local Batch] Failed: Ollama returned {response.StatusCode}. Content: {await response.Content.ReadAsStringAsync()}", LogName);
            }
            catch (Exception ex)
            {
                Log.Error($"AI Translation [Local Batch] Error: {ex.Message}", ex, LogName);
            }

            return fields; // Return original as safe fallback
        }

        private class OllamaResponse
        {
            [JsonProperty("response")]
            public string Response { get; set; }
        }
    }
}
