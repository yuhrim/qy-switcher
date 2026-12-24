using System;
using System.Collections.Generic;
using System.IO;
using QYSwitcher.Core;

namespace QYSwitcher.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();

        private static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            ConverterTests();
            HotkeyTests();
            TextTrackerTests();
            RestoreTests();
            WholeTextTests();
            CaretRangeTests();
            CaretRestoreLoopTests();
            SettingsTests();
            ModifierKeysTests();

            foreach (string failure in Failures) Console.WriteLine("FAIL " + failure);
            Console.WriteLine("Passed " + _passed + ", failed " + Failures.Count);
            return Failures.Count == 0 ? 0 : 1;
        }

        private static void Check(string name, bool condition, string details = null)
        {
            if (condition) _passed++;
            else Failures.Add(details == null ? name : name + " (" + details + ")");
        }

        private static void Eq<T>(string name, T expected, T actual)
        {
            Check(name, EqualityComparer<T>.Default.Equals(expected, actual),
                "expected <" + expected + "> got <" + actual + ">");
        }

        private static void ConverterTests()
        {
            ConversionResult r = LayoutConverter.Convert("ghbdtn vbh");
            Eq("en->ru text", "привет мир", r.Text);
            Eq("en->ru language", TargetLanguage.Russian, r.Language);
            Check("en->ru changed", r.Changed);

            Eq("en->ru case+punct", "Привет, мир!", LayoutConverter.Convert("Ghbdtn? vbh!").Text);
            Eq("en->ru comma key maps to be", "Приветб мир!", LayoutConverter.Convert("Ghbdtn, vbh!").Text);
            Eq("en->ru uppercase", "ПРИВЕТ", LayoutConverter.Convert("GHBDTN").Text);
            Eq("en->ru digits", "123 фис", LayoutConverter.Convert("123 abc").Text);

            r = LayoutConverter.Convert("Руддщ");
            Eq("ru->en text", "Hello", r.Text);
            Eq("ru->en language", TargetLanguage.English, r.Language);
            Check("ru->en changed", r.Changed);
            Eq("ru->en lowercase", "ghbdtn vbh", LayoutConverter.Convert("привет мир").Text);
            Eq("ru->en test", "test", LayoutConverter.Convert("еуые").Text);

            Eq("yo from tilde", "приветЁ", LayoutConverter.Convert("ghbdtn~").Text);
            Eq("yo from backtick", "приветё", LayoutConverter.Convert("ghbdtn`").Text);
            Eq("tilde from Yo", "ghbdtn~", LayoutConverter.Convert("приветЁ").Text);
            Eq("backtick from yo", "ghbdtn`", LayoutConverter.Convert("приветё").Text);
            Eq("yo uppercase maps to tilde", "GHBDTN~", LayoutConverter.Convert("ПРИВЕТЁ").Text);
            Eq("question mark", "привет,", LayoutConverter.Convert("ghbdtn?").Text);
            Eq("at sign", "ф\"и", LayoutConverter.Convert("a@b").Text);

            r = LayoutConverter.Convert("!?");
            Check("punctuation only unchanged", !r.Changed && r.Language == TargetLanguage.None && r.Text == "!?");
            r = LayoutConverter.Convert("12345");
            Check("digits only unchanged", !r.Changed && r.Language == TargetLanguage.None);
            r = LayoutConverter.Convert("");
            Check("empty unchanged", !r.Changed && r.Language == TargetLanguage.None && r.Text == "");
            r = LayoutConverter.Convert(null);
            Check("null unchanged", !r.Changed && r.Text == "");

            Eq("majority latin", "привет привет", LayoutConverter.Convert("ghbdtn привет").Text);
            Eq("majority cyrillic", "ab ghbdtn", LayoutConverter.Convert("ab привет").Text);

            Check("letter a", LayoutConverter.IsWordLetter('a'));
            Check("letter Ya", LayoutConverter.IsWordLetter('Я'));
            Check("letter yo", LayoutConverter.IsWordLetter('ё'));
            Check("digit is not letter", !LayoutConverter.IsWordLetter('1'));
            Check("dash is not letter", !LayoutConverter.IsWordLetter('-'));
        }

        private static void HotkeyTests()
        {
            Hotkey def = Hotkey.Default;
            Check("default valid", def.IsValid);
            Eq("default string", "Ctrl+Space", def.ToString());
            Check("default matches", def.Matches(true, false, false, false, 0x20));
            Check("default rejects extra alt", !def.Matches(true, true, false, false, 0x20));
            Check("default rejects extra shift", !def.Matches(true, false, true, false, 0x20));
            Check("default rejects no ctrl", !def.Matches(false, false, false, false, 0x20));
            Check("default rejects other key", !def.Matches(true, false, false, false, 0x41));

            var combo = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x7B);
            Eq("three modifiers", "Ctrl+Alt+Shift+F12", combo.ToString());
            Eq("win modifier", "Win+Space", new Hotkey(HotkeyModifiers.Win, 0x20).ToString());
            Check("win matches", new Hotkey(HotkeyModifiers.Win, 0x20).Matches(false, false, false, true, 0x20));

            Check("no modifier invalid", !new Hotkey(HotkeyModifiers.None, 0x20).IsValid);
            Check("zero key invalid", !new Hotkey(HotkeyModifiers.Control, 0).IsValid);
            Check("ctrl as key invalid", !new Hotkey(HotkeyModifiers.Control, 0x11).IsValid);
            Check("lwin as key invalid", !new Hotkey(HotkeyModifiers.Control, 0x5B).IsValid);

            Eq("describe Enter", "Enter", Hotkey.DescribeKey(0x0D));
            Eq("describe F1", "F1", Hotkey.DescribeKey(0x70));
            Eq("describe F24", "F24", Hotkey.DescribeKey(0x87));
            Eq("describe digit", "1", Hotkey.DescribeKey(0x31));
            Eq("describe letter", "A", Hotkey.DescribeKey(0x41));
            Eq("describe space", "Space", Hotkey.DescribeKey(0x20));
            Eq("describe semicolon", ";", Hotkey.DescribeKey(0xBA));
            Eq("describe unknown", "VKFF", Hotkey.DescribeKey(0xFF));

            Check("modifier shift", Hotkey.IsModifierKey(0x10));
            Check("modifier rwin", Hotkey.IsModifierKey(0x5C));
            Check("modifier ralt", Hotkey.IsModifierKey(0xA5));
            Check("space is not modifier", !Hotkey.IsModifierKey(0x20));
        }

        private static void TypeWord(TextTracker tracker, string text)
        {
            foreach (char c in text)
            {
                if (LayoutConverter.IsWordLetter(c)) tracker.OnLetter(c);
                else tracker.OnSeparator(c);
            }
        }

        private static void ExpectTarget(string name, TextTracker tracker, string word, string trailing)
        {
            string w, t;
            bool ok = tracker.TryGetTarget(out w, out t);
            Check(name, ok && w == word && t == trailing, "got <" + (ok ? w + "|" + t : "none") + ">");
        }

        private static void TextTrackerTests()
        {
            var tracker = new TextTracker();
            string w, t;
            Check("empty has no target", !tracker.TryGetTarget(out w, out t));

            tracker.OnLetter('g'); tracker.OnLetter('h'); tracker.OnLetter('b'); tracker.OnLetter('d'); tracker.OnLetter('t'); tracker.OnLetter('n');
            ExpectTarget("word in progress", tracker, "ghbdtn", "");

            tracker.OnSeparator(' ');
            ExpectTarget("word with trailing space", tracker, "ghbdtn", " ");
            tracker.OnSeparator('!');
            ExpectTarget("word with punctuation and space", tracker, "ghbdtn", " !");

            tracker.OnLetter('v'); tracker.OnLetter('b'); tracker.OnLetter('h');
            ExpectTarget("new word replaces completed", tracker, "vbh", "");

            tracker.OnBackspace();
            ExpectTarget("backspace removes letter", tracker, "vb", "");
            tracker.OnBackspace(); tracker.OnBackspace();
            Check("backspaced all letters", !tracker.TryGetTarget(out w, out t));

            tracker = new TextTracker();
            tracker.OnSeparator(' ');
            Check("leading separator ignored", !tracker.TryGetTarget(out w, out t));

            TypeWord(tracker, "abc");
            tracker.OnSeparator(' ');
            tracker.OnBackspace();
            ExpectTarget("backspace over space restores word", tracker, "abc", "");
            tracker.OnBackspace();
            ExpectTarget("backspace continues into word", tracker, "ab", "");
            tracker.Reset();
            Check("reset clears", !tracker.TryGetTarget(out w, out t));

            TypeWord(tracker, "abc");
            for (int i = 0; i < 8; i++) tracker.OnSeparator(' ');
            ExpectTarget("eight separators allowed", tracker, "abc", new string(' ', 8));
            tracker.OnSeparator(' ');
            Check("ninth separator resets", !tracker.TryGetTarget(out w, out t));

            tracker = new TextTracker();
            for (int i = 0; i < 299; i++) tracker.OnLetter('a');
            tracker.OnLetter('z');
            Check("word capped at 256", tracker.TryGetTarget(out w, out t) && w.Length == 256 && w[255] == 'z' && w[0] == 'a',
                "length " + w.Length);

            tracker = new TextTracker();
            TypeWord(tracker, "ghbdtn ");
            Check("tracked sentence converts", tracker.TryGetTarget(out w, out t) && LayoutConverter.Convert(w).Text + t == "привет ");
        }

        private static void RestoreTests()
        {
            string w, t;
            var tracker = new TextTracker();
            Check("fresh tracker is empty", tracker.IsEmpty);
            TypeWord(tracker, "abc");
            Check("typed letters are not empty", !tracker.IsEmpty);
            tracker.Reset();
            Check("reset makes empty", tracker.IsEmpty);

            tracker.RestoreTyped(null);
            Check("null restore keeps empty", tracker.IsEmpty);

            tracker.RestoreTyped("привет");
            ExpectTarget("restored word", tracker, "привет", "");

            tracker.Reset();
            tracker.RestoreTyped("привет ");
            ExpectTarget("restored word with trailing space", tracker, "привет", " ");
            tracker.Reset();
            tracker.RestoreTyped("привет мир ");
            ExpectTarget("restored text ends with last word", tracker, "мир", " ");
            tracker.Reset();
            tracker.RestoreTyped("a\tb");
            Check("untracked character leaves tracker empty", tracker.IsEmpty);
            tracker.Reset();
            tracker.RestoreTyped("Привет, мир!");
            ExpectTarget("restored punctuation ok", tracker, "мир", "!");

            // Fallback toggle: the last typed word is replaced and the tracker restores the inserted text,
            // so the second hotkey press converts it back.
            tracker = new TextTracker();
            TypeWord(tracker, "ghbdtn");
            tracker.OnSeparator(' ');
            ExpectTarget("before first press", tracker, "ghbdtn", " ");
            ConversionResult first = LayoutConverter.Convert("ghbdtn");
            Eq("first press to russian", "привет", first.Text);
            tracker.Reset();
            tracker.RestoreTyped(first.Text + " ");
            ExpectTarget("tracker after replace", tracker, "привет", " ");
            bool ok = tracker.TryGetTarget(out w, out t);
            ConversionResult second = LayoutConverter.Convert(w);
            Check("second press changes back", ok && second.Changed && second.Text == "ghbdtn" && second.Language == TargetLanguage.English);

            // Whole field: every word is converted, and converting the result again restores the original.
            ConversionResult all = LayoutConverter.Convert("ghbdtn vbh!");
            Check("whole text to russian", all.Changed && all.Language == TargetLanguage.Russian && all.Text == "привет мир!", all.Text);
            ConversionResult back = LayoutConverter.Convert(all.Text);
            Check("whole text back to english", back.Changed && back.Language == TargetLanguage.English && back.Text == "ghbdtn vbh!", back.Text);
            ConversionResult digits = LayoutConverter.Convert("12345");
            Check("digits are not convertible", !digits.Changed && digits.Language == TargetLanguage.None);
        }

        private static void WholeTextTests()
        {
            string fieldA = "uia:1:A";
            string fieldB = "uia:1:B";

            ConversionResult first = WholeTextConverter.Convert(fieldA, "ghbdtn vbh");
            Check("whole text converted", first.Changed && first.Language == TargetLanguage.Russian && first.Text == "привет мир", first.Text);
            WholeTextConverter.Remember(fieldA, "ghbdtn vbh", first);

            ConversionResult second = WholeTextConverter.Convert(fieldA, "привет мир");
            Check("second press restores original", second.Changed && second.Language == TargetLanguage.English && second.Text == "ghbdtn vbh", second.Text);
            WholeTextConverter.Remember(fieldA, "привет мир", second);

            ConversionResult third = WholeTextConverter.Convert(fieldA, "ghbdtn vbh");
            Check("third press converts again", third.Changed && third.Text == "привет мир" && third.Language == TargetLanguage.Russian, third.Text);

            // Majority-based conversion alone would not give the original back for mixed text; the remembered
            // replacement does.
            WholeTextConverter.Forget(fieldA, "ghbdtn vbh");
            ConversionResult mixed = WholeTextConverter.Convert(fieldA, "hello привет");
            Check("mixed text converts", mixed.Changed && mixed.Text == "hello ghbdtn" && mixed.Language == TargetLanguage.English, mixed.Text);
            WholeTextConverter.Remember(fieldA, "hello привет", mixed);
            ConversionResult mixedBack = WholeTextConverter.Convert(fieldA, mixed.Text);
            Check("mixed text restored exactly", mixedBack.Changed && mixedBack.Text == "hello привет" && mixedBack.Language == TargetLanguage.Russian, mixedBack.Text);

            // Another field of the same window neither sees nor erases this record.
            ConversionResult fieldB1 = WholeTextConverter.Convert(fieldB, "12345");
            Check("other field digits unchanged", !fieldB1.Changed && fieldB1.Language == TargetLanguage.None);
            WholeTextConverter.Forget(fieldB, "12345");
            ConversionResult fieldB2 = WholeTextConverter.Convert(fieldB, "hello ghbdtn");
            Check("other field is not reverted", fieldB2.Changed && fieldB2.Text == "руддщ привет" && fieldB2.Language == TargetLanguage.Russian, fieldB2.Text);
            WholeTextConverter.Remember(fieldB, "hello ghbdtn", fieldB2);
            ConversionResult stillThere = WholeTextConverter.Convert(fieldA, mixed.Text);
            Check("other field does not evict the record", stillThere.Text == "hello привет" && stillThere.Language == TargetLanguage.Russian, stillThere.Text);

            // A record of another window survives conversions elsewhere (bounded cache, not one slot).
            for (int i = 0; i < 3; i++)
            {
                string other = "edit:" + (100 + i);
                ConversionResult r = WholeTextConverter.Convert(other, "ghbdtn");
                WholeTextConverter.Remember(other, "ghbdtn", r);
            }
            ConversionResult kept = WholeTextConverter.Convert(fieldA, mixed.Text);
            Check("other windows do not evict the record", kept.Text == "hello привет" && kept.Language == TargetLanguage.Russian, kept.Text);

            // Forget drops the record only when the field's text is no longer the remembered replacement.
            WholeTextConverter.Forget(fieldA, mixed.Text);
            ConversionResult kept2 = WholeTextConverter.Convert(fieldA, mixed.Text);
            Check("forget keeps matching text", kept2.Text == "hello привет", kept2.Text);
            WholeTextConverter.Forget(fieldA, "hello ghbdtn!");
            ConversionResult forgotten = WholeTextConverter.Convert(fieldA, mixed.Text);
            Check("forget drops replaced text", forgotten.Text == "руддщ привет", forgotten.Text);
        }

        private static void CaretRangeTests()
        {
            CaretRange c = CaretRange.Clamp(4, 4, 10);
            Check("caret kept at same offset", c.Start == 4 && c.End == 4, c.Start + ":" + c.End);

            c = CaretRange.Clamp(5, 8, 20);
            Check("selection kept", c.Start == 5 && c.End == 8, c.Start + ":" + c.End);

            c = CaretRange.Clamp(30, 30, 10);
            Check("offset past end goes to end", c.Start == 10 && c.End == 10, c.Start + ":" + c.End);

            c = CaretRange.Clamp(-3, 2, 10);
            Check("negative offset goes to start", c.Start == 0 && c.End == 2, c.Start + ":" + c.End);

            c = CaretRange.Clamp(7, 2, 10);
            Check("end before start collapses", c.Start == 7 && c.End == 7, c.Start + ":" + c.End);

            c = CaretRange.Clamp(3, 4, 0);
            Check("empty text clamps to zero", c.Start == 0 && c.End == 0, c.Start + ":" + c.End);

            Check("reversed readback normalizes", CaretRange.Normalize(new CaretRange(8, 5)).SameAs(new CaretRange(5, 8)));
            Check("caret differs from selection", !new CaretRange(5, 5).SameAs(new CaretRange(5, 8)));
            Check("same caret matches", new CaretRange(7, 7).SameAs(new CaretRange(7, 7)));
        }

        private static void CaretRestoreLoopTests()
        {
            CaretRange target = new CaretRange(10, 10);

            // The field is already where it should be: nothing is written.
            int writes = 0;
            int used = CaretRestoreLoop.Run(target, () => (CaretRange?)new CaretRange(10, 10), r => writes++,
                () => true, 6, 40, ms => { });
            Check("loop skips write when caret matches", used == 0 && writes == 0, used + "/" + writes);

            // WM_SETTEXT moved the caret to 0: one write puts it back, the next read confirms it.
            CaretRange field = new CaretRange(0, 0);
            int sleeps = 0;
            used = CaretRestoreLoop.Run(target, () => (CaretRange?)field, r => field = r, () => true, 6, 40, ms => sleeps++);
            Check("loop restores caret once, waits before confirming", used == 1 && field.Start == 10 && sleeps == 1, used + "/" + field.Start + "/" + sleeps);

            // The application resets the caret after the first writes (as after a layout change):
            // the loop keeps going until the selection sticks.
            CaretRange volatileField = new CaretRange(0, 0);
            int resetsLeft = 2;
            used = CaretRestoreLoop.Run(target,
                () => (CaretRange?)volatileField,
                r => { volatileField = resetsLeft-- > 0 ? new CaretRange(1, 1) : r; },
                () => true, 6, 40, ms => { });
            Check("loop retries until caret sticks", used == 3 && volatileField.Start == 10, used + "/" + volatileField.Start);

            // A provider that never reports the target: the attempts run out, no endless loop.
            used = CaretRestoreLoop.Run(target, () => (CaretRange?)new CaretRange(1, 1), r => { }, () => true, 4, 40, ms => { });
            Check("loop stops after attempts", used == 4, used.ToString());

            // The user typed while the caret was being restored: stop at once, do not fight the text.
            writes = 0;
            used = CaretRestoreLoop.Run(target, () => (CaretRange?)new CaretRange(0, 0), r => writes++, () => false, 6, 40, ms => { });
            Check("loop stops when field is no longer ours", used == 0 && writes == 0, used + "/" + writes);

            // A provider that throws on read or write must not escape the loop.
            used = CaretRestoreLoop.Run(target, () => { throw new InvalidOperationException(); }, r => { throw new InvalidOperationException(); },
                () => true, 3, 40, ms => { });
            Check("loop survives provider errors", used == 3, used.ToString());
        }

        private static void SettingsTests()
        {
            Eq("windows path", "chrome.exe", Settings.NormalizeExeName(@"C:\Program Files\Google\Chrome\Application\chrome.exe"));
            Eq("quoted forward path", "app.exe", Settings.NormalizeExeName("\"C:/Program Files/App.EXE\""));
            Eq("bare name gets exe", "notepad.exe", Settings.NormalizeExeName("  Notepad  "));
            Eq("already exe", "firefox.exe", Settings.NormalizeExeName("firefox.exe"));
            Eq("empty name", "", Settings.NormalizeExeName(""));
            Eq("null name", "", Settings.NormalizeExeName(null));

            var s = new Settings { Enabled = false, Hotkey = new Hotkey(HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x7B) };
            Check("add exclusion", s.AddExclusion(@"C:\Apps\Chrome.exe"));
            Check("duplicate exclusion rejected", !s.AddExclusion("chrome"));
            Check("empty exclusion rejected", !s.AddExclusion("   "));
            s.AddExclusion("notepad.exe");
            Check("excluded case-insensitive", s.IsExcluded("CHROME.EXE"));
            Check("excluded without extension", s.IsExcluded("notepad"));
            Check("not excluded", !s.IsExcluded("word.exe"));

            Settings clone = s.Clone();
            clone.Enabled = true;
            clone.AddExclusion("calc.exe");
            Check("clone does not share list", !s.IsExcluded("calc.exe") && s.Exclusions.Count == 2);
            Check("clone does not share enabled", !s.Enabled && clone.Enabled);

            Eq("autostart command", "\"C:\\Program Files\\QYSwitcher\\QYSwitcher.exe\" --autostart",
                Settings.BuildAutostartCommand(@"C:\Program Files\QYSwitcher\QYSwitcher.exe"));

            string dir = Path.Combine(Path.GetTempPath(), "qyswitcher-tests-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "settings.ini");
            try
            {
                Settings missing = Settings.Load(path);
                Check("missing file defaults", missing.Enabled && missing.Hotkey.ToString() == "Ctrl+Space" && missing.Exclusions.Count == 0);

                s.Save(path);
                byte[] bytes = File.ReadAllBytes(path);
                Check("saved without bom", bytes.Length > 0 && bytes[0] == (byte)'[');
                Settings loaded = Settings.Load(path);
                Check("roundtrip enabled", !loaded.Enabled);
                Eq("roundtrip hotkey", "Alt+Shift+F12", loaded.Hotkey.ToString());
                Eq("roundtrip exclusions", 2, loaded.Exclusions.Count);
                Check("roundtrip exclusion value", loaded.IsExcluded("chrome.exe") && loaded.IsExcluded("notepad.exe"));

                File.WriteAllText(path, "[General]\nEnabled=yes\nHotkeyModifiers=abc\nHotkeyVk=999999\n[Exclusions]\nfoo\nBAR.EXE\n; comment\n");
                Settings corrupt = Settings.Load(path);
                Check("corrupt enabled treated false", !corrupt.Enabled);
                Eq("corrupt hotkey falls back", "Ctrl+Space", corrupt.Hotkey.ToString());
                Check("corrupt exclusions still read", corrupt.IsExcluded("foo.exe") && corrupt.IsExcluded("bar.exe") && corrupt.Exclusions.Count == 2);

                File.WriteAllText(path, "[General]\nEnabled=1\nHotkeyModifiers=0\nHotkeyVk=32\n");
                Eq("modifier-less hotkey rejected", "Ctrl+Space", Settings.Load(path).Hotkey.ToString());

                File.WriteAllText(path, "[General]\nEnabled=1\nHotkeyModifiers=1\nHotkeyVk=17\n");
                Eq("modifier as key rejected", "Ctrl+Space", Settings.Load(path).Hotkey.ToString());
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void ModifierKeysTests()
        {
            Eq("8 physical modifiers", 8, ModifierKeys.All.Length);

            Eq("nothing held", 0, ModifierKeys.Held(vk => false).Count);

            // Ctrl+Space is pressed: only Ctrl is physically down and must be lifted around the edit.
            List<ModifierKey> held = ModifierKeys.Held(vk => vk == 0xA2);
            Eq("left ctrl held", 1, held.Count);
            Eq("left ctrl vk", (ushort)0xA2, held[0].VirtualKey);
            Eq("left ctrl scan", (ushort)0x1D, held[0].ScanCode);
            Check("left ctrl not extended", !held[0].Extended);

            held = ModifierKeys.Held(vk => vk == 0xA3 || vk == 0x5C || vk == 0xB7);
            Eq("right ctrl and right win held", 2, held.Count);
            Eq("right ctrl first", (ushort)0xA3, held[0].VirtualKey);
            Eq("right win second", (ushort)0x5C, held[1].VirtualKey);
            Check("right ctrl extended", held[0].Extended);
            Check("right win extended", held[1].Extended);
            Eq("right win scan", (ushort)0x5C, held[1].ScanCode);

            bool threw = false;
            try { ModifierKeys.Held(null); }
            catch (ArgumentNullException) { threw = true; }
            Check("null isDown rejected", threw);
        }
    }
}
