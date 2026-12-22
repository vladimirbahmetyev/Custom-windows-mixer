using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Forms = System.Windows.Forms;

namespace SoundControl
{
    public partial class App : Application
    {
        private Mutex? _singleInstance;
        private Forms.NotifyIcon? _tray;
        private FlyoutWindow? _flyout;
        private DispatcherTimer? _trayTimer;
        private MMDeviceEnumerator? _trayEnumerator;
        private int _trayLevel = -1;
        private bool _trayLight;

        public bool IsExiting { get; private set; }
        public AudioService Audio { get; } = new();
        public AppSettings Settings { get; private set; } = AppSettings.Load();

        protected override void OnStartup(StartupEventArgs e)
        {
            // SoundControl.exe --screenshots <папка> — скриншоты для README (демо-данные, английский)
            int shot = Array.IndexOf(e.Args, "--screenshots");
            if (shot >= 0)
            {
                System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en-US");
                Screenshots.Run(this, shot + 1 < e.Args.Length ? e.Args[shot + 1] : "docs");
                return;
            }

            _singleInstance = new Mutex(true, @"Local\SoundControl.SingleInstance", out bool created);
            if (!created)
            {
                Shutdown();
                return;
            }

            base.OnStartup(e);
            Autostart.RefreshPathIfEnabled();

            _flyout = new FlyoutWindow(this);

            _tray = new Forms.NotifyIcon
            {
                Text = "SoundControl",
                Visible = true,
            };
            _trayMenu = new TrayMenu(this);
            _tray.MouseClick += (_, args) =>
            {
                if (args.Button == Forms.MouseButtons.Left) _flyout.Toggle();
            };
            _tray.MouseUp += (_, args) =>
            {
                if (args.Button == Forms.MouseButtons.Right) { _flyout.HideIfOpen(); _trayMenu.Show(); }
            };

            _trayEnumerator = new MMDeviceEnumerator();
            UpdateTrayIcon();
            _trayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _trayTimer.Tick += (_, _) => UpdateTrayIcon();
            _trayTimer.Start();

            _hotkeys = new HotkeyService();
            _hotkeys.Pressed += () => _flyout.Toggle();
            ApplyHotkey();

            if (Updater.UpdatedFrom() is string prev)
                Notify(L.UpdatedFromTo(prev, Updater.CurrentVersionText));
            Updater.Start();
        }

        private HotkeyService? _hotkeys;

        /// <summary>false — сочетание из настроек занято другой программой.</summary>
        public bool HotkeyOk { get; private set; } = true;

        /// <summary>Зарегистрировать хоткей из настроек заново.</summary>
        public void ApplyHotkey()
        {
            if (_hotkeys != null) HotkeyOk = _hotkeys.Register(Hotkey.TryParse(Settings.Hotkey));
        }

        /// <summary>Снять хоткей на время записи нового сочетания (иначе нажатие откроет/закроет микшер).</summary>
        public void SuspendHotkey() => _hotkeys?.Unregister();

        public Updater Updater => _updater ??= new Updater(this);
        private Updater? _updater;
        private TrayMenu? _trayMenu;

        public bool FlyoutOpen => _flyout?.IsVisible == true;

        /// <summary>Всплывающее уведомление от значка в трее.</summary>
        public void Notify(string text)
        {
            _tray?.ShowBalloonTip(5000, "SoundControl", text, Forms.ToolTipIcon.None);
        }

        public void Quit()
        {
            IsExiting = true;
            Shutdown();
        }

        public static void StartProcess(string target)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { }
        }

        public void ShowSettings()
        {
            // Откладываем: меню трея ещё закрывается и иначе сразу деактивирует флайаут.
            Dispatcher.BeginInvoke(new Action(() => _flyout?.OpenSettings()), DispatcherPriority.Background);
        }

        public void SaveSettings(AppSettings s)
        {
            Settings = s;
            s.Save();
        }

        private void UpdateTrayIcon()
        {
            if (_tray == null || _trayEnumerator == null) return;
            int level = 0;
            string tip = "SoundControl";
            try
            {
                if (_trayEnumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
                {
                    using var dev = _trayEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                    var ep = dev.AudioEndpointVolume;
                    float v = ep.MasterVolumeLevelScalar;
                    bool muted = ep.Mute;
                    level = muted || v < 0.005f ? 0 : v < 0.34f ? 1 : v < 0.67f ? 2 : 3;
                    tip = $"{dev.FriendlyName}: {(muted ? L.Muted : Math.Round(v * 100) + "%")}";
                }
            }
            catch { }

            if (tip.Length > 63) tip = tip[..63]; // лимит NotifyIcon.Text
            if (_tray.Text != tip) _tray.Text = tip;

            bool light = IconHelper.TaskbarIsLight();
            if (level == _trayLevel && light == _trayLight) return;
            _trayLevel = level;
            _trayLight = light;

            int size = Forms.SystemInformation.SmallIconSize.Width;
            var old = _tray.Icon;
            _tray.Icon = IconHelper.CreateTrayIcon(level, size);
            old?.Dispose();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _trayTimer?.Stop();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            _trayEnumerator?.Dispose();
            _hotkeys?.Dispose();
            Audio.Dispose();
            _singleInstance?.Dispose();
            base.OnExit(e);
        }
    }
}
