using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace NetPeek
{
    // Native work areas are physical pixels. WPF constraints are DIPs at the
    // window's current DPI; never apply the primary monitor's size to another one.
    internal sealed class WindowLayout
    {
        private readonly Window window;
        private IntPtr handle;
        private HwndSource source;
        private bool updating, queued, closed, moving;

        static WindowLayout()
        {
            // Loaded is a direct routed event: registering only on Window would
            // miss grids created inside virtualized application templates.
            EventManager.RegisterClassHandler(typeof(DataGrid), FrameworkElement.LoadedEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) {
                var grid = (DataGrid)sender;
                grid.SizeChanged -= EndpointSizeChanged;
                grid.SizeChanged += EndpointSizeChanged;
                FitEndpointColumns(grid);
            }));
        }
        private WindowLayout(Window window)
        {
            this.window = window;
            window.SourceInitialized += Initialized;
            window.SizeChanged += delegate { AdaptContent(); QueueBounds(); };
            window.Loaded += delegate { QueueBounds(); };
            window.LocationChanged += delegate { QueueBounds(); };
            window.Closed += delegate { closed = true; if (source != null) source.RemoveHook(Messages); };
        }
        public static void Attach(Window window) { new WindowLayout(window); }
        private static void EndpointSizeChanged(object sender, SizeChangedEventArgs args) { FitEndpointColumns((DataGrid)sender); }
        private static void FitEndpointColumns(DataGrid grid)
        {
            // A frozen area cannot itself scroll. On exceptionally small work
            // areas, release it so every column (including Copy) stays reachable.
            double required = 20; // Reserve room for a scrollbar and cell borders.
            for (int i = 0; i < Math.Min(3, grid.Columns.Count); i++) required += grid.Columns[i].MinWidth;
            grid.FrozenColumnCount = grid.ActualWidth >= required ? 3 : 0;
        }

        private void Initialized(object sender, EventArgs args)
        {
            handle = new WindowInteropHelper(window).Handle;
            source = HwndSource.FromHwnd(handle);
            if (source != null) source.AddHook(Messages);
            ApplyBounds();
        }
        private IntPtr Messages(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Let WPF process the suggested DPI rectangle, then constrain it.
            if (message == 0x0231) moving = true; // Do not snap a user drag back before it can cross monitors.
            if (message == 0x0232) { moving = false; QueueBounds(); }
            if (message == 0x02E0 || message == 0x007E || message == 0x001A) QueueBounds();
            return IntPtr.Zero;
        }
        private void QueueBounds()
        {
            if (closed || moving || updating || queued || handle == IntPtr.Zero || window.Dispatcher.HasShutdownStarted) return;
            queued = true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate {
                queued = false; if (!closed) ApplyBounds();
            }));
        }
        internal static Size LogicalWorkArea(int pixelWidth, int pixelHeight, double scaleX, double scaleY)
        {
            if (pixelWidth <= 0 || pixelHeight <= 0 || scaleX <= 0 || scaleY <= 0) throw new ArgumentOutOfRangeException("workArea");
            return new Size(pixelWidth / scaleX, pixelHeight / scaleY);
        }
        private void ApplyBounds()
        {
            if (updating || source == null || source.CompositionTarget == null) return;
            var monitor = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(MonitorFromWindow(handle, 2), ref monitor)) return;
            var transform = source.CompositionTarget.TransformToDevice;
            Size available = LogicalWorkArea(monitor.Work.Right - monitor.Work.Left, monitor.Work.Bottom - monitor.Work.Top, transform.M11, transform.M22);
            updating = true;
            try {
                // Lower minima before clamping: even 200% on a small work area must fit.
                window.MinWidth = Math.Min(720, available.Width);
                window.MinHeight = Math.Min(480, available.Height);
                if (window.WindowState == WindowState.Normal) {
                    if (window.Width > available.Width) window.Width = available.Width;
                    if (window.Height > available.Height) window.Height = available.Height;
                    RectNative rect;
                    if (GetWindowRect(handle, out rect)) {
                        int width = Math.Min(rect.Right - rect.Left, monitor.Work.Right - monitor.Work.Left);
                        int height = Math.Min(rect.Bottom - rect.Top, monitor.Work.Bottom - monitor.Work.Top);
                        int left = Math.Max(monitor.Work.Left, Math.Min(rect.Left, monitor.Work.Right - width));
                        int top = Math.Max(monitor.Work.Top, Math.Min(rect.Top, monitor.Work.Bottom - height));
                        if (left != rect.Left || top != rect.Top || width != rect.Right - rect.Left || height != rect.Bottom - rect.Top)
                            SetWindowPos(handle, IntPtr.Zero, left, top, width, height, 0x0014); // NOZORDER | NOACTIVATE
                    }
                }
                AdaptContent();
            } finally { updating = false; }
        }
        private void AdaptContent()
        {
            if (closed) return;
            double width = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            double height = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
            bool sidebar = width >= 900 && height >= 550;
            bool shortWindow = height < 540;
            ((Border)window.FindName("EmptySymbol")).Visibility = shortWindow ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)window.FindName("EmptyTitle")).FontSize = shortWindow ? 14 : 17;
            ((Grid)window.FindName("Sidebar")).Visibility = sidebar ? Visibility.Visible : Visibility.Collapsed;
            ((StackPanel)window.FindName("CompactActions")).Visibility = sidebar ? Visibility.Collapsed : Visibility.Visible;
            ((StackPanel)window.FindName("Legend")).Visibility = height < 690 ? Visibility.Collapsed : Visibility.Visible;
            ((StackPanel)window.FindName("Subtitle")).Visibility = height < 610 || width < 700 ? Visibility.Collapsed : Visibility.Visible;
            ((FrameworkElement)window.FindName("SummaryPanel")).Visibility = height < 570 || width < 700 ? Visibility.Collapsed : Visibility.Visible;
            ((DockPanel)window.FindName("Heading")).Margin = new Thickness(0, 0, 0, shortWindow ? 6 : 12);
            ((TextBlock)window.FindName("HeadingTitle")).FontSize = shortWindow ? 18 : 26;
            ((Grid)window.FindName("MainPane")).Margin = shortWindow ? new Thickness(10, 5, 10, 2) :
                width < 1100 ? new Thickness(18, 18, 18, 10) : new Thickness(28, 22, 28, 12);
            var state = (ComboBox)window.FindName("FilterBox");
            var time = (ComboBox)window.FindName("TimeFilterBox");
            bool split = width < 700;
            var pause = (Button)window.FindName("PauseButton");
            Grid.SetColumnSpan((DockPanel)window.FindName("SearchField"), split ? 4 : 1);
            Grid.SetRow(state, split ? 1 : 0); Grid.SetColumn(state, split ? 0 : 1);
            Grid.SetRow(time, split ? 1 : 0); Grid.SetColumn(time, split ? 1 : 2);
            Grid.SetRow(pause, split ? 1 : 0); Grid.SetColumn(pause, split ? 2 : 3);
            ((ColumnDefinition)window.FindName("StateColumn")).Width = split ? new GridLength(1, GridUnitType.Star) : new GridLength(132);
            ((ColumnDefinition)window.FindName("TimeColumn")).Width = split ? GridLength.Auto : new GridLength(140);
            state.Margin = time.Margin = split ? new Thickness(0, 5, 8, 0) : new Thickness(8, 0, 0, 0);
            pause.Margin = split ? new Thickness(0, 5, 0, 0) : new Thickness(8, 0, 0, 0);
            ((Grid)window.FindName("SearchToolbar")).Margin = new Thickness(0, 0, 0, shortWindow ? 4 : 6);
            ((Grid)window.FindName("ColumnLabels")).Height = shortWindow ? 28 : 36;
        }
        [StructLayout(LayoutKind.Sequential)] private struct RectNative { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public RectNative Monitor, Work; public uint Flags; }
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RectNative rectangle);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
