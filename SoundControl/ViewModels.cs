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
                Raise(); Raise(nameof(IsModified));
            }
        }

        public string VolumeText => ((int)_volume).ToString();

        /// <summary>Громкость отличается от стандартной (100%) или выключен звук.</summary>
        public bool IsModified => _muted || _volume < 99.5;

        protected void UpdateFromSystem(float volume01, bool muted)
        {
            double v = Math.Round(volume01 * 100);
            if (Math.Abs(_volume - v) >= 0.01) { _volume = v; Raise(nameof(Volume)); Raise(nameof(VolumeText)); }
            if (_muted != muted) { _muted = muted; Raise(nameof(Muted)); }
            Raise(nameof(IsModified));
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
            Raise(nameof(IsModified));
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

        private bool _hasHiddenApps;
        public bool HasHiddenApps { get => _hasHiddenApps; private set { if (_hasHiddenApps != value) { _hasHiddenApps = value; Raise(); } } }

        private bool _hasNoApps;
        public bool HasNoApps { get => _hasNoApps; private set { if (_hasNoApps != value) { _hasNoApps = value; Raise(); } } }

        public DeviceVm(DeviceSnapshot s)
        {
            Id = s.Info.Id;
            Name = s.Info.Name;
            Update(s, showAll: false);
        }

        public void Update(DeviceSnapshot s, bool showAll)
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
                bool modified = snap.Muted || snap.Volume < 0.995f;
                // уже показанное приложение не прячем, пока открыт флайаут — иначе оно исчезнет при перетаскивании к 100%
                bool show = showAll || modified || byKey.ContainsKey(snap.Key);
                if (!show) continue;

                visibleKeys.Add(snap.Key);
                if (byKey.TryGetValue(snap.Key, out var vm))
                {
                    vm.Update(snap);
                    int cur = Apps.IndexOf(vm);
                    if (cur != idx) Apps.Move(cur, idx);
                }
                else
                {
                    Apps.Insert(idx, new AppVm(snap));
                }
                idx++;
            }
            for (int i = Apps.Count - 1; i >= 0; i--)
                if (!visibleKeys.Contains(Apps[i].Key)) Apps.RemoveAt(i);

            HasHiddenApps = !showAll && s.Apps.Count > Apps.Count;
            HasNoApps = Apps.Count == 0;
        }

        protected override void ApplyVolume(float v01)
        {
            try { if (_device != null) _device.AudioEndpointVolume.MasterVolumeLevelScalar = v01; } catch { }
            Raise(nameof(IsModified));
        }

        protected override void ApplyMute(bool muted)
        {
            try { if (_device != null) _device.AudioEndpointVolume.Mute = muted; } catch { }
        }
    }
}
