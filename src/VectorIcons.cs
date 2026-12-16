using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LegionModeControl
{
    public enum StatusIconKind
    {
        Info = 0,
        Success = 1,
        Warning = 2,
        Error = 3,
        Busy = 4
    }

    public static class VectorIcons
    {
        private static Path CreateStrokePath(string geometryData, Brush stroke, double strokeThickness)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(geometryData);
            path.Stroke = stroke;
            path.StrokeThickness = strokeThickness;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.SnapsToDevicePixels = false;
            return path;
        }

        private static Path CreateFillPath(string geometryData, Brush fill)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(geometryData);
            path.Fill = fill;
            path.SnapsToDevicePixels = false;
            return path;
        }

        private static Viewbox WrapCanvas(Canvas canvas, double size)
        {
            Viewbox box = new Viewbox();
            box.Width = size;
            box.Height = size;
            box.Stretch = Stretch.Uniform;
            box.Child = canvas;
            box.IsHitTestVisible = false;
            return box;
        }

        private static Canvas NewIconCanvas()
        {
            Canvas c = new Canvas();
            c.Width = 24;
            c.Height = 24;
            return c;
        }

        /// <summary>
        /// Crisp geometric Legion prism emblem for window header & settings.
        /// </summary>
        public static UIElement CreateAppEmblem(Brush primaryStroke, Brush accentFill, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 12 2.5 L 20.5 7.4 L 20.5 16.6 L 12 21.5 L 3.5 16.6 L 3.5 7.4 Z", primaryStroke, 1.7));
            c.Children.Add(CreateStrokePath("M 9.2 7.5 L 9.2 15.8 L 15.8 15.8", accentFill, 2.1));
            Ellipse core = new Ellipse();
            core.Width = 3.2;
            core.Height = 3.2;
            core.Fill = accentFill;
            Canvas.SetLeft(core, 13.6);
            Canvas.SetTop(core, 7.2);
            c.Children.Add(core);
            return WrapCanvas(c, size);
        }

        /// <summary>
        /// SF-Symbols-inspired 1.6px stroke mode glyphs (Quiet, Balanced, Performance, Extreme).
        /// </summary>
        public static UIElement CreateModeGlyph(uint modeValue, Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            switch (modeValue)
            {
                case 1:
                    // Quiet: serene crescent + gentle airflow waves
                    c.Children.Add(CreateStrokePath(
                        "M 14.5 4.2 A 7.6 7.6 0 1 0 19.6 16.0 A 6.2 6.2 0 1 1 14.5 4.2 Z",
                        stroke, 1.65));
                    c.Children.Add(CreateStrokePath("M 15.5 8.5 Q 17.5 7.5 19.5 8.5", stroke, 1.5));
                    c.Children.Add(CreateStrokePath("M 16.2 11.8 Q 18.2 10.8 20.2 11.8", stroke, 1.5));
                    break;

                case 2:
                    // Balanced: precision equilibrium gauge arc + balanced needle
                    c.Children.Add(CreateStrokePath(
                        "M 4.6 16.5 A 8.4 8.4 0 1 1 19.4 16.5",
                        stroke, 1.65));
                    c.Children.Add(CreateStrokePath("M 12 13.8 L 15.2 9.4", stroke, 1.75));
                    c.Children.Add(CreateStrokePath("M 7.5 18.2 L 16.5 18.2", stroke, 1.55));
                    Ellipse pivot = new Ellipse();
                    pivot.Width = 3.2;
                    pivot.Height = 3.2;
                    pivot.Fill = stroke;
                    Canvas.SetLeft(pivot, 10.4);
                    Canvas.SetTop(pivot, 12.6);
                    c.Children.Add(pivot);
                    break;

                case 3:
                    // Performance: crisp energetic rising flame / bolt
                    c.Children.Add(CreateStrokePath(
                        "M 13.2 3.2 L 6.8 13.0 L 11.8 13.0 L 10.6 20.8 L 17.4 10.8 L 12.4 10.8 Z",
                        stroke, 1.65));
                    break;

                case 224:
                    // Extreme: precision twin-chevron turbine crest (clearly distinct from Error octagon)
                    c.Children.Add(CreateStrokePath(
                        "M 12 3.4 A 8.6 8.6 0 1 0 20.6 12",
                        stroke, 1.65));
                    c.Children.Add(CreateStrokePath(
                        "M 12 6.8 L 16.2 10.2 L 12 13.6 M 12 11.2 L 16.2 14.6 L 12 18.0",
                        stroke, 1.65));
                    c.Children.Add(CreateStrokePath("M 8.2 10.2 L 10.4 12.0 L 8.2 13.8", stroke, 1.65));
                    break;

                default:
                    c.Children.Add(CreateStrokePath("M 12 4 A 8 8 0 1 0 12 20 A 8 8 0 1 0 12 4 Z", stroke, 1.65));
                    c.Children.Add(CreateStrokePath("M 9.8 9.2 A 2.4 2.4 0 1 1 13.6 11.4 C 12.6 12.0 12 12.6 12 13.8", stroke, 1.65));
                    Ellipse dot = new Ellipse();
                    dot.Width = 2.4;
                    dot.Height = 2.4;
                    dot.Fill = stroke;
                    Canvas.SetLeft(dot, 10.8);
                    Canvas.SetTop(dot, 15.8);
                    c.Children.Add(dot);
                    break;
            }
            return WrapCanvas(c, size);
        }

        public static UIElement CreateQuickToggleGlyph(string key, Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            switch (key)
            {
                case "conservation":
                    // Battery with protective leaf/heart shield
                    c.Children.Add(CreateStrokePath("M 4.5 8.0 L 17.5 8.0 Q 19.0 8.0 19.0 9.5 L 19.0 14.5 Q 19.0 16.0 17.5 16.0 L 4.5 16.0 Q 3.0 16.0 3.0 14.5 L 3.0 9.5 Q 3.0 8.0 4.5 8.0 Z", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 20.8 10.5 L 20.8 13.5", stroke, 1.7));
                    c.Children.Add(CreateStrokePath("M 8.2 13.5 C 8.2 10.5 11.2 9.8 13.6 10.2 C 13.2 12.8 11.2 14.2 8.2 13.5 Z", stroke, 1.45));
                    break;

                case "fan_cooling":
                    // 3-blade cooling fan
                    c.Children.Add(CreateStrokePath("M 12 12 C 9.2 8.8 10.5 4.2 13.5 4.5 C 15.6 4.8 15.2 8.8 12 12 Z", stroke, 1.55));
                    c.Children.Add(CreateStrokePath("M 12 12 C 15.4 10.2 19.5 12.4 18.2 15.2 C 17.2 17.2 13.8 15.2 12 12 Z", stroke, 1.55));
                    c.Children.Add(CreateStrokePath("M 12 12 C 11.4 15.8 7.0 18.0 5.4 15.2 C 4.2 13.2 8.2 11.4 12 12 Z", stroke, 1.55));
                    break;

                case "overdrive":
                    // Fast display panel
                    c.Children.Add(CreateStrokePath("M 4.0 6.0 L 20.0 6.0 Q 21.0 6.0 21.0 7.0 L 21.0 15.5 Q 21.0 16.5 20.0 16.5 L 4.0 16.5 Q 3.0 16.5 3.0 15.5 L 3.0 7.0 Q 3.0 6.0 4.0 6.0 Z", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 9.0 19.5 L 15.0 19.5 M 12.0 16.5 L 12.0 19.5", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 10.8 9.0 L 14.2 11.2 L 10.8 13.5", stroke, 1.55));
                    break;

                case "winkey_lock":
                    // Keycap lock
                    c.Children.Add(CreateStrokePath("M 6.0 11.0 L 18.0 11.0 Q 19.0 11.0 19.0 12.0 L 19.0 19.0 Q 19.0 20.0 18.0 20.0 L 6.0 20.0 Q 5.0 20.0 5.0 19.0 L 5.0 12.0 Q 5.0 11.0 6.0 11.0 Z", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 8.5 11.0 L 8.5 8.2 A 3.5 3.5 0 0 1 15.5 8.2 L 15.5 11.0", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 12.0 14.5 L 12.0 16.8", stroke, 1.7));
                    break;

                case "touchpad_lock":
                    // Trackpad rectangle with slash
                    c.Children.Add(CreateStrokePath("M 4.0 6.0 L 20.0 6.0 Q 21.0 6.0 21.0 7.0 L 21.0 17.0 Q 21.0 18.0 20.0 18.0 L 4.0 18.0 Q 3.0 18.0 3.0 17.0 L 3.0 7.0 Q 3.0 6.0 4.0 6.0 Z", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 3.5 14.0 L 20.5 14.0 M 12.0 14.0 L 12.0 18.0", stroke, 1.4));
                    c.Children.Add(CreateStrokePath("M 6.5 4.2 L 17.5 19.8", stroke, 1.6));
                    break;

                case "kb_backlight":
                    // Keyboard + light rays
                    c.Children.Add(CreateStrokePath("M 5.0 14.0 L 19.0 14.0 Q 20.5 14.0 20.5 15.5 L 20.5 18.0 Q 20.5 19.5 19.0 19.5 L 5.0 19.5 Q 3.5 19.5 3.5 18.0 L 3.5 15.5 Q 3.5 14.0 5.0 14.0 Z", stroke, 1.6));
                    c.Children.Add(CreateStrokePath("M 12.0 5.0 L 12.0 9.5 M 7.2 7.2 L 9.2 10.4 M 16.8 7.2 L 14.8 10.4", stroke, 1.6));
                    break;

                default:
                    c.Children.Add(CreateStrokePath("M 12 5 L 12 19 M 5 12 L 19 12", stroke, 1.7));
                    break;
            }
            return WrapCanvas(c, size);
        }

        /// <summary>
        /// Semantic shape icons distinguishable without color (Check circle, Warning triangle, Error octagon, Busy spinner).
        /// </summary>
        public static UIElement CreateStatusIcon(StatusIconKind kind, Brush brush, double size)
        {
            Canvas c = NewIconCanvas();
            switch (kind)
            {
                case StatusIconKind.Success:
                    c.Children.Add(CreateStrokePath("M 12 3.2 A 8.8 8.8 0 1 0 12 20.8 A 8.8 8.8 0 1 0 12 3.2 Z", brush, 1.7));
                    c.Children.Add(CreateStrokePath("M 8.4 12.2 L 11.0 14.8 L 16.0 9.6", brush, 1.85));
                    break;

                case StatusIconKind.Warning:
                    c.Children.Add(CreateStrokePath("M 10.8 4.4 L 3.6 17.6 Q 2.9 19.0 4.4 19.0 L 19.6 19.0 Q 21.1 19.0 20.4 17.6 L 13.2 4.4 Q 12.0 2.6 10.8 4.4 Z", brush, 1.7));
                    c.Children.Add(CreateStrokePath("M 12 9.2 L 12 13.4", brush, 1.85));
                    Ellipse wDot = new Ellipse();
                    wDot.Width = 2.2;
                    wDot.Height = 2.2;
                    wDot.Fill = brush;
                    Canvas.SetLeft(wDot, 10.9);
                    Canvas.SetTop(wDot, 15.2);
                    c.Children.Add(wDot);
                    break;

                case StatusIconKind.Error:
                    c.Children.Add(CreateStrokePath("M 8.2 3.2 L 15.8 3.2 L 20.8 8.2 L 20.8 15.8 L 15.8 20.8 L 8.2 20.8 L 3.2 15.8 L 3.2 8.2 Z", brush, 1.7));
                    c.Children.Add(CreateStrokePath("M 9.2 9.2 L 14.8 14.8 M 14.8 9.2 L 9.2 14.8", brush, 1.85));
                    break;

                case StatusIconKind.Busy:
                    c.Children.Add(CreateStrokePath("M 12 3.5 A 8.5 8.5 0 1 1 4.2 15.2", brush, 2.0));
                    break;

                default:
                    c.Children.Add(CreateStrokePath("M 12 3.2 A 8.8 8.8 0 1 0 12 20.8 A 8.8 8.8 0 1 0 12 3.2 Z", brush, 1.7));
                    c.Children.Add(CreateStrokePath("M 12 11.2 L 12 16.0", brush, 1.85));
                    Ellipse iDot = new Ellipse();
                    iDot.Width = 2.2;
                    iDot.Height = 2.2;
                    iDot.Fill = brush;
                    Canvas.SetLeft(iDot, 10.9);
                    Canvas.SetTop(iDot, 7.6);
                    c.Children.Add(iDot);
                    break;
            }
            return WrapCanvas(c, size);
        }

        public static UIElement CreateThemeIcon(ThemePreference pref, Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            if (pref == ThemePreference.Dark)
            {
                c.Children.Add(CreateStrokePath("M 14.8 4.4 A 7.6 7.6 0 1 0 19.6 15.6 A 6.2 6.2 0 1 1 14.8 4.4 Z", stroke, 1.65));
            }
            else if (pref == ThemePreference.Light)
            {
                c.Children.Add(CreateStrokePath("M 12 7.5 A 4.5 4.5 0 1 0 12 16.5 A 4.5 4.5 0 1 0 12 7.5 Z", stroke, 1.65));
                c.Children.Add(CreateStrokePath("M 12 3 L 12 4.8 M 12 19.2 L 12 21 M 3 12 L 4.8 12 M 19.2 12 L 21 12 M 5.6 5.6 L 6.9 6.9 M 17.1 17.1 L 18.4 18.4 M 18.4 5.6 L 17.1 6.9 M 6.9 17.1 L 5.6 18.4", stroke, 1.55));
            }
            else
            {
                // Half-filled contrast circle for Auto
                c.Children.Add(CreateStrokePath("M 12 4 A 8 8 0 1 0 12 20 A 8 8 0 1 0 12 4 Z", stroke, 1.65));
                c.Children.Add(CreateFillPath("M 12 4 A 8 8 0 0 1 12 20 Z", stroke));
            }
            return WrapCanvas(c, size);
        }

        public static UIElement CreateSettingsGear(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 12 8.6 A 3.4 3.4 0 1 0 12 15.4 A 3.4 3.4 0 1 0 12 8.6 Z", stroke, 1.6));
            c.Children.Add(CreateStrokePath(
                "M 19.4 13.4 L 20.8 12.6 L 20.8 11.4 L 19.4 10.6 L 18.6 8.8 L 19.2 7.3 L 18.3 6.4 L 16.8 7.0 L 15.0 6.2 L 14.2 4.8 L 13.0 4.8 L 12.2 6.2 L 10.2 6.2 L 9.4 4.8 L 8.2 4.8 L 7.4 6.2 L 5.6 7.0 L 4.1 6.4 L 3.2 7.3 L 3.8 8.8 L 3.0 10.6 L 1.6 11.4 L 1.6 12.6 L 3.0 13.4 L 3.8 15.2 L 3.2 16.7 L 4.1 17.6 L 5.6 17.0 L 7.4 17.8 L 8.2 19.2 L 9.4 19.2 L 10.2 17.8 L 12.2 17.8 L 13.0 19.2 L 14.2 19.2 L 15.0 17.8 L 16.8 17.0 L 18.3 17.6 L 19.2 16.7 L 18.6 15.2 Z",
                stroke, 1.45));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateMinimizeDash(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 6.5 12 L 17.5 12", stroke, 1.75));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateCloseCross(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 7.2 7.2 L 16.8 16.8 M 16.8 7.2 L 7.2 16.8", stroke, 1.75));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateRefreshArrow(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 19.2 12 A 7.2 7.2 0 1 1 17.1 6.9", stroke, 1.65));
            c.Children.Add(CreateStrokePath("M 17.8 3.8 L 17.6 7.4 L 14.0 7.2", stroke, 1.65));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateRestoreArrow(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 4.8 12 A 7.2 7.2 0 1 0 6.9 6.9", stroke, 1.65));
            c.Children.Add(CreateStrokePath("M 6.2 3.8 L 6.4 7.4 L 10.0 7.2", stroke, 1.65));
            c.Children.Add(CreateStrokePath("M 12 8.2 L 12 12.2 L 14.6 13.8", stroke, 1.6));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateChevron(bool up, Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath(up ? "M 6.5 14.5 L 12 9.0 L 17.5 14.5" : "M 6.5 9.5 L 12 15.0 L 17.5 9.5", stroke, 1.75));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateBackArrow(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 15.5 6.0 L 9.5 12.0 L 15.5 18.0", stroke, 1.8));
            return WrapCanvas(c, size);
        }

        public static UIElement CreateCheckmark(Brush stroke, double size)
        {
            Canvas c = NewIconCanvas();
            c.Children.Add(CreateStrokePath("M 6.0 12.5 L 10.2 16.5 L 18.2 7.8", stroke, 2.0));
            return WrapCanvas(c, size);
        }
    }
}
