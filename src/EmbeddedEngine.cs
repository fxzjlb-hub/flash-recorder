using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace FlashRecorder
{
    /// <summary>
    /// The recording engine travels inside the single executable as a gzip resource.
    /// It is unpacked once into a versioned per-user folder; no installer or PATH lookup is needed.
    /// </summary>
    internal static class EmbeddedEngine
    {
        public const string ResourceName = "FlashRecorder.Embedded.ffmpeg.exe.gz";
        private const long ExpectedMinBytes = 50000000;
        private static readonly object Gate = new object();
        private static Task<string> pending;

        public static Task<string> PrepareAsync()
        {
            lock (Gate)
            {
                if (pending == null) pending = Task.Run(new Func<string>(Prepare));
                return pending;
            }
        }

        public static void ResetAfterFailure()
        {
            lock (Gate)
            {
                if (pending != null && pending.IsCompleted) pending = null;
            }
        }

        private static string Prepare()
        {
            string target = AppPaths.EngineFile;
            try
            {
                FileInfo existing = new FileInfo(target);
                if (existing.Exists && existing.Length >= ExpectedMinBytes) return target;
                DateTime started = DateTime.Now;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string temp = target + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".partial";
                try
                {
                    using (Stream source = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
                    {
                        if (source == null) throw new InvalidOperationException("程序包中缺少录制内核资源。");
                        using (GZipStream gzip = new GZipStream(source, CompressionMode.Decompress))
                        using (FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1048576))
                        {
                            gzip.CopyTo(output, 1048576);
                            output.Flush(true);
                        }
                    }
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(temp, target);
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                }
                FileInfo result = new FileInfo(target);
                if (!result.Exists || result.Length < ExpectedMinBytes) throw new IOException("录制内核解压后大小异常。");
                AppLog.Write("Engine unpacked: " + target + " (" + result.Length + " bytes, " + (int)(DateTime.Now - started).TotalMilliseconds + " ms)");
                return target;
            }
            catch (Exception ex)
            {
                AppLog.Error("解包录制内核失败", ex);
                throw new InvalidOperationException("录制组件初始化失败：" + ex.Message, ex);
            }
        }
    }
}
