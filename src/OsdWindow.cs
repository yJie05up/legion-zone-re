using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LegionModeControl
{
    public sealed class OsdWindow : Window
    {
        private readonly Border pillBorder;
        private readonly Border glyphCircle;
        private readonly ContentPresenter glyphHost;
        private readonly TextBlock captionText;
        private readonly TextBlock titleText;
        private readonly TextBlock subText;
        private readonly TranslateTransform slideTransform;
        private readonly DispatcherTimer hideTimer;
        private bool fadingOut;

        public OsdWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            Focusable = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;

            slideTransform = new TranslateTransform(0, 0);

            pillBorder = new Border();
            pillBorder.CornerRadius = new CornerRadius(24);
            pillBorder.BorderThickness = new Thickness(1);
            pillBorder.Padding = new Thickness(14, 10, 20, 10);
            pillBorder.Margin = new Thickness(24);
            pillBorder.RenderTransform = slideTransform;
            pillBorder.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 24,
                ShadowDepth = 6,
                Opacity = 0.30
            };

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            glyphCircle = new Border();
            glyphCircle.Width = 34;
            glyphCircle.Height = 34;
            glyphCircle.CornerRadius = new CornerRadius(17);
            glyphCircle.VerticalAlignment = VerticalAlignment.Center;

            glyphHost = new ContentPresenter();
            glyphHost.HorizontalAlignment = HorizontalAlignment.Center;
            glyphHost.VerticalAlignment = VerticalAlignment.Center;
            glyphCircle.Child = glyphHost;
            row.Children.Add(glyphCircle);

            StackPanel textCol = new StackPanel();
            textCol.Margin = new Thickness(12, 0, 0, 0);
            textCol.VerticalAlignment = VerticalAlignment.Center;

            captionText = new TextBlock();
            captionText.FontFamily = ThemeTypography.UiFont;
            captionText.FontSize = 10.5;
            captionText.FontWeight = FontWeights.Medium;
            textCol.Children.Add(captionText);

            StackPanel titleRow = new StackPanel();
            titleRow.Orientation = Orientation.Horizontal;
            titleRow.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Margin = new Thickness(0, 1, 0, 0);

            titleText = new TextBlock();
            titleText.FontFamily = ThemeTypography.DisplayFont;
            titleText.FontSize = 15;
            titleText.FontWeight = FontWeights.SemiBold;
            titleRow.Children.Add(titleText);

            subText = new TextBlock();
            subText.FontFamily = ThemeTypography.UiFont;
            subText.FontSize = 11.5;
            subText.Margin = new Thickness(8, 0, 0, 0);
            subText.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Children.Add(subText);

            textCol.Children.Add(titleRow);
            row.Children.Add(textCol);

            pillBorder.Child = row;
            Content = pillBorder;

            hideTimer = new DispatcherTimer(DispatcherPriority.Normal);
            hideTimer.Interval = TimeSpan.FromMilliseconds(1400);
            hideTimer.Tick += OnHideTimerTick;
        }

        public Border PreviewRoot
        {
            get { return pillBorder; }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeInterop.MakeClickThroughToolWindow(hwnd);
        }

        public void ApplyContent(uint modeValue, string caption, string detail, ThemePalette palette)
        {
            if (palette == null) palette = ThemeEngine.ResolvePalette(ThemePreference.Auto);

            SolidColorBrush accent = palette.AccentBrushForMode(modeValue);
            pillBorder.Background = ThemePalette.FrozenBrush(
                palette.IsDark
                    ? Color.FromArgb(236, 30, 30, 34)
                    : Color.FromArgb(244, 250, 250, 252));
            pillBorder.BorderBrush = palette.BorderHairlineBrush;

            DropShadowEffect shadow = pillBorder.Effect as DropShadowEffect;
            if (shadow != null)
            {
                shadow.Opacity = palette.IsDark ? 0.34 : 0.14;
            }

            glyphCircle.Background = accent;
            glyphHost.Content = VectorIcons.CreateModeGlyph(modeValue, palette.WhiteBrush, 18);

            captionText.Text = string.IsNullOrEmpty(caption) ? "性能模式" : caption;
            captionText.Foreground = palette.TextSecondaryBrush;

            titleText.Text = ModeDescriptor.GetChineseName(modeValue);
            titleText.Foreground = palette.TextPrimaryBrush;

            if (!string.IsNullOrEmpty(detail))
            {
                subText.Text = detail;
                subText.Foreground = accent;
                subText.Visibility = Visibility.Visible;
            }
            else
            {
                subText.Text = string.Empty;
                subText.Visibility = Visibility.Collapsed;
            }
        }

        public void ShowMode(uint modeValue, string caption, string detail, ThemePalette palette)
        {
            ApplyContent(modeValue, caption, detail, palette);
            fadingOut = false;
            hideTimer.Stop();

            BeginAnimation(OpacityProperty, null);
            slideTransform.BeginAnimation(TranslateTransform.YProperty, null);

            if (!IsVisible)
            {
                Opacity = 0;
                Show();
            }

            UpdateLayout();
            PositionBottomCenter();

            CubicEase ease = new CubicEase();
            ease.EasingMode = EasingMode.EaseOut;

            DoubleAnimation fadeIn = new DoubleAnimation(Opacity, 1.0, TimeSpan.FromMilliseconds(150));
            fadeIn.EasingFunction = ease;
            BeginAnimation(OpacityProperty, fadeIn);

            DoubleAnimation slideUp = new DoubleAnimation(8.0, 0.0, TimeSpan.FromMilliseconds(180));
            slideUp.EasingFunction = ease;
            slideTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);

            hideTimer.Start();
        }

        private void PositionBottomCenter()
        {
            NativeInterop.WorkAreaInfo wa = NativeInterop.GetWorkAreaFromCursor();
            double scale = wa.Scale > 0 ? wa.Scale : 1.0;

            double workLeft = wa.WorkArea.Left / scale;
            double workWidth = wa.WorkArea.Width / scale;
            double workBottom = wa.WorkArea.Bottom / scale;

            double w = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
            double h = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

            Left = workLeft + Math.Max(0, (workWidth - w) / 2.0);
            Top = workBottom - h - 24.0;
        }

        private void OnHideTimerTick(object sender, EventArgs e)
        {
            hideTimer.Stop();
            if (fadingOut || !IsVisible) return;
            fadingOut = true;

            CubicEase ease = new CubicEase();
            ease.EasingMode = EasingMode.EaseIn;

            DoubleAnimation fadeOut = new DoubleAnimation(Opacity, 0.0, TimeSpan.FromMilliseconds(220));
            fadeOut.EasingFunction = ease;
            fadeOut.Completed += delegate(object s, EventArgs args)
            {
                if (fadingOut)
                {
                    fadingOut = false;
                    Hide();
                }
            };
            BeginAnimation(OpacityProperty, fadeOut);
        }

        protected override void OnClosed(EventArgs e)
        {
            hideTimer.Stop();
            base.OnClosed(e);
        }
    }
}
