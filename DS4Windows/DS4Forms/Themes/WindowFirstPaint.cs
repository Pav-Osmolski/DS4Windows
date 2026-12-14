using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DS4WinWPF.DS4Forms.Themes;

public static class WindowFirstPaint
{
    private const int WmEraseBackground = 0x0014;

    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(WindowFirstPaint), new PropertyMetadata(false, OnEnabledChanged));

    private static readonly DependencyProperty PainterProperty = DependencyProperty.RegisterAttached(
        "Painter", typeof(Painter), typeof(WindowFirstPaint), new PropertyMetadata(null));

    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not Window window) return;
        if ((bool)args.NewValue)
            window.SetValue(PainterProperty, new Painter(window));
        else
        {
            (window.GetValue(PainterProperty) as Painter)?.Dispose();
            window.ClearValue(PainterProperty);
        }
    }

    private sealed class Painter : IDisposable
    {
        private static readonly DependencyPropertyDescriptor BackgroundDescriptor =
            DependencyPropertyDescriptor.FromProperty(Window.BackgroundProperty, typeof(Window));

        private readonly Window window;
        private HwndSource source;

        internal Painter(Window window)
        {
            this.window = window;
            window.SourceInitialized += SourceInitialized;
            window.Closed += WindowClosed;
            BackgroundDescriptor.AddValueChanged(window, BackgroundChanged);
            Connect();
        }

        private void SourceInitialized(object sender, EventArgs e) => Connect();
        private void WindowClosed(object sender, EventArgs e) => Dispose();
        private void BackgroundChanged(object sender, EventArgs e) => ApplyClearColor();

        private void Connect()
        {
            // Layered windows and WPF pop-ups compose their transparent edges.
            // Only seed a normal HWND's opaque client surface.
            if (source != null || window.AllowsTransparency) return;
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;

            source = HwndSource.FromHwnd(handle);
            source?.AddHook(EraseBackground);
            ApplyClearColor();
        }

        private bool TryGetColor(out Color color)
        {
            if (window.Background is SolidColorBrush { Opacity: 1 } brush && brush.Color.A == 255)
            {
                color = brush.Color;
                return true;
            }

            color = default;
            return false;
        }

        private void ApplyClearColor()
        {
            if (source is { IsDisposed: false, CompositionTarget: HwndTarget target } && TryGetColor(out Color color))
                target.BackgroundColor = color;
        }

        private IntPtr EraseBackground(IntPtr hwnd, int message, IntPtr dc, IntPtr unused, ref bool handled)
        {
            // A native erase can be presented before WPF's first composition.
            if (message != WmEraseBackground || dc == IntPtr.Zero || !TryGetColor(out Color color) ||
                !GetClientRect(hwnd, out NativeRect rect))
                return IntPtr.Zero;

            IntPtr brush = CreateSolidBrush(color.R | (color.G << 8) | (color.B << 16));
            if (brush == IntPtr.Zero) return IntPtr.Zero;
            try { handled = FillRect(dc, ref rect, brush) != 0; }
            finally { DeleteObject(brush); }
            return handled ? new IntPtr(1) : IntPtr.Zero;
        }

        public void Dispose()
        {
            window.SourceInitialized -= SourceInitialized;
            window.Closed -= WindowClosed;
            BackgroundDescriptor.RemoveValueChanged(window, BackgroundChanged);
            if (source is { IsDisposed: false }) source.RemoveHook(EraseBackground);
            source = null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr dc, ref NativeRect rect, IntPtr brush);
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateSolidBrush(int color);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr value);
}
