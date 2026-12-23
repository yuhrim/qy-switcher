using System;
using System.Text;

namespace QYSwitcher.Core
{
    /// <summary>
    /// Tracks the word the user just typed (and optional separators after it) so the
    /// hotkey can erase and retype it. Any caret movement must call Reset().
    /// </summary>
    public sealed class TextTracker
    {
        private const int MaxLength = 256;
        private const int MaxSeparators = 8;

        private readonly StringBuilder _word = new StringBuilder();
        private readonly StringBuilder _separators = new StringBuilder();
        private string _completedWord;

        public bool IsEmpty
        {
            get { return _word.Length == 0 && _separators.Length == 0 && _completedWord == null; }
        }

        public void Reset()
        {
            _word.Clear();
            _separators.Clear();
            _completedWord = null;
        }

        /// <summary>
        /// Rebuilds the state as if <paramref name="text"/> had just been typed, so that pressing the hotkey
        /// again converts the text that replaced the last word back. Text with a character that is not
        /// tracked (tab, newline, control character) leaves the tracker empty, as typing it would.
        /// </summary>
        public void RestoreTyped(string text)
        {
            if (text == null) return;
            foreach (char c in text)
            {
                if (LayoutConverter.IsWordLetter(c))
                {
                    OnLetter(c);
                }
                else if (c == ' ' || char.IsPunctuation(c) || char.IsSymbol(c))
                {
                    OnSeparator(c);
                }
                else
                {
                    Reset();
                    return;
                }
            }
        }

        public void OnLetter(char c)
        {
            if (_word.Length == 0 && _completedWord != null)
            {
                _completedWord = null;
                _separators.Clear();
            }
            AppendCapped(_word, c);
        }

        /// <summary>Handles a typed space/punctuation character that ends the current word.</summary>
        public void OnSeparator(char c)
        {
            if (_word.Length > 0)
            {
                _completedWord = _word.ToString();
                _word.Clear();
                _separators.Clear();
                _separators.Append(c);
            }
            else if (_completedWord != null)
            {
                if (_separators.Length < MaxSeparators) _separators.Append(c);
                else Reset();
            }
        }

        public void OnBackspace()
        {
            if (_word.Length > 0)
            {
                _word.Length--;
            }
            else if (_separators.Length > 0)
            {
                _separators.Length--;
            }
            else if (_completedWord != null)
            {
                _word.Append(_completedWord);
                _completedWord = null;
                _word.Length--;
            }
            if (_word.Length == 0 && _separators.Length == 0 && _completedWord == null)
                Reset();
        }

        /// <summary>Returns the word to convert and the separators typed after it.</summary>
        public bool TryGetTarget(out string word, out string trailing)
        {
            if (_word.Length > 0)
            {
                word = _word.ToString();
                trailing = string.Empty;
                return true;
            }
            if (_completedWord != null)
            {
                word = _completedWord;
                trailing = _separators.ToString();
                return true;
            }
            word = null;
            trailing = null;
            return false;
        }

        private static void AppendCapped(StringBuilder sb, char c)
        {
            if (sb.Length >= MaxLength) sb.Remove(0, 1);
            sb.Append(c);
        }
    }
}
