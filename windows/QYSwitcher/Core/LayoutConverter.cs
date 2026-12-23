using System;
using System.Collections.Generic;

namespace QYSwitcher.Core
{
    public enum TargetLanguage
    {
        None,
        Russian,
        English
    }

    public sealed class ConversionResult
    {
        public ConversionResult(string text, bool changed, TargetLanguage language)
        {
            Text = text;
            Changed = changed;
            Language = language;
        }

        public string Text { get; }
        public bool Changed { get; }
        public TargetLanguage Language { get; }
    }

    /// <summary>Maps characters by physical key position between US QWERTY and Russian ЙЦУКЕН.</summary>
    public static class LayoutConverter
    {
        private static readonly Dictionary<char, char> EnToRu = new Dictionary<char, char>();
        private static readonly Dictionary<char, char> RuToEn = new Dictionary<char, char>();

        static LayoutConverter()
        {
            Add('`', 'ё'); Add('~', 'Ё');
            Add('q', 'й'); Add('w', 'ц'); Add('e', 'у'); Add('r', 'к'); Add('t', 'е');
            Add('y', 'н'); Add('u', 'г'); Add('i', 'ш'); Add('o', 'щ'); Add('p', 'з');
            Add('[', 'х'); Add(']', 'ъ');
            Add('Q', 'Й'); Add('W', 'Ц'); Add('E', 'У'); Add('R', 'К'); Add('T', 'Е');
            Add('Y', 'Н'); Add('U', 'Г'); Add('I', 'Ш'); Add('O', 'Щ'); Add('P', 'З');
            Add('{', 'Х'); Add('}', 'Ъ');
            Add('a', 'ф'); Add('s', 'ы'); Add('d', 'в'); Add('f', 'а'); Add('g', 'п');
            Add('h', 'р'); Add('j', 'о'); Add('k', 'л'); Add('l', 'д');
            Add(';', 'ж'); Add('\'', 'э');
            Add('A', 'Ф'); Add('S', 'Ы'); Add('D', 'В'); Add('F', 'А'); Add('G', 'П');
            Add('H', 'Р'); Add('J', 'О'); Add('K', 'Л'); Add('L', 'Д');
            Add(':', 'Ж'); Add('"', 'Э');
            Add('z', 'я'); Add('x', 'ч'); Add('c', 'с'); Add('v', 'м'); Add('b', 'и');
            Add('n', 'т'); Add('m', 'ь');
            Add(',', 'б'); Add('.', 'ю'); Add('/', '.');
            Add('Z', 'Я'); Add('X', 'Ч'); Add('C', 'С'); Add('V', 'М'); Add('B', 'И');
            Add('N', 'Т'); Add('M', 'Ь');
            Add('<', 'Б'); Add('>', 'Ю'); Add('?', ',');
            Add('@', '"'); Add('#', '№'); Add('$', ';'); Add('^', ':'); Add('&', '?');
        }

        private static void Add(char en, char ru)
        {
            EnToRu[en] = ru;
            RuToEn[ru] = en;
        }

        public static bool IsWordLetter(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                   (c >= 'а' && c <= 'я') || (c >= 'А' && c <= 'Я') ||
                   c == 'ё' || c == 'Ё';
        }

        /// <summary>Direction is chosen by which alphabet dominates; Cyrillic goes to English.</summary>
        public static ConversionResult Convert(string text)
        {
            if (string.IsNullOrEmpty(text))
                return new ConversionResult(text ?? string.Empty, false, TargetLanguage.None);

            int cyrillic = 0;
            int latin = 0;
            foreach (char ch in text)
            {
                if ((ch >= 'а' && ch <= 'я') || (ch >= 'А' && ch <= 'Я') || ch == 'ё' || ch == 'Ё') cyrillic++;
                else if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z')) latin++;
            }

            if (cyrillic == 0 && latin == 0)
                return new ConversionResult(text, false, TargetLanguage.None);

            bool toEnglish = cyrillic > latin;
            Dictionary<char, char> map = toEnglish ? RuToEn : EnToRu;
            char[] buffer = text.ToCharArray();
            bool changed = false;

            for (int i = 0; i < buffer.Length; i++)
            {
                char mapped;
                if (map.TryGetValue(buffer[i], out mapped))
                {
                    buffer[i] = mapped;
                    changed = true;
                }
            }

            return new ConversionResult(
                changed ? new string(buffer) : text,
                changed,
                toEnglish ? TargetLanguage.English : TargetLanguage.Russian);
        }
    }
}
