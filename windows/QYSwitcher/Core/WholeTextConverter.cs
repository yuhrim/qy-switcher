using System;
using System.Collections.Generic;

namespace QYSwitcher.Core
{
    /// <summary>
    /// Converts the whole text of a field and remembers the last replacement per field, so that pressing the
    /// hotkey again returns the original text exactly. Majority-based conversion is not an involution for text
    /// with both scripts (for example "hello привет"): the second pass would pick the other direction and
    /// convert the originally-English word instead of restoring it.
    /// </summary>
    public static class WholeTextConverter
    {
        private const int MaxRememberedFields = 16;
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();

        private sealed class Entry
        {
            public string Before;
            public string After;
            public TargetLanguage Language;
            public long Stamp;
        }

        /// <summary>Converts <paramref name="text"/>, or restores the remembered original when it is the last replacement.</summary>
        public static ConversionResult Convert(string key, string text)
        {
            string original;
            TargetLanguage back;
            if (TryRevert(key, text, out original, out back))
                return new ConversionResult(original, true, back);
            return LayoutConverter.Convert(text);
        }

        /// <summary>Remembers a replacement that has just been written into the field.</summary>
        public static void Remember(string key, string before, ConversionResult applied)
        {
            if (key == null || !applied.Changed) return;
            lock (Gate)
            {
                if (!Entries.ContainsKey(key) && Entries.Count >= MaxRememberedFields)
                {
                    string oldestKey = null;
                    long oldest = long.MaxValue;
                    foreach (KeyValuePair<string, Entry> pair in Entries)
                    {
                        if (pair.Value.Stamp < oldest)
                        {
                            oldest = pair.Value.Stamp;
                            oldestKey = pair.Key;
                        }
                    }
                    if (oldestKey != null) Entries.Remove(oldestKey);
                }

                Entries[key] = new Entry
                {
                    Before = before,
                    After = applied.Text,
                    Language = applied.Language,
                    Stamp = DateTime.UtcNow.Ticks
                };
            }
        }

        /// <summary>
        /// Drops the remembered replacement of the field when its text is no longer that replacement
        /// (the user changed the text themselves). A different field's record is left alone.
        /// </summary>
        public static void Forget(string key, string currentText)
        {
            if (key == null) return;
            lock (Gate)
            {
                Entry entry;
                if (Entries.TryGetValue(key, out entry) && !string.Equals(entry.After, currentText, StringComparison.Ordinal))
                    Entries.Remove(key);
            }
        }

        private static bool TryRevert(string key, string text, out string original, out TargetLanguage switchTo)
        {
            original = null;
            switchTo = TargetLanguage.None;
            if (key == null) return false;
            lock (Gate)
            {
                Entry entry;
                if (!Entries.TryGetValue(key, out entry)) return false;
                if (!string.Equals(entry.After, text, StringComparison.Ordinal)) return false;
                original = entry.Before;
                switchTo = entry.Language == TargetLanguage.Russian ? TargetLanguage.English : TargetLanguage.Russian;
                return entry.Before != null;
            }
        }
    }
}
