using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace SoundControl
{
    public record DeviceInfo(string Id, string Name, bool IsDefault);

    /// <summary>Снимок одной группы сессий (одно приложение на одном устройстве).</summary>
    public class AppSnapshot
    {
        public required string Key { get; init; }
        public required string Name { get; init; }
        public string? ExePath { get; init; }
        public bool IsSystemSounds { get; init; }
        public float Volume { get; init; }
        public bool Muted { get; init; }
        public required List<SimpleAudioVolume> Volumes { get; init; }
    }

    public class DeviceSnapshot
    {
        public required DeviceInfo Info { get; init; }
        public required MMDevice Device { get; init; }
        public required List<AppSnapshot> Apps { get; init; }
    }

    /// <summary>
    /// Тонкая обёртка над Windows Core Audio (через NAudio).
    /// Все вызовы делаются с UI-потока (STA).
    /// </summary>
    public sealed class AudioService : IDisposable
    {
        private readonly MMDeviceEnumerator _enumerator = new();
        private readonly List<IDisposable> _alive = new();
        private readonly Dictionary<int, (string name, string? path)> _procCache = new();

        public List<DeviceInfo> GetOutputDevices()
        {
            string? defaultId = GetDefaultId();
            var result = new List<DeviceInfo>();
            foreach (var d in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (d)
                    result.Add(new DeviceInfo(d.ID, d.FriendlyName, d.ID == defaultId));
            }
            return result;
        }

        private string? GetDefaultId()
        {
            if (!_enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) return null;
            using var def = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return def.ID;
        }

        /// <summary>
        /// Делает свежий снимок выбранных устройств и их сессий.
        /// COM-объекты предыдущего снимка освобождаются.
        /// </summary>
        public List<DeviceSnapshot> Snapshot(IReadOnlyCollection<string> deviceIds)
        {
            ReleaseAlive();

            string? defaultId = GetDefaultId();
            var ids = deviceIds.Count > 0 ? deviceIds : (defaultId != null ? new[] { defaultId } : Array.Empty<string>());

            var result = new List<DeviceSnapshot>();
            foreach (var id in ids)
            {
                MMDevice dev;
                try { dev = _enumerator.GetDevice(id); }
                catch { continue; } // устройство отключено
                if (dev.State != DeviceState.Active) { dev.Dispose(); continue; }
                _alive.Add(dev);

                var apps = new Dictionary<string, (AppSnapshot first, List<SimpleAudioVolume> vols)>();
                try
                {
                    var mgr = dev.AudioSessionManager;
                    mgr.RefreshSessions();
                    var sessions = mgr.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        _alive.Add(s);
                        if (s.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired) continue;

                        bool isSystem = s.IsSystemSoundsSession;
                        int pid = (int)s.GetProcessID;
                        string key, name; string? path = null;
                        if (isSystem)
                        {
                            key = "#system"; name = "Системные звуки";
                        }
                        else
                        {
                            var p = ResolveProcess(pid);
                            if (p == null) continue; // процесс уже завершился
                            (name, path) = p.Value;
                            key = (path ?? name).ToLowerInvariant();
                            if (!string.IsNullOrWhiteSpace(s.DisplayName) && !s.DisplayName.StartsWith("@"))
                                name = s.DisplayName;
                        }

                        var vol = s.SimpleAudioVolume;
                        if (apps.TryGetValue(key, out var existing))
                        {
                            existing.vols.Add(vol);
                        }
                        else
                        {
                            var list = new List<SimpleAudioVolume> { vol };
                            apps[key] = (new AppSnapshot
                            {
                                Key = key, Name = name, ExePath = path, IsSystemSounds = isSystem,
                                Volume = vol.Volume, Muted = vol.Mute, Volumes = list
                            }, list);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Sessions failed for {id}: {ex}");
                }

                result.Add(new DeviceSnapshot
                {
                    Info = new DeviceInfo(dev.ID, dev.FriendlyName, dev.ID == defaultId),
                    Device = dev,
                    Apps = apps.Values.Select(a => a.first)
                        .OrderBy(a => a.IsSystemSounds ? 0 : 1).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToList()
                });
            }
            return result;
        }

        /// <summary>Сделать устройство выводом Windows по умолчанию (для всех ролей: мультимедиа, консоль, связь).</summary>
        public static void SetDefaultDevice(string deviceId)
        {
            var policy = (IPolicyConfig)new CPolicyConfigClient();
            try
            {
                foreach (var role in new[] { Role.Console, Role.Multimedia, Role.Communications })
                    Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(deviceId, role));
            }
            finally
            {
                Marshal.ReleaseComObject(policy);
            }
        }

        // Недокументированный, но стабильный с Windows 7 интерфейс — им же пользуются панель звука,
        // EarTrumpet и SoundSwitch. Важен только порядок методов в vtable: до SetDefaultEndpoint — 10 штук.
        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat();
            [PreserveSig] int GetDeviceFormat();
            [PreserveSig] int ResetDeviceFormat();
            [PreserveSig] int SetDeviceFormat();
            [PreserveSig] int GetProcessingPeriod();
            [PreserveSig] int SetProcessingPeriod();
            [PreserveSig] int GetShareMode();
            [PreserveSig] int SetShareMode();
            [PreserveSig] int GetPropertyValue();
            [PreserveSig] int SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, Role role);
            [PreserveSig] int SetEndpointVisibility();
        }

        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        private class CPolicyConfigClient { }

        private (string name, string? path)? ResolveProcess(int pid)
        {
            if (_procCache.TryGetValue(pid, out var cached))
            {
                // pid мог переиспользоваться, но для микшера это не критично
                return cached;
            }
            try
            {
                using var p = Process.GetProcessById(pid);
                string name = p.ProcessName;
                string? path = null;
                try
                {
                    path = p.MainModule?.FileName;
                    if (path != null)
                    {
                        var desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
                        if (!string.IsNullOrWhiteSpace(desc)) name = desc;
                    }
                }
                catch
                {
                    // нет доступа (процесс запущен от администратора) — остаёмся с именем процесса
                }
                _procCache[pid] = (name, path);
                return (name, path);
            }
            catch
            {
                return null;
            }
        }

        private void ReleaseAlive()
        {
            foreach (var d in _alive)
            {
                try { d.Dispose(); } catch { }
            }
            _alive.Clear();
        }

        public void Dispose()
        {
            ReleaseAlive();
            _enumerator.Dispose();
        }
    }
}
