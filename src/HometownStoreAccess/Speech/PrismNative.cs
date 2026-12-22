using System;
using System.Runtime.InteropServices;
using System.Text;

namespace HometownStoreAccess.Speech
{
    /// <summary>
    /// P/Invoke surface for Prism (https://github.com/ethindp/prism), the screen reader and TTS
    /// abstraction library. Signatures follow prism.h from release 0.18.4 (for everything used here the same as in 0.18.3).
    /// All calls are made from Unity's main thread: Prism backend instances are not thread-safe.
    /// </summary>
    internal static class PrismNative
    {
        private const string Dll = "prism";

        public const byte PrismConfigVersion = 4;

        [StructLayout(LayoutKind.Sequential)]
        public struct PrismConfig
        {
            public byte version;
            public IntPtr registry;
            public IntPtr availability_callback;
            public IntPtr availability_userdata;
            public uint availability_poll_interval_ms;
            public uint availability_debounce_samples;
            public uint availability_backoff_max_ms;
            public byte availability_auto_power_manage;
            public IntPtr availability_baseline_callback;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void AvailabilityCallback(IntPtr userdata, ulong backend, IntPtr name, [MarshalAs(UnmanagedType.U1)] bool available);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern PrismConfig prism_config_init();

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_init(IntPtr cfg);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_init(ref PrismConfig cfg);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void prism_shutdown(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_registry_create_best(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_registry_create(IntPtr ctx, ulong id);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern UIntPtr prism_registry_count(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern ulong prism_registry_id_at(IntPtr ctx, UIntPtr index);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_registry_name(IntPtr ctx, ulong id);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void prism_backend_free(IntPtr backend);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_backend_name(IntPtr backend);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_output(IntPtr backend, byte[] text, [MarshalAs(UnmanagedType.U1)] bool interrupt);

        /// <summary>Not every backend can tell (NVDA cannot): it then returns an error.</summary>
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_is_speaking(IntPtr backend, [MarshalAs(UnmanagedType.U1)] out bool speaking);

        /// <summary>A backend made with prism_registry_create must be initialized before use (the "best" ones come ready).</summary>
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_initialize(IntPtr backend);

        // The voice, speed (0 to 1) and volume (0 to 1) of Windows speech; screen readers keep their own.
        public const ulong FeatureSetVolume = 1UL << 10;
        public const ulong FeatureSetRate = 1UL << 12;
        public const ulong FeatureSetVoice = 1UL << 21;

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern ulong prism_backend_get_features(IntPtr backend);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_get_rate(IntPtr backend, out float rate);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_set_rate(IntPtr backend, float rate);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_get_volume(IntPtr backend, out float volume);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_set_volume(IntPtr backend, float volume);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_count_voices(IntPtr backend, out UIntPtr count);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_get_voice_name(IntPtr backend, UIntPtr voice, out IntPtr name);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_get_voice_language(IntPtr backend, UIntPtr voice, out IntPtr language);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_get_voice(IntPtr backend, out UIntPtr voice);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int prism_backend_set_voice(IntPtr backend, UIntPtr voice);

        public const int PrismOk = 0;
        public const int PrismErrorAlreadyInitialized = 15;

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_error_string(int error);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr prism_version_string();

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr LoadLibraryW(string path);

        private static byte[] _utf8Buf = new byte[512];

        public static byte[] Utf8Z(string s)
        {
            int n = Encoding.UTF8.GetByteCount(s);
            if (_utf8Buf.Length < n + 1) _utf8Buf = new byte[Math.Max(n + 1, _utf8Buf.Length * 2)];
            Encoding.UTF8.GetBytes(s, 0, s.Length, _utf8Buf, 0);
            _utf8Buf[n] = 0;
            return _utf8Buf;
        }

        public static string FromUtf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return string.Empty;
            int n = 0;
            while (Marshal.ReadByte(p, n) != 0) n++;
            var bytes = new byte[n];
            Marshal.Copy(p, bytes, 0, n);
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
