using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace SoundControl
{
    /// <summary>
    /// Автообновление: раз в сутки смотрим releases/latest.json в репозитории,
    /// скачиваем установщик, сверяем SHA-256 и ставим его тихо (/SILENT).
    /// Установщик сам закрывает старую версию и запускает новую.
    ///
    /// latest.json пишет installer/publish.py в CI:
    ///   {"windows": {"version": "0.1.0", "url": "...exe", "sha256": "...", "size": 123, "date": "..."}}
    ///
    /// Адрес можно переопределить переменной SOUNDCONTROL_UPDATE_URL (для теста).
    /// </summary>
    public sealed class Updater
    {
        public const string Repo = "vladimirbahmetyev/Custom-windows-mixer";
        private static readonly string ManifestUrl =
            Environment.GetEnvironmentVariable("SOUNDCONTROL_UPDATE_URL")
            ?? $"https://raw.githubusercontent.com/{Repo}/main/releases/latest.json";

        private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(24);
        private static readonly TimeSpan Tick = TimeSpan.FromMinutes(10);

        public enum UpdateState { Idle, Checking, Latest, Available, Downloading, Installing, Error }

        public class Entry
        {
            [JsonPropertyName("version")] public string Version { get; set; } = "";
            [JsonPropertyName("url")] public string Url { get; set; } = "";
            [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
            [JsonPropertyName("size")] public long? Size { get; set; }
        }

        private readonly App _app;
        private readonly HttpClient _http;
        private readonly DispatcherTimer _timer;

        public UpdateState State { get; private set; } = UpdateState.Idle;
        public Entry? Latest { get; private set; }
        public string? Error { get; private set; }
        public double? Progress { get; private set; }

        /// <summary>Вызывается на UI-потоке при любом изменении состояния.</summary>
        public event Action? Changed;

        public static Version CurrentVersion
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        public static string CurrentVersionText => CurrentVersion.ToString(3);

        /// <summary>Обновлять можно только установленную программу (есть деинсталлятор Inno Setup), не запуск из исходников.</summary>
        public static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

        private static string UpdatesDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoundControl", "updates");

        public Updater(App app)
        {
            _app = app;
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"SoundControl-Updater/{CurrentVersionText}");
            _http.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) }; // дать программе спокойно запуститься
            _timer.Tick += async (_, _) =>
            {
                _timer.Interval = Tick;
                await BackgroundTick();
            };
        }

        public void Start() => _timer.Start();

        public static Version ParseVersion(string s)
        {
            var parts = s.Split('.', '-', '+').Select(p => int.TryParse(p, out var n) ? n : 0).Take(3).ToList();
            while (parts.Count < 3) parts.Add(0);
            return new Version(parts[0], parts[1], parts[2]);
        }

        /// <summary>Версия, с которой обновились с прошлого запуска (иначе null).</summary>
        public string? UpdatedFrom()
        {
            var s = _app.Settings;
            string? prev = s.LastVersion;
            if (prev != CurrentVersionText)
            {
                s.LastVersion = CurrentVersionText;
                _app.SaveSettings(s);
            }
            return prev != null && CurrentVersion > ParseVersion(prev) ? prev : null;
        }

        public bool Busy => State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

        /// <summary>Текст пункта меню трея.</summary>
        public string MenuText => State switch
        {
            UpdateState.Checking => "Проверяю обновления…",
            UpdateState.Available when !IsInstalled => $"Есть версия {Latest?.Version} (обновление только для установленной)",
            UpdateState.Available => $"Обновить до {Latest?.Version}",
            UpdateState.Downloading => $"Скачиваю {Latest?.Version}" + (Progress is double p ? $" {Math.Round(p * 100)}%" : "…"),
            UpdateState.Installing => $"Устанавливаю {Latest?.Version}…",
            UpdateState.Error => Latest != null ? "Не удалось обновиться — повторить" : "Не удалось проверить — повторить",
            _ => "Проверить обновления",
        };

        /// <summary>Клик по пункту меню.</summary>
        public async void MenuAction()
        {
            if (Busy) return;
            if (Latest != null && State is UpdateState.Available or UpdateState.Error)
                await Install();
            else
                await CheckAndInstall();
        }

        private async Task CheckAndInstall()
        {
            await Check(manual: true, quietFound: IsInstalled);
            if (State == UpdateState.Available && IsInstalled)
                await Install();
        }

        private async Task BackgroundTick()
        {
            var s = _app.Settings;
            if (!s.AutoUpdate || Busy) return;
            if (DateTime.UtcNow - s.LastUpdateCheck > CheckEvery)
                await Check(manual: false);
            // ставим, только когда пользователь не крутит громкость прямо сейчас
            if (State == UpdateState.Available && IsInstalled && !_app.FlyoutOpen)
                await Install();
        }

        public async Task Check(bool manual, bool quietFound = false)
        {
            if (Busy) return;
            SetState(UpdateState.Checking);
            try
            {
                var url = $"{ManifestUrl}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                Entry? entry = doc.RootElement.TryGetProperty("windows", out var w) ? w.Deserialize<Entry>() : null;

                var s = _app.Settings;
                s.LastUpdateCheck = DateTime.UtcNow;
                _app.SaveSettings(s);

                if (entry != null && ParseVersion(entry.Version) > CurrentVersion)
                {
                    Latest = entry;
                    SetState(UpdateState.Available);
                    if ((manual && !quietFound) || (!manual && !s.AutoUpdate))
                        _app.Notify(IsInstalled
                            ? $"Доступна версия {entry.Version}. Обновить можно из меню значка в трее."
                            : $"Доступна версия {entry.Version}. Это запуск не из установщика — обнови через git или поставь установщик.");
                }
                else
                {
                    SetState(UpdateState.Latest);
                    if (manual) _app.Notify($"У тебя последняя версия ({CurrentVersionText}).");
                }
            }
            catch (Exception e)
            {
                Error = e.Message;
                SetState(UpdateState.Error);
                Debug.WriteLine($"[update] проверка не удалась: {e}");
                if (manual) _app.Notify($"Не удалось проверить обновления: {e.Message}");
            }
        }

        public async Task Install()
        {
            var entry = Latest;
            if (entry == null || State is not (UpdateState.Available or UpdateState.Error)) return;
            if (!IsInstalled)
            {
                _app.Notify("Обновляться умеет только установленная программа.");
                return;
            }

            Progress = entry.Size > 0 ? 0 : null;
            SetState(UpdateState.Downloading);
            try
            {
                Directory.CreateDirectory(UpdatesDir);
                var name = Path.GetFileName(new Uri(entry.Url).AbsolutePath);
                var dst = Path.Combine(UpdatesDir, string.IsNullOrEmpty(name) ? "SoundControl-Setup.exe" : name);

                using (var resp = await _http.GetAsync(entry.Url, HttpCompletionOption.ResponseHeadersRead))
                {
                    resp.EnsureSuccessStatusCode();
                    long total = resp.Content.Headers.ContentLength ?? entry.Size ?? 0;
                    using var sha = SHA256.Create();
                    await using var src = await resp.Content.ReadAsStreamAsync();
                    await using (var fs = File.Create(dst))
                    {
                        var buf = new byte[1 << 18];
                        long got = 0;
                        int n;
                        while ((n = await src.ReadAsync(buf)) > 0)
                        {
                            sha.TransformBlock(buf, 0, n, null, 0);
                            await fs.WriteAsync(buf.AsMemory(0, n));
                            got += n;
                            if (total > 0)
                            {
                                Progress = Math.Min(1.0, (double)got / total);
                                Changed?.Invoke();
                            }
                        }
                    }
                    sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                    var hex = Convert.ToHexString(sha.Hash!).ToLowerInvariant();
                    if (!string.IsNullOrEmpty(entry.Sha256) && hex != entry.Sha256.ToLowerInvariant())
                    {
                        File.Delete(dst);
                        throw new InvalidDataException("контрольная сумма скачанного установщика не совпала");
                    }
                }

                Progress = null;
                SetState(UpdateState.Installing);
                _app.Notify($"Устанавливаю версию {entry.Version}, программа перезапустится.");
                await Task.Delay(2000);

                // /SILENT — без вопросов, но с окном прогресса; после установки он запустит нас снова
                var log = Path.Combine(UpdatesDir, "update.log");
                Process.Start(new ProcessStartInfo(dst)
                {
                    Arguments = $"/SILENT /SUPPRESSMSGBOXES /NORESTART \"/LOG={log}\"",
                    UseShellExecute = true,
                });
                _app.Quit();
            }
            catch (Exception e)
            {
                Error = e.Message;
                Progress = null;
                SetState(UpdateState.Error);
                _app.Notify($"Не удалось обновиться: {e.Message}");
            }
        }

        private void SetState(UpdateState s)
        {
            State = s;
            Changed?.Invoke();
        }
    }
}
