using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LegionModeControl
{
    internal sealed class AppleToggleSwitch : ToggleButton
    {
        private Border track;
        private Border thumb;
        private TranslateTransform thumbTranslate;
        private ThemePalette palette;

        public AppleToggleSwitch()
        {
            Width = 40;
            Height = 22;
            Cursor = Cursors.Hand;
            Focusable = true;
            VerticalAlignment = VerticalAlignment.Center;
            IsEnabledChanged += delegate(object s, DependencyPropertyChangedEventArgs e)
            {
                Opacity = IsEnabled ? 1.0 : 0.45;
            };
            BuildTemplate();
        }

        private void BuildTemplate()
        {
            ControlTemplate tpl = new ControlTemplate(typeof(AppleToggleSwitch));
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
            root.SetValue(WidthProperty, 40.0);
            root.SetValue(HeightProperty, 22.0);

            FrameworkElementFactory trackFactory = new FrameworkElementFactory(typeof(Border));
            trackFactory.Name = "PART_Track";
            trackFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            trackFactory.SetValue(Border.SnapsToDevicePixelsProperty, true);

            FrameworkElementFactory thumbFactory = new FrameworkElementFactory(typeof(Border));
            thumbFactory.Name = "PART_Thumb";
            thumbFactory.SetValue(WidthProperty, 18.0);
            thumbFactory.SetValue(HeightProperty, 18.0);
            thumbFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            thumbFactory.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumbFactory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            thumbFactory.SetValue(MarginProperty, new Thickness(2, 0, 0, 0));
            thumbFactory.SetValue(BackgroundProperty, Brushes.White);

            trackFactory.AppendChild(thumbFactory);
            root.AppendChild(trackFactory);
            tpl.VisualTree = root;
            Template = tpl;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            track = GetTemplateChild("PART_Track") as Border;
            thumb = GetTemplateChild("PART_Thumb") as Border;
            if (thumb != null)
            {
                thumbTranslate = new TranslateTransform(IsChecked == true ? 18.0 : 0.0, 0);
                thumb.RenderTransform = thumbTranslate;
                thumb.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 4,
                    ShadowDepth = 1,
                    Opacity = 0.25
                };
            }
            UpdateVisuals(false);
        }

        public void ApplyTheme(ThemePalette nextPalette)
        {
            palette = nextPalette;
            UpdateVisuals(false);
        }

        protected override void OnChecked(RoutedEventArgs e)
        {
            base.OnChecked(e);
            UpdateVisuals(true);
        }

        protected override void OnUnchecked(RoutedEventArgs e)
        {
            base.OnUnchecked(e);
            UpdateVisuals(true);
        }

        private void UpdateVisuals(bool animate)
        {
            if (palette == null) palette = ThemeEngine.ResolvePalette(ThemePreference.Auto);
            bool on = IsChecked == true;
            if (track != null)
            {
                track.Background = on ? palette.ToggleTrackOnBrush : palette.ToggleTrackOffBrush;
            }
            if (thumbTranslate != null)
            {
                double targetX = on ? 18.0 : 0.0;
                if (animate)
                {
                    CubicEase ease = new CubicEase();
                    ease.EasingMode = EasingMode.EaseOut;
                    DoubleAnimation anim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(150));
                    anim.EasingFunction = ease;
                    thumbTranslate.BeginAnimation(TranslateTransform.XProperty, anim);
                }
                else
                {
                    thumbTranslate.BeginAnimation(TranslateTransform.XProperty, null);
                    thumbTranslate.X = targetX;
                }
            }
        }
    }

    internal sealed class ModeTileControl
    {
        public ModeDescriptor Descriptor { get; private set; }
        public Button Button { get; private set; }
        public Border CardBorder { get; private set; }
        public Border GlyphBadge { get; private set; }
        public ContentPresenter GlyphHost { get; private set; }
        public Border ActiveCapsule { get; private set; }
        public TextBlock ActiveCapsuleText { get; private set; }
        public ContentPresenter ActiveCapsuleIcon { get; private set; }
        public ContentPresenter SpinnerHost { get; private set; }
        public RotateTransform SpinnerRotate { get; private set; }
        public TextBlock TitleText { get; private set; }
        public TextBlock SubtitleText { get; private set; }
        public ScaleTransform PressScale { get; private set; }

        public bool IsSelected { get; set; }
        public bool IsTargetBusy { get; set; }
        public bool IsHovered { get; set; }
        public bool IsPressed { get; set; }

        public ModeTileControl(ModeDescriptor desc)
        {
            Descriptor = desc;

            Button = new Button();
            Button.Cursor = Cursors.Hand;
            Button.Margin = new Thickness(5);
            Button.Focusable = true;
            Button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Button.VerticalContentAlignment = VerticalAlignment.Stretch;
            Button.Padding = new Thickness(0);
            Button.BorderThickness = new Thickness(0);
            Button.Background = Brushes.Transparent;
            Button.RenderTransformOrigin = new Point(0.5, 0.5);
            PressScale = new ScaleTransform(1.0, 1.0);
            Button.RenderTransform = PressScale;
            Button.ToolTip = desc.ChineseName + " (" + desc.HotkeyHint + ") · " + desc.Subtitle;

            AutomationProperties.SetName(Button, desc.ChineseName);
            AutomationProperties.SetHelpText(Button, desc.Subtitle + "，快捷键 " + desc.HotkeyHint);

            // Clean flat button template so WPF chrome doesn't override hover/pressed states
            ControlTemplate flatTpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            flatTpl.VisualTree = presenter;
            Button.Template = flatTpl;
            Button.FocusVisualStyle = CreateFocusStyle();

            CardBorder = new Border();
            CardBorder.CornerRadius = new CornerRadius(16);
            CardBorder.BorderThickness = new Thickness(1.5);
            CardBorder.Padding = new Thickness(13, 12, 13, 12);
            CardBorder.MinHeight = 96;
            CardBorder.SnapsToDevicePixels = true;

            Grid root = new Grid();
            RowDefinition r0 = new RowDefinition();
            r0.Height = GridLength.Auto;
            RowDefinition r1 = new RowDefinition();
            r1.Height = GridLength.Auto;
            root.RowDefinitions.Add(r0);
            root.RowDefinitions.Add(r1);

            // Top row: circular glyph badge on left, active capsule / spinner on right
            Grid topRow = new Grid();
            Grid.SetRow(topRow, 0);

            GlyphBadge = new Border();
            GlyphBadge.Width = 36;
            GlyphBadge.Height = 36;
            GlyphBadge.CornerRadius = new CornerRadius(18);
            GlyphBadge.HorizontalAlignment = HorizontalAlignment.Left;
            GlyphBadge.VerticalAlignment = VerticalAlignment.Center;

            GlyphHost = new ContentPresenter();
            GlyphHost.HorizontalAlignment = HorizontalAlignment.Center;
            GlyphHost.VerticalAlignment = VerticalAlignment.Center;
            GlyphBadge.Child = GlyphHost;
            topRow.Children.Add(GlyphBadge);

            // Active indicator capsule
            ActiveCapsule = new Border();
            ActiveCapsule.CornerRadius = new CornerRadius(10);
            ActiveCapsule.Padding = new Thickness(7, 3, 7, 3);
            ActiveCapsule.HorizontalAlignment = HorizontalAlignment.Right;
            ActiveCapsule.VerticalAlignment = VerticalAlignment.Top;
            ActiveCapsule.Visibility = Visibility.Collapsed;

            StackPanel capStack = new StackPanel();
            capStack.Orientation = Orientation.Horizontal;
            capStack.VerticalAlignment = VerticalAlignment.Center;

            ActiveCapsuleIcon = new ContentPresenter();
            ActiveCapsuleIcon.VerticalAlignment = VerticalAlignment.Center;
            ActiveCapsuleIcon.Margin = new Thickness(0, 0, 3, 0);
            capStack.Children.Add(ActiveCapsuleIcon);

            ActiveCapsuleText = new TextBlock();
            ActiveCapsuleText.Text = "生效中";
            ActiveCapsuleText.FontFamily = ThemeTypography.UiFont;
            ActiveCapsuleText.FontSize = 10.5;
            ActiveCapsuleText.FontWeight = FontWeights.SemiBold;
            ActiveCapsuleText.VerticalAlignment = VerticalAlignment.Center;
            capStack.Children.Add(ActiveCapsuleText);

            ActiveCapsule.Child = capStack;
            topRow.Children.Add(ActiveCapsule);

            // Busy spinner host
            SpinnerHost = new ContentPresenter();
            SpinnerHost.Width = 18;
            SpinnerHost.Height = 18;
            SpinnerHost.HorizontalAlignment = HorizontalAlignment.Right;
            SpinnerHost.VerticalAlignment = VerticalAlignment.Top;
            SpinnerHost.Margin = new Thickness(0, 2, 2, 0);
            SpinnerHost.RenderTransformOrigin = new Point(0.5, 0.5);
            SpinnerRotate = new RotateTransform(0);
            SpinnerHost.RenderTransform = SpinnerRotate;
            SpinnerHost.Visibility = Visibility.Collapsed;
            topRow.Children.Add(SpinnerHost);

            root.Children.Add(topRow);

            // Bottom text block
            StackPanel textCol = new StackPanel();
            Grid.SetRow(textCol, 1);
            textCol.Margin = new Thickness(0, 10, 0, 0);

            TitleText = new TextBlock();
            TitleText.Text = desc.ChineseName;
            TitleText.FontFamily = ThemeTypography.UiFont;
            TitleText.FontSize = 14.5;
            TitleText.FontWeight = FontWeights.SemiBold;
            TitleText.TextTrimming = TextTrimming.CharacterEllipsis;
            textCol.Children.Add(TitleText);

            SubtitleText = new TextBlock();
            SubtitleText.Text = desc.Subtitle;
            SubtitleText.FontFamily = ThemeTypography.UiFont;
            SubtitleText.FontSize = 11.2;
            SubtitleText.Margin = new Thickness(0, 2, 0, 0);
            SubtitleText.TextTrimming = TextTrimming.CharacterEllipsis;
            textCol.Children.Add(SubtitleText);

            root.Children.Add(textCol);
            CardBorder.Child = root;
            Button.Content = CardBorder;
        }

        private static Style CreateFocusStyle()
        {
            Style style = new Style();
            ControlTemplate tpl = new ControlTemplate(typeof(Control));
            FrameworkElementFactory rect = new FrameworkElementFactory(typeof(Border));
            rect.SetValue(Border.CornerRadiusProperty, new CornerRadius(17));
            rect.SetValue(Border.BorderThicknessProperty, new Thickness(2));
            rect.SetValue(Border.BorderBrushProperty, ThemePalette.FrozenBrush(ThemePalette.ParseHex("#FF0A84FF")));
            rect.SetValue(FrameworkElement.MarginProperty, new Thickness(-2));
            tpl.VisualTree = rect;
            style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return style;
        }

        public void ApplyVisuals(ThemePalette palette, bool globalBusy)
        {
            Color accent = palette.AccentForMode(Descriptor.Value);
            SolidColorBrush accentBrush = ThemePalette.FrozenBrush(accent);

            if (IsSelected)
            {
                CardBorder.Background = palette.TintedBrush(accent, palette.SelectedCardTintAlpha);
                CardBorder.BorderBrush = palette.TintedBrush(accent, palette.SelectedCardBorderAlpha);

                GlyphBadge.Background = accentBrush;
                GlyphHost.Content = VectorIcons.CreateModeGlyph(Descriptor.Value, palette.WhiteBrush, 18);

                ActiveCapsule.Background = palette.TintedBrush(accent, palette.IsDark ? (byte)42 : (byte)32);
                ActiveCapsuleIcon.Content = VectorIcons.CreateCheckmark(accentBrush, 10.5);
                ActiveCapsuleText.Foreground = accentBrush;
                ActiveCapsule.Visibility = IsTargetBusy ? Visibility.Collapsed : Visibility.Visible;
            }
            else
            {
                if (IsPressed)
                {
                    CardBorder.Background = palette.SurfacePressedBrush;
                    CardBorder.BorderBrush = palette.TintedBrush(accent, 90);
                }
                else if (IsHovered && !globalBusy)
                {
                    CardBorder.Background = palette.SurfaceHoverBrush;
                    CardBorder.BorderBrush = palette.TintedBrush(accent, 80);
                }
                else
                {
                    CardBorder.Background = palette.SurfaceBrush;
                    CardBorder.BorderBrush = palette.BorderHairlineBrush;
                }

                GlyphBadge.Background = (IsHovered && !globalBusy)
                    ? palette.TintedBrush(accent, 34)
                    : palette.BadgeIdleBgBrush;
                GlyphHost.Content = VectorIcons.CreateModeGlyph(
                    Descriptor.Value,
                    (IsHovered && !globalBusy) ? accentBrush : palette.BadgeIdleIconBrush,
                    18);
                ActiveCapsule.Visibility = Visibility.Collapsed;
            }

            if (IsTargetBusy)
            {
                SpinnerHost.Content = VectorIcons.CreateStatusIcon(StatusIconKind.Busy, accentBrush, 16);
                SpinnerHost.Visibility = Visibility.Visible;
                DoubleAnimation spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(850));
                spin.RepeatBehavior = RepeatBehavior.Forever;
                SpinnerRotate.BeginAnimation(RotateTransform.AngleProperty, spin);
            }
            else
            {
                SpinnerRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                SpinnerHost.Visibility = Visibility.Collapsed;
            }

            TitleText.Foreground = palette.TextPrimaryBrush;
            SubtitleText.Foreground = palette.TextSecondaryBrush;

            bool dim = globalBusy && !IsTargetBusy;
            Button.Opacity = dim ? 0.50 : 1.0;
            Button.IsEnabled = !globalBusy;
        }
    }

    internal sealed class QuickToggleButtonItem
    {
        public QuickToggleInfo Info { get; set; }
        public Button Button { get; private set; }
        public Border CardBorder { get; private set; }
        public Border IconCircle { get; private set; }
        public ContentPresenter IconHost { get; private set; }
        public TextBlock LabelText { get; private set; }
        public TextBlock StateText { get; private set; }
        public bool IsHovered { get; set; }
        public bool IsPending { get; set; }

        public QuickToggleButtonItem(QuickToggleInfo info)
        {
            Info = info;

            Button = new Button();
            Button.Cursor = Cursors.Hand;
            Button.Margin = new Thickness(4);
            Button.Padding = new Thickness(0);
            Button.BorderThickness = new Thickness(0);
            Button.Background = Brushes.Transparent;
            Button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Button.ToolTip = info.Label + " (" + info.EnglishLabel + ")";
            AutomationProperties.SetName(Button, info.Label);
            AutomationProperties.SetHelpText(Button, info.StateText);

            ControlTemplate flatTpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            flatTpl.VisualTree = presenter;
            Button.Template = flatTpl;

            CardBorder = new Border();
            CardBorder.CornerRadius = new CornerRadius(12);
            CardBorder.BorderThickness = new Thickness(1);
            CardBorder.Padding = new Thickness(9, 7, 9, 7);
            CardBorder.SnapsToDevicePixels = true;

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            IconCircle = new Border();
            IconCircle.Width = 26;
            IconCircle.Height = 26;
            IconCircle.CornerRadius = new CornerRadius(13);
            IconCircle.VerticalAlignment = VerticalAlignment.Center;

            IconHost = new ContentPresenter();
            IconHost.HorizontalAlignment = HorizontalAlignment.Center;
            IconHost.VerticalAlignment = VerticalAlignment.Center;
            IconCircle.Child = IconHost;
            row.Children.Add(IconCircle);

            StackPanel textCol = new StackPanel();
            textCol.Margin = new Thickness(8, 0, 0, 0);
            textCol.VerticalAlignment = VerticalAlignment.Center;

            LabelText = new TextBlock();
            LabelText.Text = info.Label;
            LabelText.FontFamily = ThemeTypography.UiFont;
            LabelText.FontSize = 11.5;
            LabelText.FontWeight = FontWeights.SemiBold;
            LabelText.TextTrimming = TextTrimming.CharacterEllipsis;
            textCol.Children.Add(LabelText);

            StateText = new TextBlock();
            StateText.Text = info.StateText;
            StateText.FontFamily = ThemeTypography.UiFont;
            StateText.FontSize = 10.2;
            StateText.TextTrimming = TextTrimming.CharacterEllipsis;
            textCol.Children.Add(StateText);

            row.Children.Add(textCol);
            CardBorder.Child = row;
            Button.Content = CardBorder;
        }

        public void ApplyVisuals(ThemePalette palette)
        {
            Color onAccent = (Info.Key == "conservation")
                ? palette.AccentBalancedColor
                : palette.InfoColor;
            SolidColorBrush onBrush = ThemePalette.FrozenBrush(onAccent);

            if (Info.IsOn)
            {
                CardBorder.Background = palette.TintedBrush(onAccent, palette.IsDark ? (byte)32 : (byte)24);
                CardBorder.BorderBrush = palette.TintedBrush(onAccent, 120);
                IconCircle.Background = onBrush;
                IconHost.Content = VectorIcons.CreateQuickToggleGlyph(Info.Key, palette.WhiteBrush, 14);
                StateText.Foreground = onBrush;
            }
            else
            {
                CardBorder.Background = IsHovered ? palette.SurfaceHoverBrush : palette.SurfaceBrush;
                CardBorder.BorderBrush = palette.BorderHairlineBrush;
                IconCircle.Background = palette.BadgeIdleBgBrush;
                IconHost.Content = VectorIcons.CreateQuickToggleGlyph(Info.Key, palette.BadgeIdleIconBrush, 14);
                StateText.Foreground = palette.TextSecondaryBrush;
            }

            LabelText.Text = Info.Label;
            LabelText.Foreground = palette.TextPrimaryBrush;
            StateText.Text = IsPending ? "切换中…" : Info.StateText;
            Button.IsEnabled = !IsPending;
            Button.Opacity = IsPending ? 0.65 : 1.0;
            AutomationProperties.SetHelpText(Button, Info.StateText);
        }
    }

    public sealed class MainWindow : Window
    {
        private const int HotkeyBaseId = 9001;
        private readonly uint[] hotkeyModes = new uint[] { 1u, 2u, 3u, 224u };

        private readonly LegionWmiClient wmiClient = new LegionWmiClient();
        private readonly ThemeEngine themeEngine;
        private readonly AppSettings settings;
        private readonly OsdWindow osdWindow;
        private TrayController trayController;
        private HardwareEventMonitor hardwareMonitor;
        private readonly DispatcherTimer telemetryTimer;

        private bool previewMode;
        private bool forceExit;
        private bool isBusy;
        private bool isSettingsOpen;
        private bool isDetailsExpanded;
        private bool userToggledDetails;
        private bool hotkeysRegistered;
        private bool? lastKnownAcOnline;
        private uint? lastObservedEffectiveMode;
        private ModeState? currentState;
        private SnapshotInfo currentSnapshot;
        private TelemetrySnapshot currentTelemetry;
        private List<QuickToggleInfo> currentToggles = new List<QuickToggleInfo>();
        private List<SystemBadgeInfo> currentBadges = new List<SystemBadgeInfo>();

        private StatusIconKind currentStatusKind = StatusIconKind.Info;
        private string currentStatusHead = "正在读取固件状态…";
        private string currentStatusRaw = "LENOVO_GAMEZONE_DATA";
        private string currentStatusDiag = string.Empty;
        private Color? currentStatusAccentOverride;
        private bool isErrorState;

        // UI Elements
        private Border rootBorder;
        private Border headerEmblemHost;
        private TextBlock headerTitle;
        private Border activeModePill;
        private Ellipse activeModeDot;
        private TextBlock activeModePillText;

        private Button themeBtn;
        private Button settingsBtn;
        private Button minimizeBtn;
        private Button closeBtn;

        private Grid viewHost;
        private StackPanel dashboardView;
        private StackPanel settingsView;

        private Border telemetryPill;
        private TextBlock telemetryLeftText;
        private TextBlock telemetryRightText;

        private readonly List<ModeTileControl> modeTiles = new List<ModeTileControl>();
        private StackPanel togglesSection;
        private UniformGrid togglesGrid;
        private WrapPanel badgesPanel;
        private readonly List<QuickToggleButtonItem> toggleItems = new List<QuickToggleButtonItem>();

        private Border statusCard;
        private Button statusHeaderBtn;
        private ContentPresenter statusIconHost;
        private RotateTransform statusIconRotate;
        private TextBlock statusHeadText;
        private Border powerBadge;
        private TextBlock powerBadgeText;
        private TextBlock detailsLabelText;
        private ContentPresenter detailsChevronHost;
        private StackPanel detailsDrawer;
        private Border detailsDivider;
        private TextBlock statusRawText;
        private TextBlock statusDiagText;

        private Button restoreBtn;
        private ContentPresenter restoreIconHost;
        private TextBlock restoreBtnText;
        private Button refreshBtn;
        private ContentPresenter refreshIconHost;
        private TextBlock restoreHintText;

        // Settings UI controls
        private Button settingsBackBtn;
        private ContentPresenter settingsBackIcon;
        private TextBlock settingsBackText;
        private TextBlock settingsHeaderTitle;
        private readonly List<Border> settingsGroupCards = new List<Border>();
        private readonly List<Border> settingsDividers = new List<Border>();
        private readonly List<TextBlock> settingsLabels = new List<TextBlock>();
        private readonly List<TextBlock> settingsCaptions = new List<TextBlock>();
        private readonly List<TextBlock> settingsGroupHeaders = new List<TextBlock>();
        private readonly Dictionary<ThemePreference, Button> themeSegmentButtons = new Dictionary<ThemePreference, Button>();
        private AppleToggleSwitch minimizeToTrayToggle;
        private AppleToggleSwitch popoverModeToggle;
        private AppleToggleSwitch osdToggle;
        private AppleToggleSwitch hotkeysToggle;
        private AppleToggleSwitch autoPowerToggle;
        private StackPanel powerTargetsPanel;
        private readonly Dictionary<uint, Button> batteryTargetButtons = new Dictionary<uint, Button>();
        private readonly Dictionary<uint, Button> acTargetButtons = new Dictionary<uint, Button>();
        private TextBlock launcherStatusText;
        private Button launcherActionBtn;
        private TextBlock launcherActionText;
        private TextBlock launcherMessageText;
        private Button exitAppBtn;
        private TextBlock exitAppText;

        private HwndSource hwndSource;

#if GUI_SMOKE
        private bool smokeActive;
        private int smokeStage;
        private string smokeLogPath;
        private readonly System.Text.StringBuilder smokeReport = new System.Text.StringBuilder();
#endif

        public MainWindow(AppSettings loadedSettings, bool isPreviewMode)
        {
            settings = loadedSettings ?? new AppSettings();
            previewMode = isPreviewMode;
            themeEngine = new ThemeEngine(settings.ThemeMode);
            themeEngine.ThemeChanged += OnThemeChanged;

            Title = "Legion 性能控制";
            Width = 468;
            MinWidth = 468;
            MaxWidth = 468;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStyle = WindowStyle.SingleBorderWindow;
            AllowsTransparency = false;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            try
            {
                Icon = AppIconFactory.CreateWpfWindowIcon();
            }
            catch { }

            WindowChrome chrome = new WindowChrome();
            chrome.GlassFrameThickness = new Thickness(-1);
            chrome.CaptionHeight = 48;
            chrome.CornerRadius = new CornerRadius(0);
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            osdWindow = new OsdWindow();

            telemetryTimer = new DispatcherTimer(DispatcherPriority.Background);
            telemetryTimer.Interval = TimeSpan.FromSeconds(2);
            telemetryTimer.Tick += OnTelemetryTimerTick;

            BuildUi();
            ApplyThemeToAll();

            if (!previewMode)
            {
                Loaded += OnWindowLoaded;
                IsVisibleChanged += OnWindowIsVisibleChanged;
                StateChanged += OnWindowStateChanged;
                Deactivated += OnWindowDeactivated;
                Closing += OnWindowClosing;
                Closed += OnWindowClosed;
                SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
            }
        }

        private void BuildUi()
        {
            rootBorder = new Border();
            rootBorder.Padding = new Thickness(18, 12, 18, 16);

            StackPanel mainStack = new StackPanel();
            mainStack.Orientation = Orientation.Vertical;

            // --- TOP HEADER BAR ---
            Grid header = new Grid();
            header.Height = 36;
            header.Margin = new Thickness(0, 0, 0, 12);

            StackPanel titleGroup = new StackPanel();
            titleGroup.Orientation = Orientation.Horizontal;
            titleGroup.VerticalAlignment = VerticalAlignment.Center;
            titleGroup.HorizontalAlignment = HorizontalAlignment.Left;

            headerEmblemHost = new Border();
            headerEmblemHost.Width = 22;
            headerEmblemHost.Height = 22;
            headerEmblemHost.Margin = new Thickness(0, 0, 9, 0);
            headerEmblemHost.VerticalAlignment = VerticalAlignment.Center;
            titleGroup.Children.Add(headerEmblemHost);

            headerTitle = new TextBlock();
            headerTitle.Text = "性能模式";
            headerTitle.FontFamily = ThemeTypography.DisplayFont;
            headerTitle.FontSize = 18.5;
            headerTitle.FontWeight = FontWeights.SemiBold;
            headerTitle.VerticalAlignment = VerticalAlignment.Center;
            titleGroup.Children.Add(headerTitle);

            activeModePill = new Border();
            activeModePill.CornerRadius = new CornerRadius(11);
            activeModePill.Padding = new Thickness(8, 3, 9, 3);
            activeModePill.Margin = new Thickness(10, 1, 0, 0);
            activeModePill.VerticalAlignment = VerticalAlignment.Center;
            activeModePill.BorderThickness = new Thickness(1);

            StackPanel pillRow = new StackPanel();
            pillRow.Orientation = Orientation.Horizontal;
            pillRow.VerticalAlignment = VerticalAlignment.Center;

            activeModeDot = new Ellipse();
            activeModeDot.Width = 6;
            activeModeDot.Height = 6;
            activeModeDot.Margin = new Thickness(0, 0, 5, 0);
            activeModeDot.VerticalAlignment = VerticalAlignment.Center;
            pillRow.Children.Add(activeModeDot);

            activeModePillText = new TextBlock();
            activeModePillText.Text = "读取中…";
            activeModePillText.FontFamily = ThemeTypography.UiFont;
            activeModePillText.FontSize = 11.2;
            activeModePillText.FontWeight = FontWeights.SemiBold;
            activeModePillText.VerticalAlignment = VerticalAlignment.Center;
            pillRow.Children.Add(activeModePillText);

            activeModePill.Child = pillRow;
            titleGroup.Children.Add(activeModePill);
            header.Children.Add(titleGroup);

            StackPanel headerControls = new StackPanel();
            headerControls.Orientation = Orientation.Horizontal;
            headerControls.HorizontalAlignment = HorizontalAlignment.Right;
            headerControls.VerticalAlignment = VerticalAlignment.Center;

            themeBtn = CreateHeaderIconButton("切换外观主题", delegate(object s, RoutedEventArgs e)
            {
                CycleThemePreference();
            });
            settingsBtn = CreateHeaderIconButton("打开设置", delegate(object s, RoutedEventArgs e)
            {
                ToggleSettingsView(!isSettingsOpen);
            });
            minimizeBtn = CreateHeaderIconButton("最小化", delegate(object s, RoutedEventArgs e)
            {
                WindowState = WindowState.Minimized;
            });
            closeBtn = CreateHeaderIconButton("关闭", delegate(object s, RoutedEventArgs e)
            {
                CloseOrMinimizeToTray();
            });
            closeBtn.Margin = new Thickness(6, 0, 0, 0);

            headerControls.Children.Add(themeBtn);
            headerControls.Children.Add(settingsBtn);
            headerControls.Children.Add(minimizeBtn);
            headerControls.Children.Add(closeBtn);
            header.Children.Add(headerControls);

            mainStack.Children.Add(header);

            // --- VIEW HOST (Dashboard + Slide-in Settings Sheet) ---
            viewHost = new Grid();

            dashboardView = BuildDashboardView();
            settingsView = BuildSettingsView();
            settingsView.Visibility = Visibility.Collapsed;

            viewHost.Children.Add(dashboardView);
            viewHost.Children.Add(settingsView);

            mainStack.Children.Add(viewHost);
            rootBorder.Child = mainStack;
            Content = rootBorder;
        }

        private StackPanel BuildDashboardView()
        {
            StackPanel stack = new StackPanel();
            stack.Orientation = Orientation.Vertical;

            // 1. Mini Telemetry Pill
            telemetryPill = new Border();
            telemetryPill.CornerRadius = new CornerRadius(11);
            telemetryPill.BorderThickness = new Thickness(1);
            telemetryPill.Padding = new Thickness(11, 7, 11, 7);
            telemetryPill.Margin = new Thickness(0, 0, 0, 11);
            telemetryPill.Visibility = Visibility.Collapsed;

            Grid telGrid = new Grid();
            telemetryLeftText = new TextBlock();
            telemetryLeftText.FontFamily = ThemeTypography.MonoFont;
            telemetryLeftText.FontSize = 11.2;
            telemetryLeftText.VerticalAlignment = VerticalAlignment.Center;
            telemetryLeftText.HorizontalAlignment = HorizontalAlignment.Left;
            System.Windows.Documents.Typography.SetNumeralAlignment(telemetryLeftText, FontNumeralAlignment.Tabular);

            telemetryRightText = new TextBlock();
            telemetryRightText.FontFamily = ThemeTypography.MonoFont;
            telemetryRightText.FontSize = 11.2;
            telemetryRightText.FontWeight = FontWeights.Medium;
            telemetryRightText.VerticalAlignment = VerticalAlignment.Center;
            telemetryRightText.HorizontalAlignment = HorizontalAlignment.Right;
            System.Windows.Documents.Typography.SetNumeralAlignment(telemetryRightText, FontNumeralAlignment.Tabular);

            telGrid.Children.Add(telemetryLeftText);
            telGrid.Children.Add(telemetryRightText);
            telemetryPill.Child = telGrid;
            stack.Children.Add(telemetryPill);

            // 2. 2x2 Control Center Mode Tiles
            UniformGrid modesGrid = new UniformGrid();
            modesGrid.Columns = 2;
            modesGrid.Rows = 2;
            modesGrid.Margin = new Thickness(-5, 0, -5, 7);

            IList<ModeDescriptor> allModes = ModeDescriptor.All;
            for (int i = 0; i < allModes.Count; i++)
            {
                ModeDescriptor desc = allModes[i];
                ModeTileControl tile = new ModeTileControl(desc);
                uint capturedVal = desc.Value;

                tile.Button.MouseEnter += delegate(object s, MouseEventArgs e)
                {
                    tile.IsHovered = true;
                    tile.ApplyVisuals(themeEngine.Palette, isBusy);
                };
                tile.Button.MouseLeave += delegate(object s, MouseEventArgs e)
                {
                    tile.IsHovered = false;
                    tile.IsPressed = false;
                    AnimateScale(tile.PressScale, 1.0, 120);
                    tile.ApplyVisuals(themeEngine.Palette, isBusy);
                };
                tile.Button.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    if (!isBusy)
                    {
                        tile.IsPressed = true;
                        AnimateScale(tile.PressScale, 0.975, 80);
                        tile.ApplyVisuals(themeEngine.Palette, isBusy);
                    }
                };
                tile.Button.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    tile.IsPressed = false;
                    AnimateScale(tile.PressScale, 1.0, 110);
                    tile.ApplyVisuals(themeEngine.Palette, isBusy);
                };
                tile.Button.Click += delegate(object s, RoutedEventArgs e)
                {
                    BeginApplyMode(capturedVal, false, false);
                };

                modeTiles.Add(tile);
                modesGrid.Children.Add(tile.Button);
            }
            stack.Children.Add(modesGrid);

            // 3. Quick Hardware Toggles + Read-only System Badges
            togglesSection = new StackPanel();
            togglesSection.Orientation = Orientation.Vertical;
            togglesSection.Margin = new Thickness(0, 0, 0, 11);
            togglesSection.Visibility = Visibility.Collapsed;

            togglesGrid = new UniformGrid();
            togglesGrid.Columns = 3;
            togglesGrid.Margin = new Thickness(-4, 0, -4, 0);
            togglesSection.Children.Add(togglesGrid);

            badgesPanel = new WrapPanel();
            badgesPanel.Orientation = Orientation.Horizontal;
            badgesPanel.Margin = new Thickness(0, 6, 0, 0);
            badgesPanel.Visibility = Visibility.Collapsed;
            togglesSection.Children.Add(badgesPanel);

            stack.Children.Add(togglesSection);

            // 4. Honest Status & Diagnostics Pill
            statusCard = new Border();
            statusCard.CornerRadius = new CornerRadius(14);
            statusCard.BorderThickness = new Thickness(1);
            statusCard.Padding = new Thickness(12, 10, 12, 10);
            statusCard.Margin = new Thickness(0, 0, 0, 12);

            StackPanel statusStack = new StackPanel();
            statusStack.Orientation = Orientation.Vertical;

            statusHeaderBtn = new Button();
            statusHeaderBtn.Cursor = Cursors.Hand;
            statusHeaderBtn.Padding = new Thickness(0);
            statusHeaderBtn.BorderThickness = new Thickness(0);
            statusHeaderBtn.Background = Brushes.Transparent;
            statusHeaderBtn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(statusHeaderBtn, "固件状态与诊断详情");

            ControlTemplate transparentTpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory p = new FrameworkElementFactory(typeof(ContentPresenter));
            transparentTpl.VisualTree = p;
            statusHeaderBtn.Template = transparentTpl;

            Grid statusRow = new Grid();
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = GridLength.Auto;
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition c2 = new ColumnDefinition(); c2.Width = GridLength.Auto;
            statusRow.ColumnDefinitions.Add(c0);
            statusRow.ColumnDefinitions.Add(c1);
            statusRow.ColumnDefinitions.Add(c2);

            statusIconHost = new ContentPresenter();
            statusIconHost.Width = 18;
            statusIconHost.Height = 18;
            statusIconHost.VerticalAlignment = VerticalAlignment.Center;
            statusIconHost.RenderTransformOrigin = new Point(0.5, 0.5);
            statusIconRotate = new RotateTransform(0);
            statusIconHost.RenderTransform = statusIconRotate;
            Grid.SetColumn(statusIconHost, 0);
            statusRow.Children.Add(statusIconHost);

            statusHeadText = new TextBlock();
            statusHeadText.Text = currentStatusHead;
            statusHeadText.FontFamily = ThemeTypography.UiFont;
            statusHeadText.FontSize = 12.5;
            statusHeadText.FontWeight = FontWeights.SemiBold;
            statusHeadText.TextWrapping = TextWrapping.Wrap;
            statusHeadText.VerticalAlignment = VerticalAlignment.Center;
            statusHeadText.Margin = new Thickness(9, 0, 8, 0);
            Grid.SetColumn(statusHeadText, 1);
            statusRow.Children.Add(statusHeadText);

            StackPanel rightStatusMeta = new StackPanel();
            rightStatusMeta.Orientation = Orientation.Horizontal;
            rightStatusMeta.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(rightStatusMeta, 2);

            powerBadge = new Border();
            powerBadge.CornerRadius = new CornerRadius(8);
            powerBadge.Padding = new Thickness(6, 2, 6, 2);
            powerBadge.Margin = new Thickness(0, 0, 6, 0);
            powerBadge.VerticalAlignment = VerticalAlignment.Center;
            powerBadge.Visibility = Visibility.Collapsed;

            powerBadgeText = new TextBlock();
            powerBadgeText.FontFamily = ThemeTypography.UiFont;
            powerBadgeText.FontSize = 10.2;
            powerBadgeText.FontWeight = FontWeights.SemiBold;
            powerBadge.Child = powerBadgeText;
            rightStatusMeta.Children.Add(powerBadge);

            detailsLabelText = new TextBlock();
            detailsLabelText.Text = "详情";
            detailsLabelText.FontFamily = ThemeTypography.UiFont;
            detailsLabelText.FontSize = 11;
            detailsLabelText.VerticalAlignment = VerticalAlignment.Center;
            detailsLabelText.Margin = new Thickness(0, 0, 3, 0);
            rightStatusMeta.Children.Add(detailsLabelText);

            detailsChevronHost = new ContentPresenter();
            detailsChevronHost.VerticalAlignment = VerticalAlignment.Center;
            rightStatusMeta.Children.Add(detailsChevronHost);

            statusRow.Children.Add(rightStatusMeta);
            statusHeaderBtn.Content = statusRow;
            statusHeaderBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                userToggledDetails = true;
                isDetailsExpanded = !isDetailsExpanded;
                UpdateStatusCardVisuals();
            };
            statusStack.Children.Add(statusHeaderBtn);

            detailsDrawer = new StackPanel();
            detailsDrawer.Orientation = Orientation.Vertical;
            detailsDrawer.Visibility = Visibility.Collapsed;

            detailsDivider = new Border();
            detailsDivider.Height = 1;
            detailsDivider.Margin = new Thickness(0, 8, 0, 7);
            detailsDrawer.Children.Add(detailsDivider);

            statusRawText = new TextBlock();
            statusRawText.FontFamily = ThemeTypography.MonoFont;
            statusRawText.FontSize = 11;
            statusRawText.TextWrapping = TextWrapping.Wrap;
            System.Windows.Documents.Typography.SetNumeralAlignment(statusRawText, FontNumeralAlignment.Tabular);
            detailsDrawer.Children.Add(statusRawText);

            statusDiagText = new TextBlock();
            statusDiagText.FontFamily = ThemeTypography.UiFont;
            statusDiagText.FontSize = 11;
            statusDiagText.TextWrapping = TextWrapping.Wrap;
            statusDiagText.Margin = new Thickness(0, 4, 0, 0);
            statusDiagText.Visibility = Visibility.Collapsed;
            detailsDrawer.Children.Add(statusDiagText);

            statusStack.Children.Add(detailsDrawer);
            statusCard.Child = statusStack;
            stack.Children.Add(statusCard);

            // 5. Bottom Action Row
            Grid bottomRow = new Grid();

            StackPanel leftActions = new StackPanel();
            leftActions.Orientation = Orientation.Horizontal;
            leftActions.HorizontalAlignment = HorizontalAlignment.Left;
            leftActions.VerticalAlignment = VerticalAlignment.Center;

            restoreBtn = CreatePillButton(out restoreIconHost, out restoreBtnText, "恢复原始模式", 14);
            restoreBtn.IsEnabled = false;
            AutomationProperties.SetName(restoreBtn, "恢复原始模式");
            restoreBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                BeginRestoreOriginal();
            };
            leftActions.Children.Add(restoreBtn);

            refreshBtn = CreateCircularActionButton(out refreshIconHost, "刷新固件状态");
            refreshBtn.Margin = new Thickness(8, 0, 0, 0);
            AutomationProperties.SetName(refreshBtn, "刷新状态");
            refreshBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                BeginRefreshState();
            };
            leftActions.Children.Add(refreshBtn);

            bottomRow.Children.Add(leftActions);

            restoreHintText = new TextBlock();
            restoreHintText.Text = "首次切换前自动备份";
            restoreHintText.FontFamily = ThemeTypography.UiFont;
            restoreHintText.FontSize = 11;
            restoreHintText.HorizontalAlignment = HorizontalAlignment.Right;
            restoreHintText.VerticalAlignment = VerticalAlignment.Center;
            bottomRow.Children.Add(restoreHintText);

            stack.Children.Add(bottomRow);
            return stack;
        }

        private StackPanel BuildSettingsView()
        {
            StackPanel stack = new StackPanel();
            stack.Orientation = Orientation.Vertical;

            // Sub-header
            Grid subHeader = new Grid();
            subHeader.Margin = new Thickness(0, 0, 0, 12);

            settingsBackBtn = new Button();
            settingsBackBtn.Cursor = Cursors.Hand;
            settingsBackBtn.HorizontalAlignment = HorizontalAlignment.Left;
            settingsBackBtn.Padding = new Thickness(0);
            settingsBackBtn.BorderThickness = new Thickness(0);
            settingsBackBtn.Background = Brushes.Transparent;

            Border backPill = new Border();
            backPill.CornerRadius = new CornerRadius(14);
            backPill.Padding = new Thickness(10, 5, 12, 5);
            StackPanel backRow = new StackPanel();
            backRow.Orientation = Orientation.Horizontal;
            settingsBackIcon = new ContentPresenter();
            settingsBackIcon.VerticalAlignment = VerticalAlignment.Center;
            settingsBackIcon.Margin = new Thickness(0, 0, 3, 0);
            backRow.Children.Add(settingsBackIcon);
            settingsBackText = new TextBlock();
            settingsBackText.Text = "返回";
            settingsBackText.FontFamily = ThemeTypography.UiFont;
            settingsBackText.FontSize = 12.5;
            settingsBackText.FontWeight = FontWeights.Medium;
            settingsBackText.VerticalAlignment = VerticalAlignment.Center;
            backRow.Children.Add(settingsBackText);
            backPill.Child = backRow;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory f = new FrameworkElementFactory(typeof(ContentPresenter));
            tpl.VisualTree = f;
            settingsBackBtn.Template = tpl;
            settingsBackBtn.Content = backPill;
            settingsBackBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                ToggleSettingsView(false);
            };
            subHeader.Children.Add(settingsBackBtn);

            settingsHeaderTitle = new TextBlock();
            settingsHeaderTitle.Text = "设置";
            settingsHeaderTitle.FontFamily = ThemeTypography.DisplayFont;
            settingsHeaderTitle.FontSize = 15;
            settingsHeaderTitle.FontWeight = FontWeights.SemiBold;
            settingsHeaderTitle.HorizontalAlignment = HorizontalAlignment.Center;
            settingsHeaderTitle.VerticalAlignment = VerticalAlignment.Center;
            subHeader.Children.Add(settingsHeaderTitle);

            stack.Children.Add(subHeader);

            // Group 1: Appearance & Tray
            AddGroupHeader(stack, "外观与托盘");
            Border g1 = CreateSettingsCard();
            StackPanel g1Stack = (StackPanel)g1.Child;

            // Theme Segmented Row
            Grid themeRow = CreateSettingsRow("主题外观", null);
            Border segHost = new Border();
            segHost.CornerRadius = new CornerRadius(9);
            segHost.Padding = new Thickness(2);
            segHost.HorizontalAlignment = HorizontalAlignment.Right;
            segHost.VerticalAlignment = VerticalAlignment.Center;
            StackPanel segPanel = new StackPanel();
            segPanel.Orientation = Orientation.Horizontal;

            ThemePreference[] prefs = new ThemePreference[] { ThemePreference.Auto, ThemePreference.Dark, ThemePreference.Light };
            for (int i = 0; i < prefs.Length; i++)
            {
                ThemePreference capturedPref = prefs[i];
                Button sb = CreateSegmentButton(ThemeEngine.PreferenceLabel(capturedPref));
                sb.Click += delegate(object s, RoutedEventArgs e)
                {
                    settings.ThemeMode = capturedPref;
                    SaveSettingsSafe();
                    themeEngine.SetPreference(capturedPref);
                    UpdateSettingsControlsFromState();
                };
                themeSegmentButtons[capturedPref] = sb;
                segPanel.Children.Add(sb);
            }
            segHost.Child = segPanel;
            Grid.SetColumn(segHost, 1);
            themeRow.Children.Add(segHost);
            g1Stack.Children.Add(themeRow);

            g1Stack.Children.Add(CreateSettingsDivider());

            minimizeToTrayToggle = new AppleToggleSwitch();
            minimizeToTrayToggle.Checked += delegate(object s, RoutedEventArgs e)
            {
                settings.MinimizeToTray = true;
                SaveSettingsSafe();
            };
            minimizeToTrayToggle.Unchecked += delegate(object s, RoutedEventArgs e)
            {
                settings.MinimizeToTray = false;
                SaveSettingsSafe();
            };
            g1Stack.Children.Add(CreateToggleRow("关闭时最小化到托盘", "保持轻量常驻，秒级唤起", minimizeToTrayToggle));

            g1Stack.Children.Add(CreateSettingsDivider());

            popoverModeToggle = new AppleToggleSwitch();
            popoverModeToggle.Checked += delegate(object s, RoutedEventArgs e)
            {
                settings.PopoverMode = true;
                SaveSettingsSafe();
            };
            popoverModeToggle.Unchecked += delegate(object s, RoutedEventArgs e)
            {
                settings.PopoverMode = false;
                SaveSettingsSafe();
            };
            g1Stack.Children.Add(CreateToggleRow("托盘左键弹出任务栏悬浮窗", "开启如 macOS 控制中心从托盘上方展开", popoverModeToggle));

            stack.Children.Add(g1);

            // Group 2: Interaction & Power
            AddGroupHeader(stack, "交互与自动化");
            Border g2 = CreateSettingsCard();
            StackPanel g2Stack = (StackPanel)g2.Child;

            osdToggle = new AppleToggleSwitch();
            osdToggle.Checked += delegate(object s, RoutedEventArgs e)
            {
                settings.OsdEnabled = true;
                SaveSettingsSafe();
            };
            osdToggle.Unchecked += delegate(object s, RoutedEventArgs e)
            {
                settings.OsdEnabled = false;
                SaveSettingsSafe();
            };
            g2Stack.Children.Add(CreateToggleRow("悬浮 OSD 提示", "模式切换或 Fn+Q 触发时显示底部玻璃浮窗", osdToggle));

            g2Stack.Children.Add(CreateSettingsDivider());

            hotkeysToggle = new AppleToggleSwitch();
            hotkeysToggle.Checked += delegate(object s, RoutedEventArgs e)
            {
                settings.HotkeysEnabled = true;
                SaveSettingsSafe();
                SyncHotkeysRegistration();
            };
            hotkeysToggle.Unchecked += delegate(object s, RoutedEventArgs e)
            {
                settings.HotkeysEnabled = false;
                SaveSettingsSafe();
                SyncHotkeysRegistration();
            };
            g2Stack.Children.Add(CreateToggleRow("全局快捷键 (Ctrl+Alt+1~4)", "在任意窗口下快速切换四档性能模式", hotkeysToggle));

            g2Stack.Children.Add(CreateSettingsDivider());

            autoPowerToggle = new AppleToggleSwitch();
            autoPowerToggle.Checked += delegate(object s, RoutedEventArgs e)
            {
                settings.AutoPowerRuleEnabled = true;
                SaveSettingsSafe();
                UpdateSettingsControlsFromState();
            };
            autoPowerToggle.Unchecked += delegate(object s, RoutedEventArgs e)
            {
                settings.AutoPowerRuleEnabled = false;
                SaveSettingsSafe();
                UpdateSettingsControlsFromState();
            };
            g2Stack.Children.Add(CreateToggleRow("插拔电源自动切换模式", "仅在电源接入/断开状态变化时触发", autoPowerToggle));

            powerTargetsPanel = new StackPanel();
            powerTargetsPanel.Orientation = Orientation.Vertical;
            powerTargetsPanel.Margin = new Thickness(0, 6, 0, 2);

            Grid batRow = CreateSettingsRow("使用电池时", null);
            StackPanel batPills = new StackPanel();
            batPills.Orientation = Orientation.Horizontal;
            batPills.HorizontalAlignment = HorizontalAlignment.Right;
            uint[] batTargets = new uint[] { 1u, 2u };
            for (int i = 0; i < batTargets.Length; i++)
            {
                uint tv = batTargets[i];
                Button b = CreateSegmentButton(ModeDescriptor.GetShortChineseName(tv));
                b.Click += delegate(object s, RoutedEventArgs e)
                {
                    settings.OnBatteryTarget = tv;
                    SaveSettingsSafe();
                    UpdateSettingsControlsFromState();
                };
                batteryTargetButtons[tv] = b;
                batPills.Children.Add(b);
            }
            Grid.SetColumn(batPills, 1);
            batRow.Children.Add(batPills);
            powerTargetsPanel.Children.Add(batRow);

            Grid acRow = CreateSettingsRow("接入交流电源时", null);
            acRow.Margin = new Thickness(0, 6, 0, 0);
            StackPanel acPills = new StackPanel();
            acPills.Orientation = Orientation.Horizontal;
            acPills.HorizontalAlignment = HorizontalAlignment.Right;
            uint[] acTargets = new uint[] { 2u, 3u, 224u };
            for (int i = 0; i < acTargets.Length; i++)
            {
                uint tv = acTargets[i];
                Button b = CreateSegmentButton(ModeDescriptor.GetShortChineseName(tv));
                b.Click += delegate(object s, RoutedEventArgs e)
                {
                    settings.OnAcTarget = tv;
                    SaveSettingsSafe();
                    UpdateSettingsControlsFromState();
                };
                acTargetButtons[tv] = b;
                acPills.Children.Add(b);
            }
            Grid.SetColumn(acPills, 1);
            acRow.Children.Add(acPills);
            powerTargetsPanel.Children.Add(acRow);

            g2Stack.Children.Add(powerTargetsPanel);
            stack.Children.Add(g2);

            // Group 3: No-UAC Launcher & Quit
            AddGroupHeader(stack, "启动器与程序");
            Border g3 = CreateSettingsCard();
            StackPanel g3Stack = (StackPanel)g3.Child;

            Grid launcherRow = new Grid();
            ColumnDefinition lc0 = new ColumnDefinition(); lc0.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition lc1 = new ColumnDefinition(); lc1.Width = GridLength.Auto;
            launcherRow.ColumnDefinitions.Add(lc0);
            launcherRow.ColumnDefinitions.Add(lc1);

            StackPanel launcherTextCol = new StackPanel();
            TextBlock launcherTitle = new TextBlock();
            launcherTitle.Text = "免 UAC 桌面启动器";
            launcherTitle.FontFamily = ThemeTypography.UiFont;
            launcherTitle.FontSize = 12.5;
            launcherTitle.FontWeight = FontWeights.Medium;
            settingsLabels.Add(launcherTitle);
            launcherTextCol.Children.Add(launcherTitle);

            launcherStatusText = new TextBlock();
            launcherStatusText.Text = "状态未知 · 仅在点击后按需创建计划任务（无开机自启）";
            launcherStatusText.FontFamily = ThemeTypography.UiFont;
            launcherStatusText.FontSize = 10.8;
            launcherStatusText.TextWrapping = TextWrapping.Wrap;
            launcherStatusText.Margin = new Thickness(0, 2, 10, 0);
            settingsCaptions.Add(launcherStatusText);
            launcherTextCol.Children.Add(launcherStatusText);
            Grid.SetColumn(launcherTextCol, 0);
            launcherRow.Children.Add(launcherTextCol);

            launcherActionBtn = new Button();
            launcherActionBtn.Cursor = Cursors.Hand;
            launcherActionBtn.VerticalAlignment = VerticalAlignment.Center;
            launcherActionBtn.Padding = new Thickness(0);
            launcherActionBtn.BorderThickness = new Thickness(0);
            launcherActionBtn.Background = Brushes.Transparent;
            ControlTemplate lTpl = new ControlTemplate(typeof(Button));
            lTpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            launcherActionBtn.Template = lTpl;

            Border lPill = new Border();
            lPill.CornerRadius = new CornerRadius(13);
            lPill.Padding = new Thickness(11, 5, 11, 5);
            lPill.BorderThickness = new Thickness(1);
            launcherActionText = new TextBlock();
            launcherActionText.Text = "创建桌面启动器";
            launcherActionText.FontFamily = ThemeTypography.UiFont;
            launcherActionText.FontSize = 11.5;
            launcherActionText.FontWeight = FontWeights.SemiBold;
            lPill.Child = launcherActionText;
            launcherActionBtn.Content = lPill;
            launcherActionBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                OnLauncherActionClicked();
            };
            Grid.SetColumn(launcherActionBtn, 1);
            launcherRow.Children.Add(launcherActionBtn);
            g3Stack.Children.Add(launcherRow);

            launcherMessageText = new TextBlock();
            launcherMessageText.FontFamily = ThemeTypography.UiFont;
            launcherMessageText.FontSize = 10.8;
            launcherMessageText.TextWrapping = TextWrapping.Wrap;
            launcherMessageText.Margin = new Thickness(0, 6, 0, 0);
            launcherMessageText.Visibility = Visibility.Collapsed;
            g3Stack.Children.Add(launcherMessageText);

            stack.Children.Add(g3);

            // Exit Application Button
            exitAppBtn = new Button();
            exitAppBtn.Cursor = Cursors.Hand;
            exitAppBtn.Margin = new Thickness(0, 12, 0, 0);
            exitAppBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            exitAppBtn.Padding = new Thickness(0);
            exitAppBtn.BorderThickness = new Thickness(0);
            exitAppBtn.Background = Brushes.Transparent;
            ControlTemplate eTpl = new ControlTemplate(typeof(Button));
            eTpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            exitAppBtn.Template = eTpl;

            Border exitPill = new Border();
            exitPill.CornerRadius = new CornerRadius(12);
            exitPill.BorderThickness = new Thickness(1);
            exitPill.Padding = new Thickness(14, 9, 14, 9);
            exitAppText = new TextBlock();
            exitAppText.Text = "完全退出程序";
            exitAppText.FontFamily = ThemeTypography.UiFont;
            exitAppText.FontSize = 12.5;
            exitAppText.FontWeight = FontWeights.SemiBold;
            exitAppText.HorizontalAlignment = HorizontalAlignment.Center;
            exitPill.Child = exitAppText;
            exitAppBtn.Content = exitPill;
            exitAppBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                ExitApplicationCompletely();
            };
            stack.Children.Add(exitAppBtn);

            return stack;
        }

        private Button CreateHeaderIconButton(string tooltip, RoutedEventHandler onClick)
        {
            Button btn = new Button();
            btn.Width = 28;
            btn.Height = 28;
            btn.Margin = new Thickness(6, 0, 0, 0);
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = tooltip;
            btn.Padding = new Thickness(0);
            btn.BorderThickness = new Thickness(0);
            btn.Background = Brushes.Transparent;
            AutomationProperties.SetName(btn, tooltip);
            WindowChrome.SetIsHitTestVisibleInChrome(btn, true);

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory p = new FrameworkElementFactory(typeof(ContentPresenter));
            tpl.VisualTree = p;
            btn.Template = tpl;

            Border circle = new Border();
            circle.Width = 28;
            circle.Height = 28;
            circle.CornerRadius = new CornerRadius(14);
            circle.BorderThickness = new Thickness(1);
            ContentPresenter iconHost = new ContentPresenter();
            iconHost.HorizontalAlignment = HorizontalAlignment.Center;
            iconHost.VerticalAlignment = VerticalAlignment.Center;
            circle.Child = iconHost;
            btn.Content = circle;

            btn.MouseEnter += delegate(object s, MouseEventArgs e)
            {
                ThemePalette pal = themeEngine.Palette;
                if (btn == closeBtn)
                {
                    circle.Background = pal.TintedBrush(pal.ErrorColor, 46);
                    circle.BorderBrush = pal.TintedBrush(pal.ErrorColor, 110);
                    iconHost.Content = VectorIcons.CreateCloseCross(pal.ErrorBrush, 13);
                }
                else
                {
                    circle.Background = pal.ControlHoverBrush;
                }
            };
            btn.MouseLeave += delegate(object s, MouseEventArgs e)
            {
                ApplyHeaderButtonsTheme();
            };
            btn.Click += onClick;
            return btn;
        }

        private Button CreatePillButton(out ContentPresenter iconHost, out TextBlock label, string text, double iconSize)
        {
            Button btn = new Button();
            btn.Height = 36;
            btn.Cursor = Cursors.Hand;
            btn.Padding = new Thickness(0);
            btn.BorderThickness = new Thickness(0);
            btn.Background = Brushes.Transparent;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            btn.Template = tpl;

            Border pill = new Border();
            pill.CornerRadius = new CornerRadius(18);
            pill.BorderThickness = new Thickness(1);
            pill.Padding = new Thickness(14, 0, 15, 0);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            iconHost = new ContentPresenter();
            iconHost.Width = iconSize;
            iconHost.Height = iconSize;
            iconHost.VerticalAlignment = VerticalAlignment.Center;
            iconHost.Margin = new Thickness(0, 0, 7, 0);
            row.Children.Add(iconHost);

            label = new TextBlock();
            label.Text = text;
            label.FontFamily = ThemeTypography.UiFont;
            label.FontSize = 12.2;
            label.FontWeight = FontWeights.Medium;
            label.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(label);

            pill.Child = row;
            btn.Content = pill;
            btn.MouseEnter += delegate(object s, MouseEventArgs e) { UpdateBottomButtonsTheme(true, false); };
            btn.MouseLeave += delegate(object s, MouseEventArgs e) { UpdateBottomButtonsTheme(false, false); };
            return btn;
        }

        private Button CreateCircularActionButton(out ContentPresenter iconHost, string tooltip)
        {
            Button btn = new Button();
            btn.Width = 36;
            btn.Height = 36;
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = tooltip;
            btn.Padding = new Thickness(0);
            btn.BorderThickness = new Thickness(0);
            btn.Background = Brushes.Transparent;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            btn.Template = tpl;

            Border circle = new Border();
            circle.Width = 36;
            circle.Height = 36;
            circle.CornerRadius = new CornerRadius(18);
            circle.BorderThickness = new Thickness(1);

            iconHost = new ContentPresenter();
            iconHost.HorizontalAlignment = HorizontalAlignment.Center;
            iconHost.VerticalAlignment = VerticalAlignment.Center;
            circle.Child = iconHost;
            btn.Content = circle;

            btn.MouseEnter += delegate(object s, MouseEventArgs e) { UpdateBottomButtonsTheme(false, true); };
            btn.MouseLeave += delegate(object s, MouseEventArgs e) { UpdateBottomButtonsTheme(false, false); };
            return btn;
        }

        private void AddGroupHeader(StackPanel parent, string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = ThemeTypography.UiFont;
            tb.FontSize = 11.2;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Margin = new Thickness(4, 10, 0, 5);
            settingsGroupHeaders.Add(tb);
            parent.Children.Add(tb);
        }

        private Border CreateSettingsCard()
        {
            Border card = new Border();
            card.CornerRadius = new CornerRadius(14);
            card.BorderThickness = new Thickness(1);
            card.Padding = new Thickness(13, 10, 13, 10);
            StackPanel stack = new StackPanel();
            stack.Orientation = Orientation.Vertical;
            card.Child = stack;
            settingsGroupCards.Add(card);
            return card;
        }

        private Border CreateSettingsDivider()
        {
            Border d = new Border();
            d.Height = 1;
            d.Margin = new Thickness(0, 9, 0, 9);
            settingsDividers.Add(d);
            return d;
        }

        private Grid CreateSettingsRow(string labelText, string captionText)
        {
            Grid row = new Grid();
            ColumnDefinition c0 = new ColumnDefinition(); c0.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition c1 = new ColumnDefinition(); c1.Width = GridLength.Auto;
            row.ColumnDefinitions.Add(c0);
            row.ColumnDefinitions.Add(c1);

            StackPanel textCol = new StackPanel();
            textCol.VerticalAlignment = VerticalAlignment.Center;
            TextBlock title = new TextBlock();
            title.Text = labelText;
            title.FontFamily = ThemeTypography.UiFont;
            title.FontSize = 12.5;
            title.FontWeight = FontWeights.Medium;
            settingsLabels.Add(title);
            textCol.Children.Add(title);

            if (!string.IsNullOrEmpty(captionText))
            {
                TextBlock cap = new TextBlock();
                cap.Text = captionText;
                cap.FontFamily = ThemeTypography.UiFont;
                cap.FontSize = 10.6;
                cap.Margin = new Thickness(0, 1, 10, 0);
                cap.TextWrapping = TextWrapping.Wrap;
                settingsCaptions.Add(cap);
                textCol.Children.Add(cap);
            }

            Grid.SetColumn(textCol, 0);
            row.Children.Add(textCol);
            return row;
        }

        private Grid CreateToggleRow(string labelText, string captionText, AppleToggleSwitch toggle)
        {
            Grid row = CreateSettingsRow(labelText, captionText);
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);
            return row;
        }

        private static Button CreateSegmentButton(string text)
        {
            Button btn = new Button();
            btn.Cursor = Cursors.Hand;
            btn.Padding = new Thickness(0);
            btn.BorderThickness = new Thickness(0);
            btn.Background = Brushes.Transparent;
            btn.Margin = new Thickness(2, 0, 0, 0);

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            btn.Template = tpl;

            Border b = new Border();
            b.CornerRadius = new CornerRadius(7);
            b.Padding = new Thickness(9, 4, 9, 4);
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = ThemeTypography.UiFont;
            tb.FontSize = 11.2;
            tb.FontWeight = FontWeights.Medium;
            b.Child = tb;
            btn.Content = b;
            return btn;
        }

        // --- WINDOW LIFECYCLE & BACKDROP ---
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            hwndSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (hwndSource != null)
            {
                hwndSource.AddHook(WndProc);
            }
            ApplyBackdrop();
        }

        private void ApplyBackdrop()
        {
            ThemePalette pal = themeEngine.Palette;
            bool transparentBackdrop = ThemeEngine.ApplyWindowBackdrop(this, pal, previewMode);
            if (rootBorder != null)
            {
                rootBorder.Background = transparentBackdrop ? pal.WindowTintBrush : pal.OpaqueFallbackBrush;
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            AppLogger.Trace("window loaded");

            trayController = new TrayController(
                OnTrayLeftClick,
                delegate() { ShowWindowCentered(); },
                delegate() { ShowWindowAndOpenSettings(); },
                delegate(uint mode) { BeginApplyMode(mode, false, settings.OsdEnabled); },
                delegate() { BeginRestoreOriginal(); },
                delegate() { ExitApplicationCompletely(); });

            hardwareMonitor = new HardwareEventMonitor();
            hardwareMonitor.HardwareChanged += OnHardwareEventChanged;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try { hardwareMonitor.Start(); } catch { }
            });

            SyncHotkeysRegistration();
            UpdateSettingsControlsFromState();
            BeginRefreshState();
            UpdateTelemetryTimerState();
        }

        private void OnWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            UpdateTelemetryTimerState();
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            UpdateTelemetryTimerState();
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (previewMode || forceExit) return;
#if GUI_SMOKE
            if (smokeActive) return;
#endif
            if (settings.PopoverMode && settings.MinimizeToTray && IsVisible)
            {
                Hide();
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (previewMode || forceExit) return;
#if GUI_SMOKE
            if (smokeActive) return;
#endif
            if (settings.MinimizeToTray)
            {
                e.Cancel = true;
                Hide();
            }
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            AppLogger.Trace("window closed");
            telemetryTimer.Stop();
            try { SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged; } catch { }
            UnregisterAllHotkeys();
            if (hwndSource != null)
            {
                hwndSource.RemoveHook(WndProc);
            }
            if (hardwareMonitor != null)
            {
                hardwareMonitor.Dispose();
                hardwareMonitor = null;
            }
            if (trayController != null)
            {
                trayController.Dispose();
                trayController = null;
            }
            if (osdWindow != null)
            {
                try { osdWindow.Close(); } catch { }
            }
            themeEngine.ThemeChanged -= OnThemeChanged;
            themeEngine.Dispose();
        }

        public void ShowFromWakeup()
        {
            ShowWindowCentered();
        }

        private void OnTrayLeftClick()
        {
            if (settings.PopoverMode)
            {
                if (IsVisible && WindowState != WindowState.Minimized)
                {
                    Hide();
                }
                else
                {
                    ShowAsPopover();
                }
            }
            else
            {
                ShowWindowCentered();
            }
        }

        private void ShowAsPopover()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            UpdateLayout();
            TrayController.PositionWindowAsPopover(this);
            Activate();
            NativeInterop.SetForegroundWindow(new WindowInteropHelper(this).Handle);
            BeginRefreshTelemetryOnce();
        }

        private void ShowWindowCentered()
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            NativeInterop.WorkAreaInfo wa = NativeInterop.GetWorkAreaFromCursor();
            double scale = wa.Scale > 0 ? wa.Scale : 1.0;
            double w = ActualWidth > 0 ? ActualWidth : Width;
            double h = ActualHeight > 0 ? ActualHeight : 540;
            Left = (wa.WorkArea.Left / scale) + Math.Max(0, ((wa.WorkArea.Width / scale) - w) / 2.0);
            Top = (wa.WorkArea.Top / scale) + Math.Max(0, ((wa.WorkArea.Height / scale) - h) / 2.0);
            Activate();
            NativeInterop.SetForegroundWindow(new WindowInteropHelper(this).Handle);
            BeginRefreshTelemetryOnce();
        }

        private void ShowWindowAndOpenSettings()
        {
            ShowWindowCentered();
            ToggleSettingsView(true);
        }

        private void CloseOrMinimizeToTray()
        {
            if (settings.MinimizeToTray && !previewMode)
            {
                Hide();
            }
            else
            {
                ExitApplicationCompletely();
            }
        }

        private void ExitApplicationCompletely()
        {
            forceExit = true;
            Close();
            if (Application.Current != null)
            {
                Application.Current.Shutdown(0);
            }
        }

        // --- HOTKEYS & WNDPROC ---
        private void SyncHotkeysRegistration()
        {
            if (previewMode) return;
#if GUI_SMOKE
            if (smokeActive) return;
#endif
            if (settings.HotkeysEnabled)
            {
                RegisterAllHotkeys();
            }
            else
            {
                UnregisterAllHotkeys();
            }
        }

        private void RegisterAllHotkeys()
        {
            if (hotkeysRegistered) return;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            uint mods = NativeInterop.MOD_CONTROL | NativeInterop.MOD_ALT | NativeInterop.MOD_NOREPEAT;
            for (int i = 0; i < hotkeyModes.Length; i++)
            {
                uint vk = (uint)('1' + i);
                NativeInterop.RegisterHotKey(hwnd, HotkeyBaseId + i, mods, vk);
            }
            hotkeysRegistered = true;
        }

        private void UnregisterAllHotkeys()
        {
            if (!hotkeysRegistered) return;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                for (int i = 0; i < hotkeyModes.Length; i++)
                {
                    NativeInterop.UnregisterHotKey(hwnd, HotkeyBaseId + i);
                }
            }
            hotkeysRegistered = false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeInterop.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                int idx = id - HotkeyBaseId;
                if (idx >= 0 && idx < hotkeyModes.Length)
                {
                    uint target = hotkeyModes[idx];
                    BeginApplyMode(target, false, settings.OsdEnabled);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        // --- HARDWARE EVENTS & POWER AUTOMATION ---
        private void OnHardwareEventChanged(object sender, HardwareEventArgs e)
        {
            if (previewMode) return;
            bool isLightingEvent = e != null && string.Equals(e.Source, "LENOVO_LIGHTING_EVENT", StringComparison.OrdinalIgnoreCase);
            if (isLightingEvent)
            {
                RefreshQuickTogglesFromHardwareEvent();
                return;
            }
            if (isBusy) return;
            Dispatcher.BeginInvoke((Action)delegate()
            {
                if (isBusy) return;
                bool isPowerEvent = e != null && string.Equals(e.Source, "LENOVO_AC_PD_EVENT", StringComparison.OrdinalIgnoreCase);
                RefreshFromHardwareEvent(isPowerEvent);
            });
        }

        private void RefreshQuickTogglesFromHardwareEvent()
        {
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    List<QuickToggleInfo> toggles = LegionHardware.ProbeQuickToggles();
                    Dispatcher.BeginInvoke((Action)delegate()
                    {
                        if (toggles != null)
                        {
                            currentToggles = toggles;
                            RebuildQuickTogglesUi();
                        }
                    });
                }
                catch { }
            });
        }

        private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (previewMode || e.Mode != PowerModes.StatusChange) return;
            Dispatcher.BeginInvoke((Action)delegate()
            {
                if (!isBusy)
                {
                    RefreshFromHardwareEvent(true);
                }
            });
        }

        private void RefreshFromHardwareEvent(bool checkPowerAutomation)
        {
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    ModeState s = wmiClient.ReadState();
                    TelemetrySnapshot tel = LegionHardware.ReadTelemetry();
                    SnapshotInfo snap;
                    string snapErr;
                    wmiClient.TryReadSnapshot(out snap, out snapErr);

                    Dispatcher.BeginInvoke((Action)delegate()
                    {
                        uint? prevMode = lastObservedEffectiveMode;
                        ApplyReadState(s, snap, tel, null);

                        if (settings.OsdEnabled && prevMode.HasValue && prevMode.Value != s.Effective && !isBusy)
                        {
                            osdWindow.ShowMode(s.Effective, "硬件快捷键切换", s.Charge == 2 ? "电池供电" : null, themeEngine.Palette);
                        }

                        if (checkPowerAutomation && settings.AutoPowerRuleEnabled && tel != null && tel.AcOnline.HasValue)
                        {
                            bool nowAc = tel.AcOnline.Value;
                            if (!lastKnownAcOnline.HasValue || lastKnownAcOnline.Value != nowAc)
                            {
                                lastKnownAcOnline = nowAc;
                                uint target = nowAc ? settings.OnAcTarget : settings.OnBatteryTarget;
                                if (s.Effective != target && !isBusy)
                                {
                                    BeginApplyMode(target, false, settings.OsdEnabled);
                                }
                            }
                        }
                        else if (tel != null && tel.AcOnline.HasValue)
                        {
                            lastKnownAcOnline = tel.AcOnline.Value;
                        }
                    });
                }
                catch { }
            });
        }

        // --- ON-DEMAND TELEMETRY TIMER ---
        private void UpdateTelemetryTimerState()
        {
            if (previewMode)
            {
                telemetryTimer.Stop();
                return;
            }
            bool shouldRun = IsVisible && WindowState != WindowState.Minimized;
            if (shouldRun && !telemetryTimer.IsEnabled)
            {
                telemetryTimer.Start();
            }
            else if (!shouldRun && telemetryTimer.IsEnabled)
            {
                telemetryTimer.Stop();
            }
        }

        private void OnTelemetryTimerTick(object sender, EventArgs e)
        {
            if (!IsVisible || WindowState == WindowState.Minimized || isBusy || previewMode)
            {
                UpdateTelemetryTimerState();
                return;
            }
            BeginRefreshTelemetryOnce();
        }

        private void BeginRefreshTelemetryOnce()
        {
            if (previewMode) return;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                TelemetrySnapshot tel = LegionHardware.ReadTelemetry();
                Dispatcher.BeginInvoke((Action)delegate()
                {
                    currentTelemetry = tel;
                    if (tel != null && tel.AcOnline.HasValue && !lastKnownAcOnline.HasValue)
                    {
                        lastKnownAcOnline = tel.AcOnline.Value;
                    }
                    UpdateTelemetryPill();
                });
            });
        }

        // --- WMI OPERATIONS ---
        private void BeginRefreshState()
        {
            if (isBusy || previewMode) return;
            SetBusyState(true, null, "正在读取固件状态…");

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                ModeState? readState = null;
                Exception readEx = null;
                SnapshotInfo snap = null;
                TelemetrySnapshot tel = null;
                List<QuickToggleInfo> toggles = new List<QuickToggleInfo>();
                List<SystemBadgeInfo> badges = new List<SystemBadgeInfo>();

                try
                {
                    readState = wmiClient.ReadState();
                }
                catch (Exception ex)
                {
                    readEx = ex;
                }

                try
                {
                    string err;
                    wmiClient.TryReadSnapshot(out snap, out err);
                }
                catch { }

                try { tel = LegionHardware.ReadTelemetry(); } catch { }
                try { toggles = LegionHardware.ProbeQuickToggles(); } catch { }
                try { badges = LegionHardware.ProbeSystemBadges(); } catch { }

                Dispatcher.BeginInvoke((Action)delegate()
                {
                    currentToggles = toggles;
                    currentBadges = badges;
                    RebuildQuickTogglesUi();

                    if (readEx != null || !readState.HasValue)
                    {
                        ApplyErrorReadState(readEx, snap, tel);
                    }
                    else
                    {
                        ApplyReadState(readState.Value, snap, tel, null);
                    }

                    SetBusyState(false, null, null);
                    OnAsyncOperationCompleted();
                });
            });
        }

        private void BeginApplyMode(uint target, bool restoring, bool showOsd)
        {
            if (isBusy || previewMode) return;
            string targetName = ModeDescriptor.GetChineseName(target);
            SetBusyState(true, target, restoring ? ("正在恢复 " + targetName + "…") : ("正在切换到 " + targetName + "…"));

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                ApplyResult res = restoring
                    ? wmiClient.RestoreFromSnapshot()
                    : wmiClient.ApplyMode(target, false);

                SnapshotInfo snap = null;
                TelemetrySnapshot tel = null;
                try
                {
                    string err;
                    wmiClient.TryReadSnapshot(out snap, out err);
                }
                catch { }
                try { tel = LegionHardware.ReadTelemetry(); } catch { }

                Dispatcher.BeginInvoke((Action)delegate()
                {
                    ApplyModeResultToUi(res, snap, tel, showOsd);
                    SetBusyState(false, null, null);
                    OnAsyncOperationCompleted();
                });
            });
        }

        private void BeginRestoreOriginal()
        {
            if (isBusy || previewMode) return;
            SnapshotInfo snap = null;
            string err;
            wmiClient.TryReadSnapshot(out snap, out err);
            if (snap == null || !snap.Exists)
            {
                SetStatus(StatusIconKind.Warning, "尚无原始模式快照，首次实际切换前会自动备份。", null, null, themeEngine.Palette.WarningColor, true);
                return;
            }
            BeginApplyMode(snap.SmartFan, true, settings.OsdEnabled);
        }

        private void ApplyReadState(ModeState s, SnapshotInfo snap, TelemetrySnapshot tel, string customHead)
        {
            currentState = s;
            currentSnapshot = snap;
            currentTelemetry = tel;
            lastObservedEffectiveMode = s.Effective;
            isErrorState = false;

            if (tel != null && tel.AcOnline.HasValue)
            {
                lastKnownAcOnline = tel.AcOnline.Value;
            }

            if (s.IsAligned)
            {
                string head = customHead ?? ("运行正常 · " + ModeDescriptor.GetChineseName(s.Effective) + "生效中");
                SetStatus(StatusIconKind.Success, head, s.RawSummary, null, themeEngine.Palette.AccentForMode(s.Effective), false);
            }
            else
            {
                SetStatus(StatusIconKind.Warning, "读取正常 · 两通道读数不同，请注意", s.RawSummary, "ThermalMode 与 SmartFanMode 不一致，请刷新或恢复原始模式。", themeEngine.Palette.WarningColor, true);
            }

            UpdateModeSelectionVisuals();
            UpdateTelemetryPill();
            UpdatePowerBadge();
            UpdateRestoreControls();
            UpdateTrayFromCurrentState();
        }

        private void ApplyErrorReadState(Exception ex, SnapshotInfo snap, TelemetrySnapshot tel)
        {
            currentState = null;
            currentSnapshot = snap;
            currentTelemetry = tel;
            isErrorState = true;

            string rawErr = ex != null ? LegionWmiClient.UnwrapError(ex) : "无法访问 LENOVO_GAMEZONE_DATA。";
            if (!LegionWmiClient.IsElevated() && rawErr.IndexOf("拒绝", StringComparison.Ordinal) < 0 && rawErr.IndexOf("Access", StringComparison.OrdinalIgnoreCase) < 0)
            {
                rawErr = rawErr + "（当前非管理员权限）";
            }

            SetStatus(StatusIconKind.Error, "读取失败 · 请确认 Legion 固件 WMI 可用", rawErr, "需要以管理员权限运行并确保联想 ACPI WMI 服务正常。", themeEngine.Palette.ErrorColor, true);
            UpdateModeSelectionVisuals();
            UpdateTelemetryPill();
            UpdatePowerBadge();
            UpdateRestoreControls();
            UpdateTrayFromCurrentState();
        }

        private void ApplyModeResultToUi(ApplyResult res, SnapshotInfo snap, TelemetrySnapshot tel, bool showOsd)
        {
            currentSnapshot = snap;
            currentTelemetry = tel;

            ModeState? effectiveState = res.After.HasValue ? res.After : res.Before;
            if (effectiveState.HasValue)
            {
                currentState = effectiveState;
                lastObservedEffectiveMode = effectiveState.Value.Effective;
            }

            string rawLine = effectiveState.HasValue
                ? effectiveState.Value.RawSummary
                : (string.IsNullOrEmpty(res.RawError) ? "LENOVO_GAMEZONE_DATA" : res.RawError);

            switch (res.Outcome)
            {
                case ApplyOutcome.Success:
                case ApplyOutcome.AlreadyAtTarget:
                    isErrorState = false;
                    SetStatus(StatusIconKind.Success, res.Message, rawLine, res.WriteDiagnostic, themeEngine.Palette.AccentForMode(res.Target), false);
                    if (showOsd && !previewMode)
                    {
                        string caption = res.Restoring ? "已恢复原始模式" : "性能模式已切换";
                        osdWindow.ShowMode(res.Target, caption, null, themeEngine.Palette);
                    }
                    break;

                case ApplyOutcome.PowerGated:
                    isErrorState = false;
                    SetStatus(StatusIconKind.Warning, res.Message, rawLine, res.RawError, themeEngine.Palette.WarningColor, true);
                    break;

                case ApplyOutcome.ReadbackMismatch:
                    isErrorState = true;
                    SetStatus(StatusIconKind.Error, res.Message, rawLine, res.RawError, themeEngine.Palette.ErrorColor, true);
                    break;

                case ApplyOutcome.SnapshotMissing:
                    isErrorState = false;
                    SetStatus(StatusIconKind.Warning, res.Message, rawLine, res.RawError, themeEngine.Palette.WarningColor, true);
                    break;

                case ApplyOutcome.UnsupportedSnapshotMode:
                    isErrorState = true;
                    SetStatus(StatusIconKind.Error, res.Message, rawLine, res.RawError, themeEngine.Palette.ErrorColor, true);
                    break;

                default:
                    isErrorState = true;
                    SetStatus(StatusIconKind.Error, res.Message, rawLine, res.RawError, themeEngine.Palette.ErrorColor, true);
                    break;
            }

            UpdateModeSelectionVisuals();
            UpdateTelemetryPill();
            UpdatePowerBadge();
            UpdateRestoreControls();
            UpdateTrayFromCurrentState();
        }

        private void SetBusyState(bool busy, uint? targetMode, string busyText)
        {
            isBusy = busy;

            if (busy && !string.IsNullOrEmpty(busyText))
            {
                SetStatus(StatusIconKind.Busy, busyText, null, null, themeEngine.Palette.InfoColor, false);
            }

            for (int i = 0; i < modeTiles.Count; i++)
            {
                ModeTileControl t = modeTiles[i];
                t.IsTargetBusy = busy && targetMode.HasValue && t.Descriptor.Value == targetMode.Value;
                t.ApplyVisuals(themeEngine.Palette, busy);
            }

            refreshBtn.IsEnabled = !busy;
            refreshBtn.Opacity = busy ? 0.45 : 1.0;
            UpdateRestoreControls();
            Cursor = busy ? Cursors.Wait : Cursors.Arrow;
        }

        private void SetStatus(StatusIconKind kind, string head, string raw, string diag, Color? accentOverride, bool autoExpand)
        {
            currentStatusKind = kind;
            currentStatusHead = head;
            if (raw != null) currentStatusRaw = raw;
            currentStatusDiag = diag ?? string.Empty;
            currentStatusAccentOverride = accentOverride;

            if (!userToggledDetails)
            {
                isDetailsExpanded = autoExpand;
            }
            else if (autoExpand)
            {
                isDetailsExpanded = true;
            }

            UpdateStatusCardVisuals();
        }

        // --- QUICK TOGGLES ---
        private void RebuildQuickTogglesUi()
        {
            togglesGrid.Children.Clear();
            toggleItems.Clear();
            badgesPanel.Children.Clear();

            if (currentToggles.Count == 0 && currentBadges.Count == 0)
            {
                togglesSection.Visibility = Visibility.Collapsed;
                return;
            }

            togglesSection.Visibility = Visibility.Visible;
            if (currentToggles.Count > 0)
            {
                togglesGrid.Visibility = Visibility.Visible;
                togglesGrid.Columns = currentToggles.Count <= 2 ? currentToggles.Count : 3;

                for (int i = 0; i < currentToggles.Count; i++)
                {
                    QuickToggleInfo info = currentToggles[i];
                    QuickToggleButtonItem item = new QuickToggleButtonItem(info);
                    item.Button.MouseEnter += delegate(object s, MouseEventArgs e)
                    {
                        item.IsHovered = true;
                        item.ApplyVisuals(themeEngine.Palette);
                    };
                    item.Button.MouseLeave += delegate(object s, MouseEventArgs e)
                    {
                        item.IsHovered = false;
                        item.ApplyVisuals(themeEngine.Palette);
                    };
                    item.Button.Click += delegate(object s, RoutedEventArgs e)
                    {
                        OnQuickToggleClicked(item);
                    };
                    item.ApplyVisuals(themeEngine.Palette);
                    toggleItems.Add(item);
                    togglesGrid.Children.Add(item.Button);
                }
            }
            else
            {
                togglesGrid.Visibility = Visibility.Collapsed;
            }

            if (currentBadges.Count > 0)
            {
                badgesPanel.Visibility = Visibility.Visible;
                ThemePalette pal = themeEngine.Palette;
                for (int i = 0; i < currentBadges.Count; i++)
                {
                    SystemBadgeInfo badge = currentBadges[i];
                    Border b = new Border();
                    b.CornerRadius = new CornerRadius(9);
                    b.BorderThickness = new Thickness(1);
                    b.Padding = new Thickness(8, 3, 8, 3);
                    b.Margin = new Thickness(0, 0, 6, 0);
                    b.Background = pal.SurfaceBrush;
                    b.BorderBrush = pal.BorderHairlineBrush;

                    TextBlock tb = new TextBlock();
                    tb.Text = badge.ValueText;
                    tb.FontFamily = ThemeTypography.UiFont;
                    tb.FontSize = 10.6;
                    tb.FontWeight = FontWeights.Medium;
                    tb.Foreground = badge.IsActive ? pal.InfoBrush : pal.TextSecondaryBrush;
                    b.Child = tb;
                    badgesPanel.Children.Add(b);
                }
            }
            else
            {
                badgesPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void OnQuickToggleClicked(QuickToggleButtonItem item)
        {
            if (previewMode || item.IsPending) return;
            QuickToggleInfo info = item.Info;
            int nextVal;
            if (info.MaxLevel > 1)
            {
                nextVal = (info.Level + 1) % (info.MaxLevel + 1);
            }
            else
            {
                nextVal = info.IsOn ? 0 : 1;
            }

            item.IsPending = true;
            item.ApplyVisuals(themeEngine.Palette);

            string key = info.Key;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                ToggleResult res = LegionHardware.SetQuickToggle(key, nextVal);
                List<QuickToggleInfo> refreshed = null;
                try { refreshed = LegionHardware.ProbeQuickToggles(); } catch { }

                Dispatcher.BeginInvoke((Action)delegate()
                {
                    item.IsPending = false;
                    if (refreshed != null && refreshed.Count > 0)
                    {
                        currentToggles = refreshed;
                        RebuildQuickTogglesUi();
                    }
                    else
                    {
                        item.ApplyVisuals(themeEngine.Palette);
                    }

                    if (res.Success)
                    {
                        SetStatus(
                            StatusIconKind.Success,
                            res.Message,
                            currentState.HasValue ? currentState.Value.RawSummary : null,
                            null,
                            themeEngine.Palette.SuccessColor,
                            false);
                    }
                    else
                    {
                        SetStatus(StatusIconKind.Warning, res.Message, res.RawError, null, themeEngine.Palette.WarningColor, true);
                    }
                });
            });
        }

        // --- UI UPDATES & THEME APPLICATION ---
        private void OnThemeChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke((Action)delegate()
            {
                ApplyThemeToAll();
            });
        }

        private void CycleThemePreference()
        {
            ThemePreference next;
            if (settings.ThemeMode == ThemePreference.Auto) next = ThemePreference.Dark;
            else if (settings.ThemeMode == ThemePreference.Dark) next = ThemePreference.Light;
            else next = ThemePreference.Auto;

            settings.ThemeMode = next;
            SaveSettingsSafe();
            themeEngine.SetPreference(next);
            UpdateSettingsControlsFromState();
        }

        private void ApplyThemeToAll()
        {
            ThemePalette pal = themeEngine.Palette;

            ApplyBackdrop();

            headerEmblemHost.Child = VectorIcons.CreateAppEmblem(pal.TextPrimaryBrush, pal.InfoBrush, 21);
            headerTitle.Foreground = pal.TextPrimaryBrush;

            ApplyHeaderButtonsTheme();
            UpdateModeSelectionVisuals();
            UpdateTelemetryPill();
            UpdatePowerBadge();
            UpdateStatusCardVisuals();
            UpdateBottomButtonsTheme(false, false);
            RebuildQuickTogglesUi();
            ApplySettingsTheme(pal);
            UpdateSettingsControlsFromState();

            restoreHintText.Foreground = pal.TextTertiaryBrush;
        }

        private void ApplyHeaderButtonsTheme()
        {
            ThemePalette pal = themeEngine.Palette;
            UpdateHeaderBtnVisual(themeBtn, pal, VectorIcons.CreateThemeIcon(settings.ThemeMode, pal.TextSecondaryBrush, 13.5), false);
            UpdateHeaderBtnVisual(settingsBtn, pal, VectorIcons.CreateSettingsGear(isSettingsOpen ? pal.InfoBrush : pal.TextSecondaryBrush, 13.5), isSettingsOpen);
            UpdateHeaderBtnVisual(minimizeBtn, pal, VectorIcons.CreateMinimizeDash(pal.TextSecondaryBrush, 13.5), false);
            UpdateHeaderBtnVisual(closeBtn, pal, VectorIcons.CreateCloseCross(pal.TextSecondaryBrush, 13.0), false);
        }

        private static void UpdateHeaderBtnVisual(Button btn, ThemePalette pal, UIElement icon, bool highlighted)
        {
            Border circle = btn.Content as Border;
            if (circle == null) return;
            circle.Background = highlighted ? pal.TintedBrush(pal.InfoColor, 34) : pal.ControlSurfaceBrush;
            circle.BorderBrush = highlighted ? pal.TintedBrush(pal.InfoColor, 110) : pal.BorderSubtleBrush;
            ContentPresenter cp = circle.Child as ContentPresenter;
            if (cp != null) cp.Content = icon;
        }

        private void UpdateModeSelectionVisuals()
        {
            ThemePalette pal = themeEngine.Palette;
            uint? effective = currentState.HasValue ? (uint?)currentState.Value.Effective : null;

            for (int i = 0; i < modeTiles.Count; i++)
            {
                ModeTileControl t = modeTiles[i];
                t.IsSelected = effective.HasValue && t.Descriptor.Value == effective.Value;
                t.ApplyVisuals(pal, isBusy);
            }

            if (isErrorState)
            {
                activeModePill.Background = pal.TintedBrush(pal.ErrorColor, 30);
                activeModePill.BorderBrush = pal.TintedBrush(pal.ErrorColor, 95);
                activeModeDot.Fill = pal.ErrorBrush;
                activeModePillText.Text = "不可用";
                activeModePillText.Foreground = pal.ErrorBrush;
            }
            else if (effective.HasValue)
            {
                Color accent = pal.AccentForMode(effective.Value);
                SolidColorBrush accentBrush = ThemePalette.FrozenBrush(accent);
                activeModePill.Background = pal.TintedBrush(accent, 28);
                activeModePill.BorderBrush = pal.TintedBrush(accent, 90);
                activeModeDot.Fill = accentBrush;
                activeModePillText.Text = ModeDescriptor.GetChineseName(effective.Value);
                activeModePillText.Foreground = accentBrush;
            }
            else
            {
                activeModePill.Background = pal.SurfaceBrush;
                activeModePill.BorderBrush = pal.BorderHairlineBrush;
                activeModeDot.Fill = pal.InfoBrush;
                activeModePillText.Text = "读取中…";
                activeModePillText.Foreground = pal.TextSecondaryBrush;
            }
        }

        private void UpdateTelemetryPill()
        {
            ThemePalette pal = themeEngine.Palette;
            telemetryPill.Background = pal.SurfaceElevatedBrush;
            telemetryPill.BorderBrush = pal.BorderHairlineBrush;

            if (currentTelemetry == null)
            {
                telemetryPill.Visibility = Visibility.Collapsed;
                return;
            }

            List<string> leftParts = new List<string>();
            if (currentTelemetry.CpuTempC.HasValue)
            {
                leftParts.Add(string.Format(CultureInfo.InvariantCulture, "CPU {0}°C", currentTelemetry.CpuTempC.Value));
            }
            if (currentTelemetry.GpuTempC.HasValue)
            {
                leftParts.Add(string.Format(CultureInfo.InvariantCulture, "GPU {0}°C", currentTelemetry.GpuTempC.Value));
            }
            if (currentTelemetry.CpuFanRpm.HasValue && currentTelemetry.GpuFanRpm.HasValue)
            {
                int avgRpm = (currentTelemetry.CpuFanRpm.Value + currentTelemetry.GpuFanRpm.Value) / 2;
                leftParts.Add(string.Format(CultureInfo.InvariantCulture, "FAN {0} RPM", avgRpm));
            }
            else if (currentTelemetry.CpuFanRpm.HasValue)
            {
                leftParts.Add(string.Format(CultureInfo.InvariantCulture, "FAN {0} RPM", currentTelemetry.CpuFanRpm.Value));
            }
            else if (currentTelemetry.GpuFanRpm.HasValue)
            {
                leftParts.Add(string.Format(CultureInfo.InvariantCulture, "FAN {0} RPM", currentTelemetry.GpuFanRpm.Value));
            }

            List<string> rightParts = new List<string>();
            if (currentTelemetry.AcOnline.HasValue)
            {
                rightParts.Add(currentTelemetry.AcOnline.Value ? "⚡ AC" : "电池");
            }
            if (currentTelemetry.BatteryPercent.HasValue)
            {
                rightParts.Add(string.Format(CultureInfo.InvariantCulture, "{0}%", currentTelemetry.BatteryPercent.Value));
            }

            if (leftParts.Count == 0 && rightParts.Count == 0)
            {
                telemetryPill.Visibility = Visibility.Collapsed;
                return;
            }

            telemetryPill.Visibility = Visibility.Visible;
            telemetryLeftText.Text = leftParts.Count > 0 ? string.Join("  ·  ", leftParts.ToArray()) : "传感器仅显示可用通道";
            telemetryLeftText.Foreground = leftParts.Count > 0 ? pal.TextSecondaryBrush : pal.TextTertiaryBrush;
            telemetryRightText.Text = string.Join(" ", rightParts.ToArray());
            telemetryRightText.Foreground = (currentTelemetry.AcOnline == true) ? pal.AccentBalancedBrushCompat() : pal.TextSecondaryBrush;
        }

        private void UpdatePowerBadge()
        {
            ThemePalette pal = themeEngine.Palette;
            if (currentState.HasValue)
            {
                bool isAc = currentState.Value.Charge == 1;
                bool isBatteryGate = currentState.Value.Charge == 2;
                powerBadge.Visibility = Visibility.Visible;
                if (isBatteryGate)
                {
                    powerBadge.Background = pal.TintedBrush(pal.WarningColor, 34);
                    powerBadgeText.Text = "电池受限";
                    powerBadgeText.Foreground = pal.WarningBrush;
                }
                else if (isAc)
                {
                    powerBadge.Background = pal.TintedBrush(pal.SuccessColor, 26);
                    powerBadgeText.Text = "AC 供电";
                    powerBadgeText.Foreground = pal.SuccessBrush;
                }
                else
                {
                    powerBadge.Background = pal.SurfaceBrush;
                    powerBadgeText.Text = "Charge " + currentState.Value.Charge.ToString(CultureInfo.InvariantCulture);
                    powerBadgeText.Foreground = pal.TextSecondaryBrush;
                }
            }
            else if (currentTelemetry != null && currentTelemetry.AcOnline.HasValue)
            {
                powerBadge.Visibility = Visibility.Visible;
                bool ac = currentTelemetry.AcOnline.Value;
                powerBadge.Background = pal.SurfaceBrush;
                powerBadgeText.Text = ac ? "AC 供电" : "电池供电";
                powerBadgeText.Foreground = pal.TextSecondaryBrush;
            }
            else
            {
                powerBadge.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateStatusCardVisuals()
        {
            ThemePalette pal = themeEngine.Palette;
            Color iconColor;
            if (currentStatusAccentOverride.HasValue)
            {
                iconColor = currentStatusAccentOverride.Value;
            }
            else
            {
                switch (currentStatusKind)
                {
                    case StatusIconKind.Success: iconColor = pal.SuccessColor; break;
                    case StatusIconKind.Warning: iconColor = pal.WarningColor; break;
                    case StatusIconKind.Error: iconColor = pal.ErrorColor; break;
                    default: iconColor = pal.InfoColor; break;
                }
            }

            SolidColorBrush iconBrush = ThemePalette.FrozenBrush(iconColor);
            statusIconHost.Content = VectorIcons.CreateStatusIcon(currentStatusKind, iconBrush, 17);

            if (currentStatusKind == StatusIconKind.Busy)
            {
                DoubleAnimation spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(850));
                spin.RepeatBehavior = RepeatBehavior.Forever;
                statusIconRotate.BeginAnimation(RotateTransform.AngleProperty, spin);
            }
            else
            {
                statusIconRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            }

            bool highlightBorder = currentStatusKind == StatusIconKind.Error || currentStatusKind == StatusIconKind.Warning;
            statusCard.Background = pal.SurfaceElevatedBrush;
            statusCard.BorderBrush = highlightBorder
                ? pal.TintedBrush(iconColor, 115)
                : pal.BorderHairlineBrush;

            statusHeadText.Text = currentStatusHead;
            statusHeadText.Foreground = (currentStatusKind == StatusIconKind.Error || currentStatusKind == StatusIconKind.Warning)
                ? iconBrush
                : pal.TextPrimaryBrush;

            detailsLabelText.Foreground = pal.TextTertiaryBrush;
            detailsChevronHost.Content = VectorIcons.CreateChevron(isDetailsExpanded, pal.TextTertiaryBrush, 12);

            detailsDivider.Background = pal.DividerBrush;
            statusRawText.Text = currentStatusRaw;
            statusRawText.Foreground = pal.TextSecondaryBrush;

            if (!string.IsNullOrEmpty(currentStatusDiag))
            {
                statusDiagText.Text = currentStatusDiag;
                statusDiagText.Foreground = (currentStatusKind == StatusIconKind.Error)
                    ? pal.ErrorBrush
                    : (currentStatusKind == StatusIconKind.Warning ? pal.WarningBrush : pal.TextTertiaryBrush);
                statusDiagText.Visibility = Visibility.Visible;
            }
            else
            {
                statusDiagText.Visibility = Visibility.Collapsed;
            }

            detailsDrawer.Visibility = isDetailsExpanded ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateRestoreControls()
        {
            bool hasValidSnap = currentSnapshot != null && currentSnapshot.Exists;
            if (hasValidSnap)
            {
                restoreBtnText.Text = "恢复原始模式 · " + ModeDescriptor.GetChineseName(currentSnapshot.SmartFan);
                restoreHintText.Text = "已备份原始状态";
            }
            else
            {
                restoreBtnText.Text = "恢复原始模式";
                restoreHintText.Text = "首次切换前自动备份";
            }

            bool canRestore = !isBusy && hasValidSnap;
            restoreBtn.IsEnabled = canRestore;
            restoreBtn.Opacity = canRestore ? 1.0 : 0.44;
        }

        private void UpdateBottomButtonsTheme(bool restoreHover, bool refreshHover)
        {
            ThemePalette pal = themeEngine.Palette;

            Border restorePill = restoreBtn.Content as Border;
            if (restorePill != null)
            {
                restorePill.Background = restoreHover ? pal.ControlHoverBrush : pal.ControlSurfaceBrush;
                restorePill.BorderBrush = pal.BorderHairlineBrush;
            }
            restoreBtnText.Foreground = pal.TextPrimaryBrush;
            restoreIconHost.Content = VectorIcons.CreateRestoreArrow(pal.TextSecondaryBrush, 14);

            Border refreshCircle = refreshBtn.Content as Border;
            if (refreshCircle != null)
            {
                refreshCircle.Background = refreshHover ? pal.ControlHoverBrush : pal.ControlSurfaceBrush;
                refreshCircle.BorderBrush = pal.BorderHairlineBrush;
            }
            refreshIconHost.Content = VectorIcons.CreateRefreshArrow(pal.TextSecondaryBrush, 15);
        }

        private void UpdateTrayFromCurrentState()
        {
            if (trayController == null) return;
            bool hasSnap = currentSnapshot != null && currentSnapshot.Exists;
            uint? snapMode = hasSnap ? (uint?)currentSnapshot.SmartFan : null;
            trayController.UpdateState(currentState, hasSnap, snapMode, isErrorState);
        }

        // --- SETTINGS SHEET ---
        private void ToggleSettingsView(bool open)
        {
            isSettingsOpen = open;
            if (open)
            {
                UpdateSettingsControlsFromState();
                RefreshLauncherStatusAsync();
                dashboardView.Visibility = Visibility.Collapsed;
                settingsView.Visibility = Visibility.Visible;
            }
            else
            {
                settingsView.Visibility = Visibility.Collapsed;
                dashboardView.Visibility = Visibility.Visible;
            }
            ApplyHeaderButtonsTheme();
        }

        private void ApplySettingsTheme(ThemePalette pal)
        {
            Border backPill = settingsBackBtn.Content as Border;
            if (backPill != null)
            {
                backPill.Background = pal.ControlSurfaceBrush;
            }
            settingsBackIcon.Content = VectorIcons.CreateBackArrow(pal.InfoBrush, 13);
            settingsBackText.Foreground = pal.InfoBrush;
            settingsHeaderTitle.Foreground = pal.TextPrimaryBrush;

            for (int i = 0; i < settingsGroupHeaders.Count; i++)
            {
                settingsGroupHeaders[i].Foreground = pal.TextTertiaryBrush;
            }
            for (int i = 0; i < settingsGroupCards.Count; i++)
            {
                settingsGroupCards[i].Background = pal.SurfaceBrush;
                settingsGroupCards[i].BorderBrush = pal.BorderHairlineBrush;
            }
            for (int i = 0; i < settingsDividers.Count; i++)
            {
                settingsDividers[i].Background = pal.DividerBrush;
            }
            for (int i = 0; i < settingsLabels.Count; i++)
            {
                settingsLabels[i].Foreground = pal.TextPrimaryBrush;
            }
            for (int i = 0; i < settingsCaptions.Count; i++)
            {
                settingsCaptions[i].Foreground = pal.TextSecondaryBrush;
            }

            minimizeToTrayToggle.ApplyTheme(pal);
            popoverModeToggle.ApplyTheme(pal);
            osdToggle.ApplyTheme(pal);
            hotkeysToggle.ApplyTheme(pal);
            autoPowerToggle.ApplyTheme(pal);

            Border exitPill = exitAppBtn.Content as Border;
            if (exitPill != null)
            {
                exitPill.Background = pal.TintedBrush(pal.ErrorColor, 26);
                exitPill.BorderBrush = pal.TintedBrush(pal.ErrorColor, 90);
            }
            exitAppText.Foreground = pal.ErrorBrush;
        }

        private void UpdateSettingsControlsFromState()
        {
            ThemePalette pal = themeEngine.Palette;

            minimizeToTrayToggle.IsChecked = settings.MinimizeToTray;
            popoverModeToggle.IsChecked = settings.PopoverMode;
            osdToggle.IsChecked = settings.OsdEnabled;
            hotkeysToggle.IsChecked = settings.HotkeysEnabled;
            autoPowerToggle.IsChecked = settings.AutoPowerRuleEnabled;

            powerTargetsPanel.Visibility = settings.AutoPowerRuleEnabled ? Visibility.Visible : Visibility.Collapsed;

            foreach (KeyValuePair<ThemePreference, Button> kv in themeSegmentButtons)
            {
                StyleSegmentButton(kv.Value, kv.Key == settings.ThemeMode, pal, pal.InfoColor);
            }
            foreach (KeyValuePair<uint, Button> kv in batteryTargetButtons)
            {
                StyleSegmentButton(kv.Value, kv.Key == settings.OnBatteryTarget, pal, pal.AccentForMode(kv.Key));
            }
            foreach (KeyValuePair<uint, Button> kv in acTargetButtons)
            {
                StyleSegmentButton(kv.Value, kv.Key == settings.OnAcTarget, pal, pal.AccentForMode(kv.Key));
            }
        }

        private static void StyleSegmentButton(Button btn, bool active, ThemePalette pal, Color activeColor)
        {
            Border b = btn.Content as Border;
            if (b == null) return;
            TextBlock tb = b.Child as TextBlock;
            if (active)
            {
                b.Background = pal.TintedBrush(activeColor, pal.IsDark ? (byte)52 : (byte)38);
                if (tb != null) tb.Foreground = ThemePalette.FrozenBrush(activeColor);
            }
            else
            {
                b.Background = pal.ControlSurfaceBrush;
                if (tb != null) tb.Foreground = pal.TextSecondaryBrush;
            }
        }

        private void RefreshLauncherStatusAsync()
        {
            if (previewMode)
            {
                UpdateLauncherButtonVisuals(false, "未安装（仅按需手动创建，无开机自启）");
                return;
            }
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                bool installed = TaskLauncherHelper.IsTaskInstalled();
                Dispatcher.BeginInvoke((Action)delegate()
                {
                    UpdateLauncherButtonVisuals(installed, installed
                        ? "已安装免 UAC 计划任务与桌面快捷方式"
                        : "未安装 · 点击右侧按需创建桌面快捷方式");
                });
            });
        }

        private void UpdateLauncherButtonVisuals(bool installed, string statusMsg)
        {
            ThemePalette pal = themeEngine.Palette;
            launcherStatusText.Text = statusMsg;
            launcherActionBtn.Tag = installed;
            launcherActionText.Text = installed ? "移除启动器" : "创建桌面启动器";

            Border lPill = launcherActionBtn.Content as Border;
            if (lPill != null)
            {
                Color c = installed ? pal.ErrorColor : pal.InfoColor;
                lPill.Background = pal.TintedBrush(c, 28);
                lPill.BorderBrush = pal.TintedBrush(c, 95);
                launcherActionText.Foreground = ThemePalette.FrozenBrush(c);
            }
        }

        private void OnLauncherActionClicked()
        {
            if (previewMode) return;
            bool installed = (launcherActionBtn.Tag is bool) && (bool)launcherActionBtn.Tag;
            launcherActionBtn.IsEnabled = false;
            string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                TaskLauncherResult res = installed
                    ? TaskLauncherHelper.UninstallNoUacLauncher()
                    : TaskLauncherHelper.InstallNoUacLauncher(exePath);

                Dispatcher.BeginInvoke((Action)delegate()
                {
                    launcherActionBtn.IsEnabled = true;
                    UpdateLauncherButtonVisuals(res.Installed, res.Installed
                        ? "已安装免 UAC 计划任务与桌面快捷方式"
                        : "未安装 · 点击右侧按需创建桌面快捷方式");
                    launcherMessageText.Text = res.Message;
                    launcherMessageText.Foreground = res.Success ? themeEngine.Palette.SuccessBrush : themeEngine.Palette.WarningBrush;
                    launcherMessageText.Visibility = Visibility.Visible;
                });
            });
        }

        private void SaveSettingsSafe()
        {
            if (previewMode) return;
            try { settings.Save(); } catch { }
        }

        private static void AnimateScale(ScaleTransform scale, double target, int ms)
        {
            CubicEase ease = new CubicEase();
            ease.EasingMode = EasingMode.EaseOut;
            DoubleAnimation ax = new DoubleAnimation(target, TimeSpan.FromMilliseconds(ms));
            ax.EasingFunction = ease;
            DoubleAnimation ay = new DoubleAnimation(target, TimeSpan.FromMilliseconds(ms));
            ay.EasingFunction = ease;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
        }

        private void OnAsyncOperationCompleted()
        {
#if GUI_SMOKE
            if (smokeActive)
            {
                AdvanceSmokeStep();
            }
#endif
        }

#if GUI_SMOKE
        public void StartSmokeTest(string logPath)
        {
            smokeActive = true;
            smokeStage = 0;
            smokeLogPath = logPath;
            AppLogger.Trace("smoke armed");
        }

        private string FormatSmokeSnapshot()
        {
            string current = currentState.HasValue
                ? ModeDescriptor.GetChineseName(currentState.Value.Effective)
                : (isErrorState ? "不可用" : "读取中…");
            return string.Format(
                CultureInfo.InvariantCulture,
                "status={0} | current={1} | raw={2} | restore={3} enabled={4}",
                statusHeadText.Text,
                current,
                statusRawText.Text,
                restoreBtnText.Text,
                restoreBtn.IsEnabled);
        }

        private void AdvanceSmokeStep()
        {
            try
            {
                if (smokeStage == 0)
                {
                    AppLogger.Trace("smoke begin");
                    smokeReport.AppendLine("STARTUP " + FormatSmokeSnapshot());
                    SnapshotInfo snap;
                    string err;
                    wmiClient.TryReadSnapshot(out snap, out err);
                    uint? orig = (snap != null && snap.Exists) ? (uint?)snap.SmartFan : null;
                    smokeReport.AppendLine("SNAPSHOT_ORIGINAL=" + (orig.HasValue ? orig.Value.ToString(CultureInfo.InvariantCulture) : ""));
                    smokeStage = 1;
                    smokeReport.AppendLine("ACTION click balanced");
                    modeTiles[1].Button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    return;
                }
                if (smokeStage == 1)
                {
                    smokeReport.AppendLine("AFTER_BALANCED " + FormatSmokeSnapshot());
                    smokeStage = 2;
                    smokeReport.AppendLine("ACTION click performance");
                    modeTiles[2].Button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    return;
                }
                if (smokeStage == 2)
                {
                    smokeReport.AppendLine("AFTER_PERFORMANCE " + FormatSmokeSnapshot());
                    SnapshotInfo snap;
                    string err;
                    wmiClient.TryReadSnapshot(out snap, out err);
                    if (snap != null && snap.Exists && restoreBtn.IsEnabled)
                    {
                        smokeStage = 3;
                        smokeReport.AppendLine("ACTION click restore");
                        restoreBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                        return;
                    }
                    smokeReport.AppendLine("RESTORE_SKIPPED original or enabled missing");
                    FinishSmoke();
                    return;
                }
                if (smokeStage == 3)
                {
                    smokeReport.AppendLine("AFTER_RESTORE " + FormatSmokeSnapshot());
                    FinishSmoke();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("smoke", ex);
                smokeReport.AppendLine("SMOKE_EXCEPTION " + ex.GetType().Name + " " + ex.Message);
                FinishSmoke();
            }
        }

        private void FinishSmoke()
        {
            smokeActive = false;
            AppLogger.Trace("smoke end");
            try
            {
                if (!string.IsNullOrEmpty(smokeLogPath))
                {
                    File.WriteAllText(smokeLogPath, smokeReport.ToString(), new System.Text.UTF8Encoding(false));
                }
            }
            catch { }
            ExitApplicationCompletely();
        }
#endif

#if UI_PREVIEW
        public void ApplyPreviewScenario(string stateName, ThemePreference themePref)
        {
            settings.ThemeMode = themePref;
            themeEngine.SetPreference(themePref);
            string s = string.IsNullOrEmpty(stateName) ? "extreme" : stateName.Trim().ToLowerInvariant();

            currentTelemetry = new TelemetrySnapshot
            {
                CpuTempC = 58,
                GpuTempC = 51,
                CpuFanRpm = 2600,
                GpuFanRpm = 2500,
                BatteryPercent = 100,
                AcOnline = true
            };

            currentToggles = CreatePreviewToggles();
            currentBadges = CreatePreviewBadges();
            currentSnapshot = new SnapshotInfo
            {
                Version = 1,
                SavedAt = "2026-12-16T10:11:06+08:00",
                Thermal = 224,
                SmartFan = 224,
                Charge = 1,
                Exists = true
            };

            if (s == "balanced")
            {
                currentTelemetry.CpuTempC = 46;
                currentTelemetry.GpuTempC = 41;
                currentTelemetry.CpuFanRpm = 1800;
                currentTelemetry.GpuFanRpm = 1800;
                RebuildQuickTogglesUi();
                ApplyReadState(new ModeState(2, 2, 1), currentSnapshot, currentTelemetry, "已生效 · 均衡模式（双通道读回一致）");
                SetStatus(StatusIconKind.Success, "已生效 · 均衡模式（双通道读回一致）", "ThermalMode 2   SmartFanMode 2   PowerCharge 1", "预览模式 · 仅界面演示，未连接真实固件", themeEngine.Palette.AccentForMode(2), false);
            }
            else if (s == "mismatch")
            {
                RebuildQuickTogglesUi();
                ApplyReadState(new ModeState(2, 3, 1), currentSnapshot, currentTelemetry, null);
                SetStatus(StatusIconKind.Warning, "读取正常 · 两通道读数不同，请注意", "ThermalMode 2   SmartFanMode 3   PowerCharge 1", "预览模式 · ThermalMode 与 SmartFanMode 不一致（建议刷新或恢复）。", themeEngine.Palette.WarningColor, true);
            }
            else if (s == "error")
            {
                currentToggles = new List<QuickToggleInfo>();
                currentBadges = new List<SystemBadgeInfo>();
                currentTelemetry = new TelemetrySnapshot { AcOnline = true, BatteryPercent = 100 };
                currentSnapshot = new SnapshotInfo { Exists = false };
                RebuildQuickTogglesUi();
                ApplyErrorReadState(new UnauthorizedAccessException("拒绝访问"), currentSnapshot, currentTelemetry);
                SetStatus(StatusIconKind.Error, "读取失败 · 请确认 Legion 固件 WMI 可用", "拒绝访问（需要管理员权限访问 LENOVO_GAMEZONE_DATA）", "预览模式 · 模拟非管理员拒绝访问状态", themeEngine.Palette.ErrorColor, true);
            }
            else if (s == "busy")
            {
                RebuildQuickTogglesUi();
                ApplyReadState(new ModeState(2, 2, 1), currentSnapshot, currentTelemetry, null);
                SetBusyState(true, 3, "正在切换到 野兽模式…");
            }
            else if (s == "power-gate")
            {
                currentTelemetry = new TelemetrySnapshot
                {
                    CpuTempC = 49,
                    GpuTempC = 43,
                    CpuFanRpm = 1900,
                    GpuFanRpm = 1900,
                    BatteryPercent = 78,
                    AcOnline = false
                };
                RebuildQuickTogglesUi();
                ApplyReadState(new ModeState(2, 2, 2), currentSnapshot, currentTelemetry, null);
                SetStatus(StatusIconKind.Warning, "请连接原装电源适配器后再切换到超能模式（PowerCharge=2）。", "ThermalMode 2   SmartFanMode 2   PowerCharge 2", "预览模式 · 供电门控已拦截高功耗档位切换", themeEngine.Palette.WarningColor, true);
            }
            else if (s == "settings")
            {
                RebuildQuickTogglesUi();
                ApplyReadState(new ModeState(224, 224, 1), currentSnapshot, currentTelemetry, null);
                ToggleSettingsView(true);
            }
            else
            {
                RebuildQuickTogglesUi();
                ApplyReadState(new ModeState(224, 224, 1), currentSnapshot, currentTelemetry, null);
                SetStatus(StatusIconKind.Success, "运行正常 · 超能模式生效中", "ThermalMode 224   SmartFanMode 224   PowerCharge 1", "预览模式 · 仅界面演示，未连接真实固件", themeEngine.Palette.AccentForMode(224), false);
            }
        }

        private static List<QuickToggleInfo> CreatePreviewToggles()
        {
            return new List<QuickToggleInfo>
            {
                new QuickToggleInfo { Key = "conservation", Label = "电池养护", EnglishLabel = "Conservation Mode", IsSupported = true, IsOn = false, Level = 0, MaxLevel = 1, StateText = "关闭" },
                new QuickToggleInfo { Key = "fan_cooling", Label = "风扇强冷", EnglishLabel = "Max Fan Cooling", IsSupported = true, IsOn = false, Level = 0, MaxLevel = 1, StateText = "关闭" },
                new QuickToggleInfo { Key = "overdrive", Label = "屏幕超频", EnglishLabel = "Panel Overdrive", IsSupported = true, IsOn = true, Level = 1, MaxLevel = 1, StateText = "开启" },
                new QuickToggleInfo { Key = "winkey_lock", Label = "Win键锁", EnglishLabel = "Win Key Lock", IsSupported = true, IsOn = false, Level = 0, MaxLevel = 1, StateText = "关闭" },
                new QuickToggleInfo { Key = "kb_backlight", Label = "键盘背光", EnglishLabel = "Keyboard Backlight", IsSupported = true, IsOn = true, Level = 1, MaxLevel = 2, StateText = "低亮" }
            };
        }

        private static List<SystemBadgeInfo> CreatePreviewBadges()
        {
            return new List<SystemBadgeInfo>
            {
                new SystemBadgeInfo { Key = "gsync", Label = "G-Sync", ValueText = "G-Sync 已开", RawValue = 1, IsActive = true },
                new SystemBadgeInfo { Key = "igpu_mode", Label = "显卡模式", ValueText = "混合模式", RawValue = 0, IsActive = false }
            };
        }

        public static void RenderPreviewElementToPng(FrameworkElement target, double width, double height, ThemePalette palette, bool isOsd, string outputPath)
        {
            double pad = isOsd ? 36.0 : 40.0;
            double canvasW = width + pad * 2.0;
            double canvasH = height + pad * 2.0;
            double cornerRadius = isOsd ? 24.0 : 14.0;

            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                // Subtle macOS Sequoia-inspired desktop gradient backdrop
                LinearGradientBrush bgBrush = new LinearGradientBrush();
                bgBrush.StartPoint = new Point(0, 0);
                bgBrush.EndPoint = new Point(1, 1);
                if (palette.IsDark)
                {
                    bgBrush.GradientStops.Add(new GradientStop(ThemePalette.ParseHex("#FF161B28"), 0.0));
                    bgBrush.GradientStops.Add(new GradientStop(ThemePalette.ParseHex("#FF1D273B"), 0.48));
                    bgBrush.GradientStops.Add(new GradientStop(ThemePalette.ParseHex("#FF2A223A"), 1.0));
                }
                else
                {
                    bgBrush.GradientStops.Add(new GradientStop(ThemePalette.ParseHex("#FFDCE5F2"), 0.0));
                    bgBrush.GradientStops.Add(new GradientStop(ThemePalette.ParseHex("#FFE8E4F0"), 0.52));
                    bgBrush.GradientStops.Add(new GradientStop(ThemePalette.ParseHex("#FFD8E6EB"), 1.0));
                }
                dc.DrawRectangle(bgBrush, null, new Rect(0, 0, canvasW, canvasH));

                // Soft ambient radial glow behind window to showcase glass translucency
                RadialGradientBrush glow = new RadialGradientBrush(
                    palette.IsDark ? Color.FromArgb(65, 10, 132, 255) : Color.FromArgb(80, 0, 122, 255),
                    Color.FromArgb(0, 0, 0, 0));
                glow.Center = new Point(0.28, 0.25);
                glow.RadiusX = 0.55;
                glow.RadiusY = 0.55;
                dc.DrawRectangle(glow, null, new Rect(0, 0, canvasW, canvasH));

                Rect winRect = new Rect(pad, pad, width, height);

                // Smooth 8-step layered soft drop shadow (no visible step lines)
                for (int s = 8; s >= 1; s--)
                {
                    double t = s / 8.0;
                    double spread = s * 2.4;
                    double yOff = s * 1.6;
                    byte alpha = (byte)Math.Round((palette.IsDark ? 16.0 : 9.0) * (1.0 - t * 0.65));
                    if (alpha == 0) alpha = 1;
                    Rect sr = new Rect(
                        winRect.X - spread * 0.45,
                        winRect.Y + yOff - spread * 0.2,
                        winRect.Width + spread * 0.9,
                        winRect.Height + spread * 0.85);
                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)),
                        null,
                        sr,
                        cornerRadius + spread * 0.35,
                        cornerRadius + spread * 0.35);
                }

                RectangleGeometry clipGeo = new RectangleGeometry(winRect, cornerRadius, cornerRadius);
                dc.PushClip(clipGeo);
                VisualBrush vb = new VisualBrush(target);
                vb.Stretch = Stretch.None;
                dc.DrawRectangle(vb, null, winRect);
                dc.Pop();

                Pen rimPen = new Pen(
                    ThemePalette.FrozenBrush(palette.IsDark ? Color.FromArgb(44, 255, 255, 255) : Color.FromArgb(36, 0, 0, 0)),
                    1.0);
                dc.DrawRoundedRectangle(null, rimPen, winRect, cornerRadius, cornerRadius);
            }

            const double scale = 2.0; // Crisp 192 DPI Retina render
            RenderTargetBitmap rtb = new RenderTargetBitmap(
                (int)Math.Ceiling(canvasW * scale),
                (int)Math.Ceiling(canvasH * scale),
                96.0 * scale,
                96.0 * scale,
                PixelFormats.Pbgra32);
            rtb.Render(visual);

            string full = System.IO.Path.GetFullPath(outputPath);
            string dir = System.IO.Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(fs);
            }
        }
#endif
    }

    internal static class ThemePaletteCompatExtensions
    {
        public static SolidColorBrush AccentBalancedBrushCompat(this ThemePalette pal)
        {
            return ThemePalette.FrozenBrush(pal.AccentBalancedColor);
        }
    }
}
