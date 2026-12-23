using System;
using System.Runtime.InteropServices;
using System.Text;
using QYSwitcher.Core;

namespace QYSwitcher.Services
{
    /// <summary>
    /// Global low-level keyboard/mouse hooks. Tracks the word typed into the foreground
    /// window and, on the hotkey, replaces it with the same keys in the other layout
    /// and switches the OS keyboard layout of that window.
    /// </summary>
    internal sealed class KeyboardHookService : IDisposable
    {
        private readonly Func<Settings> _settings;
        private readonly Action<Action> _postToUi;
        private readonly string _ownExeName;
        private readonly TextTracker _tracker = new TextTracker();
        private readonly NativeMethods.LowLevelHookProc _keyboardProc;
        private readonly NativeMethods.LowLevelHookProc _mouseProc;

        private IntPtr _keyboardHook;
        private IntPtr _mouseHook;
        private int _suppressedKeyUp;
        private IntPtr _foregroundHwnd;
        private string _foregroundExe = string.Empty;
        private bool _disposed;

        public KeyboardHookService(Func<Settings> settings, Action<Action> postToUi, string ownExeName)
        {
            _settings = settings;
            _postToUi = postToUi;
            _ownExeName = ownExeName;
            _keyboardProc = KeyboardProc;
            _mouseProc = MouseProc;
        }

        public bool Install(out string error)
        {
            IntPtr module = NativeMethods.GetModuleHandle(null);
            _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, module, 0);
            if (_keyboardHook == IntPtr.Zero)
            {
                error = "Не удалось перехватить клавиатуру (код " + Marshal.GetLastWin32Error() + ").";
                return false;
            }
            _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, module, 0);
            if (_mouseHook == IntPtr.Zero)
            {
                error = "Не удалось перехватить мышь (код " + Marshal.GetLastWin32Error() + ").";
                Uninstall();
                return false;
            }
            error = null;
            return true;
        }

        public void ResetTracker()
        {
            _tracker.Reset();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Uninstall();
        }

        private void Uninstall()
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_disposed)
            {
                bool suppress = false;
                try
                {
                    suppress = HandleKeyboard(wParam.ToInt32(), lParam);
                }
                catch
                {
                    // An exception must never unwind into user32's hook dispatch.
                }
                if (suppress) return (IntPtr)1;
            }
            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_disposed)
            {
                int message = wParam.ToInt32();
                if (message == NativeMethods.WM_LBUTTONDOWN || message == NativeMethods.WM_RBUTTONDOWN ||
                    message == NativeMethods.WM_MBUTTONDOWN || message == NativeMethods.WM_XBUTTONDOWN)
                {
                    _tracker.Reset();
                }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private bool HandleKeyboard(int message, IntPtr lParam)
        {
            var info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
            if ((info.flags & NativeMethods.LLKHF_INJECTED) != 0) return false;

            bool isDown = message == NativeMethods.WM_KEYDOWN || message == NativeMethods.WM_SYSKEYDOWN;
            bool isUp = message == NativeMethods.WM_KEYUP || message == NativeMethods.WM_SYSKEYUP;
            if (!isDown && !isUp) return false;

            int vk = (int)info.vkCode;

            if (isUp)
            {
                if (_suppressedKeyUp == vk)
                {
                    _suppressedKeyUp = 0;
                    return true;
                }
                return false;
            }

            // Auto-repeat of a held hotkey.
            if (_suppressedKeyUp == vk) return true;

            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd != _foregroundHwnd)
            {
                _foregroundHwnd = hwnd;
                _foregroundExe = ForegroundApp.GetExeName(hwnd);
                _tracker.Reset();
            }
            if (hwnd == IntPtr.Zero) return false;

            Settings settings = _settings();
            bool skip = !settings.Enabled || _foregroundExe.Length == 0 ||
                        _foregroundExe == _ownExeName || settings.IsExcluded(_foregroundExe);
            if (skip)
            {
                _tracker.Reset();
                return false;
            }

            bool ctrl = IsDown(NativeMethods.VK_CONTROL);
            bool alt = IsDown(NativeMethods.VK_MENU);
            bool shift = IsDown(NativeMethods.VK_SHIFT);
            bool win = IsDown(NativeMethods.VK_LWIN) || IsDown(NativeMethods.VK_RWIN);

            if (settings.Hotkey.Matches(ctrl, alt, shift, win, vk))
            {
                _suppressedKeyUp = vk;
                IntPtr target = hwnd;
                try
                {
                    _postToUi(() => ConvertNow(target));
                }
                catch
                {
                    // UI is shutting down; the key is still swallowed.
                }
                return true;
            }

            // A modifier pressed on its own (the first half of the hotkey) must keep the tracked word;
            // only a real shortcut with another key invalidates it.
            if (ctrl || alt || win)
            {
                if (!Hotkey.IsModifierKey(vk)) _tracker.Reset();
                return false;
            }

            switch (vk)
            {
                case NativeMethods.VK_BACK:
                    _tracker.OnBackspace();
                    return false;
                case NativeMethods.VK_TAB:
                case NativeMethods.VK_RETURN:
                case NativeMethods.VK_ESCAPE:
                case NativeMethods.VK_DELETE:
                case NativeMethods.VK_INSERT:
                case NativeMethods.VK_HOME:
                case NativeMethods.VK_END:
                case NativeMethods.VK_LEFT:
                case NativeMethods.VK_RIGHT:
                case NativeMethods.VK_UP:
                case NativeMethods.VK_DOWN:
                case NativeMethods.VK_PRIOR:
                case NativeMethods.VK_NEXT:
                case NativeMethods.VK_PROCESSKEY:
                    _tracker.Reset();
                    return false;
            }

            if (Hotkey.IsModifierKey(vk)) return false;

            char ch;
            if (!TryGetTypedChar(vk, info.scanCode, hwnd, out ch))
            {
                _tracker.Reset();
                return false;
            }

            if (LayoutConverter.IsWordLetter(ch))
                _tracker.OnLetter(ch);
            else if (ch == ' ' || char.IsPunctuation(ch) || char.IsSymbol(ch))
                _tracker.OnSeparator(ch);
            else
                _tracker.Reset();
            return false;
        }

        private void ConvertNow(IntPtr expectedHwnd)
        {
            if (_disposed) return;
            Settings settings = _settings();
            if (!settings.Enabled)
            {
                _tracker.Reset();
                return;
            }

            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (expectedHwnd == IntPtr.Zero || hwnd != expectedHwnd)
            {
                _tracker.Reset();
                return;
            }

            string exe = hwnd == _foregroundHwnd ? _foregroundExe : ForegroundApp.GetExeName(hwnd);
            if (exe.Length == 0 || exe == _ownExeName || settings.IsExcluded(exe))
            {
                _tracker.Reset();
                return;
            }

            string word;
            string trailing;
            bool hasTarget = _tracker.TryGetTarget(out word, out trailing);
            _tracker.Reset();
            if (!hasTarget) return;

            ConversionResult result = LayoutConverter.Convert(word);
            if (!result.Changed) return;

            try
            {
                // The user is still holding the hotkey modifiers (Ctrl for Ctrl+Space); release them for the
                // duration of the edit so Backspace is a plain Backspace and not Ctrl+Backspace (delete word).
                var held = ModifierKeys.Held(vk => IsDown(vk));
                InputSender.SendModifierStates(held, true);
                try
                {
                    InputSender.SendBackspaces(word.Length + trailing.Length);
                    InputSender.SendUnicodeText(result.Text + trailing);
                }
                finally
                {
                    InputSender.SendModifierStates(held, false);
                }
                LayoutService.SwitchTo(result.Language, hwnd);
            }
            catch (InvalidOperationException)
            {
                // SendInput was refused (for example the target runs elevated); leave the text untouched.
            }
        }

        private static bool IsDown(int vk)
        {
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private static bool TryGetTypedChar(int vk, uint scanCode, IntPtr hwnd, out char ch)
        {
            ch = '\0';
            if (vk <= 0 || vk > 255) return false;

            var state = new byte[256];
            state[NativeMethods.VK_SHIFT] = IsDown(NativeMethods.VK_SHIFT) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_LSHIFT] = IsDown(NativeMethods.VK_LSHIFT) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_RSHIFT] = IsDown(NativeMethods.VK_RSHIFT) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_CONTROL] = IsDown(NativeMethods.VK_CONTROL) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_LCONTROL] = IsDown(NativeMethods.VK_LCONTROL) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_RCONTROL] = IsDown(NativeMethods.VK_RCONTROL) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_MENU] = IsDown(NativeMethods.VK_MENU) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_LMENU] = IsDown(NativeMethods.VK_LMENU) ? (byte)0x80 : (byte)0;
            state[NativeMethods.VK_RMENU] = IsDown(NativeMethods.VK_RMENU) ? (byte)0x80 : (byte)0;
            if ((NativeMethods.GetKeyState(NativeMethods.VK_CAPITAL) & 1) != 0) state[NativeMethods.VK_CAPITAL] = 0x01;
            state[vk] |= 0x80;

            uint processId;
            uint threadId = NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
            IntPtr layout = NativeMethods.GetKeyboardLayout(threadId);

            var buffer = new StringBuilder(8);
            int result = NativeMethods.ToUnicodeEx((uint)vk, scanCode, state, buffer, buffer.Capacity, 0x4, layout);
            if (result == 1 && buffer.Length == 1)
            {
                ch = buffer[0];
                return true;
            }
            return false;
        }
    }
}
