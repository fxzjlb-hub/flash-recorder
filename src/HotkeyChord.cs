using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Input;

namespace FlashRecorder
{
    [Flags]
    public enum HotModifiers : uint
    {
        None = 0,
        Alt = 1,
        Control = 2,
        Shift = 4,
        Windows = 8
    }

    /// <summary>A single global hotkey combination (modifiers + one non-modifier key).</summary>
    public sealed class HotkeyChord
    {
        public HotModifiers Modifiers { get; private set; }
        public Key Key { get; private set; }

        private static readonly HashSet<Key> AllowedKeys = BuildAllowedKeys();

        public HotkeyChord(HotModifiers modifiers, Key key)
        {
            Modifiers = modifiers;
            Key = key;
        }

        private static HashSet<Key> BuildAllowedKeys()
        {
            HashSet<Key> set = new HashSet<Key>();
            for (int i = 0; i < 26; i++) set.Add(Key.A + i);
            for (int i = 0; i < 10; i++) set.Add(Key.D0 + i);
            for (int i = 0; i < 24; i++) set.Add(Key.F1 + i);
            Key[] extra = new Key[] {
                Key.Space, Key.PrintScreen, Key.Pause, Key.Insert, Key.Delete, Key.Home, Key.End,
                Key.PageUp, Key.PageDown, Key.Up, Key.Down, Key.Left, Key.Right
            };
            foreach (Key k in extra) set.Add(k);
            return set;
        }

        public static bool IsAllowedKey(Key key)
        {
            return AllowedKeys.Contains(key);
        }

        public static bool IsModifierKey(Key key)
        {
            return key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin
                || key == Key.System || key == Key.None;
        }

        public static bool IsFunctionKey(Key key)
        {
            return key >= Key.F1 && key <= Key.F24;
        }

        public static HotkeyChord FromInput(Key key, ModifierKeys modifiers)
        {
            HotModifiers m = HotModifiers.None;
            if ((modifiers & ModifierKeys.Control) != 0) m |= HotModifiers.Control;
            if ((modifiers & ModifierKeys.Alt) != 0) m |= HotModifiers.Alt;
            if ((modifiers & ModifierKeys.Shift) != 0) m |= HotModifiers.Shift;
            if ((modifiers & ModifierKeys.Windows) != 0) m |= HotModifiers.Windows;
            return new HotkeyChord(m, key);
        }

        public uint NativeModifiers
        {
            get { return (uint)Modifiers; }
        }

        public uint VirtualKey
        {
            get { return (uint)KeyInterop.VirtualKeyFromKey(Key); }
        }

        public bool SameAs(HotkeyChord other)
        {
            return other != null && Modifiers == other.Modifiers && Key == other.Key;
        }

        public string ToStorageString()
        {
            StringBuilder sb = new StringBuilder();
            if ((Modifiers & HotModifiers.Control) != 0) sb.Append("Ctrl+");
            if ((Modifiers & HotModifiers.Alt) != 0) sb.Append("Alt+");
            if ((Modifiers & HotModifiers.Shift) != 0) sb.Append("Shift+");
            if ((Modifiers & HotModifiers.Windows) != 0) sb.Append("Win+");
            sb.Append(KeyToken(Key));
            return sb.ToString();
        }

        public string ToDisplayString()
        {
            List<string> parts = new List<string>();
            if ((Modifiers & HotModifiers.Control) != 0) parts.Add("Ctrl");
            if ((Modifiers & HotModifiers.Alt) != 0) parts.Add("Alt");
            if ((Modifiers & HotModifiers.Shift) != 0) parts.Add("Shift");
            if ((Modifiers & HotModifiers.Windows) != 0) parts.Add("Win");
            parts.Add(KeyLabel(Key));
            return string.Join(" + ", parts.ToArray());
        }

        public static HotkeyChord ParseOrDefault(string text, HotkeyChord fallback)
        {
            HotkeyChord parsed;
            if (TryParse(text, out parsed)) return parsed;
            return fallback;
        }

        public static bool TryParse(string text, out HotkeyChord chord)
        {
            chord = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            HotModifiers mods = HotModifiers.None;
            Key key = Key.None;
            foreach (string raw in parts)
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (t.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || t.Equals("Control", StringComparison.OrdinalIgnoreCase)) { mods |= HotModifiers.Control; continue; }
                if (t.Equals("Alt", StringComparison.OrdinalIgnoreCase)) { mods |= HotModifiers.Alt; continue; }
                if (t.Equals("Shift", StringComparison.OrdinalIgnoreCase)) { mods |= HotModifiers.Shift; continue; }
                if (t.Equals("Win", StringComparison.OrdinalIgnoreCase) || t.Equals("Windows", StringComparison.OrdinalIgnoreCase)) { mods |= HotModifiers.Windows; continue; }
                if (key != Key.None) return false;
                Key parsedKey;
                if (!TryParseKeyToken(t, out parsedKey)) return false;
                key = parsedKey;
            }
            if (key == Key.None) return false;
            chord = new HotkeyChord(mods, key);
            return true;
        }

        private static string KeyToken(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9) return "D" + (key - Key.D0);
            return key.ToString();
        }

        private static bool TryParseKeyToken(string token, out Key key)
        {
            key = Key.None;
            if (token.Length == 1)
            {
                char c = char.ToUpperInvariant(token[0]);
                if (c >= 'A' && c <= 'Z') { key = Key.A + (c - 'A'); return true; }
                if (c >= '0' && c <= '9') { key = Key.D0 + (c - '0'); return true; }
            }
            if ((token.StartsWith("D", StringComparison.OrdinalIgnoreCase) && token.Length == 2 && token[1] >= '0' && token[1] <= '9'))
            {
                key = Key.D0 + (token[1] - '0');
                return true;
            }
            if (token.StartsWith("F", StringComparison.OrdinalIgnoreCase))
            {
                int num;
                if (int.TryParse(token.Substring(1), out num) && num >= 1 && num <= 24)
                {
                    key = Key.F1 + (num - 1);
                    return true;
                }
            }
            if (token.Equals("PrintScreen", StringComparison.OrdinalIgnoreCase) || token.Equals("Print", StringComparison.OrdinalIgnoreCase)) { key = Key.PrintScreen; return true; }
            if (token.Equals("Space", StringComparison.OrdinalIgnoreCase)) { key = Key.Space; return true; }
            string[] names = new string[] { "Pause", "Insert", "Delete", "Home", "End", "PageUp", "PageDown", "Up", "Down", "Left", "Right" };
            foreach (string n in names)
            {
                if (token.Equals(n, StringComparison.OrdinalIgnoreCase))
                {
                    key = (Key)Enum.Parse(typeof(Key), n, true);
                    return IsAllowedKey(key);
                }
            }
            return false;
        }

        private static string KeyLabel(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            switch (key)
            {
                case Key.PrintScreen: return "Print Screen";
                case Key.PageUp: return "Page Up";
                case Key.PageDown: return "Page Down";
                case Key.Up: return "↑";
                case Key.Down: return "↓";
                case Key.Left: return "←";
                case Key.Right: return "→";
                default: return key.ToString();
            }
        }
    }
}
