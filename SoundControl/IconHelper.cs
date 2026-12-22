using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SoundControl
{
    public static class IconHelper
    {
        private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

        public static ImageSource? ForApp(string? exePath, bool isSystem)
        {
            string key = isSystem ? "#system" : exePath ?? "";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            ImageSource? result = null;
            try
            {
                string? path = isSystem
                    ? System.IO.Path.Combine(Environment.SystemDirectory, "SndVol.exe")
                    : exePath;
                if (path != null && System.IO.File.Exists(path))
                {
                    using var ico = Icon.ExtractAssociatedIcon(path);
                    if (ico != null)
                    {
                        var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        result = src;
                    }
                }
            }
            catch { }

            Cache[key] = result;
            return result;
        }

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static bool TaskbarIsLight()
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        }

        // Звуковая волна «Sound 2» (Software Mansion Curved Line Icons, CC BY 4.0, svgrepo.com/svg/506325):
        // полоски в координатах viewBox 0..24 — x, y1, y2.
        private static readonly float[][] WaveBars =
        {
            new[] { 3f, 11f, 13f }, new[] { 6f, 8f, 16f }, new[] { 9f, 10f, 14f }, new[] { 12f, 7f, 17f },
            new[] { 15f, 4f, 20f }, new[] { 18f, 9f, 15f }, new[] { 21f, 11f, 13f },
        };

        /// <summary>
        /// Иконка трея: звуковая волна цвета панели задач.
        /// level: 0 = без звука (волна приглушена и перечёркнута), иначе обычная.
        /// </summary>
        public static Icon CreateTrayIcon(int level, int sizePx)
        {
            bool light = TaskbarIsLight();
            var baseColor = light ? System.Drawing.Color.Black : System.Drawing.Color.White;
            bool muted = level == 0;

            using var bmp = new Bitmap(sizePx, sizePx);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // вписываем 24x24 почти во всю иконку: в трее важна каждая точка
                float k = sizePx / 24f * 1.08f;
                float off = (sizePx - 24 * k) / 2;
                var waveColor = muted ? System.Drawing.Color.FromArgb(110, baseColor) : baseColor;
                using var pen = new System.Drawing.Pen(waveColor, Math.Max(1.15f, 2.0f * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                foreach (var b in WaveBars)
                {
                    float x = off + b[0] * k;
                    g.DrawLine(pen, x, off + b[1] * k, x, off + b[2] * k);
                }

                if (muted)
                {
                    using var slash = new System.Drawing.Pen(baseColor, Math.Max(1.3f, 2.2f * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(slash, sizePx * 0.18f, sizePx * 0.18f, sizePx * 0.82f, sizePx * 0.82f);
                }
            }
            IntPtr h = bmp.GetHicon();
            var icon = (Icon)Icon.FromHandle(h).Clone();
            DestroyIcon(h);
            return icon;
        }
    }
}
