using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace LegionModeControl
{
    public static class NativeInterop
    {
        // DWM Window Attributes
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        // DWM_WINDOW_CORNER_PREFERENCE
        public const int DWMWCP_DEFAULT = 0;
        public const int DWMWCP_DONOTROUND = 1;
        public const int DWMWCP_ROUND = 2;
        public const int DWMWCP_ROUNDSMALL = 3;

        // DWM_SYSTEMBACKDROP_TYPE
        public const int DWMSBT_AUTO = 0;
        public const int DWMSBT_NONE = 1;
        public const int DWMSBT_MAINWINDOW = 2;      // Mica
        public const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic
        public const int DWMSBT_TABBEDWINDOW = 4;    // Tabbed Mica

        // Win32 HotKeys & Messages
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        // Window Styles
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int SW_SHOW = 5;
        public const int SW_RESTORE = 9;

        // Monitor flags
        public const uint MONITOR_DEFAULTTONULL = 0;
        public const uint MONITOR_DEFAULTTOPRIMARY = 1;
        public const uint MONITOR_DEFAULTTONEAREST = 2;

        // CreateFile / EnergyDrv constants
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x00000001;
        public const uint FILE_SHARE_WRITE = 0x00000002;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
        public static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS
        {
            public int Left;
            public int Right;
            public int Top;
            public int Bottom;

            public MARGINS(int left, int right, int top, int bottom)
            {
                Left = left;
                Right = right;
                Top = top;
                Bottom = bottom;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;

            public POINT(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        public struct WorkAreaInfo
        {
            public RECT MonitorBounds;
            public RECT WorkArea;
            public uint Dpi;
            public double Scale { get { return Dpi > 0 ? (Dpi / 96.0) : 1.0; } }
        }

        public sealed class IconBgraFrame
        {
            public int Width { get; private set; }
            public int Height { get; private set; }
            public byte[] BgraPixels { get; private set; }

            public IconBgraFrame(int width, int height, byte[] bgraPixels)
            {
                Width = width;
                Height = height;
                BgraPixels = bgraPixels;
            }
        }

        // DWM P/Invoke
        [DllImport("dwmapi.dll", PreserveSig = true)]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        public static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        // User32 P/Invoke
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        private const int MDT_EFFECTIVE_DPI = 0;

        [DllImport("shcore.dll", PreserveSig = true)]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        // Kernel32 P/Invoke (EnergyDrv IOCTL & Power Status)
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeviceIoControl(
            IntPtr hDevice,
            uint dwIoControlCode,
            byte[] lpInBuffer,
            int nInBufferSize,
            byte[] lpOutBuffer,
            int nOutBufferSize,
            out int lpBytesReturned,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
        {
            if (IntPtr.Size == 8) return GetWindowLongPtr64(hWnd, nIndex);
            return new IntPtr(GetWindowLong32(hWnd, nIndex));
        }

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        {
            if (IntPtr.Size == 8) return SetWindowLongPtr64(hWnd, nIndex, dwNewLong);
            return new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));
        }

        public static void MakeClickThroughToolWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            exStyle |= (long)(WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));
        }

        public static bool TrySetImmersiveDarkMode(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return false;
            int value = dark ? 1 : 0;
            try
            {
                if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, Marshal.SizeOf(typeof(int))) == 0)
                {
                    return true;
                }
                return DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref value, Marshal.SizeOf(typeof(int))) == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool TrySetWindowCornerPreference(IntPtr hwnd, int cornerPreference)
        {
            if (hwnd == IntPtr.Zero) return false;
            int value = cornerPreference;
            try
            {
                return DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref value, Marshal.SizeOf(typeof(int))) == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool TrySetSystemBackdrop(IntPtr hwnd, int backdropType)
        {
            if (hwnd == IntPtr.Zero) return false;
            int value = backdropType;
            try
            {
                return DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref value, Marshal.SizeOf(typeof(int))) == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryExtendFrameIntoClientArea(IntPtr hwnd, int left, int right, int top, int bottom)
        {
            if (hwnd == IntPtr.Zero) return false;
            MARGINS m = new MARGINS(left, right, top, bottom);
            try
            {
                return DwmExtendFrameIntoClientArea(hwnd, ref m) == 0;
            }
            catch
            {
                return false;
            }
        }

        public static int GetWindowsBuildNumber()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        object buildObj = key.GetValue("CurrentBuildNumber");
                        if (buildObj != null)
                        {
                            int build;
                            if (int.TryParse(buildObj.ToString(), out build)) return build;
                        }
                    }
                }
            }
            catch { }
            return Environment.OSVersion.Version.Build;
        }

        public static bool IsWindows11OrGreater()
        {
            return GetWindowsBuildNumber() >= 22000;
        }

        public static bool IsWindowsAppsLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null)
                        {
                            return Convert.ToInt32(val) != 0;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public static uint SafeGetDpiForMonitor(IntPtr hMonitor)
        {
            if (hMonitor != IntPtr.Zero)
            {
                try
                {
                    uint dpiX;
                    uint dpiY;
                    if (GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out dpiX, out dpiY) == 0 && dpiX >= 72)
                    {
                        return dpiX;
                    }
                }
                catch { }
            }
            return 96;
        }

        public static uint SafeGetDpiForWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return 96;
            try
            {
                uint dpi = GetDpiForWindow(hwnd);
                if (dpi >= 72) return dpi;
            }
            catch { }
            IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            return SafeGetDpiForMonitor(hMon);
        }

        public static WorkAreaInfo GetWorkAreaFromCursor()
        {
            POINT pt;
            if (!GetCursorPos(out pt))
            {
                pt = new POINT(0, 0);
            }
            IntPtr hMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
            uint dpi = SafeGetDpiForMonitor(hMon);
            return ReadMonitorWorkArea(hMon, dpi);
        }

        public static WorkAreaInfo GetWorkAreaFromWindow(IntPtr hwnd)
        {
            IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            uint dpi = hwnd != IntPtr.Zero ? SafeGetDpiForWindow(hwnd) : SafeGetDpiForMonitor(hMon);
            return ReadMonitorWorkArea(hMon, dpi);
        }

        private static WorkAreaInfo ReadMonitorWorkArea(IntPtr hMonitor, uint dpi)
        {
            WorkAreaInfo info = new WorkAreaInfo();
            info.Dpi = dpi > 0 ? dpi : 96;
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (hMonitor != IntPtr.Zero && GetMonitorInfo(hMonitor, ref mi))
            {
                info.MonitorBounds = mi.rcMonitor;
                info.WorkArea = mi.rcWork;
            }
            else
            {
                RECT fallback = new RECT();
                fallback.Right = 1920;
                fallback.Bottom = 1040;
                info.MonitorBounds = fallback;
                info.WorkArea = fallback;
            }
            return info;
        }

        public static bool TryEnergyDrvIoctl(uint ioctlCode, byte[] inBuffer, byte[] outBuffer, out int bytesReturned)
        {
            bytesReturned = 0;
            IntPtr handle = CreateFile(
                @"\\.\EnergyDrv",
                GENERIC_READ | GENERIC_WRITE,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_ATTRIBUTE_NORMAL,
                IntPtr.Zero);

            if (handle == IntPtr.Zero || handle == INVALID_HANDLE_VALUE)
            {
                return false;
            }

            try
            {
                int inLen = inBuffer != null ? inBuffer.Length : 0;
                int outLen = outBuffer != null ? outBuffer.Length : 0;
                return DeviceIoControl(handle, ioctlCode, inBuffer, inLen, outBuffer, outLen, out bytesReturned, IntPtr.Zero);
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        /// <summary>
        /// Builds a valid Windows .ico file containing multiple PNG-encoded frames (16..256px).
        /// </summary>
        public static byte[] BuildMultiResIcoFromPngFrames(IList<byte[]> pngFrames, IList<int> sizes)
        {
            if (pngFrames == null || sizes == null || pngFrames.Count == 0 || pngFrames.Count != sizes.Count)
            {
                throw new ArgumentException("pngFrames and sizes must be non-empty and have equal length.");
            }

            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.ASCII))
            {
                int count = pngFrames.Count;
                // ICONDIR header
                bw.Write((ushort)0);     // Reserved
                bw.Write((ushort)1);     // Type = 1 (ICO)
                bw.Write((ushort)count); // Image count

                int offset = 6 + (16 * count);
                for (int i = 0; i < count; i++)
                {
                    int size = sizes[i];
                    byte dim = size >= 256 ? (byte)0 : (byte)size;
                    byte[] payload = pngFrames[i];

                    bw.Write(dim);              // Width (0 = 256)
                    bw.Write(dim);              // Height (0 = 256)
                    bw.Write((byte)0);          // ColorCount
                    bw.Write((byte)0);          // Reserved
                    bw.Write((ushort)1);        // Planes
                    bw.Write((ushort)32);       // BitCount
                    bw.Write((uint)payload.Length);
                    bw.Write((uint)offset);
                    offset += payload.Length;
                }

                for (int i = 0; i < count; i++)
                {
                    bw.Write(pngFrames[i]);
                }

                bw.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Builds a universally compatible Windows .ico (32bpp DIB for small icons, PNG for 256px)
        /// from top-down BGRA pixel buffers.
        /// </summary>
        public static byte[] BuildMultiResIcoFromBgraFrames(IList<IconBgraFrame> frames, byte[] png256Frame)
        {
            if (frames == null) frames = new List<IconBgraFrame>();
            int total = frames.Count + (png256Frame != null ? 1 : 0);
            if (total == 0) throw new ArgumentException("At least one icon frame is required.");

            List<byte[]> payloads = new List<byte[]>(total);
            List<byte> dims = new List<byte>(total);

            for (int i = 0; i < frames.Count; i++)
            {
                IconBgraFrame f = frames[i];
                payloads.Add(EncodeBgraDibEntry(f));
                dims.Add(f.Width >= 256 ? (byte)0 : (byte)f.Width);
            }

            if (png256Frame != null)
            {
                payloads.Add(png256Frame);
                dims.Add(0);
            }

            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.ASCII))
            {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)total);

                int offset = 6 + (16 * total);
                for (int i = 0; i < total; i++)
                {
                    byte dim = dims[i];
                    byte[] data = payloads[i];
                    bw.Write(dim);
                    bw.Write(dim);
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
                    bw.Write((uint)data.Length);
                    bw.Write((uint)offset);
                    offset += data.Length;
                }

                for (int i = 0; i < total; i++)
                {
                    bw.Write(payloads[i]);
                }

                bw.Flush();
                return ms.ToArray();
            }
        }

        private static byte[] EncodeBgraDibEntry(IconBgraFrame frame)
        {
            int w = frame.Width;
            int h = frame.Height;
            int andStride = ((w + 31) / 32) * 4;
            int xorSize = w * h * 4;
            int andSize = andStride * h;

            using (MemoryStream ms = new MemoryStream(40 + xorSize + andSize))
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.ASCII))
            {
                // BITMAPINFOHEADER (40 bytes)
                bw.Write((uint)40);        // biSize
                bw.Write((int)w);          // biWidth
                bw.Write((int)(h * 2));    // biHeight (XOR + AND)
                bw.Write((ushort)1);       // biPlanes
                bw.Write((ushort)32);      // biBitCount
                bw.Write((uint)0);         // biCompression = BI_RGB
                bw.Write((uint)xorSize);   // biSizeImage
                bw.Write((int)0);
                bw.Write((int)0);
                bw.Write((uint)0);
                bw.Write((uint)0);

                // XOR pixels: bottom-up BGRA
                for (int y = h - 1; y >= 0; y--)
                {
                    int rowStart = y * w * 4;
                    bw.Write(frame.BgraPixels, rowStart, w * 4);
                }

                // AND mask: bottom-up 1bpp (0 = opaque/alpha-blended)
                byte[] andMask = new byte[andSize];
                for (int y = 0; y < h; y++)
                {
                    int srcY = h - 1 - y;
                    for (int x = 0; x < w; x++)
                    {
                        byte alpha = frame.BgraPixels[(srcY * w + x) * 4 + 3];
                        if (alpha == 0)
                        {
                            andMask[y * andStride + (x / 8)] |= (byte)(0x80 >> (x % 8));
                        }
                    }
                }
                bw.Write(andMask);
                bw.Flush();
                return ms.ToArray();
            }
        }
    }
}
