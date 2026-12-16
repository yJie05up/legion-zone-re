using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace LegionModeControl
{
    public sealed class ThemePalette
    {
        public bool IsDark { get; private set; }

        public Color WindowTintColor { get; private set; }
        public Color OpaqueFallbackColor { get; private set; }
        public Color SurfaceColor { get; private set; }
        public Color SurfaceElevatedColor { get; private set; }
        public Color SurfaceHoverColor { get; private set; }
        public Color SurfacePressedColor { get; private set; }
        public Color ControlSurfaceColor { get; private set; }
        public Color ControlHoverColor { get; private set; }
        public Color BorderHairlineColor { get; private set; }
        public Color BorderSubtleColor { get; private set; }
        public Color DividerColor { get; private set; }

        public Color TextPrimaryColor { get; private set; }
        public Color TextSecondaryColor { get; private set; }
        public Color TextTertiaryColor { get; private set; }

        public Color BadgeIdleBgColor { get; private set; }
        public Color BadgeIdleIconColor { get; private set; }
        public Color FocusRingColor { get; private set; }

        public Color AccentQuietColor { get; private set; }
        public Color AccentBalancedColor { get; private set; }
        public Color AccentPerformanceColor { get; private set; }
        public Color AccentExtremeColor { get; private set; }
        public Color AccentUnknownColor { get; private set; }

        public Color SuccessColor { get; private set; }
        public Color WarningColor { get; private set; }
        public Color ErrorColor { get; private set; }
        public Color InfoColor { get; private set; }

        public Color ToggleTrackOffColor { get; private set; }
        public Color ToggleTrackOnColor { get; private set; }
        public Color ToggleThumbColor { get; private set; }

        public byte SelectedCardTintAlpha { get; private set; }
        public byte SelectedCardBorderAlpha { get; private set; }
        public double DropShadowOpacity { get; private set; }

        public SolidColorBrush WindowTintBrush { get; private set; }
        public SolidColorBrush OpaqueFallbackBrush { get; private set; }
        public SolidColorBrush SurfaceBrush { get; private set; }
        public SolidColorBrush SurfaceElevatedBrush { get; private set; }
        public SolidColorBrush SurfaceHoverBrush { get; private set; }
        public SolidColorBrush SurfacePressedBrush { get; private set; }
        public SolidColorBrush ControlSurfaceBrush { get; private set; }
        public SolidColorBrush ControlHoverBrush { get; private set; }
        public SolidColorBrush BorderHairlineBrush { get; private set; }
        public SolidColorBrush BorderSubtleBrush { get; private set; }
        public SolidColorBrush DividerBrush { get; private set; }

        public SolidColorBrush TextPrimaryBrush { get; private set; }
        public SolidColorBrush TextSecondaryBrush { get; private set; }
        public SolidColorBrush TextTertiaryBrush { get; private set; }

        public SolidColorBrush BadgeIdleBgBrush { get; private set; }
        public SolidColorBrush BadgeIdleIconBrush { get; private set; }
        public SolidColorBrush FocusRingBrush { get; private set; }

        public SolidColorBrush SuccessBrush { get; private set; }
        public SolidColorBrush WarningBrush { get; private set; }
        public SolidColorBrush ErrorBrush { get; private set; }
        public SolidColorBrush InfoBrush { get; private set; }

        public SolidColorBrush ToggleTrackOffBrush { get; private set; }
        public SolidColorBrush ToggleTrackOnBrush { get; private set; }
        public SolidColorBrush ToggleThumbBrush { get; private set; }
        public SolidColorBrush WhiteBrush { get; private set; }

        private ThemePalette()
        {
        }

        public static ThemePalette CreateDark()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = true;

            p.WindowTintColor = ParseHex("#D41C1C1E");
            p.OpaqueFallbackColor = ParseHex("#FF1C1C1E");
            p.SurfaceColor = ParseHex("#14FFFFFF");
            p.SurfaceElevatedColor = ParseHex("#1CFFFFFF");
            p.SurfaceHoverColor = ParseHex("#1FFFFFFF");
            p.SurfacePressedColor = ParseHex("#10FFFFFF");
            p.ControlSurfaceColor = ParseHex("#18FFFFFF");
            p.ControlHoverColor = ParseHex("#28FFFFFF");
            p.BorderHairlineColor = ParseHex("#1EFFFFFF");
            p.BorderSubtleColor = ParseHex("#12FFFFFF");
            p.DividerColor = ParseHex("#18FFFFFF");

            p.TextPrimaryColor = ParseHex("#FFF5F5F7");
            p.TextSecondaryColor = ParseHex("#FFAEAEB2");
            p.TextTertiaryColor = ParseHex("#FF7C7C82");

            p.BadgeIdleBgColor = ParseHex("#1EFFFFFF");
            p.BadgeIdleIconColor = ParseHex("#FFE5E5EA");
            p.FocusRingColor = ParseHex("#FF0A84FF");

            p.AccentQuietColor = ParseHex("#FF0A84FF");
            p.AccentBalancedColor = ParseHex("#FF30D158");
            p.AccentPerformanceColor = ParseHex("#FFFF9F0A");
            p.AccentExtremeColor = ParseHex("#FFFF453A");
            p.AccentUnknownColor = ParseHex("#FFBF5AF2");

            p.SuccessColor = ParseHex("#FF30D158");
            p.WarningColor = ParseHex("#FFFF9F0A");
            p.ErrorColor = ParseHex("#FFFF453A");
            p.InfoColor = ParseHex("#FF0A84FF");

            p.ToggleTrackOffColor = ParseHex("#38FFFFFF");
            p.ToggleTrackOnColor = ParseHex("#FF30D158");
            p.ToggleThumbColor = Colors.White;

            p.SelectedCardTintAlpha = 34;   // ~13% glass tint
            p.SelectedCardBorderAlpha = 148; // ~58% soft accent border
            p.DropShadowOpacity = 0.28;

            p.FreezeBrushes();
            return p;
        }

        public static ThemePalette CreateLight()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = false;

            p.WindowTintColor = ParseHex("#DCF5F5F7");
            p.OpaqueFallbackColor = ParseHex("#FFF5F5F7");
            p.SurfaceColor = ParseHex("#ECFFFFFF");
            p.SurfaceElevatedColor = ParseHex("#F7FFFFFF");
            p.SurfaceHoverColor = ParseHex("#FFFFFFFF");
            p.SurfacePressedColor = ParseHex("#FFE8E8ED");
            p.ControlSurfaceColor = ParseHex("#DCFFFFFF");
            p.ControlHoverColor = ParseHex("#FFFFFFFF");
            p.BorderHairlineColor = ParseHex("#16000000");
            p.BorderSubtleColor = ParseHex("#0E000000");
            p.DividerColor = ParseHex("#14000000");

            p.TextPrimaryColor = ParseHex("#FF1D1D1F");
            p.TextSecondaryColor = ParseHex("#FF6E6E73");
            p.TextTertiaryColor = ParseHex("#FF8E8E93");

            p.BadgeIdleBgColor = ParseHex("#10000000");
            p.BadgeIdleIconColor = ParseHex("#FF3A3A3C");
            p.FocusRingColor = ParseHex("#FF007AFF");

            p.AccentQuietColor = ParseHex("#FF007AFF");
            p.AccentBalancedColor = ParseHex("#FF28CD41");
            p.AccentPerformanceColor = ParseHex("#FFFF9500");
            p.AccentExtremeColor = ParseHex("#FFFF3B30");
            p.AccentUnknownColor = ParseHex("#FFAF52DE");

            p.SuccessColor = ParseHex("#FF28CD41");
            p.WarningColor = ParseHex("#FFFF9500");
            p.ErrorColor = ParseHex("#FFFF3B30");
            p.InfoColor = ParseHex("#FF007AFF");

            p.ToggleTrackOffColor = ParseHex("#26000000");
            p.ToggleTrackOnColor = ParseHex("#FF28CD41");
            p.ToggleThumbColor = Colors.White;

            p.SelectedCardTintAlpha = 28;    // ~11% glass tint
            p.SelectedCardBorderAlpha = 152; // ~60% soft accent border
            p.DropShadowOpacity = 0.08;

            p.FreezeBrushes();
            return p;
        }

        public Color AccentForMode(uint modeValue)
        {
            switch (modeValue)
            {
                case 1: return AccentQuietColor;
                case 2: return AccentBalancedColor;
                case 3: return AccentPerformanceColor;
                case 224: return AccentExtremeColor;
                default: return AccentUnknownColor;
            }
        }

        public SolidColorBrush AccentBrushForMode(uint modeValue)
        {
            return FrozenBrush(AccentForMode(modeValue));
        }

        public SolidColorBrush TintedBrush(Color baseColor, byte alpha)
        {
            return FrozenBrush(Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B));
        }

        public static SolidColorBrush FrozenBrush(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            if (brush.CanFreeze) brush.Freeze();
            return brush;
        }

        private void FreezeBrushes()
        {
            WindowTintBrush = FrozenBrush(WindowTintColor);
            OpaqueFallbackBrush = FrozenBrush(OpaqueFallbackColor);
            SurfaceBrush = FrozenBrush(SurfaceColor);
            SurfaceElevatedBrush = FrozenBrush(SurfaceElevatedColor);
            SurfaceHoverBrush = FrozenBrush(SurfaceHoverColor);
            SurfacePressedBrush = FrozenBrush(SurfacePressedColor);
            ControlSurfaceBrush = FrozenBrush(ControlSurfaceColor);
            ControlHoverBrush = FrozenBrush(ControlHoverColor);
            BorderHairlineBrush = FrozenBrush(BorderHairlineColor);
            BorderSubtleBrush = FrozenBrush(BorderSubtleColor);
            DividerBrush = FrozenBrush(DividerColor);

            TextPrimaryBrush = FrozenBrush(TextPrimaryColor);
            TextSecondaryBrush = FrozenBrush(TextSecondaryColor);
            TextTertiaryBrush = FrozenBrush(TextTertiaryColor);

            BadgeIdleBgBrush = FrozenBrush(BadgeIdleBgColor);
            BadgeIdleIconBrush = FrozenBrush(BadgeIdleIconColor);
            FocusRingBrush = FrozenBrush(FocusRingColor);

            SuccessBrush = FrozenBrush(SuccessColor);
            WarningBrush = FrozenBrush(WarningColor);
            ErrorBrush = FrozenBrush(ErrorColor);
            InfoBrush = FrozenBrush(InfoColor);

            ToggleTrackOffBrush = FrozenBrush(ToggleTrackOffColor);
            ToggleTrackOnBrush = FrozenBrush(ToggleTrackOnColor);
            ToggleThumbBrush = FrozenBrush(ToggleThumbColor);
            WhiteBrush = FrozenBrush(Colors.White);
        }

        public static Color ParseHex(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
    }

    public static class ThemeTypography
    {
        public static readonly FontFamily UiFont = new FontFamily("Noto Sans SC, Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Noto Sans SC, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Courier New");
    }

    public sealed class ThemeEngine : IDisposable
    {
        private static readonly ThemePalette DarkPalette = ThemePalette.CreateDark();
        private static readonly ThemePalette LightPalette = ThemePalette.CreateLight();

        private ThemePreference preference;
        private ThemePalette currentPalette;
        private bool listeningSystem;
        private bool disposed;

        public event EventHandler ThemeChanged;

        public ThemePreference Preference
        {
            get { return preference; }
        }

        public ThemePalette Palette
        {
            get { return currentPalette; }
        }

        public ThemeEngine(ThemePreference initialPreference)
        {
            preference = initialPreference;
            currentPalette = ResolvePalette(initialPreference);
            try
            {
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
                listeningSystem = true;
            }
            catch
            {
                listeningSystem = false;
            }
        }

        public void SetPreference(ThemePreference nextPreference)
        {
            preference = nextPreference;
            RefreshPalette(true);
        }

        public static ThemePalette ResolvePalette(ThemePreference pref)
        {
            if (pref == ThemePreference.Dark) return DarkPalette;
            if (pref == ThemePreference.Light) return LightPalette;
            return NativeInterop.IsWindowsAppsLightTheme() ? LightPalette : DarkPalette;
        }

        public static string PreferenceLabel(ThemePreference pref)
        {
            switch (pref)
            {
                case ThemePreference.Dark: return "深色";
                case ThemePreference.Light: return "浅色";
                default: return "跟随系统";
            }
        }

        public static bool ApplyWindowBackdrop(Window window, ThemePalette palette, bool forceOpaque)
        {
            if (window == null || palette == null) return false;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return false;

            NativeInterop.TrySetImmersiveDarkMode(hwnd, palette.IsDark);
            NativeInterop.TrySetWindowCornerPreference(hwnd, NativeInterop.DWMWCP_ROUND);

            if (forceOpaque || !NativeInterop.IsWindows11OrGreater())
            {
                return false;
            }

            try
            {
                HwndSource source = HwndSource.FromHwnd(hwnd);
                if (source != null && source.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                }
            }
            catch { }

            NativeInterop.TryExtendFrameIntoClientArea(hwnd, -1, -1, -1, -1);

            // Prefer Acrylic (3) for Control Center glass depth; fall back to Mica (2)
            if (NativeInterop.TrySetSystemBackdrop(hwnd, NativeInterop.DWMSBT_TRANSIENTWINDOW))
            {
                return true;
            }
            return NativeInterop.TrySetSystemBackdrop(hwnd, NativeInterop.DWMSBT_MAINWINDOW);
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (disposed) return;
            if (preference == ThemePreference.Auto)
            {
                RefreshPalette(false);
            }
        }

        private void RefreshPalette(bool alwaysNotify)
        {
            ThemePalette resolved = ResolvePalette(preference);
            bool changed = (resolved.IsDark != currentPalette.IsDark);
            currentPalette = resolved;
            if (changed || alwaysNotify)
            {
                EventHandler handler = ThemeChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (listeningSystem)
            {
                try
                {
                    SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                }
                catch { }
                listeningSystem = false;
            }
        }
    }
}
