using System.Runtime.InteropServices;
using Microsoft.Maui.Controls;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Kandoo.App;

/// <summary>
/// Windows implementation of the customer-screen capture (dispatch 2026-12-01, C-AND-CUST).
/// Synchronous on purpose: PrintWindow (GDI) grabs the real window pixels and the WinRT PNG
/// encoder runs on the thread pool, so this can be called from the UI flow without deadlock.
/// The framework-free logic (plan, manifest, fixtures) lives in Logic/CustomerScreenCaptureContext.cs.
/// </summary>
public static partial class CustomerScreenCapture
{
    private const uint PrintWindowRenderFullContent = 2;

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr bitmap, uint start, uint lines, byte[] bits, ref BITMAPINFO info, uint usage);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPelsPerMeter, YPelsPerMeter;
        public uint ClrUsed, ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER Header;
        public uint Colors0, Colors1, Colors2, Colors3;
    }

    static partial void CaptureTo(ContentPage page, bool dark, string path)
    {
        var hwnd = WindowHandleOf(page);
        if (hwnd == IntPtr.Zero)
            return;

        GetClientRect(hwnd, out var rect);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0)
            return;

        var screenDc = GetDC(hwnd);
        var memDc = CreateCompatibleDC(screenDc);
        var bitmap = CreateCompatibleBitmap(screenDc, width, height);
        var previous = SelectObject(memDc, bitmap);
        try
        {
            if (!PrintWindow(hwnd, memDc, PrintWindowRenderFullContent))
                return;

            var info = new BITMAPINFO
            {
                Header = new BITMAPINFOHEADER
                {
                    Size = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    Width = width,
                    Height = -height, // top-down
                    Planes = 1,
                    BitCount = 32,
                    Compression = 0, // BI_RGB
                }
            };
            var bgra = new byte[width * height * 4];
            if (GetDIBits(memDc, bitmap, 0, (uint)height, bgra, ref info, 0) == 0)
                return;

            EncodePng(path, (uint)width, (uint)height, bgra);
        }
        finally
        {
            SelectObject(memDc, previous);
            DeleteObject(bitmap);
            DeleteDC(memDc);
            ReleaseDC(hwnd, screenDc);
        }
    }

    private static IntPtr WindowHandleOf(ContentPage page)
    {
        try
        {
            if (page.Window?.Handler?.PlatformView is Microsoft.UI.Xaml.Window xamlWindow)
                return WinRT.Interop.WindowNative.GetWindowHandle(xamlWindow);
        }
        catch
        {
            // fall through — TryCapture records captured=false
        }
        return IntPtr.Zero;
    }

    private static void EncodePng(string path, uint width, uint height, byte[] bgra)
    {
        using var stream = new InMemoryRandomAccessStream();
        // The WinRT encoder completes on the thread pool; blocking here cannot deadlock the UI.
        Task.Run(async () =>
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, width, height, 96, 96, bgra);
            await encoder.FlushAsync();
        }).GetAwaiter().GetResult();

        using var file = File.Create(path);
        using var reader = stream.AsStreamForRead();
        reader.CopyTo(file);
    }
}
