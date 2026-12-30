using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PinShot
{
    sealed class Shortcut
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        public const string Default = "Ctrl+Alt+A";
        public const string ClipboardDefault = "Alt+Shift+A";
        public string Value { get; private set; }
        public bool Active { get { return id != 0; } }
        public string Storage { get; private set; }
        readonly Settings settings;
        readonly IntPtr hwnd;
        readonly int firstId;
        int id;

        public Shortcut(IntPtr handle, Settings settings, bool clipboard = false)
        {
            hwnd = handle;
            this.settings = settings;
            firstId = clipboard ? 201 : 101;
            Value = clipboard ? ClipboardDefault : Default;
        }

        public void Load(Shortcut other = null)
        {
            string source;
            Value = settings.LoadHotkey(out source, Value);
            Storage = source;
            if (other != null && other.Value == Value)
            {
                if (source == "default") Value = "Ctrl+Alt+C";
                else throw new Fault("hotkey_conflict", "两个截图快捷键不能相同。");
            }
            Set(Value, false);
        }

        public bool Matches(IntPtr messageId) { return Active && messageId.ToInt32() == id; }

        public void Release()
        {
            if (Active) UnregisterHotKey(hwnd, id);
            id = 0;
        }

        public struct Combination { public uint Mods, Key; public string Text; }

        public static Combination Parse(string text)
        {
            uint mods = 0;
            var parts = text.ToUpperInvariant().Split('+');
            for (int i = 0; i < parts.Length - 1; ++i)
            {
                uint bit = parts[i] == "CTRL" ? 2u : parts[i] == "ALT" ? 1u : parts[i] == "SHIFT" ? 4u : 0;
                if (bit == 0 || (mods & bit) != 0) throw Invalid();
                mods |= bit;
            }
            string key = parts[parts.Length - 1];
            uint code;
            if (key.Length == 1 && ((key[0] >= 'A' && key[0] <= 'Z') || (key[0] >= '0' && key[0] <= '9')))
            {
                if ((mods & 3) == 0) throw Invalid();
                code = key[0];
            }
            else if (key == "PRINTSCREEN" || key == "PRTSC")
            {
                key = "PrintScreen";
                code = (uint)Keys.PrintScreen;
            }
            else
            {
                int f;
                if (!key.StartsWith("F") || !int.TryParse(key.Substring(1), out f) ||
                    f < 1 || f > 24 || f == 12 || key != "F" + f) throw Invalid();
                code = (uint)Keys.F1 + (uint)f - 1;
            }
            return new Combination { Mods = mods, Key = code, Text =
                ((mods & 2) != 0 ? "Ctrl+" : "") + ((mods & 1) != 0 ? "Alt+" : "") +
                ((mods & 4) != 0 ? "Shift+" : "") + key };
        }

        static Fault Invalid()
        {
            return new Fault("invalid_hotkey", "请用 Ctrl 或 Alt 搭配字母、数字，或使用功能键（F12 除外）。");
        }

        public void Set(string input, bool persist)
        {
            var combo = Parse(input);
            if (Active && Value == combo.Text)
            {
                if (persist && Storage == "session") Storage = settings.SaveHotkey(combo.Text);
                return;
            }
            int candidate = id == firstId ? firstId + 1 : firstId;
            if (!RegisterHotKey(hwnd, candidate, combo.Mods | 0x4000, combo.Key))
                throw new Fault("hotkey_unavailable", "快捷键已被占用或不可用，请更换。");
            if (persist) Storage = settings.SaveHotkey(combo.Text);
            Release();
            id = candidate;
            Value = combo.Text;
        }
    }
}
