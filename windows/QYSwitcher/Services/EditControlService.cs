using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using QYSwitcher.Core;

namespace QYSwitcher.Services
{
    /// <summary>
    /// Whole-field conversion for a plain Win32 Edit control (Notepad, dialog text boxes): reads and replaces
    /// its text with WM_GETTEXT / WM_SETTEXT. Exact and independent of UI Automation providers.
    /// Restricted to the "Edit" class: a rich-text or document control (RichEdit, WordPad) would lose its
    /// formatting on WM_SETTEXT.
    /// </summary>
    internal static class EditControlService
    {
        public const int MaxTextLength = 4000;
        private const uint TimeoutMs = 500;
        private const int RestoreAttempts = 6;
        private const int RestoreDelayMs = 40;

        /// <summary>
        /// Returns true when the focused window of the foreground window's thread is a writable plain Edit
        /// control, including "nothing to convert". Returns false when it is any other control, or the control
        /// did not answer.
        /// </summary>
        public static bool TryConvert(IntPtr foregroundHwnd, out TargetLanguage language, out Action restore)
        {
            language = TargetLanguage.None;
            restore = null;
            IntPtr edit = FindFocusedEdit(foregroundHwnd);
            if (edit == IntPtr.Zero) return false;

            var className = new StringBuilder(64);
            if (NativeMethods.GetClassName(edit, className, className.Capacity) <= 0) return false;
            if (!string.Equals(className.ToString(), "Edit", StringComparison.OrdinalIgnoreCase)) return false;

            // A password or read-only Edit is handled (left untouched): falling back to Backspace and retyping
            // keys would act on a field the user cannot edit.
            long style = NativeMethods.GetWindowLongPtr(edit, NativeMethods.GWL_STYLE).ToInt64();
            if ((style & NativeMethods.ES_PASSWORD) != 0 || (style & NativeMethods.ES_READONLY) != 0) return true;

            string text = ReadText(edit);
            if (text == null) return false;

            IntPtr ignored;
            IntPtr returned;
            string key = "edit:" + edit.ToInt64();
            ConversionResult converted = WholeTextConverter.Convert(key, text);
            if (!converted.Changed)
            {
                WholeTextConverter.Forget(key, text);
                return true;
            }

            // The user may have typed or switched fields while the messages above were in flight: write only
            // into the same edit of the same foreground window, and only if its text is still what was converted.
            if (NativeMethods.GetForegroundWindow() != foregroundHwnd || FindFocusedEdit(foregroundHwnd) != edit) return false;
            if (!string.Equals(ReadText(edit), text, StringComparison.Ordinal)) return false;

            // WM_SETTEXT drops the caret to the start of the text: read the selection first and put it back
            // afterwards, so the cursor stays where the user left it. The restore runs after the keyboard
            // layout switch (the caller invokes it there), because changing the layout can reset the caret
            // in some applications; it re-checks the field and retries until the selection sticks.
            CaretRange? selection = ReadSelection(edit);
            if (!selection.HasValue) selection = new CaretRange(0, 0);

            returned = NativeMethods.SendMessageTimeout(edit, NativeMethods.WM_SETTEXT, IntPtr.Zero,
                converted.Text, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
            if (returned == IntPtr.Zero) return false;

            CaretRange caret = CaretRange.Clamp(selection.Value.Start, selection.Value.End, converted.Text.Length);
            string newText = converted.Text;
            IntPtr target = edit;
            restore = () => CaretRestoreLoop.Run(caret,
                () => ReadSelection(target),
                range => SetSelection(target, range),
                () => NativeMethods.GetForegroundWindow() == foregroundHwnd &&
                      FindFocusedEdit(foregroundHwnd) == target &&
                      string.Equals(ReadText(target), newText, StringComparison.Ordinal),
                RestoreAttempts, RestoreDelayMs, Thread.Sleep);

            WholeTextConverter.Remember(key, text, converted);
            language = converted.Language;
            return true;
        }

        /// <summary>Selection offsets of the edit; null when the control did not answer.</summary>
        private static CaretRange? ReadSelection(IntPtr edit)
        {
            IntPtr result;
            if (NativeMethods.SendMessageTimeout(edit, NativeMethods.EM_GETSEL, IntPtr.Zero, IntPtr.Zero,
                    NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out result) == IntPtr.Zero) return null;
            // lResult packs the start offset in the low word and the end offset in the high word.
            long packed = result.ToInt64();
            int start = (int)(packed & 0xFFFF);
            int end = (int)((packed >> 16) & 0xFFFF);
            return CaretRange.Normalize(new CaretRange(start, end));
        }

        private static void SetSelection(IntPtr edit, CaretRange range)
        {
            IntPtr ignored;
            NativeMethods.SendMessageTimeout(edit, NativeMethods.EM_SETSEL, new IntPtr(range.Start),
                new IntPtr(range.End), NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
        }

        /// <summary>The edit's text, or null when it did not answer or is too long.</summary>
        private static string ReadText(IntPtr edit)
        {
            IntPtr ignored;
            IntPtr returned = NativeMethods.SendMessageTimeout(edit, NativeMethods.WM_GETTEXTLENGTH, IntPtr.Zero,
                IntPtr.Zero, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
            if (returned == IntPtr.Zero) return null;
            int length = ignored.ToInt32();
            if (length < 0 || length > MaxTextLength) return null;

            var buffer = new StringBuilder(length + 2);
            returned = NativeMethods.SendMessageTimeout(edit, NativeMethods.WM_GETTEXT, new IntPtr(length + 1),
                buffer, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
            if (returned == IntPtr.Zero) return null;
            return buffer.ToString();
        }

        private static IntPtr FindFocusedEdit(IntPtr foregroundHwnd)
        {
            uint processId;
            uint threadId = NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out processId);
            if (threadId == 0) return IntPtr.Zero;

            var info = new NativeMethods.GUITHREADINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO));
            if (!NativeMethods.GetGUIThreadInfo(threadId, ref info)) return IntPtr.Zero;
            if (info.hwndFocus == IntPtr.Zero) return IntPtr.Zero;
            if (NativeMethods.GetAncestor(info.hwndFocus, NativeMethods.GA_ROOT) != foregroundHwnd) return IntPtr.Zero;
            return info.hwndFocus;
        }
    }
}
