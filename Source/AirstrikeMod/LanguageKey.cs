using System;
using Verse;

namespace AirstrikeMod
{
    /// <summary>Cache key part for translated text: a language switch reloads play data in-process, and dev mode pseudo-translates keys the active language lacks.</summary>
    internal readonly struct LanguageKey : IEquatable<LanguageKey>
    {
        private readonly LoadedLanguage _language;
        private readonly bool _devMode;

        private LanguageKey(LoadedLanguage language, bool devMode)
        {
            _language = language;
            _devMode = devMode;
        }

        public static LanguageKey Current => new(LanguageDatabase.activeLanguage, Prefs.DevMode);

        public bool Equals(LanguageKey other) =>
            ReferenceEquals(_language, other._language) && _devMode == other._devMode;

        public override bool Equals(object obj) => obj is LanguageKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_language, _devMode);
    }
}
