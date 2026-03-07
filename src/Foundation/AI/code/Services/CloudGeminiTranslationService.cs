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
    public class CloudGeminiTranslationService : ITranslationService
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        
        // Settings read from Sitecore configuration
        public string ApiKey { get; }
        public string ModelName { get; }
        public string Url { get; }
        
        private const string LogName = "Sitecore.AI";

        private const string PromptTemplate = @"You are a professional {source_lang} ({source_code}) to {target_lang} ({target_code}) translator for a global corporate website.

Your goal is to accurately convey the meaning and nuances of the original {source_lang} text while producing natural, professional {target_lang} suitable for corporate content.

CRITICAL RULES — FOLLOW WITHOUT EXCEPTION:
1. Output ONLY the translated text. Nothing else. No explanations. No notes. No brackets. No labels like [TRANSLATION].
2. The entire output must be 100% in the {target_lang} language.
3. Translate every single word accurately. Never leave any source words (English, Chinese, Russian, etc.) untranslated.
4. Preserve all HTML tags, Sitecore tokens ($name$), special characters, and formatting exactly as they appear.

Please translate the following {source_lang} text into {target_lang}:";

        public CloudGeminiTranslationService(string apiKey, string modelName, string url)
        {
            ApiKey = apiKey;
            ModelName = modelName;
            Url = url.Replace("{0}", modelName);
        }

        public async Task<IDictionary<string, string>> TranslateBatchAsync(IDictionary<string, string> fields, string targetLanguageName, string targetLanguageCode, string sourceLanguageName, string sourceLanguageCode)
        {
            if (fields == null || !fields.Any()) return fields;

            try
            {
                Log.Info($"AI Translation [Gemini Batch]: Starting batch translation of {fields.Count} fields to '{targetLanguageName}'", LogName);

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
                    contents = new[]
                    {
                        new { parts = new[] { new { text = fullPrompt } } }
                    },
                    generationConfig = new
                    {
                        temperature = 0.0,
                        response_mime_type = "application/json"
                    }
                };

                var jsonPayload = JsonConvert.SerializeObject(payload);
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                var requestMessage = new HttpRequestMessage(HttpMethod.Post, Url);
                requestMessage.Content = content;
                requestMessage.Headers.Add("x-goog-api-key", ApiKey);

                var response = await _httpClient.SendAsync(requestMessage).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var geminiResult = JsonConvert.DeserializeObject<GeminiResponse>(responseString);

                    if (geminiResult?.Candidates != null && geminiResult.Candidates.Length > 0 && geminiResult.Candidates[0].Content?.Parts != null && geminiResult.Candidates[0].Content.Parts.Length > 0)
                    {
                        string translatedJson = geminiResult.Candidates[0].Content.Parts[0].Text.Trim();
                        Log.Info($"AI Translation [Gemini Batch]: Successfully translated {fields.Count} fields", LogName);
                        return JsonConvert.DeserializeObject<Dictionary<string, string>>(translatedJson);
                    }
                }

                Log.Error($"AI Translation [Gemini Batch] Failed: Gemini returned {response.StatusCode}. Content: {await response.Content.ReadAsStringAsync()}", LogName);
            }
            catch (Exception ex)
            {
                Log.Error($"AI Translation [Gemini Batch] Error: {ex.Message}", ex, LogName);
            }

            return fields; // Return original as safe fallback
        }
        public async Task<string> TranslateAsync(string text, string targetLanguageName, string targetLanguageCode, string sourceLanguageName, string sourceLanguageCode)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            try
            {
                Log.Info($"AI Translation [Gemini Cloud]: Starting translation to '{targetLanguageName}' ({targetLanguageCode})", LogName);

                string finalPrompt = PromptTemplate
                    .Replace("{source_lang}", sourceLanguageName)
                    .Replace("{source_code}", sourceLanguageCode)
                    .Replace("{target_lang}", targetLanguageName)
                    .Replace("{target_code}", targetLanguageCode)
                    + "\n\n\n" + text;

                var url = Url;

                var payload = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text = finalPrompt }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.0 // Strict precision
                    }
                };

                var jsonPayload = JsonConvert.SerializeObject(payload);
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                var requestMessage = new HttpRequestMessage(HttpMethod.Post, url);
                requestMessage.Content = content;
                requestMessage.Headers.Add("x-goog-api-key", ApiKey);

                var response = await _httpClient.SendAsync(requestMessage).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var geminiResult = JsonConvert.DeserializeObject<GeminiResponse>(responseString);
                    
                    if (geminiResult?.Candidates != null && geminiResult.Candidates.Length > 0 && geminiResult.Candidates[0].Content?.Parts != null && geminiResult.Candidates[0].Content.Parts.Length > 0)
                    {
                        Log.Info($"AI Translation [Gemini Cloud]: Successfully translated to '{targetLanguageName}'", LogName);
                        return geminiResult.Candidates[0].Content.Parts[0].Text.Trim();
                    }
                }

                Log.Error($"AI Translation [Gemini Cloud] Failed: Gemini returned {response.StatusCode}. Content: {await response.Content.ReadAsStringAsync()}", LogName);
            }
            catch (Exception ex)
            {
                Log.Error($"AI Translation [Gemini Cloud] Error: {ex.Message}", ex, LogName);
            }

            return text; // Return original text as safe fallback
        }

        private class GeminiResponse
        {
            [JsonProperty("candidates")]
            public Candidate[] Candidates { get; set; }
        }

        private class Candidate
        {
            [JsonProperty("content")]
            public Content Content { get; set; }
        }

        private class Content
        {
            [JsonProperty("parts")]
            public Part[] Parts { get; set; }
        }

        private class Part
        {
            [JsonProperty("text")]
            public string Text { get; set; }
        }
    }
}
