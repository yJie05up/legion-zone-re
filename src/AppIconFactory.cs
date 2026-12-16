using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace LegionModeControl
{
    public static class AppIconFactory
    {
        public static byte[] BuildIcoBytes()
        {
            int[] smallSizes = new int[] { 16, 24, 32, 48 };
            List<NativeInterop.IconBgraFrame> frames = new List<NativeInterop.IconBgraFrame>(smallSizes.Length);
            for (int i = 0; i < smallSizes.Length; i++)
            {
                int sz = smallSizes[i];
                using (Bitmap bmp = RenderEmblemBitmap(sz, null))
                {
                    frames.Add(ExtractBgraFrame(bmp));
                }
            }

            byte[] png256;
            using (Bitmap bmp256 = RenderEmblemBitmap(256, null))
            using (MemoryStream ms = new MemoryStream())
            {
                bmp256.Save(ms, ImageFormat.Png);
                png256 = ms.ToArray();
            }

            return NativeInterop.BuildMultiResIcoFromBgraFrames(frames, png256);
        }

        public static void SaveIcoFile(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            byte[] bytes = BuildIcoBytes();
            string temp = full + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(full))
            {
                File.Delete(full);
            }
            File.Move(temp, full);
        }

        public static System.Windows.Media.ImageSource CreateWpfWindowIcon()
        {
            using (Bitmap bmp = RenderEmblemBitmap(64, null))
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                ms.Position = 0;

                System.Windows.Media.Imaging.BitmapImage img = new System.Windows.Media.Imaging.BitmapImage();
                img.BeginInit();
                img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                img.StreamSource = ms;
                img.EndInit();
                if (img.CanFreeze) img.Freeze();
                return img;
            }
        }

        public static Icon CreateTrayIcon(uint? activeMode, bool isError)
        {
            Color? pipColor = null;
            if (isError)
            {
                pipColor = Color.FromArgb(255, 255, 69, 58);
            }
            else if (activeMode.HasValue)
            {
                switch (activeMode.Value)
                {
                    case 1: pipColor = Color.FromArgb(255, 10, 132, 255); break;
                    case 2: pipColor = Color.FromArgb(255, 48, 209, 88); break;
                    case 3: pipColor = Color.FromArgb(255, 255, 159, 10); break;
                    case 224: pipColor = Color.FromArgb(255, 255, 69, 58); break;
                    default: pipColor = Color.FromArgb(255, 191, 90, 242); break;
                }
            }

            List<NativeInterop.IconBgraFrame> frames = new List<NativeInterop.IconBgraFrame>(2);
            using (Bitmap bmp16 = RenderEmblemBitmap(16, pipColor))
            {
                frames.Add(ExtractBgraFrame(bmp16));
            }
            using (Bitmap bmp32 = RenderEmblemBitmap(32, pipColor))
            {
                frames.Add(ExtractBgraFrame(bmp32));
            }

            byte[] icoBytes = NativeInterop.BuildMultiResIcoFromBgraFrames(frames, null);
            using (MemoryStream ms = new MemoryStream(icoBytes))
            {
                return new Icon(ms);
            }
        }

        private static NativeInterop.IconBgraFrame ExtractBgraFrame(Bitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            Rectangle rect = new Rectangle(0, 0, w, h);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] pixels = new byte[w * h * 4];
                if (data.Stride == w * 4)
                {
                    Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                }
                else
                {
                    for (int y = 0; y < h; y++)
                    {
                        IntPtr rowPtr = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
                        Marshal.Copy(rowPtr, pixels, y * w * 4, w * 4);
                    }
                }
                return new NativeInterop.IconBgraFrame(w, h, pixels);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private static Bitmap RenderEmblemBitmap(int size, Color? statusPipColor)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float pad = Math.Max(1.0f, size * 0.06f);
                float boxSize = size - pad * 2f;
                float radius = boxSize * 0.24f;
                RectangleF cardRect = new RectangleF(pad, pad, boxSize, boxSize);

                using (GraphicsPath bgPath = CreateRoundedRect(cardRect, radius))
                {
                    using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                        cardRect,
                        Color.FromArgb(255, 44, 44, 48),
                        Color.FromArgb(255, 22, 22, 25),
                        LinearGradientMode.Vertical))
                    {
                        g.FillPath(bgBrush, bgPath);
                    }

                    // Inner subtle rim
                    float rimWidth = Math.Max(1.0f, size * 0.03f);
                    using (Pen rimPen = new Pen(Color.FromArgb(62, 255, 255, 255), rimWidth))
                    {
                        g.DrawPath(rimPen, bgPath);
                    }
                }

                // Normalized 24x24 design space scaled into emblem
                GraphicsState state = g.Save();
                g.TranslateTransform(pad, pad);
                float scale = boxSize / 24.0f;
                g.ScaleTransform(scale, scale);

                // Precision hexagon frame
                PointF[] hex = new PointF[]
                {
                    new PointF(12.0f, 3.6f),
                    new PointF(19.3f, 7.8f),
                    new PointF(19.3f, 16.2f),
                    new PointF(12.0f, 20.4f),
                    new PointF(4.7f, 16.2f),
                    new PointF(4.7f, 7.8f)
                };
                using (Pen hexPen = new Pen(Color.FromArgb(220, 225, 225, 232), 1.65f))
                {
                    hexPen.LineJoin = LineJoin.Round;
                    g.DrawPolygon(hexPen, hex);
                }

                // Stylized Legion L stroke in Apple System Blue -> Cyan
                using (LinearGradientBrush lBrush = new LinearGradientBrush(
                    new PointF(8f, 7f),
                    new PointF(16f, 17f),
                    Color.FromArgb(255, 56, 189, 248),
                    Color.FromArgb(255, 10, 132, 255)))
                using (Pen lPen = new Pen(lBrush, 2.35f))
                {
                    lPen.StartCap = LineCap.Round;
                    lPen.EndCap = LineCap.Round;
                    lPen.LineJoin = LineJoin.Round;
                    g.DrawLines(lPen, new PointF[]
                    {
                        new PointF(9.2f, 7.8f),
                        new PointF(9.2f, 15.6f),
                        new PointF(15.6f, 15.6f)
                    });
                }

                // Precision performance spark dot (Crimson)
                using (SolidBrush sparkBrush = new SolidBrush(Color.FromArgb(255, 255, 69, 58)))
                {
                    g.FillEllipse(sparkBrush, 13.0f, 7.2f, 3.4f, 3.4f);
                }

                g.Restore(state);

                // Optional tray status pip at bottom-right
                if (statusPipColor.HasValue)
                {
                    float pipD = size * 0.34f;
                    float pipX = size - pipD - 1.0f;
                    float pipY = size - pipD - 1.0f;
                    using (SolidBrush cutout = new SolidBrush(Color.FromArgb(255, 20, 20, 22)))
                    {
                        g.FillEllipse(cutout, pipX - 1.2f, pipY - 1.2f, pipD + 2.4f, pipD + 2.4f);
                    }
                    using (SolidBrush pipBrush = new SolidBrush(statusPipColor.Value))
                    {
                        g.FillEllipse(pipBrush, pipX, pipY, pipD, pipD);
                    }
                }
            }
            return bmp;
        }

        private static GraphicsPath CreateRoundedRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
