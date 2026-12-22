using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SoundControl
{
    /// <summary>Пользовательские настройки, хранятся в %AppData%\SoundControl\settings.json.</summary>
    public class AppSettings
    {
        /// <summary>ID устройств вывода, которые показываются во флайауте. Пусто = только устройство по умолчанию.</summary>
        public List<string> VisibleDeviceIds { get; set; } = new();

        /// <summary>Спрятанные пользователем приложения (ключ — путь к exe в нижнем регистре или "#system").</summary>
        public List<string> HiddenApps { get; set; } = new();

        /// <summary>Глобальное сочетание для микшера ("Win+Alt+V"); пустая строка — выключено.</summary>
        public string Hotkey { get; set; } = SoundControl.Hotkey.Default;

        /// <summary>Сам скачивать и ставить новые версии.</summary>
        public bool AutoUpdate { get; set; } = true;

        /// <summary>Когда последний раз проверяли обновления (UTC).</summary>
        public DateTime LastUpdateCheck { get; set; } = DateTime.MinValue;

        /// <summary>Версия прошлого запуска — чтобы сказать «обновлено до X».</summary>
        public string? LastVersion { get; set; }

        private static readonly string Dir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoundControl");
        private static readonly string FilePath = Path.Combine(Dir, "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
            catch
            {
                // битый файл — начинаем с дефолтов
            }
            return new AppSettings();
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
