using System;

namespace QYSwitcher.Core
{
    /// <summary>
    /// Puts the selection back into a field and keeps checking it. Applications may move the caret
    /// themselves a moment after the text or the keyboard layout changes, so a single write right after
    /// the replacement is not always the last word: the loop re-applies the selection until the field
    /// reports it back, the text is no longer the converted one (the user typed), or the attempts run out.
    /// </summary>
    public static class CaretRestoreLoop
    {
        /// <summary>Returns the number of times the selection was applied.</summary>
        public static int Run(CaretRange target, Func<CaretRange?> read, Action<CaretRange> apply,
            Func<bool> stillValid, int attempts, int delayMs, Action<int> sleep)
        {
            int applied = 0;
            while (applied < attempts)
            {
                bool valid;
                try
                {
                    valid = stillValid();
                }
                catch (Exception)
                {
                    return applied;
                }
                if (!valid) return applied;

                CaretRange? current = null;
                try
                {
                    current = read();
                }
                catch (Exception)
                {
                    current = null;
                }
                if (current.HasValue && current.Value.SameAs(target)) return applied;

                try
                {
                    apply(target);
                }
                catch (Exception)
                {
                    // A provider that refuses the selection: try again until the attempts run out.
                }
                applied++;
                if (applied < attempts && delayMs > 0 && sleep != null) sleep(delayMs);
            }
            return applied;
        }
    }
}
