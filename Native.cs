using System.Runtime.InteropServices;
using System.Text;

namespace LanDrop;

[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left, Top, Right, Bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

/// <summary>O que o vidro pede ao Windows. Veio do MacBar.</summary>
static class Native
{
    public const uint SWP_NOACTIVATE = 0x10;

    delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct THUMBNAIL { public uint Flags; public RECT Destination, Source; public byte Opacity; public int Visible, ClientAreaOnly; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc each, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr target, IntPtr source, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref THUMBNAIL properties);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out RECT value, int size);

    public static bool OnScreen(IntPtr h) => IsWindowVisible(h);

    public static RECT MonitorOf(IntPtr h)
    {
        const uint nearest = 2;
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(MonitorFromWindow(h, nearest), ref info);
        return info.Monitor;
    }

    /// <summary>As janelas na tela, da mais ao fundo para a mais a frente, sem as nossas.</summary>
    public static List<(IntPtr Window, RECT Bounds)> WindowStack()
    {
        const int cloakedAttr = 14;
        List<(IntPtr, RECT)> found = [];
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (pid == Environment.ProcessId) return true;
            if (DwmGetWindowAttribute(h, cloakedAttr, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            if (GetWindowRect(h, out var r) && r.Width > 0 && r.Height > 0) found.Add((h, r));
            return true;
        }, 0);
        found.Reverse();
        return found;
    }

    /// <summary>A janela continua sendo desenhada pelo Windows, mas ninguem a ve nem clica nela.</summary>
    public static void Cloak(IntPtr h)
    {
        var on = 1;
        DwmSetWindowAttribute(h, 13, ref on, sizeof(int));
    }

    // ---- Espelhos: o proprio Windows desenha uma janela dentro da outra, sem copiar a imagem ----

    public static IntPtr OpenMirror(IntPtr target, IntPtr source) => DwmRegisterThumbnail(target, source, out var thumb) == 0 ? thumb : 0;

    public static void EndMirror(IntPtr thumb) => DwmUnregisterThumbnail(thumb);

    public static void PlaceMirror(IntPtr thumb, RECT area, RECT part)
    {
        const uint destination = 1, source = 2, opaque = 4, visible = 8;
        var p = new THUMBNAIL { Flags = destination | source | opaque | visible, Destination = area, Source = part, Opacity = 255, Visible = 1 };
        DwmUpdateThumbnailProperties(thumb, ref p);
    }

    /// <summary>O retangulo da tela que a imagem de uma janela ocupa, e quantos pixels da imagem ha em cada pixel dele.</summary>
    public static (RECT Area, double X, double Y) MeasureMirror(IntPtr thumb, IntPtr source, RECT window)
    {
        const int frameBounds = 9;
        if (DwmQueryThumbnailSourceSize(thumb, out var size) != 0 || size.Width < 1 || size.Height < 1) return (window, 1, 1);
        if (size.Width == window.Width && size.Height == window.Height) return (window, 1, 1);
        // Em muitas janelas a imagem vem sem a borda invisivel de redimensionar.
        if (DwmGetWindowAttribute(source, frameBounds, out RECT frame, Marshal.SizeOf<RECT>()) == 0 && size.Width == frame.Width) return (frame, 1, 1);
        // Com dois monitores a area de trabalho diz ter o tamanho de um so, mas a imagem segue a janela.
        var name = new StringBuilder(64);
        GetClassNameW(source, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW") return (window, 1, 1);
        return (window, size.Width / (double)window.Width, size.Height / (double)window.Height); // app sem suporte a escala
    }
}
