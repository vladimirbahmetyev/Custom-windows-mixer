using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace SoundControl
{
    /// <summary>Сочетание клавиш: модификаторы + клавиша. В настройках хранится строкой "Win+Alt+V".</summary>
    public sealed record Hotkey(ModifierKeys Modifiers, Key Key)
    {
        public const string Default = "Win+Alt+V";

        public override string ToString()
        {
            var parts = new List<string>();
            if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            parts.Add(KeyName(Key));
            return string.Join("+", parts);
        }

        private static string KeyName(Key k) => k switch
        {
            >= Key.D0 and <= Key.D9 => ((int)(k - Key.D0)).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => "Num" + (int)(k - Key.NumPad0),
            _ => k.ToString(),
        };

        public static Hotkey? TryParse(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var mods = ModifierKeys.None;
            Key? key = null;
            foreach (var raw in text.Split('+').Select(p => p.Trim()))
            {
                switch (raw.ToLowerInvariant())
                {
                    case "win": mods |= ModifierKeys.Windows; break;
                    case "ctrl": mods |= ModifierKeys.Control; break;
                    case "alt": mods |= ModifierKeys.Alt; break;
                    case "shift": mods |= ModifierKeys.Shift; break;
                    default:
                        if (raw.Length == 1 && char.IsDigit(raw[0])) key = Key.D0 + (raw[0] - '0');
                        else if (raw.StartsWith("Num") && raw.Length == 4 && char.IsDigit(raw[3])) key = Key.NumPad0 + (raw[3] - '0');
                        else if (Enum.TryParse<Key>(raw, true, out var k)) key = k;
                        else return null;
                        break;
                }
            }
            return key is Key kk && mods != ModifierKeys.None ? new Hotkey(mods, kk) : null;
        }

        /// <summary>Клавиши-модификаторы сами по себе сочетанием не считаются.</summary>
        public static bool IsModifierKey(Key k) => k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;
    }

    /// <summary>Глобальный хоткей через RegisterHotKey на скрытом окне сообщений.</summary>
    public sealed class HotkeyService : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int Id = 0x5C01;
        private const uint MOD_NOREPEAT = 0x4000;

        private readonly HwndSource _source;
        private bool _registered;

        public event Action? Pressed;

        public HotkeyService()
        {
            // HWND_MESSAGE (-3): невидимое окно только для сообщений
            _source = new HwndSource(new HwndSourceParameters("SoundControlHotkey") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            _source.AddHook(WndProc);
        }

        /// <summary>Зарегистрировать сочетание (null — выключить). false — сочетание занято другой программой.</summary>
        public bool Register(Hotkey? hotkey)
        {
            Unregister();
            if (hotkey == null) return true;
            // значения ModifierKeys (Alt=1, Control=2, Shift=4, Windows=8) совпадают с MOD_* WinAPI
            _registered = RegisterHotKey(_source.Handle, Id, (uint)hotkey.Modifiers | MOD_NOREPEAT,
                (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key));
            return _registered;
        }

        public void Unregister()
        {
            if (!_registered) return;
            UnregisterHotKey(_source.Handle, Id);
            _registered = false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == Id)
            {
                handled = true;
                Pressed?.Invoke();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            Unregister();
            _source.Dispose();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
