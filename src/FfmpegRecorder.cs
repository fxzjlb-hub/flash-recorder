using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace FlashRecorder
{
    internal sealed class RecordingResult
    {
        public string Path;
        public string Error;
        public double Seconds;
        public long Bytes;
        public int ExitCode;
        public string Mode;
        public bool Success { get { return Error == null && File.Exists(Path) && Bytes > 0; } }
    }

    /// <summary>
    /// Owns one FFmpeg process per recording. Hardware Desktop Duplication (ddagrab) is preferred;
    /// if it cannot start (RDP, virtual display, driver), GDI capture is used without user intervention.
    /// </summary>
    internal sealed class FfmpegRecorder : IDisposable
    {
        private const int StartupProbeMs = 1300;
        private const int GracefulExitMs = 15000;
        private readonly StringBuilder stderr = new StringBuilder();
        private readonly object gate = new object();
        private Process process;
        private string outputPath;
        private string mode;
        private DateTime startedAt;
        private bool announced;
        private bool stopSignalSent;
        private volatile bool exitedBeforeReady;
        private string lastDdaDiagnostic = string.Empty;
        private bool disposed;

        public event EventHandler UnexpectedExit;

        public string OutputPath { get { return outputPath; } }
        public bool IsRecording { get { lock (gate) { return process != null && announced && !stopSignalSent; } } }

        public async Task<string> StartAsync(string enginePath, string saveDirectory, int frameRate)
        {
            return await Task.Run(new Func<string>(delegate { return StartCore(enginePath, saveDirectory, frameRate); }));
        }

        private string StartCore(string enginePath, string saveDirectory, int frameRate)
        {
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException("FfmpegRecorder");
                if (process != null) throw new InvalidOperationException("已有录屏任务正在进行。");
            }
            if (!File.Exists(enginePath)) throw new InvalidOperationException("找不到录制内核文件：" + enginePath);
            try
            {
                Directory.CreateDirectory(saveDirectory);
                string path = CreateUniquePath(saveDirectory);
                string probe = Path.Combine(saveDirectory, ".flashrecorder_write_test_" + Process.GetCurrentProcess().Id + ".tmp");
                using (FileStream fs = new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose))
                {
                    fs.WriteByte(0);
                }
                lock (gate)
                {
                    outputPath = path;
                    stderr.Length = 0;
                    announced = false;
                    stopSignalSent = false;
                    exitedBeforeReady = false;
                    lastDdaDiagnostic = string.Empty;
                }

                string ddaArgs = BuildDdaArguments(frameRate, path);
                Process dda = Launch(enginePath, ddaArgs);
                if (WaitForReady(dda))
                {
                    Activate(dda, "Intel/AMD/NVIDIA 桌面复制 (ddagrab)");
                    AppLog.Write("Recording started [ddagrab] -> " + path);
                    return path;
                }
                lastDdaDiagnostic = Summarize(stderr.ToString());
                AppLog.Write("ddagrab did not stay up; falling back to gdigrab. " + lastDdaDiagnostic);
                Retire(dda);
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                lock (gate) { stderr.Length = 0; exitedBeforeReady = false; }
                string gdiArgs = BuildGdiArguments(frameRate, path);
                Process gdi = Launch(enginePath, gdiArgs);
                if (WaitForReady(gdi))
                {
                    Activate(gdi, "Windows GDI 兼容捕获 (gdigrab)");
                    AppLog.Write("Recording started [gdigrab fallback] -> " + path);
                    return path;
                }
                string gdiDiagnostic = Summarize(stderr.ToString());
                Retire(gdi);
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                throw new InvalidOperationException("FFmpeg 未能开始捕获。" + gdiDiagnostic);
            }
            catch (Exception ex)
            {
                AppLog.Error("启动录屏失败", ex);
                lock (gate) { announced = false; }
                throw;
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static string BuildOutputArguments(string path)
        {
            return "-an -sn -dn -c:v libx264 -preset ultrafast -crf 21 -pix_fmt yuv420p -movflags +faststart -y " + Quote(path);
        }

        private static string BuildDdaArguments(int fps, string path)
        {
            string fpsText = fps.ToString(CultureInfo.InvariantCulture);
            return "-hide_banner -loglevel warning -nostats -filter_complex \"ddagrab=output_idx=0:framerate=" + fpsText + ",hwdownload,format=bgra\" " + BuildOutputArguments(path);
        }

        private static string BuildGdiArguments(int fps, string path)
        {
            return "-hide_banner -loglevel warning -nostats -f gdigrab -framerate " + fps.ToString(CultureInfo.InvariantCulture) + " -i desktop -vf \"scale=trunc(iw/2)*2:trunc(ih/2)*2\" " + BuildOutputArguments(path);
        }

        private Process Launch(string enginePath, string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = enginePath;
            psi.Arguments = arguments;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardInput = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.WorkingDirectory = Path.GetDirectoryName(outputPath);
            Process p = new Process();
            p.StartInfo = psi;
            p.EnableRaisingEvents = true;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (gate)
                {
                    if (stderr.Length < 65536) stderr.AppendLine(e.Data);
                }
            };
            p.Exited += OnProcessExited;
            lock (gate) { process = p; }
            try
            {
                p.Start();
            }
            catch
            {
                lock (gate) { if (ReferenceEquals(process, p)) process = null; }
                p.Dispose();
                throw;
            }
            p.BeginErrorReadLine();
            p.BeginOutputReadLine();
            return p;
        }

        private bool WaitForReady(Process p)
        {
            if (!p.WaitForExit(StartupProbeMs))
            {
                return !p.HasExited && !exitedBeforeReady;
            }
            return false;
        }

        private void Activate(Process p, string captureMode)
        {
            lock (gate)
            {
                process = p;
                mode = captureMode;
                startedAt = DateTime.Now;
                announced = true;
            }
        }

        private void Retire(Process p)
        {
            try
            {
                if (p != null)
                {
                    if (!p.HasExited) p.Kill();
                    p.WaitForExit(3000);
                    p.Dispose();
                }
            }
            catch (Exception ex) { AppLog.Error("回收探测进程", ex); }
        }

        private void OnProcessExited(object sender, EventArgs e)
        {
            Process p = sender as Process;
            bool early = false;
            bool notify = false;
            lock (gate)
            {
                if (!ReferenceEquals(p, process) || stopSignalSent || disposed) return;
                if (!announced)
                {
                    exitedBeforeReady = true;
                    early = true;
                }
                else
                {
                    notify = true;
                }
            }
            if (early) return;
            if (notify)
            {
                AppLog.Write("Recording process exited unexpectedly. " + Summarize(stderr.ToString()));
                EventHandler handler = UnexpectedExit;
                if (handler != null)
                {
                    try { handler(this, EventArgs.Empty); }
                    catch (Exception ex) { AppLog.Error("处理意外结束事件", ex); }
                }
            }
        }

        private static string Summarize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "没有可用的错误输出。";
            string[] lines = text.Replace("\r", string.Empty).Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length > 0)
                {
                    if (line.Length > 360) line = line.Substring(0, 360) + "…";
                    return line;
                }
            }
            return "没有可用的错误输出。";
        }

        private static string CreateUniquePath(string directory)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string baseName = "录屏_" + stamp;
            string path = Path.Combine(directory, baseName + ".mp4");
            int suffix = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(directory, baseName + "_" + suffix.ToString(CultureInfo.InvariantCulture) + ".mp4");
                suffix++;
            }
            return path;
        }

        public async Task<RecordingResult> StopAsync()
        {
            Process p;
            string path;
            DateTime begin;
            string captureMode;
            lock (gate)
            {
                p = process;
                path = outputPath;
                begin = startedAt;
                captureMode = mode;
                if (p == null) return new RecordingResult { Path = path, Error = "当前没有正在进行的录屏。" };
                stopSignalSent = true;
                announced = false;
            }
            AppLog.Write("Stopping recording; sending q to FFmpeg.");
            try
            {
                if (!p.HasExited)
                {
                    try
                    {
                        p.StandardInput.WriteLine("q");
                        p.StandardInput.Flush();
                    }
                    catch (Exception ex) { AppLog.Error("写入 FFmpeg 停止指令", ex); }
                    bool exited = await Task.Run(new Func<bool>(delegate { return p.WaitForExit(GracefulExitMs); }));
                    if (!exited)
                    {
                        AppLog.Write("FFmpeg missed graceful stop deadline; terminating process.");
                        try { p.Kill(); } catch (Exception ex) { AppLog.Error("结束 FFmpeg 进程", ex); }
                        await Task.Run(new Action(delegate { p.WaitForExit(4000); }));
                    }
                }
                try { p.WaitForExit(); } catch { }
                int exitCode = -1;
                try { exitCode = p.ExitCode; } catch { }
                double seconds = (DateTime.Now - begin).TotalSeconds;
                string errors;
                lock (gate) { errors = stderr.ToString(); }
                FileInfo fi = new FileInfo(path);
                long bytes = fi.Exists ? fi.Length : 0;
                RecordingResult result = new RecordingResult();
                result.Path = path;
                result.Seconds = seconds;
                result.Bytes = bytes;
                result.ExitCode = exitCode;
                result.Mode = captureMode;
                if (exitCode != 0)
                {
                    result.Error = "录制内核异常结束（退出码 " + exitCode + "）。" + Summarize(errors);
                }
                else if (bytes <= 0)
                {
                    result.Error = "录制已停止，但没有生成有效的视频文件。" + Summarize(errors);
                }
                AppLog.Write("Recording stopped: exit=" + exitCode + ", bytes=" + bytes + ", seconds=" + seconds.ToString("0.0", CultureInfo.InvariantCulture) + ", file=" + path);
                if (!string.IsNullOrEmpty(errors)) AppLog.Write("FFmpeg diagnostics: " + Summarize(errors));
                return result;
            }
            finally
            {
                try { p.StandardInput.Close(); } catch { }
                try { p.Dispose(); } catch { }
                lock (gate)
                {
                    if (ReferenceEquals(process, p)) process = null;
                    announced = false;
                    stopSignalSent = false;
                }
            }
        }

        public void Dispose()
        {
            Process p = null;
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                p = process;
                if (p != null)
                {
                    stopSignalSent = true;
                    announced = false;
                }
            }
            if (p != null)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.StandardInput.WriteLine("q");
                        p.StandardInput.Flush();
                        if (!p.WaitForExit(5000)) p.Kill();
                    }
                    p.Dispose();
                }
                catch (Exception ex) { AppLog.Error("退出时停止录屏", ex); }
            }
        }
    }
}
