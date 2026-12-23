using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace QYSwitcher.Core
{
    public sealed class Settings
    {
        public bool Enabled { get; set; } = true;
        public Hotkey Hotkey { get; set; } = Hotkey.Default;
        public List<string> Exclusions { get; private set; } = new List<string>();

        public static string DefaultPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "QYSwitcher", "settings.ini");
            }
        }

        public static Settings Load(string path)
        {
            var settings = new Settings();
            if (!File.Exists(path)) return settings;

            string section = string.Empty;
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (section.Equals("General", StringComparison.OrdinalIgnoreCase))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.Enabled = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (key.Equals("HotkeyModifiers", StringComparison.OrdinalIgnoreCase))
                    {
                        int mods;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out mods))
                            settings._pendingModifiers = (HotkeyModifiers)mods;
                    }
                    else if (key.Equals("HotkeyVk", StringComparison.OrdinalIgnoreCase))
                    {
                        int vk;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out vk))
                            settings._pendingVk = vk;
                    }
                }
                else if (section.Equals("Exclusions", StringComparison.OrdinalIgnoreCase))
                {
                    settings.AddExclusion(line);
                }
            }

            if (settings._pendingModifiers.HasValue && settings._pendingVk.HasValue)
            {
                var hotkey = new Hotkey(settings._pendingModifiers.Value, settings._pendingVk.Value);
                if (hotkey.IsValid) settings.Hotkey = hotkey;
            }
            return settings;
        }

        private HotkeyModifiers? _pendingModifiers;
        private int? _pendingVk;

        public void Save(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var lines = new List<string>
            {
                "[General]",
                "Enabled=" + (Enabled ? "1" : "0"),
                "HotkeyModifiers=" + ((int)Hotkey.Modifiers).ToString(CultureInfo.InvariantCulture),
                "HotkeyVk=" + Hotkey.VirtualKey.ToString(CultureInfo.InvariantCulture),
                "[Exclusions]"
            };
            lines.AddRange(Exclusions);
            File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(false));
        }

        public Settings Clone()
        {
            var copy = new Settings { Enabled = Enabled, Hotkey = Hotkey };
            copy.Exclusions.AddRange(Exclusions);
            return copy;
        }

        public bool AddExclusion(string name)
        {
            string normalized = NormalizeExeName(name);
            if (normalized.Length == 0) return false;
            if (Exclusions.Contains(normalized)) return false;
            Exclusions.Add(normalized);
            return true;
        }

        public bool IsExcluded(string processName)
        {
            string normalized = NormalizeExeName(processName);
            return normalized.Length > 0 && Exclusions.Contains(normalized);
        }

        /// <summary>Reduces a path or name to a lowercase exe file name without using OS path rules.</summary>
        public static string NormalizeExeName(string input)
        {
            if (input == null) return string.Empty;
            string s = input.Trim().Trim('"').Trim();
            if (s.Length == 0) return string.Empty;
            int slash = Math.Max(s.LastIndexOf('\\'), s.LastIndexOf('/'));
            if (slash >= 0 && slash < s.Length - 1) s = s.Substring(slash + 1);
            s = s.Trim().ToLowerInvariant();
            if (s.Length == 0) return string.Empty;
            if (!s.EndsWith(".exe", StringComparison.Ordinal)) s += ".exe";
            return s;
        }

        public static string BuildAutostartCommand(string exePath)
        {
            return "\"" + exePath + "\" --autostart";
        }
    }
}
