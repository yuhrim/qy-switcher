using System;
using System.Collections.Generic;
using System.Text;

namespace QYSwitcher.Core
{
    [Flags]
    public enum HotkeyModifiers
    {
        None = 0,
        Control = 1,
        Alt = 2,
        Shift = 4,
        Win = 8
    }

    public sealed class Hotkey
    {
        public const int VkSpace = 0x20;
        public const int VkEscape = 0x1B;

        private static readonly Dictionary<int, string> SpecialNames = new Dictionary<int, string>
        {
            { 0x08, "Backspace" }, { 0x09, "Tab" }, { 0x0D, "Enter" }, { 0x13, "Pause" },
            { 0x14, "CapsLock" }, { 0x1B, "Esc" }, { 0x20, "Space" }, { 0x21, "PageUp" },
            { 0x22, "PageDown" }, { 0x23, "End" }, { 0x24, "Home" }, { 0x25, "Left" },
            { 0x26, "Up" }, { 0x27, "Right" }, { 0x28, "Down" }, { 0x2C, "PrintScreen" },
            { 0x2D, "Insert" }, { 0x2E, "Delete" }, { 0x90, "NumLock" }, { 0x91, "ScrollLock" },
            { 0xBA, ";" }, { 0xBB, "=" }, { 0xBC, "," }, { 0xBD, "-" }, { 0xBE, "." },
            { 0xBF, "/" }, { 0xC0, "`" }, { 0xDB, "[" }, { 0xDC, "\\" }, { 0xDD, "]" }, { 0xDE, "'" },
            { 0x6A, "Num*" }, { 0x6B, "Num+" }, { 0x6D, "Num-" }, { 0x6E, "Num." }, { 0x6F, "Num/" }
        };

        public Hotkey(HotkeyModifiers modifiers, int virtualKey)
        {
            Modifiers = modifiers;
            VirtualKey = virtualKey;
        }

        public HotkeyModifiers Modifiers { get; }
        public int VirtualKey { get; }

        public static Hotkey Default
        {
            get { return new Hotkey(HotkeyModifiers.Control, VkSpace); }
        }

        public bool IsValid
        {
            get
            {
                if (VirtualKey <= 0 || Modifiers == HotkeyModifiers.None) return false;
                return !IsModifierKey(VirtualKey);
            }
        }

        public static bool IsModifierKey(int vk)
        {
            return vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x5B || vk == 0x5C ||
                   vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 || vk == 0xA4 || vk == 0xA5;
        }

        public bool Matches(bool ctrl, bool alt, bool shift, bool win, int virtualKey)
        {
            if (virtualKey != VirtualKey) return false;
            return HasControl == ctrl && HasAlt == alt && HasShift == shift && HasWin == win;
        }

        public bool HasControl { get { return (Modifiers & HotkeyModifiers.Control) != 0; } }
        public bool HasAlt { get { return (Modifiers & HotkeyModifiers.Alt) != 0; } }
        public bool HasShift { get { return (Modifiers & HotkeyModifiers.Shift) != 0; } }
        public bool HasWin { get { return (Modifiers & HotkeyModifiers.Win) != 0; } }

        public override string ToString()
        {
            var sb = new StringBuilder();
            if (HasControl) sb.Append("Ctrl+");
            if (HasAlt) sb.Append("Alt+");
            if (HasShift) sb.Append("Shift+");
            if (HasWin) sb.Append("Win+");
            sb.Append(DescribeKey(VirtualKey));
            return sb.ToString();
        }

        public static string DescribeKey(int vk)
        {
            string name;
            if (SpecialNames.TryGetValue(vk, out name)) return name;
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x70 + 1);
            if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60);
            return "VK" + vk.ToString("X2");
        }
    }
}
