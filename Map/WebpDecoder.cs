using System;
using System.Runtime.InteropServices;

namespace dark.SatelliteInfil.Map;

// Satellite ships its scans as WebP. Unity's texture loader reads JPEG and PNG, so the picker decodes through
// Windows Imaging Component, which has a WebP codec on Windows 11.
sealed class WebpDecoder : IDisposable
{
    private readonly IntPtr _factory;
    private readonly int _com;

    public WebpDecoder()
    {
        _com = CoInitializeEx(IntPtr.Zero, 2);
        if (WICCreateImagingFactory_Proxy(0x237, out _factory) != 0 || _factory == IntPtr.Zero)
        {
            if (_com >= 0)
                CoUninitialize();
            throw new InvalidOperationException("Windows Imaging Component is not available");
        }
    }

    public byte[] Decode(byte[] webp, out int width, out int height)
    {
        var stream = SHCreateMemStream(webp, (uint)webp.Length);
        if (stream == IntPtr.Zero)
            throw new InvalidOperationException("Could not open a WebP tile");

        var decoder = IntPtr.Zero;
        var frame = IntPtr.Zero;
        var converter = IntPtr.Zero;
        try
        {
            if (DecodeFromStream(_factory, stream, IntPtr.Zero, 0, out decoder) != 0 || decoder == IntPtr.Zero)
                throw new InvalidOperationException("Could not decode a WebP tile");
            if (GetFrame(decoder, 0, out frame) != 0 || frame == IntPtr.Zero)
                throw new InvalidOperationException("A WebP tile has no image");
            if (CreateConverter(_factory, out converter) != 0 || converter == IntPtr.Zero)
                throw new InvalidOperationException("Could not convert a WebP tile");

            var format = new Guid(0x6fddc324, 0x4e03, 0x4bfe, 0xb1, 0x85, 0x3d, 0x77, 0x76, 0x8d, 0xc9, 0x0e);
            if (Initialize(converter, frame, ref format, 0, IntPtr.Zero, 0, 0) != 0)
                throw new InvalidOperationException("Could not convert a WebP tile");
            if (GetSize(converter, out var w, out var h) != 0 || w == 0 || h == 0 || w > 8192 || h > 8192)
                throw new InvalidOperationException("A WebP tile has an unexpected size");

            var stride = w * 4;
            var bgra = new byte[stride * h];
            var pin = GCHandle.Alloc(bgra, GCHandleType.Pinned);
            try
            {
                if (CopyPixels(converter, IntPtr.Zero, stride, (uint)bgra.Length, pin.AddrOfPinnedObject()) != 0)
                    throw new InvalidOperationException("Could not read a WebP tile");
            }
            finally
            {
                pin.Free();
            }

            // WIC's rows start at the top. Unity's texture rows start at the bottom.
            var rgba = new byte[bgra.Length];
            for (var y = 0; y < h; y++)
            {
                var from = ((int)h - 1 - y) * (int)stride;
                var to = y * (int)stride;
                for (var x = 0; x < stride; x += 4)
                {
                    rgba[to + x] = bgra[from + x + 2];
                    rgba[to + x + 1] = bgra[from + x + 1];
                    rgba[to + x + 2] = bgra[from + x];
                    rgba[to + x + 3] = bgra[from + x + 3];
                }
            }

            width = (int)w;
            height = (int)h;
            return rgba;
        }
        finally
        {
            Release(converter);
            Release(frame);
            Release(decoder);
            Release(stream);
        }
    }

    public void Dispose()
    {
        Release(_factory);
        if (_com >= 0)
            CoUninitialize();
    }

    private static void Release(IntPtr com)
    {
        if (com != IntPtr.Zero)
            ReleaseCom(com);
    }

    private static int DecodeFromStream(IntPtr self, IntPtr stream, IntPtr vendor, uint meta, out IntPtr decoder) =>
        Fn<CreateDecoderFromStream>(self, 4)(self, stream, vendor, meta, out decoder);

    private static int GetFrame(IntPtr self, uint index, out IntPtr frame) =>
        Fn<GetFrameDelegate>(self, 13)(self, index, out frame);

    private static int CreateConverter(IntPtr self, out IntPtr converter) =>
        Fn<CreateFormatConverter>(self, 10)(self, out converter);

    private static int Initialize(IntPtr self, IntPtr source, ref Guid format, uint dither, IntPtr palette, double alpha, uint paletteType) =>
        Fn<InitializeDelegate>(self, 8)(self, source, ref format, dither, palette, alpha, paletteType);

    private static int GetSize(IntPtr self, out uint width, out uint height) =>
        Fn<GetSizeDelegate>(self, 3)(self, out width, out height);

    private static int CopyPixels(IntPtr self, IntPtr rect, uint stride, uint size, IntPtr buffer) =>
        Fn<CopyPixelsDelegate>(self, 7)(self, rect, stride, size, buffer);

    private static int ReleaseCom(IntPtr self) => Fn<ReleaseDelegate>(self, 2)(self);

    private static T Fn<T>(IntPtr self, int slot) where T : Delegate
    {
        var table = Marshal.ReadIntPtr(self);
        var method = Marshal.ReadIntPtr(table, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(method);
    }

    private delegate int CreateDecoderFromStream(IntPtr self, IntPtr stream, IntPtr vendor, uint meta, out IntPtr decoder);
    private delegate int GetFrameDelegate(IntPtr self, uint index, out IntPtr frame);
    private delegate int CreateFormatConverter(IntPtr self, out IntPtr converter);
    private delegate int InitializeDelegate(IntPtr self, IntPtr source, ref Guid format, uint dither, IntPtr palette, double alpha, uint paletteType);
    private delegate int GetSizeDelegate(IntPtr self, out uint width, out uint height);
    private delegate int CopyPixelsDelegate(IntPtr self, IntPtr rect, uint stride, uint size, IntPtr buffer);
    private delegate int ReleaseDelegate(IntPtr self);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint coinit);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    [DllImport("windowscodecs.dll")]
    private static extern int WICCreateImagingFactory_Proxy(uint version, out IntPtr factory);

    [DllImport("shlwapi.dll", PreserveSig = true)]
    private static extern IntPtr SHCreateMemStream(byte[] bytes, uint count);
}
