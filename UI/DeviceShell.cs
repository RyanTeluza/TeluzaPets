using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace TeluzaPets.UI
{
    /// <summary>
    /// Draws the clear plastic shell and the circuit board living inside it.
    /// Content (LCD, buttons) is layered on top by MainWindow.xaml.
    /// </summary>
    public sealed class DeviceShell : FrameworkElement
    {
        /// <summary>The device at 100%: the window grows and shrinks from this size.</summary>
        public const double BaseWidth = 340;
        public const double BaseHeight = 452;

        private double _pixelsPerDip = 1;

        /// <summary>Power state of the little green LED sitting on the chip (steady when off).</summary>
        public bool PowerOn { get; set; } = true;

        private double _blinkClock;

        /// <summary>Called every frame so the LED can breathe.</summary>
        public void Advance(double dt)
        {
            _blinkClock += dt;
            InvalidateVisual();
        }

        // board inset and chip metrics, in fraction of the shell size
        private const double BoardInset = 10.5;
        private const double BoardW = 129, BoardH = 93;
        private const double ChipCx = 0.50, ChipCy = 0.626, ChipW = 0.205, ChipH = 0.066;

        /// <summary>Centre of the power LED, relative to the board's top-left corner.</summary>
        public static Point LedOnBoard => new Point(BoardW * ChipCx - BoardW * ChipW / 2 + 4.6,
                                                    BoardH * ChipCy - BoardH * ChipH / 2 + 3.6);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 80 || h < 120) return;
            _pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            var rim = Rim(w, h);
            var board = Egg(w, h, 10.5, 129, 93);

            // ---- clear plastic body (transparent in the middle, frosty at the edges)
            var glass = new LinearGradientBrush
            {
                StartPoint = new Point(0.05, 0),
                EndPoint = new Point(0.9, 1)
            };
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(48, 225, 248, 250), 0));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(8, 110, 180, 190), 0.42));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(34, 160, 220, 228), 1));
            glass.Freeze();
            dc.DrawGeometry(glass, null, rim);

            // ---- the board
            var boardFill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            boardFill.GradientStops.Add(new GradientStop(Color.FromRgb(10, 31, 33), 0));
            boardFill.GradientStops.Add(new GradientStop(Color.FromRgb(7, 22, 27), 0.55));
            boardFill.GradientStops.Add(new GradientStop(Color.FromRgb(11, 38, 34), 1));
            boardFill.Freeze();
            dc.DrawGeometry(boardFill, new Pen(Solid(90, 80, 158, 134), 1.1), board);

            dc.PushClip(board);
            DrawBoardArt(dc, w, h);

            // the power LED on the chip: bright and breathing when on, a dead grey dot when off
            double pulse = PowerOn ? 0.55 + 0.45 * Math.Sin(_blinkClock * 2.1) : 0;
            var c = new Point(w * ChipCx - w * ChipW / 2 + 4.6, h * ChipCy - h * ChipH / 2 + 3.6);
            if (PowerOn)
            {
                var halo = new RadialGradientBrush(Color.FromArgb((byte)(90 + 70 * pulse), 110, 255, 180),
                                                   Color.FromArgb(0, 110, 255, 180));
                halo.Freeze();
                dc.DrawEllipse(halo, null, c, 9, 9);
                dc.DrawEllipse(Solid((byte)(215 + 40 * pulse), 200, 255, 228), null, c, 1.45, 1.45);
                dc.DrawEllipse(null, new Pen(Solid(190, 210, 255, 230), 0.8), c, 2.1, 2.1);
            }
            else
            {
                dc.DrawEllipse(Solid(150, 46, 58, 62), new Pen(Solid(120, 140, 190, 175), 0.7), c, 1.2, 1.2);
                dc.DrawEllipse(null, new Pen(Solid(90, 150, 200, 185), 0.6), c, 2.0, 2.0);
            }

            dc.Pop();

            // board edge: inner shadow then an edge highlight
            dc.DrawGeometry(null, new Pen(Solid(95, 0, 0, 0), 6), board);
            dc.DrawGeometry(null, new Pen(Solid(78, 112, 213, 188), 1), board);

            // ---- mounting screws
            Screw(dc, w * 0.282, h * 0.064, 4.4);
            Screw(dc, w * 0.718, h * 0.064, 4.4);
            Screw(dc, w * 0.082, h * 0.630, 4.4);
            Screw(dc, w * 0.918, h * 0.630, 4.4);

            // ---- glass rim: bright top-left, cooler bottom
            var rimPen = new LinearGradientBrush
            {
                StartPoint = new Point(0.1, 0),
                EndPoint = new Point(0.8, 1)
            };
            rimPen.GradientStops.Add(new GradientStop(Color.FromArgb(235, 240, 255, 250), 0));
            rimPen.GradientStops.Add(new GradientStop(Color.FromArgb(120, 160, 226, 224), 0.5));
            rimPen.GradientStops.Add(new GradientStop(Color.FromArgb(160, 196, 240, 240), 1));
            rimPen.Freeze();
            dc.DrawGeometry(null, new Pen(rimPen, 1.6), rim);

            dc.DrawGeometry(null, new Pen(Solid(44, 255, 255, 255), 1), Egg(w, h, 4.0, 138, 100));
            dc.DrawGeometry(null, new Pen(Solid(20, 255, 255, 255), 1), Egg(w, h, 7.0, 135, 97));

            // ---- reflections across the plastic
            dc.PushClip(rim);
            var sheen = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0)
            };
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(30, 245, 255, 255), 0.5));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            sheen.Freeze();

            dc.PushTransform(new RotateTransform(-38, w * 0.28, h * 0.08));
            dc.DrawRoundedRectangle(sheen, null,
                new Rect(-w * 0.30, -h * 0.06, w * 0.95, h * 0.22), 40, 40);
            dc.Pop();

            dc.PushTransform(new RotateTransform(-38, w * 0.30, h * 0.10));
            dc.DrawRoundedRectangle(Solid(26, 255, 255, 255), null,
                new Rect(-w * 0.05, h * 0.12, w * 0.55, h * 0.035), 20, 20);
            dc.Pop();

            // bottom edge bounce light
            var bounce = new LinearGradientBrush(
                Color.FromArgb(0, 220, 250, 250), Color.FromArgb(26, 220, 250, 250), 90);
            bounce.Freeze();
            dc.DrawRectangle(bounce, null, new Rect(0, h * 0.86, w, h * 0.14));
            dc.Pop();
        }

        private void DrawBoardArt(DrawingContext dc, double w, double h)
        {
            var trace = Solid(88, 84, 201, 174);
            var traceDim = Solid(52, 62, 145, 128);
            var traceGold = Solid(130, 201, 167, 96);
            var via = Solid(190, 208, 178, 112);

            // header traces
            Trace(dc, traceDim, 1.0,
                new Point(w * 0.075, h * 0.020), new Point(w * 0.075, h * 0.075),
                new Point(w * 0.135, h * 0.105), new Point(w * 0.215, h * 0.105));
            Trace(dc, traceDim, 1.0,
                new Point(w * 0.925, h * 0.020), new Point(w * 0.925, h * 0.078),
                new Point(w * 0.865, h * 0.105), new Point(w * 0.785, h * 0.105));
            Trace(dc, trace, 1.0,
                new Point(w * 0.145, h * 0.020), new Point(w * 0.145, h * 0.052),
                new Point(w * 0.185, h * 0.075));
            Vias(dc, via, new Point(w * 0.185, h * 0.075), new Point(w * 0.075, h * 0.075),
                new Point(w * 0.865, h * 0.105), new Point(w * 0.925, h * 0.078));

            // small header parts
            Resistor(dc, w * 0.115, h * 0.060, 8, 3.4, 0);
            Resistor(dc, w * 0.885, h * 0.060, 8, 3.4, 0);
            Capacitor(dc, w * 0.205, h * 0.060, 2.9);
            Capacitor(dc, w * 0.795, h * 0.060, 2.9);

            // ---- main chip in the gap under the screen
            double cx = w * 0.50;
            double cy = h * 0.626;
            double cw = w * 0.205;
            double ch = h * 0.066;

            for (int i = 0; i < 8; i++)
            {
                double px = cx - cw / 2 + 5 + i * (cw - 10) / 7.0;
                dc.DrawRectangle(Solid(200, 197, 170, 108), null,
                    new Rect(px - 1.5, cy - ch / 2 - 3.2, 3, 3.2));
                dc.DrawRectangle(Solid(200, 197, 170, 108), null,
                    new Rect(px - 1.5, cy + ch / 2, 3, 3.2));
            }
            for (int i = 0; i < 3; i++)
            {
                double py = cy - ch / 2 + 5 + i * (ch - 10) / 2.0;
                dc.DrawRectangle(Solid(190, 191, 166, 108), null,
                    new Rect(cx - cw / 2 - 3, py - 1.5, 3, 3));
                dc.DrawRectangle(Solid(190, 191, 166, 108), null,
                    new Rect(cx + cw / 2, py - 1.5, 3, 3));
            }

            var chipBody = new LinearGradientBrush(
                Color.FromRgb(9, 18, 20), Color.FromRgb(16, 33, 34), 90);
            chipBody.Freeze();
            dc.DrawRoundedRectangle(chipBody,
                new Pen(Solid(160, 82, 140, 122), 1),
                new Rect(cx - cw / 2, cy - ch / 2, cw, ch), 2.5, 2.5);

            Label(dc, "TWST-64", 6.8, Color.FromArgb(225, 150, 231, 197),
                new Point(cx - cw / 2 + 10, cy - 7.5));

            // (the green power LED on the chip is a XAML overlay in MainWindow.xaml so it can blink)
            Label(dc, "MCU  REV.C", 5.2, Color.FromArgb(130, 130, 186, 170),
                new Point(cx - cw / 2 + 5, cy + 1.5));
            dc.DrawEllipse(Solid(230, 127, 231, 180), null,
                new Point(cx - cw / 2 + 3.6, cy - ch / 2 + 3.6), 1.7, 1.7);

            // oscillator + passives around the chip
            Crystal(dc, w * 0.325, cy, 7.5);
            Capacitor(dc, w * 0.365, cy - 5, 3.0);
            Capacitor(dc, w * 0.365, cy + 5, 3.0);
            Capacitor(dc, w * 0.635, cy - 5, 3.0);
            Capacitor(dc, w * 0.635, cy + 5, 3.0);
            Resistor(dc, w * 0.675, cy, 10, 3.6, 0);
            Resistor(dc, w * 0.298, cy + 13, 9, 3.4, 90);

            // ribbon / flex connector under the screen
            for (int i = 0; i < 9; i++)
            {
                double x = w * 0.455 + i * 3.4;
                dc.DrawLine(new Pen(i % 2 == 0
                        ? Solid(135, 197, 168, 102)
                        : Solid(70, 110, 150, 130), 3.2),
                    new Point(x, h * 0.585), new Point(x, h * 0.598));
            }
            dc.DrawRectangle(null, new Pen(Solid(120, 140, 186, 156), 1),
                new Rect(w * 0.449, h * 0.582, w * 0.102, h * 0.022));

            // traces from chip to the three button switches
            Trace(dc, trace, 1.1,
                new Point(cx - cw * 0.30, cy + ch / 2), new Point(cx - cw * 0.30, cy + ch / 2 + 8),
                new Point(w * 0.23, cy + ch / 2 + 8), new Point(w * 0.23, cy + ch / 2 + 16));
            Trace(dc, trace, 1.1,
                new Point(cx, cy + ch / 2), new Point(cx, cy + ch / 2 + 22));
            Trace(dc, trace, 1.1,
                new Point(cx + cw * 0.30, cy + ch / 2), new Point(cx + cw * 0.30, cy + ch / 2 + 8),
                new Point(w * 0.77, cy + ch / 2 + 8), new Point(w * 0.77, cy + ch / 2 + 16));
            Trace(dc, traceDim, 1,
                new Point(cx - cw / 2 - 4, cy - 4), new Point(w * 0.185, cy - 4),
                new Point(w * 0.185, h * 0.795));
            Trace(dc, traceDim, 1,
                new Point(cx + cw / 2 + 4, cy + 4), new Point(w * 0.815, cy + 4),
                new Point(w * 0.815, h * 0.795));
            Vias(dc, via,
                new Point(w * 0.185, h * 0.795), new Point(w * 0.815, h * 0.795),
                new Point(w * 0.23, cy + ch / 2 + 16), new Point(w * 0.77, cy + ch / 2 + 16));

            // switch footprints beneath the clear button caps
            SwitchFootprint(dc, w * 0.2308, h * 0.735);
            SwitchFootprint(dc, w * 0.5000, h * 0.735);
            SwitchFootprint(dc, w * 0.7692, h * 0.735);

            // components in the gaps between buttons
            Resistor(dc, w * 0.365, h * 0.718, 9, 3.4, 90);
            Resistor(dc, w * 0.635, h * 0.742, 9, 3.4, 90);
            Capacitor(dc, w * 0.360, h * 0.770, 2.8);
            Capacitor(dc, w * 0.640, h * 0.770, 2.8);
            Resistor(dc, w * 0.118, h * 0.800, 9, 3.2, 0);
            Resistor(dc, w * 0.882, h * 0.800, 9, 3.2, 0);

            // battery and crystal in the chin
            Battery(dc, w * 0.155, h * 0.876, 13.5);
            Crystal(dc, w * 0.845, h * 0.873, 8.5);

            // silkscreen: kept clear of the music switch sitting under the menu cap
            Label(dc, "TELUZAPETS", 5.6, Color.FromArgb(120, 130, 200, 180),
                new Point(w * 0.542, h * 0.876));
            Label(dc, "PCB-01  REV.C", 4.9, Color.FromArgb(90, 130, 200, 180),
                new Point(w * 0.542, h * 0.889));
            Label(dc, "SN 00128", 4.9, Color.FromArgb(80, 130, 200, 180),
                new Point(w * 0.542, h * 0.902));

            // tiny gold test pads
            foreach (var p in new[]
            {
                new Point(w * 0.50, h * 0.035),
                new Point(w * 0.45, h * 0.035),
                new Point(w * 0.55, h * 0.035)
            })
            {
                dc.DrawEllipse(traceGold, null, p, 1.6, 1.6);
            }

            // side strips: exposed copper and vias peeking past the screen
            dc.DrawLine(new Pen(Solid(90, 84, 201, 174), 1),
                new Point(w * 0.045, h * 0.33), new Point(w * 0.045, h * 0.57));
            dc.DrawLine(new Pen(Solid(90, 84, 201, 174), 1),
                new Point(w * 0.955, h * 0.33), new Point(w * 0.955, h * 0.57));
            Vias(dc, via,
                new Point(w * 0.045, h * 0.33), new Point(w * 0.045, h * 0.57),
                new Point(w * 0.955, h * 0.33), new Point(w * 0.955, h * 0.57));
        }

        // ------------------------------------------------------------------ parts
        private static void SwitchFootprint(DrawingContext dc, double x, double y)
        {
            dc.DrawEllipse(Solid(38, 214, 173, 126), null, new Point(x, y), 25.5, 25.5);
            dc.DrawEllipse(null, new Pen(Solid(105, 208, 175, 97), 1), new Point(x, y), 24, 24);
            foreach (var (dx, dy) in new[] { (-18.0, 0.0), (18.0, 0.0), (0.0, -18.0), (0.0, 18.0) })
            {
                dc.DrawEllipse(Solid(175, 201, 170, 104), null, new Point(x + dx, y + dy), 2.5, 2.5);
            }
            dc.DrawEllipse(Solid(230, 20, 27, 25), null, new Point(x, y), 13, 13);
            dc.DrawEllipse(Solid(255, 176, 188, 178), null, new Point(x, y), 9, 9);
            dc.DrawEllipse(Solid(130, 236, 249, 243), null, new Point(x - 2.5, y - 2.5), 3.2, 3.2);
        }

        private static void Resistor(DrawingContext dc, double x, double y,
            double length, double thickness, double angle)
        {
            dc.PushTransform(new RotateTransform(angle, x, y));
            dc.DrawRoundedRectangle(Solid(235, 24, 36, 38), null,
                new Rect(x - length / 2, y - thickness / 2, length, thickness), 1.2, 1.2);
            dc.DrawRectangle(Solid(210, 178, 190, 184), null,
                new Rect(x - length / 2, y - thickness / 2, 2, thickness));
            dc.DrawRectangle(Solid(210, 178, 190, 184), null,
                new Rect(x + length / 2 - 2, y - thickness / 2, 2, thickness));
            dc.Pop();
        }

        private static void Capacitor(DrawingContext dc, double x, double y, double r)
        {
            dc.DrawEllipse(Solid(210, 38, 62, 66), null, new Point(x, y), r, r);
            dc.DrawEllipse(Solid(235, 158, 196, 190), null, new Point(x, y), r * 0.62, r * 0.62);
            dc.DrawEllipse(Solid(150, 60, 88, 90), null, new Point(x, y), r * 0.22, r * 0.22);
        }

        private static void Crystal(DrawingContext dc, double x, double y, double hw)
        {
            var metal = new LinearGradientBrush(
                Color.FromRgb(176, 192, 190), Color.FromRgb(94, 112, 110), 90);
            metal.Freeze();
            dc.DrawRoundedRectangle(metal, new Pen(Solid(180, 46, 60, 58), 0.8),
                new Rect(x - hw / 2, y - hw * 0.34, hw, hw * 0.68), 2, 2);
            dc.DrawLine(new Pen(Solid(120, 232, 242, 240), 0.8),
                new Point(x - hw * 0.25, y - hw * 0.2), new Point(x - hw * 0.25, y + hw * 0.2));
        }

        private void Battery(DrawingContext dc, double x, double y, double r)
        {
            dc.DrawEllipse(Solid(130, 0, 0, 0), null, new Point(x + 1.5, y + 1.5), r + 1, r + 1);
            var disc = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.35, 0.3),
                Center = new Point(0.4, 0.35)
            };
            disc.GradientStops.Add(new GradientStop(Color.FromRgb(228, 236, 232), 0));
            disc.GradientStops.Add(new GradientStop(Color.FromRgb(154, 170, 168), 0.55));
            disc.GradientStops.Add(new GradientStop(Color.FromRgb(92, 108, 106), 1));
            disc.Freeze();
            dc.DrawEllipse(disc, new Pen(Solid(220, 66, 82, 80), 1), new Point(x, y), r, r);
            dc.DrawEllipse(null, new Pen(Solid(150, 74, 90, 88), 0.9), new Point(x, y), r * 0.72, r * 0.72);
            dc.DrawEllipse(Solid(210, 76, 90, 88), null, new Point(x, y), r * 0.15, r * 0.15);
            Label(dc, "+", 6.5, Color.FromArgb(170, 40, 52, 52),
                new Point(x + r * 0.36, y - r * 0.30));
        }

        private static void Screw(DrawingContext dc, double x, double y, double r)
        {
            dc.DrawEllipse(Solid(150, 3, 10, 12), null, new Point(x, y), r + 2, r + 2);
            dc.DrawEllipse(Solid(255, 160, 178, 174), new Pen(Solid(190, 52, 68, 66), 1),
                new Point(x, y), r, r);
            dc.DrawEllipse(Solid(100, 220, 234, 230), null,
                new Point(x - r * 0.25, y - r * 0.28), r * 0.45, r * 0.45);
            dc.DrawLine(new Pen(Solid(210, 40, 54, 52), 1.2),
                new Point(x - r * 0.58, y + r * 0.20), new Point(x + r * 0.58, y - r * 0.20));
        }

        // ------------------------------------------------------------------ helpers
        private static void Trace(DrawingContext dc, Brush brush, double thickness, params Point[] points)
        {
            if (points.Length < 2) return;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(points[0], false, false);
                for (int i = 1; i < points.Length; i++) c.LineTo(points[i], true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(brush, thickness), g);
        }

        private static void Vias(DrawingContext dc, Brush brush, params Point[] points)
        {
            foreach (var p in points)
            {
                dc.DrawEllipse(brush, null, p, 2.0, 2.0);
                dc.DrawEllipse(Solid(220, 8, 24, 24), null, p, 0.9, 0.9);
            }
        }

        private void Label(DrawingContext dc, string text, double size, Color color, Point at)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            var ft = new FormattedText(
                text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Consolas"), FontStyles.Normal,
                    FontWeights.Normal, FontStretches.Normal),
                size, brush, _pixelsPerDip);
            dc.DrawText(ft, at);
        }

        private static SolidColorBrush Solid(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        /// <summary>The outer plastic silhouette, for anything that has to fit inside the shell.</summary>
        public static Geometry Rim(double w, double h) => Egg(w, h, 0.8, 142, 104);

        private static Geometry Egg(double w, double h, double inset, double topR, double botR) =>
            EggShape(inset, inset, w - inset, h - inset, topR, botR);

        /// <summary>The same egg outline, drawn between explicit bounds, so a screen can be cut to follow it.</summary>
        public static Geometry EggShape(double l, double t, double r, double b, double topR, double botR)
        {
            topR = Math.Min(topR, Math.Min((r - l) / 2, (b - t) / 2));
            botR = Math.Min(botR, Math.Min((r - l) / 2, (b - t) / 2));

            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(l + topR, t), true, true);
                c.LineTo(new Point(r - topR, t), true, false);
                c.ArcTo(new Point(r, t + topR), new Size(topR, topR), 0,
                    false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(r, b - botR), true, false);
                c.ArcTo(new Point(r - botR, b), new Size(botR, botR), 0,
                    false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(l + botR, b), true, false);
                c.ArcTo(new Point(l, b - botR), new Size(botR, botR), 0,
                    false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(l, t + topR), true, false);
                c.ArcTo(new Point(l + topR, t), new Size(topR, topR), 0,
                    false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }
    }
}