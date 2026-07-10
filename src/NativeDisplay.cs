using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace PubgOptimizer
{
    public sealed class DisplayMode
    {
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int FrequencyHz { get; private set; }

        public DisplayMode(int width, int height, int frequencyHz)
        {
            Width = width;
            Height = height;
            FrequencyHz = frequencyHz;
        }

        public override string ToString()
        {
            return string.Format("{0} × {1}  •  {2} Hz", Width, Height, FrequencyHz);
        }
    }

    public static class NativeDisplay
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        private const int EnumCurrentSettings = -1;
        private const int CdsFullscreen = 0x00000004;
        private const int CdsUpdateRegistry = 0x00000001;
        private const int DispChangeSuccessful = 0;
        private const int DmPelsWidth = 0x00080000;
        private const int DmPelsHeight = 0x00100000;
        private const int DmDisplayFrequency = 0x00400000;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int EnumDisplaySettings(string deviceName, int modeNumber, ref DevMode devMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsEx(
            string deviceName,
            ref DevMode devMode,
            IntPtr window,
            int flags,
            IntPtr parameter);

        [DllImport("user32.dll", EntryPoint = "ChangeDisplaySettingsW", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettings(ref DevMode devMode, int flags);

        public static DisplayMode GetCurrentMode()
        {
            DevMode mode = CreateMode();
            if (EnumDisplaySettings(null, EnumCurrentSettings, ref mode) == 0)
                throw new InvalidOperationException("O Windows não informou o modo atual do monitor principal.");
            return new DisplayMode(mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency);
        }

        public static IList<DisplayMode> GetAvailableModes()
        {
            Dictionary<string, DisplayMode> unique = new Dictionary<string, DisplayMode>();
            int number = 0;
            while (true)
            {
                DevMode mode = CreateMode();
                if (EnumDisplaySettings(null, number++, ref mode) == 0) break;
                if (mode.dmPelsWidth <= 0 || mode.dmPelsHeight <= 0 || mode.dmDisplayFrequency <= 0) continue;
                string key = string.Format("{0}x{1}@{2}", mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency);
                if (!unique.ContainsKey(key))
                    unique.Add(key, new DisplayMode(mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency));
            }

            return unique.Values
                .OrderByDescending(delegate(DisplayMode item) { return (long)item.Width * item.Height; })
                .ThenByDescending(delegate(DisplayMode item) { return item.FrequencyHz; })
                .ToList();
        }

        public static bool TryApplyTemporary(DisplayMode requested, out string error)
        {
            DevMode mode = CreateMode();
            if (EnumDisplaySettings(null, EnumCurrentSettings, ref mode) == 0)
            {
                error = "Não foi possível ler o modo de vídeo atual.";
                return false;
            }

            mode.dmPelsWidth = requested.Width;
            mode.dmPelsHeight = requested.Height;
            mode.dmDisplayFrequency = requested.FrequencyHz;
            mode.dmFields |= DmPelsWidth | DmPelsHeight | DmDisplayFrequency;

            int result = ChangeDisplaySettingsEx(null, ref mode, IntPtr.Zero, CdsFullscreen, IntPtr.Zero);
            if (result != DispChangeSuccessful)
            {
                // Alguns drivers (especialmente modos personalizados NVIDIA/CRU) rejeitam
                // CDS_FULLSCREEN, mas aceitam o mesmo método usado pelo script original.
                // O estado anterior já está salvo e será restaurado ao final da sessão.
                result = ChangeDisplaySettingsEx(null, ref mode, IntPtr.Zero, CdsUpdateRegistry, IntPtr.Zero);
            }
            if (result != DispChangeSuccessful)
                result = ChangeDisplaySettings(ref mode, CdsUpdateRegistry);
            error = result == DispChangeSuccessful ? null : "O driver rejeitou essa combinação de resolução e frequência (código " + result + ").";
            return result == DispChangeSuccessful;
        }

        private static DevMode CreateMode()
        {
            DevMode mode = new DevMode();
            mode.dmSize = (short)Marshal.SizeOf(typeof(DevMode));
            return mode;
        }
    }
}
