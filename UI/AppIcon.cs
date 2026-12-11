using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace TeluzaPets.UI
{
    /// <summary>
    /// The Teluza Pets mark: the handheld itself. A clear plastic case over a teal circuit board,
    /// with the little buddy on the LCD and its green power light glowing on the chip.
    /// Everything is drawn from the same shapes and colours as the in-game device, so the icon
    /// never drifts away from the product it represents.
    /// </summary>
    public static class AppIcon
    {
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        // the palette of the device shell and LCD
        private static readonly Color Plastic = Color.FromArgb(0x10, 0xB3, 0x9E);
        private static readonly Color CaseTop = Color.FromArgb(0x5A, 0x9A, 0x8E);
        private static readonly Color CaseBottom = Color.FromArgb(0x07, 0x22, 0x1F);
        private static readonly Color Board = Color.FromArgb(0x0E, 0x3B, 0x33);
        private static readonly Color Trace = Color.FromArgb(0x1F, 0x6B, 0x58);
        private static readonly Color Chip = Color.FromArgb(0x16, 0x1E, 0x24);
        private static readonly Color ChipPin = Color.FromArgb(0xC7, 0xA2, 0x6B);
        private static readonly Color Lcd = Color.FromArgb(0x07, 0x0F, 0x12);
        private static readonly Color Glass = Color.FromArgb(0x2E, 0x7F, 0x74);
        private static readonly Color Power = Color.FromArgb(0x8C, 0xFF, 0xC9);
        private static readonly Color Buddy = Color.FromArgb(0xFF, 0xC4, 0x9B);
        private static readonly Color BuddyBelly = Color.FromArgb(0xFF, 0xEA, 0xD6);
        private static readonly Color BuddyAccent = Color.FromArgb(0xE8, 0x8B, 0x5E);
        private static readonly Color Eye = Color.FromArgb(0x14, 0x2A, 0x22);

        /// <summary>A multi-size Windows icon (16, 24, 32, 48, 64, 128 and 256 px).</summary>
        public static Icon Create()
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var blobs = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using var frame = Draw(sizes[i]);
                blobs[i] = PngOf(frame);
            }
            return FromImageBlobs(blobs);
        }

        /// <summary>Writes the multi-size icon file used as the exe's Windows icon.</summary>
        public static void SaveIco(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var blobs = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using var frame = Draw(sizes[i]);
                blobs[i] = PngOf(frame);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            using var ms = new MemoryStream();
            WriteIco(ms, blobs);
            File.WriteAllBytes(path, ms.ToArray());
        }

        /// <summary>Renders the icon to a PNG (the preview used in the About tab).</summary>
        public static void SavePng(int size, string path)
        {
            using var bmp = Draw(size);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            using var fs = File.Create(path);
            fs.Write(PngOf(bmp));
        }

        public static System.Windows.Media.ImageSource ToImageSource(Icon icon)
        {
            return Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }

        // ------------------------------------------------------------------ drawing
        private static Bitmap Draw(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                // draw big, then step down: the artwork scales cleanly into 16px
                const int Ss = 4;
                int baseSize = System.Math.Max(size, 32) * Ss;
                using (var big = new Bitmap(baseSize, baseSize, PixelFormat.Format32bppArgb))
                {
                    using (var bg = Graphics.FromImage(big))
                    {
                        bg.SmoothingMode = SmoothingMode.AntiAlias;
                        bg.CompositingQuality = CompositingQuality.HighQuality;
                        bg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        bg.Clear(Color.Transparent);
                        PaintDevice(bg, new RectangleF(0, 0, baseSize, baseSize));
                    }
                    g.DrawImage(big, new Rectangle(0, 0, size, size),
                        new Rectangle(0, 0, baseSize, baseSize), GraphicsUnit.Pixel);
                }
            }
            return bmp;
        }

        /// <summary>Normalised layout of the handheld, in units of a 256px canvas.</summary>
        private static void PaintDevice(Graphics g, RectangleF box)
        {
            float u = box.Width / 256f;
            float X(float v) => box.X + v * u;
            float Y(float v) => box.Y + v * u;
            RectangleF R(float x, float y, float w, float h) => new(X(x), Y(y), w * u, h * u);

            // coverage outline of the plastic (a soft teal edge so it reads on any background)
            using (var path = CasePath(box, u))
            {
                using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                {
                    g.TranslateTransform(0, 3 * u);
                    g.FillPath(shadow, path);
                    g.TranslateTransform(0, -3 * u);
                }
                using (var edge = new Pen(Plastic, System.Math.Max(1.6f * u, 1f)) { Alignment = PenAlignment.Center })
                {
                    g.DrawPath(edge, path);
                }
                using (var glass = new LinearGradientBrush(box,
                           Color.FromArgb(255, CaseTop.R, CaseTop.G, CaseTop.B),
                           Color.FromArgb(255, CaseBottom.R, CaseBottom.G, CaseBottom.B), 90f))
                {
                    g.FillPath(glass, path);
                }
                using (var sheen = new LinearGradientBrush(box, Color.FromArgb(64, 255, 255, 255),
                           Color.FromArgb(0, 255, 255, 255), 90f))
                {
                    g.FillPath(sheen, path);
                }
            }

            // circuit board seen through the case
            var board = R(30, 24, 196, 208);
            using (var b = new SolidBrush(Board)) g.FillRectangle(b, board);
            float thickness = System.Math.Max(2f * u, 0.7f);
            using (var p = new Pen(Trace, thickness))
            {
                foreach (var seg in new[]
                {
                    new RectangleF(30, 44, 196, 0), new RectangleF(30, 216, 196, 0),
                    new RectangleF(48, 24, 0, 76), new RectangleF(112, 24, 0, 58),
                    new RectangleF(158, 24, 0, 58), new RectangleF(208, 24, 0, 76),
                    new RectangleF(30, 132, 62, 76), new RectangleF(176, 140, 50, 66),
                })
                {
                    g.DrawLine(p, X(seg.X), Y(seg.Y), X(seg.Right), Y(seg.Bottom));
                }
            }

            // the chip, and its power light
            var chip = R(94, 168, 68, 24);
            using (var pin = new SolidBrush(ChipPin))
            using (var pinPen = new Pen(ChipPin, System.Math.Max(1.4f * u, 0.5f)))
            {
                for (int i = 0; i < 6; i++)
                {
                    float px = chip.X + (8 + i * 10) * u;
                    g.DrawLine(pinPen, px, chip.Y - 3 * u, px, chip.Y);
                    g.DrawLine(pinPen, px, chip.Bottom, px, chip.Bottom + 3 * u);
                }
                using (var c = new SolidBrush(Chip)) g.FillRectangle(c, chip);
            }
            using (var halo = new GraphicsPath())
            {
                var centre = new PointF(X(106), Y(180));
                float radius = 13 * u;
                var e = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
                halo.AddEllipse(e);
                using (var glow = new PathGradientBrush(halo)
                       {
                           CenterColor = Color.FromArgb(150, Power),
                           SurroundColors = new[] { Color.FromArgb(0, Power) },
                           CenterPoint = centre,
                       })
                {
                    g.FillPath(glow, halo);
                }
            }
            using (var light = new SolidBrush(Power))
            {
                g.FillEllipse(light, R(102, 176, 8, 8));
            }

            // the buddy, on the glass
            var lcd = R(44, 34, 168, 104);
            using (var scr = new SolidBrush(Lcd)) g.FillRectangle(scr, lcd);
            using (var shine = new LinearGradientBrush(lcd, Color.FromArgb(46, Glass),
                       Color.FromArgb(0, Glass), 60f))
            {
                g.FillRectangle(shine, lcd);
            }

            using (var body = new SolidBrush(Buddy))
            using (var belly = new SolidBrush(BuddyBelly))
            using (var accent = new SolidBrush(BuddyAccent))
            using (var eye = new SolidBrush(Eye))
            {
                // ears
                g.FillPolygon(body, new[]
                {
                    new PointF(X(104), Y(62)), new PointF(X(104), Y(30)), new PointF(X(140), Y(52)),
                });
                g.FillPolygon(body, new[]
                {
                    new PointF(X(152), Y(62)), new PointF(X(152), Y(30)), new PointF(X(116), Y(52)),
                });
                // curl of a tail
                g.FillEllipse(body, R(178, 92, 16, 16));
                g.FillEllipse(accent, R(184, 98, 6, 6));
                // head and belly
                g.FillEllipse(body, R(84, 40, 88, 84));
                g.FillEllipse(belly, R(106, 92, 44, 26));
                // eyes, with a spark
                g.FillEllipse(eye, R(106, 70, 15, 18));
                g.FillEllipse(eye, R(135, 70, 15, 18));
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillEllipse(white, R(110, 73, 5, 5));
                    g.FillEllipse(white, R(139, 73, 5, 5));
                }
                using (var smile = new Pen(Eye, System.Math.Max(2.2f * u, 0.6f))
                       { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(smile, R(119, 92, 18, 12), 20, 140);
                }
            }

            // the three buttons of the case
            foreach (var (bx, by) in new[] { (80f, 232f), (128f, 232f), (176f, 232f) })
            {
                using (var cap = new SolidBrush(Color.FromArgb(255, 0x1B, 0x30, 0x2E)))
                using (var rim = new Pen(Color.FromArgb(150, 0xB9, 0xE6, 0xDF), System.Math.Max(1.2f * u, 0.5f)))
                {
                    g.FillEllipse(cap, R(bx - 15, by - 15, 30, 30));
                    g.DrawEllipse(rim, R(bx - 15, by - 15, 30, 30));
                }
            }
        }

        private static GraphicsPath CasePath(RectangleF box, float u)
        {
            float X(float v) => box.X + v * u;
            float Y(float v) => box.Y + v * u;
            // rounded pod: wide shoulders, straight sides, soft base
            float x0 = X(12), x1 = X(244), y0 = Y(14), y1 = Y(244);
            float shoulder = 62 * u, side = 26 * u, baseR = 54 * u;
            var p = new GraphicsPath();
            p.AddArc(new RectangleF(x0, y0, 2 * shoulder, 2 * shoulder), 180, 90);
            p.AddLine(new PointF(X(12) + shoulder, y0), new PointF(x1 - shoulder, y0));
            p.AddArc(new RectangleF(x1 - 2 * shoulder, y0, 2 * shoulder, 2 * shoulder), 270, 90);
            p.AddLine(new PointF(x1, y0 + shoulder), new PointF(x1, y1 - baseR));
            p.AddArc(new RectangleF(x1 - 2 * baseR, y1 - 2 * baseR, 2 * baseR, 2 * baseR), 0, 90);
            p.AddLine(new PointF(x1 - baseR, y1), new PointF(x0 + baseR, y1));
            p.AddArc(new RectangleF(x0, y1 - 2 * baseR, 2 * baseR, 2 * baseR), 90, 90);
            p.AddLine(new PointF(x0, y1 - baseR), new PointF(x0, y0 + shoulder));
            p.CloseFigure();
            return p;
        }

        // ------------------------------------------------------------------ containers
        private static byte[] PngOf(Bitmap bmp)
        {
            using var ms = new MemoryStream();
            if (Environment.OSVersion.Version.Major >= 6)
            {
                // PNG payloads let one file hold 256px artwork; older Windows needs BMP entries
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
            return BmpOf(bmp);
        }

        /// <summary>Classic 32-bit DIB payload, used inside .ico files for pre-Vista Windows.</summary>
        private static byte[] BmpOf(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);
            bw.Write(40);            // biSize
            bw.Write(w);             // biWidth
            bw.Write(h * 2);         // biHeight (image + mask)
            bw.Write((short)1);      // biPlanes
            bw.Write((short)32);     // biBitCount
            bw.Write(0);             // biCompression
            bw.Write(w * h * 4);     // biSizeImage
            bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = 0; x < w; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    bw.Write(c.B); bw.Write(c.G); bw.Write(c.R); bw.Write(c.A);
                }
            }
            int stride = ((w + 31) / 32) * 4;
            for (int y = h - 1; y >= 0; y--)
            {
                for (int xb = 0; xb < stride; xb++)
                {
                    byte bits = 0;
                    for (int bit = 0; bit < 8; bit++)
                    {
                        int x = xb * 8 + bit;
                        if (x < w && bmp.GetPixel(x, y).A == 0) bits |= (byte)(0x80 >> bit);
                    }
                    bw.Write(bits);
                }
            }
            bw.Flush();
            return ms.ToArray();
        }

        /// <summary>Builds a .ico file in memory from PNG-encoded images (Vista+ icon format).</summary>
        private static Icon FromImageBlobs(byte[][] blobs)
        {
            using var ms = new MemoryStream();
            WriteIco(ms, blobs);
            ms.Position = 0;
            return new Icon(ms);
        }

        private static void WriteIco(Stream ms, byte[][] blobs)
        {
            using var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true);
            w.Write((ushort)0); // reserved
            w.Write((ushort)1); // type: icon
            w.Write((ushort)blobs.Length);
            int offset = 6 + 16 * blobs.Length;
            foreach (var blob in blobs)
            {
                // the size is read back from each PNG header
                int size = (blob[16] << 24) | (blob[17] << 16) | (blob[18] << 8) | blob[19];
                w.Write((byte)(size >= 256 ? 0 : size));
                w.Write((byte)(size >= 256 ? 0 : size));
                w.Write((byte)0); // palette
                w.Write((byte)0); // reserved
                w.Write((ushort)1); // planes
                w.Write((ushort)32); // bpp
                w.Write(blob.Length);
                w.Write(offset);
                offset += blob.Length;
            }
            foreach (var blob in blobs) w.Write(blob);
            w.Flush();
        }
    }
}