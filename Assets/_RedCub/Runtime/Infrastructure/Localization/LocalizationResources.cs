using System;
using System.Globalization;
using RedCub.Application;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace RedCub.Infrastructure
{
    [CreateAssetMenu(menuName="RedCub/Localization Resources")]
    public sealed class LocalizationResources : ScriptableObject
    {
        public StringTable russian, english;
        public Locale russianLocale, englishLocale;
        public ITextCatalog CreateCatalog(string preferenceKey="redcub.settings.language") => new UnityTextCatalog(this, preferenceKey);
    }

    // Direct table references are local player dependencies: no network or first-frame key flash.
    public sealed class UnityTextCatalog : ITextCatalog
    {
        private readonly LocalizationResources resources;
        private readonly string preferenceKey;
        private StringTable table;
        public event Action Changed;
        public LanguageChoice Choice { get; private set; }
        public CultureInfo Culture { get; private set; }
        public UnityTextCatalog(LocalizationResources resources, string preferenceKey)
        {
            this.resources=resources ?? throw new ArgumentNullException(nameof(resources));this.preferenceKey=preferenceKey;
            if(resources.russian==null || resources.english==null || resources.russianLocale==null || resources.englishLocale==null)
                throw new InvalidOperationException("Localization resources are not assigned.");
            int stored=PlayerPrefs.GetInt(preferenceKey,0);
            Choice=Enum.IsDefined(typeof(LanguageChoice),stored)?(LanguageChoice)stored:LanguageChoice.System;
            Resolve();
        }
        private void Resolve()
        {
            bool ru=Choice==LanguageChoice.Russian || (Choice==LanguageChoice.System && UnityEngine.Application.systemLanguage==SystemLanguage.Russian);
            table=ru?resources.russian:resources.english;Culture=CultureInfo.GetCultureInfo(ru?"ru-RU":"en-US");
        }
        public void Select(LanguageChoice choice)
        {
            if(!Enum.IsDefined(typeof(LanguageChoice),choice))throw new ArgumentOutOfRangeException(nameof(choice));
            if(choice==Choice)return;
            Choice=choice;Resolve();PlayerPrefs.SetInt(preferenceKey,(int)choice);PlayerPrefs.Save();Changed?.Invoke();
        }
        public string Text(string key, object arguments=null)
        {
            var entry=table.GetEntry(key);
            if(entry==null || string.IsNullOrWhiteSpace(entry.Value))throw new InvalidOperationException("Missing localization key: "+key);
            return entry.GetLocalizedString(Culture,arguments==null?Array.Empty<object>():new[]{arguments},null);
        }
    }
}
