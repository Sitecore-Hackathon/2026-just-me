using System.Collections.Generic;
using System.Threading.Tasks;

namespace Foundation.AI.Services
{
    public interface ITranslationService
    {
        Task<string> TranslateAsync(string text, string targetLanguageName, string targetLanguageCode, string sourceLanguageName, string sourceLanguageCode);
        Task<IDictionary<string, string>> TranslateBatchAsync(IDictionary<string, string> fields, string targetLanguageName, string targetLanguageCode, string sourceLanguageName, string sourceLanguageCode);
    }
}
