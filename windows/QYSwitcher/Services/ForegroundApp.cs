using System;
using System.Text;
using QYSwitcher.Core;

namespace QYSwitcher.Services
{
    internal static class ForegroundApp
    {
        /// <summary>Lowercase exe name of the process owning the window, or an empty string when unknown.</summary>
        public static string GetExeName(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return string.Empty;

            uint processId;
            NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
            if (processId == 0) return string.Empty;

            IntPtr process = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (process == IntPtr.Zero) return string.Empty;

            try
            {
                var buffer = new StringBuilder(1024);
                uint size = (uint)buffer.Capacity;
                if (!NativeMethods.QueryFullProcessImageName(process, 0, buffer, ref size))
                    return string.Empty;
                return Settings.NormalizeExeName(buffer.ToString());
            }
            finally
            {
                NativeMethods.CloseHandle(process);
            }
        }

        /// <summary>Process id owning the window, or 0 when unknown.</summary>
        public static int GetProcessId(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return 0;
            uint processId;
            NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
            return (int)processId;
        }
    }

    internal static class LayoutService
    {
        /// <summary>Asks the foreground window's thread to activate the Russian or English keyboard layout.</summary>
        public static bool SwitchTo(TargetLanguage language, IntPtr hwnd)
        {
            if (language != TargetLanguage.Russian && language != TargetLanguage.English) return false;
            if (hwnd == IntPtr.Zero) hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            IntPtr target = FindLayout(language);
            if (target == IntPtr.Zero) return false;

            uint processId;
            uint threadId = NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
            if (threadId != 0 && NativeMethods.GetKeyboardLayout(threadId) == target) return true;

            return NativeMethods.PostMessage(hwnd, NativeMethods.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, target);
        }

        private static IntPtr FindLayout(TargetLanguage language)
        {
            int count = NativeMethods.GetKeyboardLayoutList(0, null);
            if (count <= 0) return IntPtr.Zero;

            var layouts = new IntPtr[count];
            count = NativeMethods.GetKeyboardLayoutList(count, layouts);
            if (count <= 0) return IntPtr.Zero;

            int exactLangId = language == TargetLanguage.Russian ? 0x0419 : 0x0409;
            int primaryLangId = language == TargetLanguage.Russian ? 0x19 : 0x09;
            IntPtr fallback = IntPtr.Zero;

            for (int i = 0; i < count; i++)
            {
                int langId = (int)(layouts[i].ToInt64() & 0xFFFF);
                if (langId == exactLangId) return layouts[i];
                if ((langId & 0x3FF) == primaryLangId && fallback == IntPtr.Zero) fallback = layouts[i];
            }
            return fallback;
        }
    }
}
