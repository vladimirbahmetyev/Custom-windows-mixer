using System.Globalization;

namespace SoundControl
{
    /// <summary>
    /// Строки интерфейса. Язык — по языку интерфейса Windows: русский для ru, английский для всего остального.
    /// В XAML: Text="{x:Static local:L.Settings}".
    /// </summary>
    public static class L
    {
        public static readonly bool Ru = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";

        private static string T(string ru, string en) => Ru ? ru : en;

        // ---- трей
        public static string MenuSettings => T("Настройки…", "Settings…");
        public static string StartWithWindows => T("Запускать при старте Windows", "Start with Windows");
        public static string WindowsMixer => T("Микшер громкости Windows", "Windows Volume Mixer");
        public static string SoundSettings => T("Параметры звука", "Sound settings");
        public static string Exit => T("Выход", "Exit");
        public static string Muted => T("без звука", "muted");
        public static string UpdatedFromTo(string from, string to) => T($"Обновлено: {from} → {to}", $"Updated: {from} → {to}");

        // ---- микшер
        public static string OutputDevice => T("Устройство вывода", "Output device");
        public static string SystemSounds => T("Системные звуки", "System sounds");
        public static string ToggleMute => T("Вкл/выкл звук", "Mute / unmute");
        public static string ShowHidden => T("Показать спрятанные", "Show hidden");
        public static string HideHidden => T("Скрыть спрятанные", "Hide hidden");
        public static string HideApp => T("Спрятать из микшера", "Hide from mixer");
        public static string UnhideApp => T("Вернуть в микшер", "Show in mixer");
        public static string NoAppsPlaying => T("Сейчас ни одно приложение не выводит звук", "No apps are playing sound right now");
        public static string AllAppsHidden => T("Все приложения спрятаны", "All apps are hidden");
        public static string SwitchFailed(string e) => T($"Не удалось переключить устройство: {e}", $"Could not switch device: {e}");

        // ---- настройки
        public static string Settings => T("Настройки", "Settings");
        public static string Back => T("Назад", "Back");
        public static string QuickSwitch => T("Быстрое переключение", "Quick switch");
        public static string QuickSwitchHint => T(
            "Отмеченные устройства появятся кнопками вверху микшера: клик делает устройство выводом звука Windows. Нужно отметить хотя бы два.",
            "Checked devices appear as buttons at the top of the mixer: a click makes the device the Windows sound output. Check at least two.");
        public static string General => T("Общее", "General");
        public static string HotkeyLabel => T("Открыть микшер", "Open the mixer");
        public static string HotkeyPress => T("Нажми сочетание…", "Press a shortcut…");
        public static string HotkeyOff => T("Выключено", "Off");
        public static string HotkeyHint => T(
            "Клик — задать сочетание. Esc — отмена, Backspace — выключить.",
            "Click to set a shortcut. Esc cancels, Backspace turns it off.");
        public static string HotkeyTaken => T("Это сочетание занято другой программой — выбери другое.",
            "This shortcut is taken by another app — pick another one.");
        public static string AutoUpdate => T("Обновляться автоматически", "Update automatically");
        public static string DefaultSuffix => T(" · по умолчанию", " · default");
        public static string DisconnectedDevice => T("Отключённое устройство", "Disconnected device");
        public static string NotConnectedSuffix => T(" · не подключено", " · not connected");
        public static string VersionLine(string v, bool installed) =>
            T($"Версия {v}", $"Version {v}") + (installed ? "" : T(" · запуск не из установщика", " · not installed (dev build)"));

        // ---- обновления
        public static string UpdCheck => T("Проверить обновления", "Check for updates");
        public static string UpdChecking => T("Проверяю обновления…", "Checking for updates…");
        public static string UpdAvailableDev(string? v) => T($"Есть версия {v} (обновление только для установленной)", $"Version {v} available (updates need the installed app)");
        public static string UpdTo(string? v) => T($"Обновить до {v}", $"Update to {v}");
        public static string UpdDownloading(string? v, string pct) => T($"Скачиваю {v}{pct}", $"Downloading {v}{pct}");
        public static string UpdInstalling(string? v) => T($"Устанавливаю {v}…", $"Installing {v}…");
        public static string UpdErrorRetry => T("Не удалось обновиться — повторить", "Update failed — retry");
        public static string CheckErrorRetry => T("Не удалось проверить — повторить", "Check failed — retry");
        public static string UpdAvailableInstalled(string v) => T(
            $"Доступна версия {v}. Обновить можно из меню значка в трее.",
            $"Version {v} is available. Update from the tray icon menu.");
        public static string UpdAvailableNotInstalled(string v) => T(
            $"Доступна версия {v}. Это запуск не из установщика — обнови через git или поставь установщик.",
            $"Version {v} is available. This copy was not installed by the installer — update via git or run the installer.");
        public static string UpdLatest(string v) => T($"У тебя последняя версия ({v}).", $"You have the latest version ({v}).");
        public static string UpdCheckFailed(string e) => T($"Не удалось проверить обновления: {e}", $"Could not check for updates: {e}");
        public static string UpdOnlyInstalled => T("Обновляться умеет только установленная программа.", "Only the installed app can update itself.");
        public static string UpdBadChecksum => T("контрольная сумма скачанного установщика не совпала", "checksum of the downloaded installer does not match");
        public static string UpdInstallingRestart(string v) => T($"Устанавливаю версию {v}, программа перезапустится.", $"Installing version {v}, the app will restart.");
        public static string UpdFailed(string e) => T($"Не удалось обновиться: {e}", $"Update failed: {e}");
    }
}
