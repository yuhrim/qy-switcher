using System;

namespace QYSwitcher.Core
{
    /// <summary>
    /// Converts the whole text of a field and remembers the last replacement per window, so that pressing the
    /// hotkey again returns the original text exactly. Majority-based conversion is not an involution for text
    /// with both scripts (for example "hello привет"): the second pass would pick the other direction and
    /// convert the originally-English word instead of restoring it.
    /// </summary>
    public static class WholeTextConverter
    {
        private static readonly object Gate = new object();
        private static IntPtr _hwnd;
        private static string _before;
        private static string _after;
        private static TargetLanguage _language;

        /// <summary>Converts <paramref name="text"/>, or restores the remembered original when it is the last replacement.</summary>
        public static ConversionResult Convert(IntPtr hwnd, string text)
        {
            string original;
            TargetLanguage back;
            if (TryRevert(hwnd, text, out original, out back))
                return new ConversionResult(original, true, back);
            return LayoutConverter.Convert(text);
        }

        /// <summary>Remembers a replacement that has just been written into the window.</summary>
        public static void Remember(IntPtr hwnd, string before, ConversionResult applied)
        {
            if (!applied.Changed) return;
            lock (Gate)
            {
                _hwnd = hwnd;
                _before = before;
                _after = applied.Text;
                _language = applied.Language;
            }
        }

        /// <summary>Drops the remembered replacement (the user changed the text themselves).</summary>
        public static void Forget(IntPtr hwnd)
        {
            lock (Gate)
            {
                if (_hwnd == hwnd)
                {
                    _before = null;
                    _after = null;
                }
            }
        }

        private static bool TryRevert(IntPtr hwnd, string text, out string original, out TargetLanguage switchTo)
        {
            original = null;
            switchTo = TargetLanguage.None;
            lock (Gate)
            {
                if (_hwnd != hwnd || _after == null || !string.Equals(_after, text, StringComparison.Ordinal)) return false;
                original = _before;
                switchTo = _language == TargetLanguage.Russian ? TargetLanguage.English : TargetLanguage.Russian;
                return _before != null;
            }
        }
    }
}
