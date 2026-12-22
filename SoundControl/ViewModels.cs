using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using NAudio.CoreAudioApi;

namespace SoundControl
{
    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void Raise([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>Громкость 0..100 + mute; запись идёт в систему, чтение — из снимка.</summary>
    public abstract class VolumeItem : Observable
    {
        private double _volume;
        private bool _muted;

        public double Volume
        {
            get => _volume;
            set
            {
                value = Math.Clamp(Math.Round(value), 0, 100);
                if (Math.Abs(_volume - value) < 0.01) return;
                _volume = value;
                ApplyVolume((float)(value / 100.0));
                Raise(); Raise(nameof(VolumeText));
            }
        }

        public bool Muted
        {
            get => _muted;
            set
            {
                if (_muted == value) return;
                _muted = value;
                ApplyMute(value);
                Raise();
            }
        }

        public string VolumeText => ((int)_volume).ToString();


        protected void UpdateFromSystem(float volume01, bool muted)
        {
            double v = Math.Round(volume01 * 100);
            if (Math.Abs(_volume - v) >= 0.01) { _volume = v; Raise(nameof(Volume)); Raise(nameof(VolumeText)); }
            if (_muted != muted) { _muted = muted; Raise(nameof(Muted)); }
        }

        protected abstract void ApplyVolume(float v01);
        protected abstract void ApplyMute(bool muted);
    }

    public class AppVm : VolumeItem
    {
        private List<SimpleAudioVolume> _volumes = new();

        public string Key { get; }
        public string Name { get; private set; }
        public ImageSource? Icon { get; }

        private bool _isHidden;
        /// <summary>Пользователь спрятал приложение (видно только в режиме «Show hidden»).</summary>
        public bool IsHidden { get => _isHidden; set { if (_isHidden != value) { _isHidden = value; Raise(); } } }

        public AppVm(AppSnapshot s)
        {
            Key = s.Key;
            Name = s.Name;
            Icon = IconHelper.ForApp(s.ExePath, s.IsSystemSounds);
            Update(s);
        }

        public void Update(AppSnapshot s)
        {
            _volumes = s.Volumes;
            if (Name != s.Name) { Name = s.Name; Raise(nameof(Name)); }
            UpdateFromSystem(s.Volume, s.Muted);
        }

        protected override void ApplyVolume(float v01)
        {
            foreach (var v in _volumes) { try { v.Volume = v01; } catch { } }
        }

        protected override void ApplyMute(bool muted)
        {
            foreach (var v in _volumes) { try { v.Mute = muted; } catch { } }
        }
    }

    public class DeviceVm : VolumeItem
    {
        private MMDevice? _device;

        public string Id { get; }
        public string Name { get; private set; }
        public bool IsDefault { get; private set; }
        public ObservableCollection<AppVm> Apps { get; } = new();

        private bool _hasNoApps;
        public bool HasNoApps { get => _hasNoApps; private set { if (_hasNoApps != value) { _hasNoApps = value; Raise(); } } }

        private string _emptyText = "";
        /// <summary>Что написать, когда список пуст: никто не играет звук или всё спрятано.</summary>
        public string EmptyText { get => _emptyText; private set { if (_emptyText != value) { _emptyText = value; Raise(); } } }

        public DeviceVm(DeviceSnapshot s)
        {
            Id = s.Info.Id;
            Name = s.Info.Name;
        }

        public void Update(DeviceSnapshot s, bool showHidden, ISet<string> hidden)
        {
            _device = s.Device;
            if (Name != s.Info.Name) { Name = s.Info.Name; Raise(nameof(Name)); }
            if (IsDefault != s.Info.IsDefault) { IsDefault = s.Info.IsDefault; Raise(nameof(IsDefault)); }

            try
            {
                var ep = s.Device.AudioEndpointVolume;
                UpdateFromSystem(ep.MasterVolumeLevelScalar, ep.Mute);
            }
            catch { }

            // Синхронизация списка приложений без пересоздания (чтобы не ломать перетаскивание слайдера).
            var byKey = Apps.ToDictionary(a => a.Key);
            var visibleKeys = new HashSet<string>();
            int idx = 0;
            foreach (var snap in s.Apps)
            {
                bool isHidden = hidden.Contains(snap.Key);
                if (isHidden && !showHidden) continue;

                visibleKeys.Add(snap.Key);
                if (byKey.TryGetValue(snap.Key, out var vm))
                {
                    vm.Update(snap);
                    vm.IsHidden = isHidden;
                    int cur = Apps.IndexOf(vm);
                    if (cur != idx) Apps.Move(cur, idx);
                }
                else
                {
                    Apps.Insert(idx, new AppVm(snap) { IsHidden = isHidden });
                }
                idx++;
            }
            for (int i = Apps.Count - 1; i >= 0; i--)
                if (!visibleKeys.Contains(Apps[i].Key)) Apps.RemoveAt(i);

            HasNoApps = Apps.Count == 0;
            EmptyText = s.Apps.Count == 0 ? L.NoAppsPlaying : L.AllAppsHidden;
        }

        /// <summary>Демо-данные для скриншотов README (без настоящего устройства).</summary>
        internal void SetDemo(float volume01, IEnumerable<(AppSnapshot snap, bool hidden)> apps)
        {
            UpdateFromSystem(volume01, false);
            Apps.Clear();
            foreach (var (snap, hidden) in apps)
                Apps.Add(new AppVm(snap) { IsHidden = hidden });
            HasNoApps = Apps.Count == 0;
            EmptyText = L.NoAppsPlaying;
        }

        protected override void ApplyVolume(float v01)
        {
            try { if (_device != null) _device.AudioEndpointVolume.MasterVolumeLevelScalar = v01; } catch { }
        }

        protected override void ApplyMute(bool muted)
        {
            try { if (_device != null) _device.AudioEndpointVolume.Mute = muted; } catch { }
        }
    }
}
