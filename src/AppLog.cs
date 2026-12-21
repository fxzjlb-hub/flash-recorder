using System;
using System.IO;
using System.Text;

namespace FlashRecorder
{
    internal static class AppLog
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    string path = AppPaths.LogFile;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    FileInfo fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        string old = path + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(path, old);
                    }
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message + Environment.NewLine;
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
            }
            catch
            {
                // Diagnostics must never become a reason for the capture itself to fail.
            }
        }

        public static void Error(string context, Exception ex)
        {
            if (ex == null)
            {
                Write("ERROR " + context);
                return;
            }
            Write("ERROR " + context + ": " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}
