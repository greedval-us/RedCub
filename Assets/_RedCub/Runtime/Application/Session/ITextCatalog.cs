using System;
using System.Globalization;

namespace RedCub.Application
{
    public enum LanguageChoice { System, Russian, English, Spanish, Portuguese }
    public interface ITextCatalog
    {
        event Action Changed;
        LanguageChoice Choice { get; }
        CultureInfo Culture { get; }
        string Text(string key, object arguments = null);
        void Select(LanguageChoice choice);
    }
}
