using System;
using System.IO;
using System.Reflection;
using System.Text;

namespace FlashRecorder
{
    /// <summary>All runtime locations and embedded resources in one place.</summary>
    internal static class AppPaths
    {
        public const string ProductName = "闪录";
        public const string ProductTitle = "闪录 FlashRecorder";
        public const string Version = "1.0.0";
        public const string EngineVersion = "6.1.1";
        public const string MutexName = "Local\\FlashRecorder.SingleInstance.v1";
        public const string ShowEventName = "Local\\FlashRecorder.ShowMain.v1";
        public const string RecordHotkeyDefault = "Ctrl+Alt+R";
        public const string ScreenshotHotkeyDefault = "Ctrl+Alt+S";

        public static string RoamingDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FlashRecorder"); }
        }

        public static string LocalDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlashRecorder"); }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(RoamingDir, "settings.xml"); }
        }

        public static string LogFile
        {
            get { return Path.Combine(LocalDir, "logs", "FlashRecorder.log"); }
        }

        public static string EngineFile
        {
            get { return Path.Combine(Path.Combine(Path.Combine(LocalDir, "engine"), "ffmpeg-" + EngineVersion), "ffmpeg.exe"); }
        }

        public static string DefaultSaveDirectory
        {
            get
            {
                string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                if (string.IsNullOrEmpty(videos))
                {
                    videos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos");
                }
                return Path.Combine(videos, "FlashRecorder");
            }
        }

        public static string ResourceText(string resourceName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("缺少内嵌界面资源: " + resourceName);
                }
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        public static byte[] ResourceBytes(string resourceName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("缺少内嵌资源: " + resourceName);
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }
    }
}
