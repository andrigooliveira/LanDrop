using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace LanDrop;

static class Shell
{
    /// <summary>A miniatura do Explorer: serve para foto, video e documento, ja na posicao certa.</summary>
    public static BitmapSource? Thumbnail(string path, int size)
    {
        nint bitmap = 0;
        try
        {
            SHCreateItemFromParsingName(path, 0, typeof(IShellItemImageFactory).GUID, out var item);
            if (item.GetImage(new() { W = size, H = size }, 0, out bitmap) != 0) return null;
            var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is COMException or IOException or ArgumentException) { return null; }
        finally { if (bitmap != 0) DeleteObject(bitmap); }
    }

    public static void Reveal(string path) => Process.Start("explorer.exe", $"/select,\"{path}\"")?.Dispose();

    public static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();

    /// <summary>Aparece sem tirar o foco de onde a pessoa esta, e fora do Alt+Tab.</summary>
    public static void Quiet(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        SetWindowLongPtr(h, -20, GetWindowLongPtr(h, -20) | 0x08000000 | 0x80);
    }

    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out nint bitmap); }

    [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, nint context, [MarshalAs(UnmanagedType.LPStruct)] Guid id, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
    [DllImport("gdi32")] static extern bool DeleteObject(nint h);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
}
