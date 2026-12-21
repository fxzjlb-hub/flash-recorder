using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace FlashRecorder
{
    internal sealed class ScreenshotResult
    {
        public string Path;
        public string Error;
        public long Bytes;
        public int Width;
        public int Height;
        public bool Success { get { return Error == null && File.Exists(Path) && Bytes > 0; } }
    }

    internal static class ScreenshotService
    {
        public static ScreenshotResult CapturePrimary(string saveDirectory)
        {
            ScreenshotResult result = new ScreenshotResult();
            string path = null;
            try
            {
                Directory.CreateDirectory(saveDirectory);
                Rectangle bounds = Screen.PrimaryScreen.Bounds;
                if (bounds.Width <= 0 || bounds.Height <= 0) throw new InvalidOperationException("没有可用的显示屏。");
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string baseName = "截屏_" + stamp;
                path = Path.Combine(saveDirectory, baseName + ".png");
                int suffix = 2;
                while (File.Exists(path))
                {
                    path = Path.Combine(saveDirectory, baseName + "_" + suffix.ToString(CultureInfo.InvariantCulture) + ".png");
                    suffix++;
                }
                using (Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                    }
                    bitmap.Save(path, ImageFormat.Png);
                }
                FileInfo fi = new FileInfo(path);
                result.Path = path;
                result.Bytes = fi.Length;
                result.Width = bounds.Width;
                result.Height = bounds.Height;
                AppLog.Write("Screenshot saved: " + path + " (" + bounds.Width + "x" + bounds.Height + ", " + fi.Length + " bytes)");
                return result;
            }
            catch (Exception ex)
            {
                AppLog.Error("截图失败", ex);
                try { if (path != null && File.Exists(path)) File.Delete(path); } catch { }
                result.Path = path;
                result.Error = "截图失败：" + ex.Message;
                return result;
            }
        }
    }
}
