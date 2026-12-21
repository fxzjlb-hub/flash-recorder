using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using WinForms = System.Windows.Forms;

namespace FlashRecorder
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool createdNew;
            using (Mutex instanceMutex = new Mutex(true, AppPaths.MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (EventWaitHandle existing = EventWaitHandle.OpenExisting(AppPaths.ShowEventName))
                        {
                            existing.Set();
                        }
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error("唤起已有实例失败", ex);
                    }
                    return 0;
                }

                WinForms.Application.EnableVisualStyles();
                WinForms.Application.SetCompatibleTextRenderingDefault(false);

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppPaths.ShowEventName))
                {
                    System.Windows.Application app = new System.Windows.Application();
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    MainWindow window;
                    try
                    {
                        window = new MainWindow();
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error("应用启动失败", ex);
                        WinForms.MessageBox.Show("闪录启动失败：" + ex.Message + "\n\n详细信息已写入日志：\n" + AppPaths.LogFile, "闪录 FlashRecorder", WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Error);
                        return 1;
                    }

                    app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                    {
                        AppLog.Error("界面线程未处理异常", e.Exception);
                    };

                    bool showMinimized = false;
                    if (args != null)
                    {
                        foreach (string arg in args)
                        {
                            if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase)) showMinimized = true;
                        }
                    }

                    Thread listener = new Thread(delegate()
                    {
                        while (true)
                        {
                            try
                            {
                                showEvent.WaitOne();
                                if (app.Dispatcher.HasShutdownStarted) break;
                                app.Dispatcher.BeginInvoke(new Action(window.ShowMainWindow));
                            }
                            catch (Exception ex)
                            {
                                AppLog.Error("监听实例唤醒事件失败", ex);
                                break;
                            }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Name = "FlashRecorder.ActivationListener";
                    listener.Start();

                    if (!showMinimized) window.Show();
                    else new WindowInteropHelper(window).EnsureHandle();
                    int exitCode = app.Run();
                    try { showEvent.Set(); } catch { }
                    return exitCode;
                }
            }
        }
    }
}
