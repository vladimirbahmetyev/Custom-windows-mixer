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
                ContextMenuStrip = BuildMenu()
            };
            _tray.MouseClick += (_, args) =>
            {
                if (args.Button == Forms.MouseButtons.Left) _flyout.Toggle();
            };

            _trayEnumerator = new MMDeviceEnumerator();
            UpdateTrayIcon();
            _trayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _trayTimer.Tick += (_, _) => UpdateTrayIcon();
            _trayTimer.Start();

            Updater.Changed += () => { if (_updateItem != null) _updateItem.Text = Updater.MenuText; };
            if (Updater.UpdatedFrom() is string prev)
                Notify($"Обновлено: {prev} → {Updater.CurrentVersionText}");
            Updater.Start();
        }

        public Updater Updater => _updater ??= new Updater(this);
        private Updater? _updater;
        private Forms.ToolStripMenuItem? _updateItem;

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

        private Forms.ContextMenuStrip BuildMenu()
        {
            var menu = new Forms.ContextMenuStrip();
            _updateItem = new Forms.ToolStripMenuItem("Проверить обновления", null, (_, _) => Updater.MenuAction());
            var versionItem = new Forms.ToolStripMenuItem($"SoundControl {Updater.CurrentVersionText}") { Enabled = false };
            menu.Opening += (_, _) => _updateItem.Text = Updater.MenuText;
            var autostart = new Forms.ToolStripMenuItem("Запускать при старте Windows") { CheckOnClick = true };
            menu.Opening += (_, _) => autostart.Checked = Autostart.IsEnabled;
            autostart.CheckedChanged += (_, _) =>
            {
                if (autostart.Checked != Autostart.IsEnabled) Autostart.Set(autostart.Checked);
            };

            menu.Items.Add("Настройки…", null, (_, _) => ShowSettings());
            menu.Items.Add(autostart);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Микшер громкости Windows", null, (_, _) => StartProcess("sndvol.exe"));
            menu.Items.Add("Параметры звука", null, (_, _) => StartProcess("ms-settings:sound"));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(versionItem);
            menu.Items.Add(_updateItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Выход", null, (_, _) => Quit());
            return menu;
        }

        private static void StartProcess(string target)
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
                    tip = $"{dev.FriendlyName}: {(muted ? "без звука" : Math.Round(v * 100) + "%")}";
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
            Audio.Dispose();
            _singleInstance?.Dispose();
            base.OnExit(e);
        }
    }
}
