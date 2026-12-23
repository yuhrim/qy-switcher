using System;
using System.Collections.Generic;

namespace QYSwitcher.Core
{
    public sealed class ModifierKey
    {
        public ModifierKey(ushort virtualKey, ushort scanCode, bool extended)
        {
            VirtualKey = virtualKey;
            ScanCode = scanCode;
            Extended = extended;
        }

        public ushort VirtualKey { get; }
        public ushort ScanCode { get; }
        public bool Extended { get; }
    }

    /// <summary>
    /// Physical modifier keys. They are released while injected input is sent, because the user still holds
    /// the hotkey modifiers and applications would read Backspace as Ctrl+Backspace and delete whole words.
    /// </summary>
    public static class ModifierKeys
    {
        public static readonly ModifierKey[] All =
        {
            new ModifierKey(0xA2, 0x1D, false), // left Ctrl
            new ModifierKey(0xA3, 0x1D, true),  // right Ctrl
            new ModifierKey(0xA4, 0x38, false), // left Alt
            new ModifierKey(0xA5, 0x38, true),  // right Alt
            new ModifierKey(0xA0, 0x2A, false), // left Shift
            new ModifierKey(0xA1, 0x36, true),  // right Shift
            new ModifierKey(0x5B, 0x5B, true),  // left Win
            new ModifierKey(0x5C, 0x5C, true)   // right Win
        };

        public static List<ModifierKey> Held(Func<ushort, bool> isDown)
        {
            if (isDown == null) throw new ArgumentNullException(nameof(isDown));
            var held = new List<ModifierKey>();
            foreach (ModifierKey key in All)
            {
                if (isDown(key.VirtualKey)) held.Add(key);
            }
            return held;
        }
    }
}
