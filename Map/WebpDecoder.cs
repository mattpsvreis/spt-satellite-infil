using System;
using System.IO;
using System.Runtime.InteropServices;

namespace dark.SatelliteInfil.Map;

// Satellite ships its scans as WebP. Unity's texture loader reads JPEG and PNG, so the picker decodes
// tiles with libwebp. The Windows WebP codec is a Store package and is missing on IoT, LTSC, and stripped installs.
sealed class WebpDecoder
{
    public byte[] Decode(byte[] webp, out int width, out int height, byte[] buffer = null)
    {
        var pin = GCHandle.Alloc(webp, GCHandleType.Pinned);
        var decoded = IntPtr.Zero;
        try
        {
            decoded = Native.Decode(pin.AddrOfPinnedObject(), (UIntPtr)webp.Length, out var w, out var h);
            if (decoded == IntPtr.Zero)
                throw new InvalidOperationException("Could not decode a WebP tile");
            if (w <= 0 || h <= 0 || w > 8192 || h > 8192)
                throw new InvalidOperationException("A WebP tile has an unexpected size");

            // libwebp's rows start at the top. Unity's texture rows start at the bottom.
            var stride = w * 4;
            int size = stride * h;
            var rgba = buffer != null && buffer.Length >= size ? buffer : new byte[size];
            for (var y = 0; y < h; y++)
                Marshal.Copy(IntPtr.Add(decoded, (h - 1 - y) * stride), rgba, y * stride, stride);

            width = w;
            height = h;
            return rgba;
        }
        finally
        {
            if (decoded != IntPtr.Zero)
                Native.Free(decoded);
            pin.Free();
        }
    }

    private static class Native
    {
        private static readonly object Gate = new object();
        private static volatile DecodeDelegate _decode;
        private static volatile FreeDelegate _free;

        public static IntPtr Decode(IntPtr data, UIntPtr size, out int width, out int height)
        {
            EnsureLoaded();
            return _decode(data, size, out width, out height);
        }

        public static void Free(IntPtr ptr)
        {
            _free(ptr);
        }

        private static void EnsureLoaded()
        {
            if (_decode != null)
                return;

            lock (Gate)
            {
                if (_decode != null)
                    return;

                var path = FindLibrary();
                var module = LoadLibrary(path);
                if (module == IntPtr.Zero)
                    throw new InvalidOperationException($"Could not load the WebP decoder ({Marshal.GetLastWin32Error()})");

                var decode = GetProcAddress(module, "SI_WebPDecodeRGBA");
                var free = GetProcAddress(module, "SI_WebPFree");
                if (decode == IntPtr.Zero || free == IntPtr.Zero)
                {
                    FreeLibrary(module);
                    throw new InvalidOperationException("The WebP decoder is missing an export");
                }

                _free = Marshal.GetDelegateForFunctionPointer<FreeDelegate>(free);
                _decode = Marshal.GetDelegateForFunctionPointer<DecodeDelegate>(decode);
            }
        }

        private static string FindLibrary()
        {
            var location = typeof(WebpDecoder).Assembly.Location;
            var dir = Path.GetDirectoryName(location);
            if (string.IsNullOrEmpty(dir))
                throw new InvalidOperationException("libwebpdecoder.dll was not found next to Satellite Infil");

            var name = typeof(WebpDecoder).Assembly.GetName().Name;
            var candidates = new[]
            {
                Path.Combine(dir, name, "native", "libwebpdecoder.dll"),
                Path.Combine(dir, "native", "libwebpdecoder.dll"),
            };
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            throw new InvalidOperationException("libwebpdecoder.dll was not found next to Satellite Infil");
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr DecodeDelegate(IntPtr data, UIntPtr size, out int width, out int height);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void FreeDelegate(IntPtr ptr);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        [DllImport("kernel32")]
        private static extern bool FreeLibrary(IntPtr module);

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);
    }
}
