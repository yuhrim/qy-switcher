using System;
using System.Runtime.InteropServices;
using System.Text;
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

        /// <summary>
        /// Returns true when the focused window of the foreground window's thread is a writable plain Edit
        /// control, including "nothing to convert". Returns false when it is any other control, or the control
        /// did not answer.
        /// </summary>
        public static bool TryConvert(IntPtr foregroundHwnd, out TargetLanguage language)
        {
            language = TargetLanguage.None;
            IntPtr edit = FindFocusedEdit(foregroundHwnd);
            if (edit == IntPtr.Zero) return false;

            var className = new StringBuilder(64);
            if (NativeMethods.GetClassName(edit, className, className.Capacity) <= 0) return false;
            if (!string.Equals(className.ToString(), "Edit", StringComparison.OrdinalIgnoreCase)) return false;

            // A password or read-only Edit is handled (left untouched): falling back to Backspace and retyping
            // keys would act on a field the user cannot edit.
            long style = NativeMethods.GetWindowLongPtr(edit, NativeMethods.GWL_STYLE).ToInt64();
            if ((style & NativeMethods.ES_PASSWORD) != 0 || (style & NativeMethods.ES_READONLY) != 0) return true;

            IntPtr ignored;
            IntPtr returned = NativeMethods.SendMessageTimeout(edit, NativeMethods.WM_GETTEXTLENGTH, IntPtr.Zero,
                IntPtr.Zero, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
            if (returned == IntPtr.Zero) return false;
            int length = ignored.ToInt32();
            if (length < 0 || length > MaxTextLength) return false;

            var buffer = new StringBuilder(length + 2);
            returned = NativeMethods.SendMessageTimeout(edit, NativeMethods.WM_GETTEXT, new IntPtr(length + 1),
                buffer, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
            if (returned == IntPtr.Zero) return false;

            string text = buffer.ToString();
            ConversionResult converted = WholeTextConverter.Convert(foregroundHwnd, text);
            if (!converted.Changed)
            {
                WholeTextConverter.Forget(foregroundHwnd);
                return true;
            }

            returned = NativeMethods.SendMessageTimeout(edit, NativeMethods.WM_SETTEXT, IntPtr.Zero,
                converted.Text, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out ignored);
            if (returned == IntPtr.Zero) return false;

            WholeTextConverter.Remember(foregroundHwnd, text, converted);
            language = converted.Language;
            return true;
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
