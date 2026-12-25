using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace LanDrop;

/// <summary>A placa de video e a captura de janelas do Windows, para o vidro. Veio do MacBar.</summary>
static class GlassDevice
{
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICaptureInterop { IntPtr CreateForWindow(IntPtr h, ref Guid id); }

    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, IntPtr level, IntPtr context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);

    public static bool Supported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && GraphicsCaptureSession.IsSupported();


    /// <summary>A placa so devolve o que foi solto quando alguem pede.</summary>
    internal static void Trim(IDirect3DDevice? device)
    {
        try { device?.Trim(); }
        catch (Exception e) when (e is ExternalException or InvalidOperationException) { } // a placa reiniciou: ja soltou tudo
    }

    internal static IDirect3DDevice CreateDevice()
    {
        const int hardware = 1;
        const uint bgra = 0x20, sdk = 7;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(0, hardware, 0, bgra, 0, 0, sdk, out var d3d, 0, 0));
        IntPtr dxgi = 0, device = 0;
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d, new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C"), out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out device));
            return MarshalInterface<IDirect3DDevice>.FromAbi(device);
        }
        finally { foreach (var p in new[] { device, dxgi, d3d }) if (p != 0) Marshal.Release(p); }
    }

    internal static GraphicsCaptureItem ItemFor(IntPtr window)
    {
        using var factory = ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");
        var interop = (ICaptureInterop)Marshal.GetObjectForIUnknown(factory.ThisPtr);
        var id = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var raw = interop.CreateForWindow(window, ref id);
        try { return GraphicsCaptureItem.FromAbi(raw); }
        finally { Marshal.Release(raw); }
    }
}
