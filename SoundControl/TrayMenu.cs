using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace SoundControl
{
    /// <summary>
    /// Меню по правому клику на значке в трее — WPF-меню в стиле Windows 11
    /// (вместо WinForms ContextMenuStrip, который выглядит как Office 2003).
    /// </summary>
    public sealed class TrayMenu
    {
        private readonly App _app;
        private readonly ContextMenu _menu;
        private readonly MenuItem _autostart;
        private readonly MenuItem _update;
        private Window? _host;

        public TrayMenu(App app)
        {
            _app = app;
            _menu = new ContextMenu
            {
                Style = (Style)app.FindResource("W11Menu"),
                Placement = PlacementMode.MousePoint,
            };

            _autostart = Item(L.StartWithWindows, () =>
            {
                bool want = !Autostart.IsEnabled;
                try { Autostart.Set(want); } catch { }
            });
            _update = Item(L.UpdCheck, () => _app.Updater.MenuAction());
            var version = Item($"SoundControl {Updater.CurrentVersionText}", null);
            version.IsEnabled = false;

            _menu.Items.Add(Item(L.MenuSettings, () => _app.ShowSettings()));
            _menu.Items.Add(_autostart);
            _menu.Items.Add(Sep());
            _menu.Items.Add(Item(L.WindowsMixer, () => App.StartProcess("sndvol.exe")));
            _menu.Items.Add(Item(L.SoundSettings, () => App.StartProcess("ms-settings:sound")));
            _menu.Items.Add(Sep());
            _menu.Items.Add(version);
            _menu.Items.Add(_update);
            _menu.Items.Add(Sep());
            _menu.Items.Add(Item(L.Exit, () => _app.Quit()));

            _app.Updater.Changed += () => _update.Header = _app.Updater.MenuText;
        }

        private MenuItem Item(string text, Action? onClick)
        {
            var mi = new MenuItem { Header = text, Style = (Style)_app.FindResource("W11MenuItem") };
            if (onClick != null) mi.Click += (_, _) => onClick();
            return mi;
        }

        private Separator Sep() => new() { Style = (Style)_app.FindResource("W11Separator") };

        public void Show()
        {
            ApplyTheme(IconHelper.TaskbarIsLight());
            _autostart.IsChecked = Autostart.IsEnabled;
            _update.Header = _app.Updater.MenuText;

            // Невидимое окно-хозяин: без своего окна на переднем плане меню из трея
            // не закрывается по клику мимо (классическая проблема значков в трее).
            if (_host == null)
            {
                _host = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                    ShowInTaskbar = false, ShowActivated = true, Topmost = true,
                    Width = 1, Height = 1, Left = -32000, Top = -32000,
                };
                // WS_EX_TOOLWINDOW — не показывать окно-хозяина в Alt+Tab
                _host.SourceInitialized += (_, _) =>
                {
                    var h = new WindowInteropHelper(_host).Handle;
                    SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
                };
                _host.Show();
            }
            _host.Activate();
            SetForegroundWindow(new WindowInteropHelper(_host).Handle);

            _menu.PlacementTarget = _host;
            _menu.IsOpen = true;
        }

        /// <summary>Открыть меню для скриншота README (тёмная тема, автозапуск включён) и вернуть его.</summary>
        internal ContextMenu OpenForScreenshot(Window host)
        {
            ApplyTheme(light: false);
            _autostart.IsChecked = true;
            _update.Header = L.UpdCheck;
            _menu.PlacementTarget = host;
            _menu.Placement = PlacementMode.Relative;
            _menu.IsOpen = true;
            return _menu;
        }

        private void ApplyTheme(bool light)
        {
            static SolidColorBrush B(uint argb) => new(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            var r = _menu.Resources;
            if (light)
            {
                r["MenuBg"] = B(0xFFF9F9F9);
                r["MenuBorder"] = B(0x1F000000);
                r["MenuFg"] = B(0xE4000000);
                r["MenuFgDim"] = B(0x72000000);
                r["MenuHover"] = B(0x0A000000);
                r["MenuSep"] = B(0x14000000);
            }
            else
            {
                r["MenuBg"] = B(0xFF2C2C2C);
                r["MenuBorder"] = B(0x33000000);
                r["MenuFg"] = B(0xFFFFFFFF);
                r["MenuFgDim"] = B(0x78FFFFFF);
                r["MenuHover"] = B(0x0FFFFFFF);
                r["MenuSep"] = B(0x15FFFFFF);
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int index, int value);
    }
}
