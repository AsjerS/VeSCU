using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VeSCU;

internal static partial class BitmapClipboardExtensions
{
    private const uint CF_DIB = 8;
    private const uint GMEM_MOVEABLE = 0x0002;
    private const int MAX_RETRIES = 10;
    private const int RETRY_INTERVAL_MS = 20;

    // This function exists to circumvent a memory leak that happened with
    // System.Windows.Forms.Clipboard.SetImage().
    public static unsafe void CopyToClipboard(this Bitmap bitmap)
    {
        var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        BitmapData data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);

        IntPtr hGlobal = IntPtr.Zero;
        try
        {
            int width = bitmap.Width;
            int height = bitmap.Height;
            int rowBytes = width * 4;
            int imageSize = rowBytes * height;
            int headerSize = sizeof(BITMAPINFOHEADER);

            hGlobal = GlobalAlloc(GMEM_MOVEABLE, (nuint)(headerSize + imageSize));
            if (hGlobal == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            byte* ptr = (byte*)GlobalLock(hGlobal);
            if (ptr == null)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                *(BITMAPINFOHEADER*)ptr = new BITMAPINFOHEADER
                {
                    biSize = headerSize,
                    biWidth = width,
                    biHeight = height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biSizeImage = imageSize
                };

                byte* dst = ptr + headerSize;
                for (int y = height - 1; y >= 0; y--)
                {
                    byte* src = (byte*)data.Scan0 + (long)y * data.Stride;
                    Buffer.MemoryCopy(src, dst, rowBytes, rowBytes);
                    dst += rowBytes;
                }
            }
            finally
            {
                GlobalUnlock(hGlobal);
            }

            bitmap.UnlockBits(data);
            data = null!;

            var owner = new NativeWindow();
            owner.CreateHandle(new CreateParams());
            try
            {
                for (int i = 0; !OpenClipboard(owner.Handle); i++)
                {
                    if (i >= MAX_RETRIES)
                        throw new Win32Exception(Marshal.GetLastWin32Error(),
                            "Failed to open clipboard.");
                    Thread.Sleep(RETRY_INTERVAL_MS);
                }

                try
                {
                    if (!EmptyClipboard() || SetClipboardData(CF_DIB, hGlobal) == IntPtr.Zero)
                        throw new Win32Exception(Marshal.GetLastWin32Error());

                    hGlobal = IntPtr.Zero;
                }
                finally
                {
                    CloseClipboard();
                }
            }
            finally
            {
                owner.DestroyHandle();
            }
        }
        finally
        {
            if (data is not null)
                bitmap.UnlockBits(data);

            if (hGlobal != IntPtr.Zero)
                GlobalFree(hGlobal);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(IntPtr hWndNewOwner);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr GlobalLock(IntPtr hMem);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(IntPtr hMem);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr GlobalFree(IntPtr hMem);
}
