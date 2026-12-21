using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace FlashRecorder
{
    internal sealed class MainWindow : Window
    {
        private const int HotkeyRecord = 0x4101;
        private const int HotkeyScreenshot = 0x4102;
        private const int HotkeyProbe = 0x4103;

        private enum CaptureState { Idle, Preparing, Recording, Stopping }
        private enum HotkeyTarget { None, Record, Screenshot }

        private FrameworkElement root;
        private AppSettings settings;
        private readonly FfmpegRecorder recorder = new FfmpegRecorder();
        private ToastWindow toast;
        private IntPtr hwnd;
        private HwndSource source;

        private CaptureState state = CaptureState.Idle;
        private HotkeyTarget captureTarget = HotkeyTarget.None;
        private DateTime hotkeyGuardUntil = DateTime.MinValue;
        private DateTime recordingStarted;
        private bool initializingUi;
        private bool exiting;
        private bool exitRequested;
        private bool cleaned;
        private bool handlingUnexpected;
        private volatile bool unexpectedExitPending;
        private bool hotkeyWarningShown;
        private string hotkeyWarning;
        private bool recordHotkeyActive;
        private bool shotHotkeyActive;

        private readonly DispatcherTimer recordingTimer = new DispatcherTimer();
        private readonly DispatcherTimer volumeSaveTimer = new DispatcherTimer();

        private System.Drawing.Icon trayIdleIcon;
        private System.Drawing.Icon trayRecIcon;
        private WinForms.NotifyIcon trayIcon;
        private WinForms.ContextMenuStrip trayMenu;
        private WinForms.ToolStripMenuItem trayToggleItem;

        // Controls
        private TextBlock statusText;
        private TextBlock timerText;
        private Button recordButton;
        private TextBlock recordButtonText;
        private Button snapshotButton;
        private Button recordHotkeyButton;
        private TextBlock recordHotkeyText;
        private Button screenshotHotkeyButton;
        private TextBlock screenshotHotkeyText;
        private TextBlock hotkeyMessageText;
        private TextBlock saveDirectoryText;
        private Button browseDirectoryButton;
        private Button openDirectoryButton;
        private TextBlock saveDirErrorText;
        private ToggleButton soundEnabledToggle;
        private Slider volumeSlider;
        private TextBlock volumeValueText;
        private Button testSoundButton;
        private ToggleButton autoStartToggle;

        private Brush hotkeyButtonDefaultBackground;
        private Brush hotkeyButtonDefaultBorder;

        public MainWindow()
        {
            settings = AppSettings.CreateDefault();
            try
            {
                AppSettings loaded = AppSettings.Load();
                if (loaded != null) settings = loaded;
            }
            catch (Exception ex)
            {
                AppLog.Error("加载设置失败，使用默认值", ex);
            }
            settings.Normalize();

            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("FlashRecorder.UI.MainWindow.xaml"))
                {
                    if (stream == null) throw new InvalidOperationException("缺少主界面资源。");
                    root = (FrameworkElement)XamlReader.Load(stream);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("加载主界面失败", ex);
                throw;
            }

            Title = AppPaths.ProductTitle;
            Content = root;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 600;
            Background = ColorBrush("#FF17191D");
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            BindControls();
            LoadIcons();
            ConfigureTimers();
            AttachEvents();
            InitializeTray();
            RefreshFromSettings();
            SetState(CaptureState.Idle);
        }

        private static SolidColorBrush ColorBrush(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private T Find<T>(string name) where T : class
        {
            object value = root.FindName(name);
            T typed = value as T;
            if (typed == null) throw new InvalidOperationException("界面元素缺失或类型不匹配: " + name);
            return typed;
        }

        private void BindControls()
        {
            statusText = Find<TextBlock>("StatusText");
            timerText = Find<TextBlock>("TimerText");
            recordButton = Find<Button>("RecordButton");
            recordButtonText = Find<TextBlock>("RecordButtonText");
            snapshotButton = Find<Button>("SnapshotButton");
            recordHotkeyButton = Find<Button>("RecordHotkeyButton");
            recordHotkeyText = Find<TextBlock>("RecordHotkeyText");
            screenshotHotkeyButton = Find<Button>("ScreenshotHotkeyButton");
            screenshotHotkeyText = Find<TextBlock>("ScreenshotHotkeyText");
            hotkeyMessageText = Find<TextBlock>("HotkeyMessageText");
            saveDirectoryText = Find<TextBlock>("SaveDirectoryText");
            browseDirectoryButton = Find<Button>("BrowseDirectoryButton");
            openDirectoryButton = Find<Button>("OpenDirectoryButton");
            saveDirErrorText = Find<TextBlock>("SaveDirErrorText");
            soundEnabledToggle = Find<ToggleButton>("SoundEnabledToggle");
            volumeSlider = Find<Slider>("VolumeSlider");
            volumeValueText = Find<TextBlock>("VolumeValueText");
            testSoundButton = Find<Button>("TestSoundButton");
            autoStartToggle = Find<ToggleButton>("AutoStartToggle");
            hotkeyButtonDefaultBackground = recordHotkeyButton.Background;
            hotkeyButtonDefaultBorder = recordHotkeyButton.BorderBrush;
        }

        private void LoadIcons()
        {
            try
            {
                using (Stream s1 = Assembly.GetExecutingAssembly().GetManifestResourceStream("FlashRecorder.Embedded.app.ico"))
                using (Stream s2 = Assembly.GetExecutingAssembly().GetManifestResourceStream("FlashRecorder.Embedded.app-rec.ico"))
                {
                    if (s1 != null) trayIdleIcon = new System.Drawing.Icon(s1);
                    if (s2 != null) trayRecIcon = new System.Drawing.Icon(s2);
                }
                if (trayIdleIcon != null)
                {
                    Icon = Imaging.CreateBitmapSourceFromHIcon(trayIdleIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("加载应用图标失败", ex);
            }
        }

        private void ConfigureTimers()
        {
            recordingTimer.Interval = TimeSpan.FromMilliseconds(200);
            recordingTimer.Tick += delegate { UpdateElapsed(); };
            volumeSaveTimer.Interval = TimeSpan.FromMilliseconds(380);
            volumeSaveTimer.Tick += delegate { volumeSaveTimer.Stop(); Persist(true); };
        }

        private void AttachEvents()
        {
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closing += OnClosing;
            Closed += delegate { CleanupResources(); };
            Deactivated += delegate { if (captureTarget != HotkeyTarget.None) CancelHotkeyCapture(""); };
            PreviewKeyDown += OnPreviewKeyDown;
            PreviewMouseDown += OnPreviewMouseDown;

            recordButton.Click += OnRecordButtonClick;
            snapshotButton.Click += delegate { TakeScreenshot(); };
            recordHotkeyButton.Click += delegate { ToggleHotkeyCapture(HotkeyTarget.Record); };
            screenshotHotkeyButton.Click += delegate { ToggleHotkeyCapture(HotkeyTarget.Screenshot); };
            browseDirectoryButton.Click += OnBrowseDirectory;
            openDirectoryButton.Click += OnOpenDirectory;
            testSoundButton.Click += OnTestSound;
            soundEnabledToggle.Checked += OnSoundToggleChanged;
            soundEnabledToggle.Unchecked += OnSoundToggleChanged;
            autoStartToggle.Checked += OnAutoStartChanged;
            autoStartToggle.Unchecked += OnAutoStartChanged;
            volumeSlider.ValueChanged += OnVolumeChanged;
            recorder.UnexpectedExit += OnRecorderUnexpectedExit;
        }

        private void InitializeTray()
        {
            if (trayIdleIcon == null) return;
            trayMenu = new WinForms.ContextMenuStrip();
            trayToggleItem = new WinForms.ToolStripMenuItem("开始录屏");
            WinForms.ToolStripMenuItem shot = new WinForms.ToolStripMenuItem("截屏");
            WinForms.ToolStripMenuItem show = new WinForms.ToolStripMenuItem("显示主窗口");
            WinForms.ToolStripMenuItem open = new WinForms.ToolStripMenuItem("打开保存文件夹");
            WinForms.ToolStripMenuItem exit = new WinForms.ToolStripMenuItem("退出闪录");
            trayToggleItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleFromTray)); };
            shot.Click += delegate { Dispatcher.BeginInvoke(new Action(TakeScreenshot)); };
            show.Click += delegate { Dispatcher.BeginInvoke(new Action(ShowMainWindow)); };
            open.Click += delegate { Dispatcher.BeginInvoke(new Action(OpenSaveDirectory)); };
            exit.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitFromTray)); };
            trayMenu.Items.Add(trayToggleItem);
            trayMenu.Items.Add(shot);
            trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            trayMenu.Items.Add(show);
            trayMenu.Items.Add(open);
            trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            trayMenu.Items.Add(exit);
            trayMenu.Opening += delegate { UpdateTrayMenu(); };

            trayIcon = new WinForms.NotifyIcon();
            trayIcon.Icon = trayIdleIcon;
            trayIcon.Text = "闪录";
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(ShowMainWindow)); };
            trayIcon.Visible = true;
        }

        private void UpdateTrayMenu()
        {
            if (trayToggleItem == null) return;
            if (state == CaptureState.Idle) trayToggleItem.Text = "开始录屏";
            else if (state == CaptureState.Recording) trayToggleItem.Text = "停止并保存";
            else { trayToggleItem.Text = "处理中…"; trayToggleItem.Enabled = false; return; }
            trayToggleItem.Enabled = !exiting;
        }

        private void UpdateTrayIcon(bool recording)
        {
            if (trayIcon == null) return;
            trayIcon.Icon = recording && trayRecIcon != null ? trayRecIcon : trayIdleIcon;
            trayIcon.Text = recording ? "闪录 · 录制中" : "闪录";
        }

        private async void ToggleFromTray()
        {
            try { await ToggleRecordingAsync(); }
            catch (Exception ex) { AppLog.Error("托盘录屏切换异常", ex); }
        }

        private async void ExitFromTray()
        {
            try { await ExitApplicationAsync(); }
            catch (Exception ex) { AppLog.Error("托盘退出异常", ex); FinishExit(); }
        }

        public void ShowMainWindow()
        {
            if (exiting) return;
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            if (hwnd != IntPtr.Zero) NativeMethods.SetForegroundWindow(hwnd);
            Focus();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!hotkeyWarningShown)
            {
                hotkeyWarningShown = true;
                if (!string.IsNullOrEmpty(hotkeyWarning))
                {
                    Notify(ToastKind.Error, "快捷键未生效", hotkeyWarning, "", 6000);
                }
            }
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (!exiting)
            {
                e.Cancel = true;
                Hide();
            }
        }

        private void Notify(ToastKind kind, string title, string detail, string badge, int durationMs)
        {
            if (cleaned) return;
            try
            {
                if (toast == null) toast = new ToastWindow();
                toast.ShowToast(kind, title, detail, badge, durationMs);
            }
            catch (Exception ex)
            {
                AppLog.Error("显示通知失败", ex);
            }
        }

        private bool Persist(bool notifyErrors)
        {
            string error;
            bool ok = settings.TrySave(out error);
            if (!ok)
            {
                AppLog.Write("保存设置失败: " + (error ?? "unknown"));
                if (notifyErrors && !cleaned && !exiting)
                {
                    Notify(ToastKind.Error, "设置未能保存", Shorten(error, 160), "", 5200);
                }
                return false;
            }
            return true;
        }

        private static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "";
            string line = value.Replace("\r", " ").Replace("\n", " ").Trim();
            if (line.Length <= max) return line;
            return line.Substring(0, Math.Max(0, max - 1)) + "…";
        }

        private void RefreshFromSettings()
        {
            initializingUi = true;
            try
            {
                recordHotkeyText.Text = settings.RecordChord.ToDisplayString();
                screenshotHotkeyText.Text = settings.ScreenshotChord.ToDisplayString();
                string dir = settings.SaveDirectory ?? "";
                saveDirectoryText.Text = dir;
                saveDirectoryText.ToolTip = dir;
                soundEnabledToggle.IsChecked = settings.SoundEnabled;
                volumeSlider.Value = settings.Volume;
                volumeValueText.Text = settings.Volume + "%";
                testSoundButton.IsEnabled = settings.SoundEnabled;
                autoStartToggle.IsChecked = AutoStartManager.IsEnabled();
                saveDirErrorText.Visibility = Visibility.Collapsed;
            }
            finally
            {
                initializingUi = false;
            }
        }

        private static string FormatDuration(double seconds)
        {
            TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            int totalHours = (int)t.TotalHours;
            if (totalHours > 0) return totalHours.ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
            return t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }

        private static string FormatElapsed(TimeSpan t)
        {
            int totalHours = (int)t.TotalHours;
            return totalHours.ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 KB";
            if (bytes >= 1073741824L) return (bytes / 1073741824.0).ToString("0.00") + " GB";
            if (bytes >= 1048576L) return (bytes / 1048576.0).ToString("0.0") + " MB";
            return Math.Max(1, bytes / 1024).ToString("0") + " KB";
        }

        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                T typed = current as T;
                if (typed != null) return typed;
                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D) current = VisualTreeHelper.GetParent(current);
                else current = LogicalTreeHelper.GetParent(current);
            }
            return null;
        }

        // ------------------------- Recording state -------------------------

        private async void OnRecordButtonClick(object sender, RoutedEventArgs e)
        {
            await ToggleRecordingAsync();
        }

        private async Task ToggleRecordingAsync()
        {
            if (exiting || handlingUnexpected || state == CaptureState.Preparing || state == CaptureState.Stopping) return;
            if (state == CaptureState.Recording) await StopRecordingAsync(true);
            else await StartRecordingAsync();
        }

        private async Task StartRecordingAsync()
        {
            state = CaptureState.Preparing;
            unexpectedExitPending = false;
            SetState(CaptureState.Preparing);
            Notify(ToastKind.Preparing, "正在准备录屏", "", "", 2600);

            string enginePath = null;
            try
            {
                enginePath = await EmbeddedEngine.PrepareAsync();
            }
            catch (Exception ex)
            {
                EmbeddedEngine.ResetAfterFailure();
                HandleStartFailure("录制组件准备失败", ex.Message);
                return;
            }

            if (exitRequested)
            {
                SetState(CaptureState.Idle);
                FinishExit();
                return;
            }

            try
            {
                await recorder.StartAsync(enginePath, settings.SaveDirectory, settings.FrameRate);
            }
            catch (Exception ex)
            {
                HandleStartFailure("未能开始录屏", ex.Message);
                return;
            }

            recordingStarted = DateTime.Now;
            state = CaptureState.Recording;
            SetState(CaptureState.Recording);
            recordingTimer.Start();

            if (exitRequested)
            {
                await StopRecordingAsync(false);
                return;
            }
            if (unexpectedExitPending)
            {
                await HandleUnexpectedExitAsync();
                return;
            }

            AudioService.Play(true, settings.Volume, settings.SoundEnabled);
            Notify(ToastKind.Recording, "开始录制", "", "", 3200);
        }

        private void HandleStartFailure(string title, string detail)
        {
            unexpectedExitPending = false;
            SetState(CaptureState.Idle);
            string message = Shorten(detail, 180);
            if (string.IsNullOrEmpty(message)) message = "请检查保存目录。";
            AppLog.Write("Start failure: " + title + ": " + message);
            if (exitRequested) { FinishExit(); return; }
            Notify(ToastKind.Error, title, message, "", 5200);
        }

        private async Task StopRecordingAsync(bool userInitiated)
        {
            if (state != CaptureState.Recording) return;
            recordingTimer.Stop();
            SetState(CaptureState.Stopping);

            RecordingResult result = null;
            string failure = null;
            try
            {
                result = await recorder.StopAsync();
            }
            catch (Exception ex)
            {
                failure = ex.Message;
                AppLog.Error("停止录制时出现异常", ex);
            }

            unexpectedExitPending = false;
            SetState(CaptureState.Idle);

            if (result != null && result.Success)
            {
                settings.AddRecent(result.Path, "VIDEO", result.Seconds, result.Bytes, 0, 0);
                Persist(false);
                if (userInitiated && !exitRequested)
                {
                    AudioService.Play(false, settings.Volume, settings.SoundEnabled);
                    Notify(ToastKind.Saved, "录屏已保存", FormatDuration(result.Seconds) + " · " + FormatBytes(result.Bytes), "", 3800);
                }
            }
            else
            {
                string message = result != null && !string.IsNullOrEmpty(result.Error) ? result.Error : (failure ?? "未生成有效的视频文件。");
                AppLog.Write("Recording stop failed: " + Shorten(message, 300));
                if (userInitiated && !exitRequested)
                {
                    Notify(ToastKind.Error, "录屏保存失败", Shorten(message, 180), "", 5200);
                }
            }

            if (exitRequested) FinishExit();
        }

        private void OnRecorderUnexpectedExit(object sender, EventArgs e)
        {
            unexpectedExitPending = true;
            try { Dispatcher.BeginInvoke(new Action(ProcessUnexpectedExit)); }
            catch (Exception ex) { AppLog.Error("调度意外退出处理失败", ex); }
        }

        private void ProcessUnexpectedExit()
        {
            if (state == CaptureState.Recording && unexpectedExitPending && !handlingUnexpected)
            {
                HandleUnexpectedFromDispatcher();
            }
        }

        private async void HandleUnexpectedFromDispatcher()
        {
            await HandleUnexpectedExitAsync();
        }

        private async Task HandleUnexpectedExitAsync()
        {
            if (handlingUnexpected || state != CaptureState.Recording) return;
            handlingUnexpected = true;
            try
            {
                unexpectedExitPending = false;
                recordingTimer.Stop();
                SetState(CaptureState.Stopping);
                RecordingResult result = null;
                try { result = await recorder.StopAsync(); }
                catch (Exception ex) { AppLog.Error("回收意外退出的录制进程失败", ex); }
                SetState(CaptureState.Idle);
                if (result != null && result.Success)
                {
                    settings.AddRecent(result.Path, "VIDEO", result.Seconds, result.Bytes, 0, 0);
                    Persist(false);
                    if (!exitRequested)
                    {
                        AudioService.Play(false, settings.Volume, settings.SoundEnabled);
                        Notify(ToastKind.Saved, "录屏已保存", FormatDuration(result.Seconds) + " · " + FormatBytes(result.Bytes), "", 3800);
                    }
                }
                else
                {
                    string message = result != null ? result.Error : "未生成有效的视频文件。";
                    if (!exitRequested) Notify(ToastKind.Error, "录制意外中断", Shorten(message, 180), "", 5200);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("处理意外结束的录制失败", ex);
                SetState(CaptureState.Idle);
                if (!exitRequested) Notify(ToastKind.Error, "录制意外中断", Shorten(ex.Message, 180), "", 5200);
            }
            finally
            {
                handlingUnexpected = false;
                if (exitRequested) FinishExit();
            }
        }

        private void UpdateElapsed()
        {
            if (state != CaptureState.Recording) return;
            TimeSpan elapsed = DateTime.Now - recordingStarted;
            if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
            timerText.Text = FormatElapsed(elapsed);
        }

        private void SetState(CaptureState next)
        {
            state = next;
            switch (next)
            {
                case CaptureState.Idle:
                    recordButton.IsEnabled = true;
                    snapshotButton.IsEnabled = true;
                    recordButtonText.Text = "开始录屏";
                    statusText.Text = "就绪";
                    statusText.Foreground = ColorBrush("#FFACB5C1");
                    timerText.Text = "00:00:00";
                    UpdateTrayIcon(false);
                    break;
                case CaptureState.Preparing:
                    recordButton.IsEnabled = false;
                    snapshotButton.IsEnabled = false;
                    recordButtonText.Text = "正在准备…";
                    statusText.Text = "准备中";
                    statusText.Foreground = ColorBrush("#FFE2AE48");
                    timerText.Text = "00:00:00";
                    UpdateTrayIcon(false);
                    break;
                case CaptureState.Recording:
                    recordButton.IsEnabled = true;
                    snapshotButton.IsEnabled = true;
                    recordButtonText.Text = "停止并保存";
                    statusText.Text = "录制中";
                    statusText.Foreground = ColorBrush("#FFFF8A80");
                    timerText.Text = "00:00:00";
                    UpdateTrayIcon(true);
                    break;
                case CaptureState.Stopping:
                    recordButton.IsEnabled = false;
                    snapshotButton.IsEnabled = false;
                    recordButtonText.Text = "正在保存…";
                    statusText.Text = "保存中…";
                    statusText.Foreground = ColorBrush("#FFE2AE48");
                    UpdateTrayIcon(false);
                    break;
            }
            UpdateTrayMenu();
        }

        // ------------------------- Screenshot -------------------------

        private void TakeScreenshot()
        {
            if (exiting || cleaned || handlingUnexpected) return;
            if (state == CaptureState.Preparing || state == CaptureState.Stopping) return;
            ScreenshotResult result = ScreenshotService.CapturePrimary(settings.SaveDirectory);
            if (result.Success)
            {
                settings.AddRecent(result.Path, "PHOTO", 0, result.Bytes, result.Width, result.Height);
                Persist(false);
                Notify(ToastKind.Screenshot, "截屏已保存", result.Width + " × " + result.Height + " · " + FormatBytes(result.Bytes), "", 3000);
            }
            else
            {
                AppLog.Write("Screenshot failed: " + (result.Error ?? "unknown"));
                Notify(ToastKind.Error, "截屏未保存", Shorten(result.Error ?? "请检查保存目录。", 160), "", 5200);
            }
        }

        // ------------------------- Settings -------------------------

        private void OnBrowseDirectory(object sender, RoutedEventArgs e)
        {
            if (exitRequested) return;
            using (WinForms.FolderBrowserDialog dialog = new WinForms.FolderBrowserDialog())
            {
                dialog.Description = "选择保存文件夹";
                dialog.ShowNewFolderButton = true;
                string initial = settings.SaveDirectory;
                while (!string.IsNullOrEmpty(initial) && !Directory.Exists(initial)) initial = Path.GetDirectoryName(initial);
                if (!string.IsNullOrEmpty(initial) && Directory.Exists(initial)) dialog.SelectedPath = initial;
                if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
                string chosen = dialog.SelectedPath;
                if (string.IsNullOrEmpty(chosen) || string.Equals(chosen, settings.SaveDirectory, StringComparison.OrdinalIgnoreCase)) return;
                string old = settings.SaveDirectory;
                settings.SaveDirectory = chosen;
                if (Persist(true)) RefreshFromSettings();
                else
                {
                    settings.SaveDirectory = old;
                    RefreshFromSettings();
                }
            }
        }

        private void OnOpenDirectory(object sender, RoutedEventArgs e)
        {
            OpenSaveDirectory();
        }

        private void OpenSaveDirectory()
        {
            try
            {
                Directory.CreateDirectory(settings.SaveDirectory);
                Process.Start(new ProcessStartInfo { FileName = settings.SaveDirectory, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppLog.Error("打开保存文件夹失败", ex);
                Notify(ToastKind.Error, "未打开保存文件夹", Shorten(ex.Message, 160), "", 5000);
            }
        }

        private void OnSoundToggleChanged(object sender, RoutedEventArgs e)
        {
            if (initializingUi) return;
            bool enabled = soundEnabledToggle.IsChecked == true;
            settings.SoundEnabled = enabled;
            testSoundButton.IsEnabled = enabled;
            Persist(true);
        }

        private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (initializingUi || volumeValueText == null) return;
            int v = (int)Math.Round(e.NewValue);
            if (v < 0) v = 0;
            if (v > 100) v = 100;
            settings.Volume = v;
            volumeValueText.Text = v + "%";
            volumeSaveTimer.Stop();
            volumeSaveTimer.Start();
        }

        private void OnTestSound(object sender, RoutedEventArgs e)
        {
            if (!settings.SoundEnabled) return;
            AudioService.Play(true, settings.Volume, true);
        }

        private void OnAutoStartChanged(object sender, RoutedEventArgs e)
        {
            if (initializingUi) return;
            bool requested = autoStartToggle.IsChecked == true;
            string error;
            if (AutoStartManager.TrySetEnabled(requested, out error)) return;
            initializingUi = true;
            try { autoStartToggle.IsChecked = AutoStartManager.IsEnabled(); }
            finally { initializingUi = false; }
            Notify(ToastKind.Error, "开机自启动设置失败", Shorten(string.IsNullOrEmpty(error) ? "注册表更新失败" : error, 160), "", 5200);
        }

        // ------------------------- Hotkeys -------------------------

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            source = HwndSource.FromHwnd(hwnd);
            if (source != null) source.AddHook(WndProc);
            try
            {
                int dark = 1;
                NativeMethods.DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
            }
            catch (Exception ex) { AppLog.Write("Title bar appearance unavailable: " + ex.Message); }
            RegisterInitialHotkeys();
        }

        private void RegisterInitialHotkeys()
        {
            recordHotkeyActive = NativeMethods.RegisterHotKey(hwnd, HotkeyRecord, settings.RecordChord.NativeModifiers | NativeMethods.MOD_NOREPEAT, settings.RecordChord.VirtualKey);
            shotHotkeyActive = NativeMethods.RegisterHotKey(hwnd, HotkeyScreenshot, settings.ScreenshotChord.NativeModifiers | NativeMethods.MOD_NOREPEAT, settings.ScreenshotChord.VirtualKey);
            if (!recordHotkeyActive || !shotHotkeyActive)
            {
                List<string> failed = new List<string>();
                if (!recordHotkeyActive) failed.Add("录屏 " + settings.RecordChord.ToDisplayString());
                if (!shotHotkeyActive) failed.Add("截屏 " + settings.ScreenshotChord.ToDisplayString());
                hotkeyWarning = string.Join("、", failed.ToArray()) + " 已被占用";
                AppLog.Write("Hotkey registration failed: " + hotkeyWarning);
                ShowHotkeyMessage(hotkeyWarning, true);
            }
        }

        private IntPtr WndProc(IntPtr hookHwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HotkeyRecord || id == HotkeyScreenshot)
                {
                    handled = true;
                    OnGlobalHotkey(id == HotkeyRecord ? HotkeyTarget.Record : HotkeyTarget.Screenshot);
                }
            }
            return IntPtr.Zero;
        }

        private async void OnGlobalHotkey(HotkeyTarget target)
        {
            if (exiting) return;
            if (captureTarget != HotkeyTarget.None && DateTime.UtcNow < hotkeyGuardUntil) return;
            if (target == HotkeyTarget.Record) await ToggleRecordingAsync();
            else if (target == HotkeyTarget.Screenshot) TakeScreenshot();
        }

        private bool ProbeChord(HotkeyChord chord)
        {
            if (hwnd == IntPtr.Zero) return false;
            if (!NativeMethods.RegisterHotKey(hwnd, HotkeyProbe, chord.NativeModifiers | NativeMethods.MOD_NOREPEAT, chord.VirtualKey)) return false;
            NativeMethods.UnregisterHotKey(hwnd, HotkeyProbe);
            return true;
        }

        private bool ReplaceHotkeys(HotkeyChord newRecord, HotkeyChord newShot, out string error)
        {
            error = null;
            HotkeyChord oldRecord = settings.RecordChord;
            HotkeyChord oldShot = settings.ScreenshotChord;
            bool oldRecordActive = recordHotkeyActive;
            bool oldShotActive = shotHotkeyActive;

            if (!newRecord.SameAs(oldRecord) && !ProbeChord(newRecord))
            {
                error = "录屏快捷键已被占用";
                return false;
            }
            if (!newShot.SameAs(oldShot) && !ProbeChord(newShot))
            {
                error = "截屏快捷键已被占用";
                return false;
            }

            if (recordHotkeyActive) NativeMethods.UnregisterHotKey(hwnd, HotkeyRecord);
            if (shotHotkeyActive) NativeMethods.UnregisterHotKey(hwnd, HotkeyScreenshot);
            recordHotkeyActive = false;
            shotHotkeyActive = false;

            bool rr = NativeMethods.RegisterHotKey(hwnd, HotkeyRecord, newRecord.NativeModifiers | NativeMethods.MOD_NOREPEAT, newRecord.VirtualKey);
            bool sr = NativeMethods.RegisterHotKey(hwnd, HotkeyScreenshot, newShot.NativeModifiers | NativeMethods.MOD_NOREPEAT, newShot.VirtualKey);
            if (!rr || !sr)
            {
                if (rr) NativeMethods.UnregisterHotKey(hwnd, HotkeyRecord);
                if (sr) NativeMethods.UnregisterHotKey(hwnd, HotkeyScreenshot);
                recordHotkeyActive = oldRecordActive && NativeMethods.RegisterHotKey(hwnd, HotkeyRecord, oldRecord.NativeModifiers | NativeMethods.MOD_NOREPEAT, oldRecord.VirtualKey);
                shotHotkeyActive = oldShotActive && NativeMethods.RegisterHotKey(hwnd, HotkeyScreenshot, oldShot.NativeModifiers | NativeMethods.MOD_NOREPEAT, oldShot.VirtualKey);
                error = "新快捷键注册失败，已保留原快捷键";
                return false;
            }
            recordHotkeyActive = true;
            shotHotkeyActive = true;
            settings.RecordHotkey = newRecord.ToStorageString();
            settings.ScreenshotHotkey = newShot.ToStorageString();
            return true;
        }

        private bool CommitHotkey(HotkeyTarget target, HotkeyChord chord, out string error)
        {
            error = null;
            HotkeyChord newRecord = target == HotkeyTarget.Record ? chord : settings.RecordChord;
            HotkeyChord newShot = target == HotkeyTarget.Screenshot ? chord : settings.ScreenshotChord;
            if (newRecord.SameAs(newShot))
            {
                error = "两项功能不能使用同一快捷键";
                return false;
            }
            bool unchanged = target == HotkeyTarget.Record ? newRecord.SameAs(settings.RecordChord) : newShot.SameAs(settings.ScreenshotChord);
            if (unchanged) return true;
            if (!ReplaceHotkeys(newRecord, newShot, out error)) return false;
            settings.Normalize();
            RefreshFromSettings();
            Persist(true);
            return true;
        }

        private void ToggleHotkeyCapture(HotkeyTarget target)
        {
            if (captureTarget == target)
            {
                CancelHotkeyCapture("");
                return;
            }
            captureTarget = target;
            recordHotkeyButton.Background = hotkeyButtonDefaultBackground;
            recordHotkeyButton.BorderBrush = hotkeyButtonDefaultBorder;
            screenshotHotkeyButton.Background = hotkeyButtonDefaultBackground;
            screenshotHotkeyButton.BorderBrush = hotkeyButtonDefaultBorder;
            recordHotkeyText.Text = settings.RecordChord.ToDisplayString();
            screenshotHotkeyText.Text = settings.ScreenshotChord.ToDisplayString();
            Button active = target == HotkeyTarget.Record ? recordHotkeyButton : screenshotHotkeyButton;
            active.Background = ColorBrush("#FF343B45");
            active.BorderBrush = ColorBrush("#FFB8C2CF");
            if (target == HotkeyTarget.Record) recordHotkeyText.Text = "请按快捷键…";
            else screenshotHotkeyText.Text = "请按快捷键…";
            hotkeyMessageText.Visibility = Visibility.Collapsed;
            active.Focus();
        }

        private void RestoreHotkeyButtons()
        {
            recordHotkeyButton.Background = hotkeyButtonDefaultBackground;
            recordHotkeyButton.BorderBrush = hotkeyButtonDefaultBorder;
            screenshotHotkeyButton.Background = hotkeyButtonDefaultBackground;
            screenshotHotkeyButton.BorderBrush = hotkeyButtonDefaultBorder;
            recordHotkeyText.Text = settings.RecordChord.ToDisplayString();
            screenshotHotkeyText.Text = settings.ScreenshotChord.ToDisplayString();
        }

        private void CancelHotkeyCapture(string message)
        {
            if (captureTarget == HotkeyTarget.None) return;
            captureTarget = HotkeyTarget.None;
            hotkeyGuardUntil = DateTime.UtcNow.AddMilliseconds(280);
            RestoreHotkeyButtons();
            if (string.IsNullOrEmpty(message)) hotkeyMessageText.Visibility = Visibility.Collapsed;
            else ShowHotkeyMessage(message, false);
        }

        private void ShowHotkeyMessage(string message, bool isError)
        {
            hotkeyMessageText.Text = message;
            hotkeyMessageText.Foreground = ColorBrush(isError ? "#FFFF8A80" : "#FFE4E8ED");
            hotkeyMessageText.Visibility = Visibility.Visible;
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (captureTarget == HotkeyTarget.None) return;
            e.Handled = true;
            if (DateTime.UtcNow < hotkeyGuardUntil) return;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.ImeProcessed) key = e.ImeProcessedKey;
            if (key == Key.Escape)
            {
                CancelHotkeyCapture("");
                return;
            }
            if (key == Key.Back)
            {
                HotkeyChord defaults = captureTarget == HotkeyTarget.Record
                    ? HotkeyChord.ParseOrDefault(AppPaths.RecordHotkeyDefault, settings.RecordChord)
                    : HotkeyChord.ParseOrDefault(AppPaths.ScreenshotHotkeyDefault, settings.ScreenshotChord);
                FinishHotkeyCapture(captureTarget, defaults);
                return;
            }
            if (HotkeyChord.IsModifierKey(key)) return;
            if (!HotkeyChord.IsAllowedKey(key))
            {
                ShowHotkeyMessage("不支持的按键", true);
                return;
            }
            HotkeyChord chord = HotkeyChord.FromInput(key, Keyboard.Modifiers);
            if (chord.Modifiers == HotModifiers.None && !HotkeyChord.IsFunctionKey(key))
            {
                ShowHotkeyMessage("需同时按 Ctrl、Alt、Shift 或 Win", true);
                return;
            }
            FinishHotkeyCapture(captureTarget, chord);
        }

        private void FinishHotkeyCapture(HotkeyTarget target, HotkeyChord chord)
        {
            string error;
            if (!CommitHotkey(target, chord, out error))
            {
                ShowHotkeyMessage(error, true);
                return;
            }
            captureTarget = HotkeyTarget.None;
            hotkeyGuardUntil = DateTime.UtcNow.AddMilliseconds(280);
            RestoreHotkeyButtons();
            hotkeyMessageText.Visibility = Visibility.Collapsed;
        }

        private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (captureTarget == HotkeyTarget.None) return;
            Button active = captureTarget == HotkeyTarget.Record ? recordHotkeyButton : screenshotHotkeyButton;
            Button hit = FindAncestor<Button>(e.OriginalSource as DependencyObject);
            if (!ReferenceEquals(hit, active)) CancelHotkeyCapture("");
        }

        // ------------------------- Shutdown -------------------------

        private async Task ExitApplicationAsync()
        {
            if (exiting) return;
            exiting = true;
            exitRequested = true;
            if (state == CaptureState.Recording)
            {
                await StopRecordingAsync(false);
            }
            if (state == CaptureState.Idle) FinishExit();
        }

        private void FinishExit()
        {
            if (cleaned) return;
            exiting = true;
            exitRequested = true;
            try { string ignored; settings.TrySave(out ignored); } catch { }
            CleanupResources();
            Application app = Application.Current;
            if (app != null) app.Shutdown();
        }

        private void CleanupResources()
        {
            if (cleaned) return;
            cleaned = true;
            recordingTimer.Stop();
            volumeSaveTimer.Stop();
            if (hwnd != IntPtr.Zero)
            {
                if (recordHotkeyActive) NativeMethods.UnregisterHotKey(hwnd, HotkeyRecord);
                if (shotHotkeyActive) NativeMethods.UnregisterHotKey(hwnd, HotkeyScreenshot);
                recordHotkeyActive = false;
                shotHotkeyActive = false;
                if (source != null)
                {
                    source.RemoveHook(WndProc);
                    source = null;
                }
            }
            try { recorder.Dispose(); } catch (Exception ex) { AppLog.Error("释放录制器失败", ex); }
            if (trayIcon != null)
            {
                try { trayIcon.Visible = false; trayIcon.Dispose(); } catch { }
                trayIcon = null;
            }
            if (trayMenu != null)
            {
                try { trayMenu.Dispose(); } catch { }
                trayMenu = null;
            }
            if (trayIdleIcon != null) { try { trayIdleIcon.Dispose(); } catch { } trayIdleIcon = null; }
            if (trayRecIcon != null) { try { trayRecIcon.Dispose(); } catch { } trayRecIcon = null; }
            if (toast != null)
            {
                try { toast.DismissNow(); toast.Close(); } catch { }
                toast = null;
            }
        }
    }
}
