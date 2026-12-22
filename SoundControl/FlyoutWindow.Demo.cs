using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace SoundControl
{
    /// <summary>
    /// Демо-режим флайаута для скриншотов README: выдуманные устройства и приложения
    /// вместо настоящих (в публичный README не должны попадать устройства и программы автора).
    /// </summary>
    public partial class FlyoutWindow
    {
        private bool _demo;

        private static string? FirstExisting(params string[] paths) => paths.FirstOrDefault(File.Exists);

        private static string? DiscordExe()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
            if (!Directory.Exists(dir)) return null;
            return Directory.GetDirectories(dir, "app-*").OrderBy(d => d)
                .Select(d => Path.Combine(d, "Discord.exe")).LastOrDefault(File.Exists);
        }

        private static AppSnapshot DemoApp(string key, string name, string? exe, float volume, bool muted = false, bool system = false) =>
            new() { Key = key, Name = name, ExePath = exe, IsSystemSounds = system, Volume = volume, Muted = muted, Volumes = new() };

        /// <summary>Заполнить микшер демо-данными. showHidden — режим «Show hidden» со спрятанным Steam.</summary>
        internal void LoadDemoMixer(bool showHidden)
        {
            _demo = true;
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            var apps = new List<(AppSnapshot, bool)>
            {
                (DemoApp("#system", L.SystemSounds, null, 0.40f, system: true), false),
                (DemoApp("discord", "Discord", DiscordExe(), 0.80f), false),
                (DemoApp("chrome", "Google Chrome", FirstExisting(Path.Combine(pf, @"Google\Chrome\Application\chrome.exe")), 0.65f), false),
            };
            if (showHidden)
                apps.Add((DemoApp("steam", "Steam", FirstExisting(Path.Combine(pf86, @"Steam\steam.exe")), 1.0f), true));
            apps.Add((DemoApp("telegram", "Telegram Desktop", FirstExisting(Path.Combine(appData, @"Telegram Desktop\Telegram.exe")), 0.55f, muted: true), false));
            apps.Add((DemoApp("vlc", "VLC media player", FirstExisting(Path.Combine(pf, @"VideoLAN\VLC\vlc.exe")), 1.0f), false));

            var dev = new DeviceVm(new DeviceSnapshot
            {
                Info = new DeviceInfo("demo-speakers", "Speakers (Realtek(R) Audio)", true),
                Device = null!,
                Apps = new(),
            });
            dev.SetDemo(0.62f, apps);
            _devices.Clear();
            _devices.Add(dev);

            _switch.Clear();
            _switch.Add(new SwitchItem { Id = "demo-speakers", Label = "Speakers", FullName = "Speakers (Realtek(R) Audio)", IsCurrent = true });
            _switch.Add(new SwitchItem { Id = "demo-headphones", Label = "Headphones", FullName = "Headphones (HyperX Cloud II)" });
            _switch.Add(new SwitchItem { Id = "demo-tv", Label = "LG TV", FullName = "LG TV (NVIDIA High Definition Audio)" });

            SettingsView.Visibility = Visibility.Collapsed;
            BackButton.Visibility = Visibility.Collapsed;
            MixerView.Visibility = Visibility.Visible;
            SwitcherPanel.Visibility = Visibility.Visible;
            SettingsButton.Visibility = Visibility.Visible;
            ShowHiddenToggle.Visibility = Visibility.Visible;
            ShowHiddenToggle.IsChecked = showHidden;
        }

        /// <summary>Экран настроек с выдуманными устройствами.</summary>
        internal void LoadDemoSettings()
        {
            _demo = true;
            _choices = new List<DeviceChoice>
            {
                new() { Id = "demo-speakers", Name = "Speakers (Realtek(R) Audio)", Suffix = L.DefaultSuffix, IsChecked = true },
                new() { Id = "demo-headphones", Name = "Headphones (HyperX Cloud II)", IsChecked = true },
                new() { Id = "demo-tv", Name = "LG TV (NVIDIA High Definition Audio)", IsChecked = true },
                new() { Id = "demo-monitor", Name = "DELL U2720Q (NVIDIA High Definition Audio)" },
            };
            SettingsDevices.ItemsSource = _choices;
            AutostartBox.IsChecked = true;
            AutoUpdateBox.IsChecked = true;
            HotkeyButton.Content = Hotkey.Default;
            HotkeyStatus.Visibility = Visibility.Collapsed;
            VersionText.Text = L.VersionLine(Updater.CurrentVersionText, installed: true);

            MixerView.Visibility = Visibility.Collapsed;
            SwitcherPanel.Visibility = Visibility.Collapsed;
            ShowHiddenToggle.Visibility = Visibility.Collapsed;
            SettingsButton.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Visible;
            BackButton.Visibility = Visibility.Visible;
        }
    }
}
