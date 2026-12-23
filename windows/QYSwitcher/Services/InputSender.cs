using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using QYSwitcher.Core;

namespace QYSwitcher.Services
{
    /// <summary>Erases text with Backspace and types text as Unicode characters, independent of the active layout.</summary>
    internal static class InputSender
    {
        public static void SendBackspaces(int count)
        {
            if (count <= 0) return;
            var inputs = new NativeMethods.INPUT[count * 2];
            for (int i = 0; i < count; i++)
            {
                inputs[i * 2] = MakeKey((ushort)NativeMethods.VK_BACK, 0, 0);
                inputs[i * 2 + 1] = MakeKey((ushort)NativeMethods.VK_BACK, 0, NativeMethods.KEYEVENTF_KEYUP);
            }
            Send(inputs);
        }

        /// <summary>
        /// Runs <paramref name="action"/> with the physically held modifiers (typically Ctrl of the hotkey)
        /// released, so the injected keys are not read as shortcuts such as Ctrl+Backspace, then presses them back.
        /// </summary>
        public static void WithModifiersLifted(Action action)
        {
            var held = ModifierKeys.Held(vk => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0);
            SendModifierStates(held, true);
            try
            {
                action();
            }
            finally
            {
                SendModifierStates(held, false);
            }
        }

        /// <summary>Injects a release (keyUp) or a press of the given modifiers, with their real scan codes.</summary>
        public static void SendModifierStates(IList<ModifierKey> keys, bool keyUp)
        {
            if (keys == null || keys.Count == 0) return;
            var inputs = new NativeMethods.INPUT[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                ModifierKey key = keys[i];
                uint flags = (key.Extended ? NativeMethods.KEYEVENTF_EXTENDEDKEY : 0u) |
                             (keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0u);
                inputs[i] = MakeKey(key.VirtualKey, key.ScanCode, flags);
            }
            Send(inputs);
        }

        public static void SendUnicodeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var inputs = new List<NativeMethods.INPUT>(text.Length * 2);
            foreach (char c in text)
            {
                inputs.Add(MakeKey(0, c, NativeMethods.KEYEVENTF_UNICODE));
                inputs.Add(MakeKey(0, c, NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP));
            }
            Send(inputs.ToArray());
        }

        private static NativeMethods.INPUT MakeKey(ushort vk, ushort scan, uint flags)
        {
            var input = new NativeMethods.INPUT();
            input.type = NativeMethods.INPUT_KEYBOARD;
            input.u.ki = new NativeMethods.KEYBDINPUT
            {
                wVk = vk,
                wScan = scan,
                dwFlags = flags
            };
            return input;
        }

        private static void Send(NativeMethods.INPUT[] inputs)
        {
            int size = Marshal.SizeOf(typeof(NativeMethods.INPUT));
            uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, size);
            if (sent != inputs.Length)
                throw new InvalidOperationException("SendInput accepted " + sent + " of " + inputs.Length + " events");
        }
    }
}
