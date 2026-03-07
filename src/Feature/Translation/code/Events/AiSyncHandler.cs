using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Foundation.AI.Services;
using Sitecore.Data.Items;
using Sitecore.Events;
using Sitecore.SecurityModel;
using Sitecore.Diagnostics;
using Sitecore.DependencyInjection;
using Sitecore.Data.Managers;
using Sitecore.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Feature.Translation.Events
{
    /// <summary>
    /// Universal AI Pipeline: No static configuration. 
    /// Dynamic Language Discovery + Intrinsic Field Identification + Visual Parity.
    /// Logs to dedicated "Sitecore.AI" logger.
    /// </summary>
    public class AiSyncHandler
    {
        private readonly ITranslationService _translationService;
        private const string LogName = "Sitecore.AI";
        
        // Comprehensive list of Sitecore field types that contain translatable text
        private static readonly string[] TranslatableFieldTypes = 
        { 
            "Single-Line Text", "Rich Text", "Multi-Line Text", "Memo", "html", "text", "Word Document", "RichText", "SingleLine Text", "MultiLine Text"
        };

        public AiSyncHandler()
        {
            _translationService = ServiceLocator.ServiceProvider.GetService<ITranslationService>();
        }

        [ThreadStatic]
        private static bool _isProcessing;

        public void OnItemSaving(object sender, EventArgs args)
        {
            if (_isProcessing) return;

            var item = Event.ExtractParameter(args, 0) as Item;
            if (item == null) return;

            if (!IsAiSyncEnabled(item)) return;

            if (item.Database == null || item.Database.Name != "master") return;

            // Include ALL non-standard, non-shared fields so images/links sync too
            var syncFields = item.Fields
                .Where(f => !f.Name.StartsWith("__") && !f.Shared)
                .ToList();

            if (!syncFields.Any()) return;

            _isProcessing = true;
            try
            {
                var allLanguages = LanguageManager.GetLanguages(item.Database);
                var message = $"AI Pipeline: Processing '{item.Paths.FullPath}' [{item.Language.Name}]. Found {syncFields.Count} potential fields to sync.";
                Log.Info(message, LogName);

                foreach (var language in allLanguages)
                {
                    if (language.Name.Equals(item.Language.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    SyncToLanguage(item, language.Name, syncFields);
                }
            }
            finally
            {
                _isProcessing = false;
            }
        }

        public void OnVersionAdded(object sender, EventArgs args)
        {
            if (_isProcessing) return;

            var item = Event.ExtractParameter(args, 0) as Item;
            if (item == null) 
            {
                Log.Warn("AI Pipeline: item:versionAdded event fired but item was null.", this);
                return;
            }

            // Sitecore 10.4.1 might fire this event before the field values are fully available in the provider cache
            // We'll wait a tiny bit or force a reload if needed, but first let's log the raw state
            Log.Warn($"AI Pipeline Diagnostics: OnVersionAdded for '{item.Paths.FullPath}' [{item.Language.Name}] ver {item.Version}. Sync Enabled: {IsAiSyncEnabled(item)}", this);

            if (!IsAiSyncEnabled(item)) return;

            _isProcessing = true;
            try
            {
                Log.Info($"AI Pipeline: Triggering population for '{item.Paths.FullPath}' [{item.Language.Name}].", LogName);
                PopulateUniversal(item);
            }
            finally
            {
                _isProcessing = false;
            }
        }

        private bool IsAiSyncEnabled(Item item)
        {
            if (item == null) return false;
            
            // Check the field directly by ID to bypass name-mapping issues
            // ID: f5651b1d-9b84-4e38-9b9b-d5b58fe8b2f1 (from EnableAISync.yml)
            var syncFieldId = new Sitecore.Data.ID("{f5651b1d-9b84-4e38-9b9b-d5b58fe8b2f1}");
            var field = item.Fields[syncFieldId];
            
            if (field == null)
            {
                // Fallback to name check
                field = item.Fields["EnableAISync"];
            }

            return field != null && field.Value == "1";
        }

        private bool IsTranslatable(Sitecore.Data.Fields.Field field)
        {
            return TranslatableFieldTypes.Any(t => t.Equals(field.Type, StringComparison.OrdinalIgnoreCase));
        }

        private void PopulateUniversal(Item newItem)
        {
            var sourceItem = GetBestSourceVersion(newItem);
            if (sourceItem == null) 
            {
                return;
            }

            Log.Info($"AI Pipeline: Populating '{newItem.Language.Name}' from '{sourceItem.Language.Name}' for '{newItem.Paths.FullPath}'.", LogName);

            using (new SecurityDisabler())
            {
                newItem.Editing.BeginEdit();
                try
                {
                    var targetLangName = newItem.Language.CultureInfo.EnglishName;
                    var targetLangCode = newItem.Language.Name;
                    var sourceLangName = sourceItem.Language.CultureInfo.EnglishName;
                    var sourceLangCode = sourceItem.Language.Name;
                    
                    var fieldsToTranslate = new Dictionary<string, string>();
                    
                    foreach (Sitecore.Data.Fields.Field field in sourceItem.Fields)
                    {
                        if (field.Name.StartsWith("__") || field.Shared) continue;

                        if (IsTranslatable(field))
                        {
                            if (!string.IsNullOrEmpty(field.Value))
                            {
                                fieldsToTranslate[field.ID.ToString()] = field.Value;
                            }
                        }
                        else
                        {
                            newItem.Fields[field.ID].Value = field.Value;
                        }
                    }

                    if (fieldsToTranslate.Any())
                    {
                        var results = Task.Run(async () => await _translationService.TranslateBatchAsync(fieldsToTranslate, targetLangName, targetLangCode, sourceLangName, sourceLangCode)).GetAwaiter().GetResult();
                        
                        foreach (var result in results)
                        {
                            if (Sitecore.Data.ID.TryParse(result.Key, out var fieldId))
                            {
                                newItem.Fields[fieldId].Value = result.Value;
                            }
                        }
                    }

                    newItem.Editing.EndEdit();
                    Log.Info($"AI Pipeline: Successfully populated '{newItem.Language.Name}' version.", LogName);
                }
                catch (Exception ex)
                {
                    newItem.Editing.CancelEdit();
                    Log.Error($"AI Pipeline: Error populating '{newItem.Language.Name}': {ex.Message}", ex, LogName);
                }
            }
        }

        private void SyncToLanguage(Item sourceItem, string langCode, List<Sitecore.Data.Fields.Field> syncFields)
        {
            var targetLanguage = Sitecore.Globalization.Language.Parse(langCode);
            
            using (new SecurityDisabler())
            {
                // No EventDisabler to ensure caches update
                var targetItem = sourceItem.Database.GetItem(sourceItem.ID, targetLanguage);
                if (targetItem == null || targetItem.Versions.Count == 0)
                {
                    targetItem = sourceItem.Database.GetItem(sourceItem.ID, targetLanguage).Versions.AddVersion();
                }

                if (targetItem == null) return;

                targetItem.Editing.BeginEdit();
                try
                {
                    var targetLangName = targetLanguage.CultureInfo.EnglishName;
                    var targetLangCode = targetLanguage.Name;
                    var sourceLangName = sourceItem.Language.CultureInfo.EnglishName;
                    var sourceLangCode = sourceItem.Language.Name;
                    
                    var fieldsToTranslate = new Dictionary<string, string>();

                    foreach (var field in syncFields)
                    {
                        var targetField = targetItem.Fields[field.ID];
                        bool shouldSync = field.IsModified || string.IsNullOrWhiteSpace(targetField.Value);
                        
                        if (shouldSync)
                        {
                            if (IsTranslatable(field))
                            {
                                if (!string.IsNullOrEmpty(field.Value))
                                {
                                    fieldsToTranslate[field.ID.ToString()] = field.Value;
                                }
                            }
                            else
                            {
                                targetField.Value = field.Value;
                            }
                        }
                    }

                    if (fieldsToTranslate.Any())
                    {
                        Log.Info($"AI Pipeline: Syncing {fieldsToTranslate.Count} fields to '{langCode}'", LogName);
                        var results = Task.Run(async () => await _translationService.TranslateBatchAsync(fieldsToTranslate, targetLangName, targetLangCode, sourceLangName, sourceLangCode)).GetAwaiter().GetResult();
                        
                        foreach (var result in results)
                        {
                            if (Sitecore.Data.ID.TryParse(result.Key, out var fieldId))
                            {
                                targetItem.Fields[fieldId].Value = result.Value;
                            }
                        }
                    }

                    targetItem.Editing.EndEdit();
                }
                catch (Exception ex)
                {
                    targetItem.Editing.CancelEdit();
                    Log.Error($"AI Pipeline: Error syncing to '{langCode}': {ex.Message}", ex, LogName);
                }
            }
        }

        private Item GetBestSourceVersion(Item item)
        {
            var en = Sitecore.Globalization.Language.Parse("en");
            var enItem = item.Database.GetItem(item.ID, en);
            if (enItem != null && enItem.Versions.Count > 0) return enItem;

            return LanguageManager.GetLanguages(item.Database)
                .Select(l => item.Database.GetItem(item.ID, l))
                .FirstOrDefault(i => i != null && i.Versions.Count > 0 && i.Language.Name != item.Language.Name);
        }

        private string Translate(string text, string targetLangName, string targetLangCode, string sourceLangName = "English", string sourceLangCode = "en")
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            
            try 
            {
                return Task.Run(async () => await _translationService.TranslateAsync(text, targetLangName, targetLangCode, sourceLangName, sourceLangCode)).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log.Error($"AI Pipeline: Translation fatal error for '{targetLangName}': {ex.Message}", ex, LogName);
                return null;
            }
        }
    }
}
