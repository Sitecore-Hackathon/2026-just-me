using Microsoft.Extensions.DependencyInjection;
using Sitecore.DependencyInjection;
using Sitecore.Configuration;
using Foundation.AI.Services;

namespace Foundation.AI.DependencyInjection
{
    public class ServicesConfigurator : IServicesConfigurator
    {
        public void Configure(IServiceCollection serviceCollection)
        {
            serviceCollection.AddTransient<ITranslationService>(provider =>
            {
                var mode = Settings.GetSetting("AI.Translation.Mode", "Local");

                if (mode.Equals("Cloud", System.StringComparison.OrdinalIgnoreCase))
                {
                    var apiKey = Settings.GetSetting("AI.Translation.GeminiKey");
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        Sitecore.Diagnostics.Log.Warn("AI Pipeline: Translation Mode is 'Cloud' but 'AI.Translation.GeminiKey' is missing. Falling back to Local.", this);
                        return new LocalAiTranslationService();
                    }

                    var modelName = Settings.GetSetting("AI.Translation.GeminiModel", "gemini-flash-latest");
                    var geminiUrl = Settings.GetSetting("AI.Translation.GeminiUrl", "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent");
                    Sitecore.Diagnostics.Log.Info($"AI Pipeline: Initializing Cloud Translation using {modelName}.", this);
                    return new CloudGeminiTranslationService(apiKey, modelName, geminiUrl);
                }

                // Default to Local
                Sitecore.Diagnostics.Log.Info("AI Pipeline: Initializing Local AI Translation.", this);
                return new LocalAiTranslationService();
            });
        }
    }
}
