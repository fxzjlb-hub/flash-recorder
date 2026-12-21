using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;

namespace FlashRecorder
{
    internal enum ToastKind
    {
        Preparing,
        Recording,
        Saved,
        Screenshot,
        Error,
        Info
    }

    /// <summary>Plain, non-activating status notification at the bottom-right of the cursor monitor.</summary>
    internal sealed class ToastWindow : Window
    {
        private readonly FrameworkElement root;
        private readonly Border accentBar;
        private readonly TextBlock titleText;
        private readonly TextBlock detailText;
        private readonly DispatcherTimer hideTimer;

        public ToastWindow()
        {
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(AppPaths.ResourceText("FlashRecorder.UI.Toast.xaml"));
            root = (FrameworkElement)XamlReader.Load(new XmlNodeReader(doc));
            Width = 320;
            Height = 72;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Focusable = false;
            IsTabStop = false;
            UseLayoutRounding = true;
            Content = root;
            root.IsHitTestVisible = false;
            accentBar = (Border)root.FindName("AccentBar");
            titleText = (TextBlock)root.FindName("TitleText");
            detailText = (TextBlock)root.FindName("DetailText");
            hideTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); };
            SourceInitialized += OnSourceInitialized;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            style |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(style));
        }

        public void ShowToast(ToastKind kind, string title, string detail, string badge, int durationMs)
        {
            hideTimer.Stop();
            accentBar.Background = new SolidColorBrush(AccentColor(kind));
            titleText.Text = title ?? string.Empty;
            detailText.Text = detail ?? string.Empty;
            if (durationMs <= 0) durationMs = DefaultDuration(kind);
            if (!IsVisible) Show();
            PositionOnCursorMonitor();
            hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(500, durationMs));
            hideTimer.Start();
        }

        private static Color AccentColor(ToastKind kind)
        {
            switch (kind)
            {
                case ToastKind.Recording: return Color.FromRgb(224, 82, 93);
                case ToastKind.Saved: return Color.FromRgb(66, 196, 133);
                case ToastKind.Screenshot: return Color.FromRgb(91, 156, 235);
                case ToastKind.Error: return Color.FromRgb(242, 145, 75);
                case ToastKind.Preparing: return Color.FromRgb(226, 174, 72);
                default: return Color.FromRgb(130, 147, 168);
            }
        }

        private void PositionOnCursorMonitor()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.POINT cursor;
            if (!NativeMethods.GetCursorPos(out cursor)) { cursor.X = 0; cursor.Y = 0; }
            IntPtr monitor = NativeMethods.MonitorFromPoint(cursor, NativeMethods.MONITOR_DEFAULTTOPRIMARY);
            NativeMethods.MONITORINFO info = new NativeMethods.MONITORINFO();
            info.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
            int right = 0, bottom = 0, left = 0, top = 0;
            if (monitor != IntPtr.Zero && NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                left = info.rcWork.Left;
                top = info.rcWork.Top;
                right = info.rcWork.Right;
                bottom = info.rcWork.Bottom;
            }
            else
            {
                right = (int)SystemParameters.WorkArea.Right;
                bottom = (int)SystemParameters.WorkArea.Bottom;
            }
            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            int width = (int)Math.Round(Width * dpi.DpiScaleX);
            int height = (int)Math.Round(Height * dpi.DpiScaleY);
            int gapX = (int)Math.Round(16 * dpi.DpiScaleX);
            int gapY = (int)Math.Round(14 * dpi.DpiScaleY);
            int x = right - width - gapX;
            int y = bottom - height - gapY;
            if (x < left) x = left;
            if (y < top) y = top;
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, x, y, width, height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOOWNERZORDER);
        }

        private static int DefaultDuration(ToastKind kind)
        {
            switch (kind)
            {
                case ToastKind.Recording: return 3200;
                case ToastKind.Saved: return 3800;
                case ToastKind.Screenshot: return 3000;
                case ToastKind.Error: return 5200;
                case ToastKind.Preparing: return 2600;
                default: return 3000;
            }
        }

        public void DismissNow()
        {
            hideTimer.Stop();
            if (IsVisible) Hide();
        }

        protected override void OnClosed(EventArgs e)
        {
            hideTimer.Stop();
            base.OnClosed(e);
        }
    }
}
