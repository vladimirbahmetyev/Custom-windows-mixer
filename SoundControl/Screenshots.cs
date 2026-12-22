using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SoundControl
{
    /// <summary>
    /// Скриншоты для README: SoundControl.exe --screenshots docs
    /// Рисует флайаут и меню трея с демо-данными в PNG (2x, прозрачный фон) и выходит.
    /// Язык — английский (README на английском).
    /// </summary>
    public static class Screenshots
    {
        private const double Scale = 2;

        public static async void Run(App app, string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);

                var flyout = new FlyoutWindow(app) { ShowActivated = false, Left = -20000, Top = 0 };
                flyout.Show();

                flyout.LoadDemoMixer(showHidden: false);
                await Render(flyout, Path.Combine(dir, "mixer.png"));

                flyout.LoadDemoMixer(showHidden: true);
                await Render(flyout, Path.Combine(dir, "mixer-hidden.png"));

                flyout.LoadDemoSettings();
                await Render(flyout, Path.Combine(dir, "settings.png"));

                var host = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                    ShowInTaskbar = false, ShowActivated = false, Width = 1, Height = 1, Left = -20000, Top = 0,
                };
                host.Show();
                var menu = new TrayMenu(app).OpenForScreenshot(host);
                await Idle();
                Save(menu, menu.ActualWidth, menu.ActualHeight, Path.Combine(dir, "tray-menu.png"));
                menu.IsOpen = false;

                Console.WriteLine($"Screenshots saved to {Path.GetFullPath(dir)}");
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                Environment.ExitCode = 1;
            }
            app.Quit();
        }

        private static async Task Idle() =>
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

        private static async Task Render(Window w, string path)
        {
            await Idle();
            w.UpdateLayout();
            await Idle();
            // корень шаблона окна: лежит в (0,0) и включает поля с тенью
            var root = (Visual)VisualTreeHelper.GetChild(w, 0);
            Save(root, w.ActualWidth, w.ActualHeight, path);
        }

        private static void Save(Visual v, double width, double height, string path)
        {
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(width * Scale), (int)Math.Ceiling(height * Scale),
                96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            rtb.Render(v);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        }
    }
}
