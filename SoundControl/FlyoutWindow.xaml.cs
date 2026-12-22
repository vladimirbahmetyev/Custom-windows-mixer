using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SoundControl
{
    public class MuteGlyphConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c) => value is true ? "\uE74F" : "\uE767";
        public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    public class DeviceChoice
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public string Suffix { get; init; } = "";
        public bool IsChecked { get; set; }
    }

    public class SwitchItem
    {
        public required string Id { get; init; }
        public required string Label { get; init; }
        public required string FullName { get; init; }
        public bool IsCurrent { get; init; }
    }

    public partial class FlyoutWindow : Window
    {
        private readonly App _app;
        private readonly ObservableCollection<DeviceVm> _devices = new();
        private readonly DispatcherTimer _poll;
        private DateTime _lastHidden = DateTime.MinValue;
        private Forms.Screen? _screen;

        public FlyoutWindow(App app)
        {
            _app = app;
            InitializeComponent();
            DevicesList.ItemsSource = _devices;
            SwitcherList.ItemsSource = _switch;

            // Пока окно открыто — обновляем громкости/список раз в 500 мс.
            _poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _poll.Tick += (_, _) => Refresh();

            Deactivated += (_, _) => HideFlyout();
            // Высота меняется, когда появляются/исчезают приложения — держим окно прижатым к трею.
            SizeChanged += (_, _) => { if (IsVisible) PositionNearTray(); };
            PreviewKeyDown += (_, e) =>
            {
                if (_recordingHotkey) RecordHotkey(e);
                else if (e.Key == Key.Escape) HideFlyout();
            };
        }

        public void Toggle()
        {
            // Клик по трею сначала деактивирует окно (оно прячется), потом приходит клик — не открываем заново.
            if (IsVisible || (DateTime.Now - _lastHidden).TotalMilliseconds < 300)
            {
                HideFlyout();
                return;
            }
            ShowFlyout();
        }

        private void ShowFlyout()
        {
            _screen = Forms.Screen.FromPoint(Forms.Cursor.Position);
            ShowHiddenToggle.IsChecked = false;
            ShowMixerView(); // всегда открываемся на микшере; заодно сбрасываем "закреплённые" приложения
            Opacity = 0;
            Show();
            UpdateLayout();
            PositionNearTray();
            Opacity = 1;
            Activate();
            _poll.Start();
        }

        public void HideIfOpen() => HideFlyout();

        private void HideFlyout()
        {
            if (_recordingHotkey) StopRecording();
            if (!IsVisible) return;
            _poll.Stop();
            Hide();
            _lastHidden = DateTime.Now;
        }

        private void Refresh()
        {
            if (_demo) return; // скриншоты: данные выставлены вручную
            bool showHidden = ShowHiddenToggle.IsChecked == true;
            var hidden = new HashSet<string>(_app.Settings.HiddenApps, StringComparer.OrdinalIgnoreCase);
            // кнопка «Show hidden» нужна, только если что-то спрятано
            ShowHiddenToggle.Visibility = MixerView.Visibility == Visibility.Visible && (hidden.Count > 0 || showHidden)
                ? Visibility.Visible : Visibility.Collapsed;
            // в микшере — только текущее устройство вывода Windows
            var snaps = _app.Audio.Snapshot(Array.Empty<string>());
            RefreshSwitcher(snaps.FirstOrDefault()?.Info.Id);

            var byId = _devices.ToDictionary(d => d.Id);
            for (int i = 0; i < snaps.Count; i++)
            {
                var s = snaps[i];
                if (byId.TryGetValue(s.Info.Id, out var vm))
                {
                    vm.Update(s, showHidden, hidden);
                    int cur = _devices.IndexOf(vm);
                    if (cur != i) _devices.Move(cur, i);
                }
                else
                {
                    vm = new DeviceVm(s);
                    vm.Update(s, showHidden, hidden);
                    _devices.Insert(i, vm);
                }
            }
            var ids = snaps.Select(s => s.Info.Id).ToHashSet();
            for (int i = _devices.Count - 1; i >= 0; i--)
                if (!ids.Contains(_devices[i].Id)) _devices.RemoveAt(i);
        }

        // ---------- Переключатель устройств ----------

        private readonly ObservableCollection<SwitchItem> _switch = new();
        private string _switchSignature = "";

        /// <summary>Кнопки устройств, отмеченных в настройках; текущее подсвечено.</summary>
        private void RefreshSwitcher(string? currentId)
        {
            var chosen = _app.Settings.VisibleDeviceIds;
            var active = chosen.Count == 0 ? new List<DeviceInfo>() :
                _app.Audio.GetOutputDevices().Where(d => chosen.Contains(d.Id))
                    .OrderBy(d => chosen.IndexOf(d.Id)).ToList();

            string sig = currentId + "|" + string.Join("|", active.Select(d => d.Id + d.Name));
            if (sig == _switchSignature) return;
            _switchSignature = sig;

            // Короткое имя — до скобок («Динамики»); если такие совпали — то, что в скобках.
            static string Short(string n) { int i = n.IndexOf(" ("); return i > 0 ? n[..i] : n; }
            static string Inner(string n)
            {
                int a = n.IndexOf('('), b = n.LastIndexOf(')');
                return a >= 0 && b > a ? n[(a + 1)..b] : n;
            }
            var dup = active.GroupBy(d => Short(d.Name)).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

            _switch.Clear();
            foreach (var d in active)
                _switch.Add(new SwitchItem
                {
                    Id = d.Id,
                    FullName = d.Name,
                    Label = dup.Contains(Short(d.Name)) ? Inner(d.Name) : Short(d.Name),
                    IsCurrent = d.Id == currentId,
                });
            SwitcherPanel.Visibility = _switch.Count >= 2 && MixerView.Visibility == Visibility.Visible
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Switch_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not SwitchItem item || item.IsCurrent) return;
            try
            {
                AudioService.SetDefaultDevice(item.Id);
            }
            catch (Exception ex)
            {
                _app.Notify(L.SwitchFailed(ex.Message));
            }
            _devices.Clear();
            Refresh();
        }

        private void PositionNearTray()
        {
            var screen = _screen ?? Forms.Screen.PrimaryScreen!;
            var wa = screen.WorkingArea;   // пиксели
            var bounds = screen.Bounds;

            var src = PresentationSource.FromVisual(this);
            Matrix toDip = src?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var topLeft = toDip.Transform(new Point(wa.Left, wa.Top));
            var bottomRight = toDip.Transform(new Point(wa.Right, wa.Bottom));

            double w = ActualWidth, h = ActualHeight;

            // Где панель задач: смотрим, какой край рабочей области "отъеден".
            if (wa.Top > bounds.Top)           // сверху
            {
                Left = bottomRight.X - w; Top = topLeft.Y;
            }
            else if (wa.Left > bounds.Left)    // слева
            {
                Left = topLeft.X; Top = bottomRight.Y - h;
            }
            else                                // снизу или справа
            {
                Left = bottomRight.X - w; Top = bottomRight.Y - h;
            }
        }

        private void ShowHidden_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || _demo) return;
            _devices.Clear();
            Refresh();
            Dispatcher.BeginInvoke(new Action(() => { UpdateLayout(); PositionNearTray(); }), DispatcherPriority.Loaded);
        }

        /// <summary>Спрятать приложение из микшера или вернуть спрятанное.</summary>
        private void HideApp_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not AppVm app) return;
            var s = _app.Settings;
            if (s.HiddenApps.RemoveAll(k => string.Equals(k, app.Key, StringComparison.OrdinalIgnoreCase)) == 0)
                s.HiddenApps.Add(app.Key);
            _app.SaveSettings(s);
            Refresh();
        }

        // ---------- Экран настроек ----------

        private List<DeviceChoice> _choices = new();

        /// <summary>Открыть флайаут сразу на экране настроек (из меню трея).</summary>
        public void OpenSettings()
        {
            if (!IsVisible) ShowFlyout();
            ShowSettingsView();
        }

        private void ShowSettingsView()
        {
            _poll.Stop();

            var selected = _app.Settings.VisibleDeviceIds.ToHashSet();
            _choices = _app.Audio.GetOutputDevices()
                .Select(d => new DeviceChoice
                {
                    Id = d.Id, Name = d.Name,
                    Suffix = d.IsDefault ? L.DefaultSuffix : "",
                    IsChecked = selected.Contains(d.Id)
                })
                .ToList();
            // Отмеченные, но сейчас отключённые устройства не теряем.
            foreach (var id in _app.Settings.VisibleDeviceIds.Where(id => _choices.All(c => c.Id != id)))
                _choices.Add(new DeviceChoice { Id = id, Name = L.DisconnectedDevice, Suffix = L.NotConnectedSuffix, IsChecked = true });

            SettingsDevices.ItemsSource = _choices;
            AutostartBox.IsChecked = Autostart.IsEnabled;
            AutoUpdateBox.IsChecked = _app.Settings.AutoUpdate;
            UpdateHotkeyUi();
            VersionText.Text = L.VersionLine(Updater.CurrentVersionText, Updater.IsInstalled);

            MixerView.Visibility = Visibility.Collapsed;
            SwitcherPanel.Visibility = Visibility.Collapsed;
            ShowHiddenToggle.Visibility = Visibility.Collapsed;
            SettingsButton.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Visible;
            BackButton.Visibility = Visibility.Visible;
        }

        private void ShowMixerView()
        {
            SettingsView.Visibility = Visibility.Collapsed;
            BackButton.Visibility = Visibility.Collapsed;
            MixerView.Visibility = Visibility.Visible;
            SettingsButton.Visibility = Visibility.Visible;

            _switchSignature = ""; // пересобрать переключатель (могли поменять устройства в настройках)
            _devices.Clear();
            Refresh();
            if (IsVisible) _poll.Start();
        }

        private void Settings_Click(object sender, RoutedEventArgs e) => ShowSettingsView();

        private void Back_Click(object sender, RoutedEventArgs e) => ShowMixerView();

        private void DeviceCheck_Click(object sender, RoutedEventArgs e)
        {
            var s = _app.Settings;
            s.VisibleDeviceIds = _choices.Where(c => c.IsChecked).Select(c => c.Id).ToList();
            _app.SaveSettings(s);
        }

        // ---------- Хоткей ----------

        private bool _recordingHotkey;

        private void UpdateHotkeyUi()
        {
            HotkeyButton.Content = _recordingHotkey ? L.HotkeyPress
                : string.IsNullOrEmpty(_app.Settings.Hotkey) ? L.HotkeyOff : _app.Settings.Hotkey;
            HotkeyButton.Tag = _recordingHotkey ? "recording" : null;
            HotkeyStatus.Visibility = !_recordingHotkey && !_app.HotkeyOk ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Hotkey_Click(object sender, RoutedEventArgs e)
        {
            if (_recordingHotkey) { StopRecording(); return; }
            _recordingHotkey = true;
            _app.SuspendHotkey();
            Keyboard.Focus(this);
            UpdateHotkeyUi();
        }

        private void StopRecording()
        {
            _recordingHotkey = false;
            _app.ApplyHotkey();
            UpdateHotkeyUi();
        }

        /// <summary>Записать нажатое сочетание: нужен хотя бы Ctrl, Alt или Win.</summary>
        private void RecordHotkey(KeyEventArgs e)
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var mods = Keyboard.Modifiers;
            if (Hotkey.IsModifierKey(key)) return; // ждём основную клавишу

            if (mods == ModifierKeys.None && key == Key.Escape) { StopRecording(); return; }
            if (mods == ModifierKeys.None && key is Key.Back or Key.Delete)
            {
                SaveHotkey("");
                return;
            }
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0) return;
            SaveHotkey(new Hotkey(mods, key).ToString());
        }

        private void SaveHotkey(string text)
        {
            var s = _app.Settings;
            s.Hotkey = text;
            _app.SaveSettings(s);
            StopRecording();
        }

        private void AutoUpdate_Click(object sender, RoutedEventArgs e)
        {
            var s = _app.Settings;
            s.AutoUpdate = AutoUpdateBox.IsChecked == true;
            _app.SaveSettings(s);
        }

        private void Autostart_Click(object sender, RoutedEventArgs e)
        {
            bool want = AutostartBox.IsChecked == true;
            try { if (want != Autostart.IsEnabled) Autostart.Set(want); }
            catch { AutostartBox.IsChecked = Autostart.IsEnabled; }
        }

        private void Slider_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is Slider s)
            {
                s.Value = Math.Clamp(s.Value + (e.Delta > 0 ? 2 : -2), 0, 100);
                e.Handled = true;
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // окно живёт всё время работы приложения (Alt+F4 просто прячет)
            if (_app.IsExiting) return;
            e.Cancel = true;
            HideFlyout();
        }
    }
}
