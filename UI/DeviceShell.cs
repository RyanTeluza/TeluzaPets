using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace TeluzaPets.UI
{
    /// <summary>The fixed scatter of the starlight headliner, shared by the shell and its preview tile.</summary>
    internal static class StarField
    {
        /// <summary>Across the cabin.</summary>
        internal static readonly double[] U =
        {
            0.113, 0.268, 0.402, 0.518, 0.671, 0.792, 0.881, 0.191, 0.337, 0.463, 0.604, 0.733, 0.842, 0.945,
            0.058, 0.229, 0.386, 0.512, 0.649, 0.714, 0.878, 0.152, 0.296, 0.438, 0.575, 0.688, 0.806, 0.922,
            0.071, 0.353, 0.497, 0.631, 0.764, 0.899, 0.178, 0.415, 0.559, 0.702
        };

        /// <summary>Along the roof, so the lights sit in a band rather than over the whole cabin.</summary>
        internal static readonly double[] V =
        {
            0.062, 0.118, 0.081, 0.145, 0.094, 0.058, 0.132, 0.206, 0.171, 0.228, 0.196, 0.152, 0.238, 0.104,
            0.286, 0.312, 0.268, 0.341, 0.296, 0.285, 0.352, 0.384, 0.421, 0.366, 0.438, 0.402, 0.455, 0.318,
            0.470, 0.505, 0.562, 0.618, 0.664, 0.712, 0.758, 0.806, 0.852, 0.898
        };

        /// <summary>A real fibre-optic roof has a wide spread: a few bright fibres, most faint.</summary>
        internal static readonly double[] B =
        {
            1.00, 0.55, 0.82, 0.40, 0.95, 0.48, 0.72, 0.35, 0.88, 0.62, 0.44, 0.98, 0.52, 0.78, 0.38,
            0.66, 0.90, 0.46, 0.84, 0.58, 0.42, 0.96, 0.70, 0.50, 0.86, 0.36, 0.74, 0.56, 0.92, 0.60,
            0.80, 0.45, 0.68, 0.54, 0.76, 0.94, 0.48, 0.64
        };

        /// <summary>A slight warm/cool drift: fibre-optic roofs are tuned warm-white, but scatter reads cool.</summary>
        internal static readonly double[] Hue =
        {
            0.00, 0.18, -0.12, 0.22, 0.05, -0.20, 0.10, 0.28, 0.02, -0.08, 0.15, 0.07, -0.18, 0.12,
            0.24, -0.05, 0.09, -0.22, 0.14, 0.03, 0.20, -0.10, 0.11, -0.15, 0.06, 0.26, -0.02, 0.16,
            -0.14, 0.08, 0.19, -0.06, 0.13, -0.24, 0.04, 0.22, -0.16, 0.01
        };
    }
    /// <summary>
    /// A small picture of the case itself, for the settings picker: the same silhouettes the real
    /// shell is built from, shrunk into a tile.
    /// </summary>
    public sealed class ShellSwatch : FrameworkElement
    {
        public string Skin { get; set; } = "clear";

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 20) return;
            var rim = DeviceShell.Rim(w, h);

            if (Skin == "starlight")
            {
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(16, 17, 21)), null, rim);

                var glow = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.3),
                    GradientOrigin = new Point(0.5, 0.3),
                    RadiusX = 0.62,
                    RadiusY = 0.5
                };
                glow.GradientStops.Add(new GradientStop(Color.FromArgb(60, 198, 208, 235), 0));
                glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
                glow.Freeze();
                dc.DrawGeometry(glow, null, rim);

                dc.PushClip(rim);
                for (int i = 0; i < StarField.U.Length; i++)
                {
                    double x = StarField.U[i] * w, y = StarField.V[i] * h * 0.8 + h * 0.04;
                    double p = StarField.B[i];
                    var halo = new RadialGradientBrush
                    {
                        Center = new Point(x, y),
                        GradientOrigin = new Point(x, y),
                        RadiusX = 1.2 + p * 2.4,
                        RadiusY = 1.2 + p * 2.4
                    };
                    halo.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(200 * p), 240, 246, 255), 0));
                    halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, 240, 246, 255), 1));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, new Point(x, y), 1.2 + p * 2.4, 1.2 + p * 2.4);
                    var core = new SolidColorBrush(Color.FromArgb((byte)(255 * p), 255, 255, 255));
                    core.Freeze();
                    dc.DrawEllipse(core, null, new Point(x, y), 0.35 + p * 0.5, 0.35 + p * 0.5);
                }
                dc.Pop();
            }
            else
            {
                // clear plastic: the board shows through
                var glass = new LinearGradientBrush(
                    Color.FromArgb(44, 225, 248, 250), Color.FromArgb(26, 160, 220, 228), 90);
                glass.Freeze();
                dc.DrawGeometry(glass, null, rim);

                var board = DeviceShell.EggShape(w * 0.3, h * 0.34, w * 0.7, h * 0.66, 14, 10);
                var boardFill = new LinearGradientBrush(Color.FromRgb(10, 31, 33), Color.FromRgb(11, 38, 34), 45);
                boardFill.Freeze();
                dc.DrawGeometry(boardFill, new Pen(new SolidColorBrush(Color.FromArgb(90, 80, 158, 134)), 0.7), board);
            }

            var rimPen = new SolidColorBrush(Color.FromArgb(170, 214, 228, 240));
            rimPen.Freeze();
            dc.DrawGeometry(null, new Pen(rimPen, 1.1), rim);
        }
    }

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

        /// <summary>Which finish the case has. "clear" is the see-through plastic, "starlight" the lit headliner.</summary>
        public string Skin { get; set; } = "clear";

        /// <summary>How far the starlight headliner turns up, 0..1. Comes from the night setting at draw time.</summary>
        public double StarBrightness { get; set; } = 1;

        /// <summary>The colour the case is dyed. "#FFFFFF" leaves the plastic as it is.</summary>
        public string Tint { get; set; } = "#FFFFFF";

        /// <summary>
        /// How strongly the case takes the dye, 0..1. At 0 the plastic stays see-through; at 1 it is a
        /// solid colour and you can no longer see through it to the desk behind.
        /// </summary>
        public double TintStrength { get; set; } = 0;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 80 || h < 120) return;
            _pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            var rim = Rim(w, h);
            var board = Egg(w, h, 10.5, 97, 93);

            if (Skin == "starlight")
            {
                DrawStarlight(dc, w, h, rim);
                DrawEngraving(dc, w, h);
                return;
            }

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

            // ---- the dye. A tinted case is still plastic, so the light still plays across it:
            // it is darkest at the edges and lifts to let a little of the room through the middle.
            double dyeAmt = Math.Clamp(TintStrength, 0, 1);
            if (dyeAmt > 0.01)
            {
                var dye = ColorUtil.Parse(Tint, Colors.White);
                var dyed = new RadialGradientBrush
                {
                    Center = new Point(w * 0.5, h * 0.46),
                    GradientOrigin = new Point(w * 0.5, h * 0.42),
                    RadiusX = w * 0.72,
                    RadiusY = h * 0.80
                };
                dyed.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(dyeAmt * 150), dye.R, dye.G, dye.B), 0));
                dyed.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(dyeAmt * 205), dye.R, dye.G, dye.B), 0.55));
                dyed.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(dyeAmt * 246), dye.R, dye.G, dye.B), 1));
                dyed.Freeze();
                dc.DrawGeometry(dyed, null, rim);

                // a moulding crease where the plastic catches the light, so a solid case still reads as plastic
                dc.PushClip(rim);
                var crease = ColorUtil.WithAlpha(ColorUtil.Shade(dye, 0.35), (byte)(dyeAmt * 120));
                dc.DrawGeometry(null, new Pen(crease, 1.2), Egg(w, h, 5.5, 111, 99));
                dc.Pop();
            }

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

            // ---- brand engraving on the top of the case
            DrawEngraving(dc, w, h);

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
                new Rect(-w * 0.34, -h * 0.30, w * 1.05, h * 0.46), 40, 40);
            dc.Pop();

            dc.PushTransform(new RotateTransform(-38, w * 0.30, h * 0.10));
            dc.DrawRoundedRectangle(Solid(26, 255, 255, 255), null,
                new Rect(-w * 0.08, h * 0.06, w * 0.60, h * 0.035), 20, 20);
            dc.Pop();

            // bottom edge bounce light
            var bounce = new LinearGradientBrush(
                Color.FromArgb(0, 220, 250, 250), Color.FromArgb(26, 220, 250, 250), 90);
            bounce.Freeze();
            dc.DrawRectangle(bounce, null, new Rect(0, h * 0.86, w, h * 0.14));
            dc.Pop();
        }

        /// <summary>
        /// The starlight headliner, drawn as light rather than as dots: each star is a tiny hot core,
        /// a soft halo that falls off faster than a plain gradient, and a long faint spike where light
        /// catches the hairs of the fabric. The whole thing is masked by the cabin so the lights sit
        /// in a real interior instead of on a flat panel.
        /// </summary>
        private void DrawStarlight(DrawingContext dc, double w, double h, Geometry rim)
        {
            double bright = Math.Clamp(StarBrightness, 0.25, 1);

            // ---- the roof: brushed dark headliner, dusted with a fine weave too small to read as lines
            var cabin = new LinearGradientBrush
            {
                StartPoint = new Point(0.3, 0),
                EndPoint = new Point(0.65, 1)
            };
            cabin.GradientStops.Add(new GradientStop(Color.FromRgb(20, 22, 29), 0));
            cabin.GradientStops.Add(new GradientStop(Color.FromRgb(27, 29, 38), 0.5));
            cabin.GradientStops.Add(new GradientStop(Color.FromRgb(17, 19, 26), 1));
            cabin.Freeze();
            dc.DrawGeometry(cabin, null, rim);
            dc.PushClip(rim);

            // ---- the light the roof itself throws: a broad wash that falls off from the centre
            var ambient = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.22),
                GradientOrigin = new Point(0.5, 0.2),
                RadiusX = 0.95,
                RadiusY = 0.95
            };
            ambient.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(86 * bright), 196, 208, 240), 0));
            ambient.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(54 * bright), 168, 184, 220), 0.34));
            ambient.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(30 * bright), 146, 164, 208), 0.66));
            ambient.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(12 * bright), 128, 148, 196), 1));
            ambient.Freeze();
            dc.DrawRectangle(ambient, null, new Rect(0, 0, w, h));

            // the fine dust: many tiny fibres, each with a hairline dropping from it so the roof
            // reads as fabric with light suspended in it rather than as dots painted on a wall
            for (int i = 0; i < 420; i++)
            {
                double u = (i * 0.61803398875) % 1.0;
                // two independent strides so the scatter covers the whole cabin with no seam or fold
                double v = ((i * 0.3711) % 1.0);
                double x = u * w, y = (0.012 + v * 0.965) * h;
                double fp = (0.18 + 0.52 * ((i * 0.7321) % 1.0) * ((i * 0.4177) % 1.0)) * bright;

                double mr = 2.0 + fp * 9.0;
                var mote = new RadialGradientBrush
                {
                    Center = new Point(x, y),
                    GradientOrigin = new Point(x, y),
                    RadiusX = mr,
                    RadiusY = mr
                };
                mote.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0));
                mote.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(190 * fp + 40, 0, 230), 236, 243, 255), 0.20));
                mote.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(90 * fp, 0, 100), 220, 232, 255), 0.40));
                mote.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(30 * fp, 0, 34), 210, 224, 252), 0.66));
                mote.GradientStops.Add(new GradientStop(Color.FromArgb(0, 210, 224, 252), 1));
                mote.Freeze();
                dc.DrawEllipse(mote, null, new Point(x, y), mr, mr);
                // a solid white pip, so the fibre is a point of light rather than a smudge
                dc.DrawEllipse(Solid(255, 255, 255, 255), null, new Point(x, y), 1.05, 1.05);

                // the fibre itself: a hairline hanging down from the light
                var hair = new LinearGradientBrush(
                    Color.FromArgb((byte)Math.Clamp(90 + 80 * fp, 0, 170), 238, 244, 255),
                    Color.FromArgb(0, 226, 236, 255), 90);
                hair.Freeze();
                dc.DrawRectangle(hair, null, new Rect(x - 0.4, y + 0.8, 0.8, 2.6 + fp * 3.4));
            }

            // ---- the stars, drawn as light: halo, hot core, and a spike where a fibre catches the eye
            for (int i = 0; i < StarField.U.Length; i++)
            {
                double x = StarField.U[i] * w;
                double y = (StarField.V[i] * 0.92 + 0.02) * h;
                double power = StarField.B[i] * bright;
                double hue = StarField.Hue[i];

                // each fibre twinkles on its own slow clock, never the whole roof in step
                double drift = 0.78 + 0.22 * Math.Sin(_blinkClock * (0.35 + StarField.B[i] * 0.55) + i * 1.73);
                // and now and then one fibre fires a short bright glint, so the roof sparkles at random
                double rate = 0.10 + StarField.B[i] * 0.42;
                double phase = (_blinkClock * rate + i * 0.61803398875) % 1.0;
                double glint = phase < 0.10 ? Math.Sin(phase / 0.10 * Math.PI) : 0.0;
                power *= drift + glint * (0.85 + StarField.B[i] * 1.5);

                // warm drift: positive hue toward warm white, negative toward ice
                byte r = (byte)Math.Clamp(255 - hue * 26, 205, 255);
                byte g = (byte)Math.Clamp(249 - Math.Abs(hue) * 20, 205, 255);
                byte b = (byte)Math.Clamp(240 + hue * 30, 205, 255);

                // 1. the wide bleed the fibre throws into the fabric
                double farR = 11 + power * 22;
                var far = new RadialGradientBrush
                {
                    Center = new Point(x, y),
                    GradientOrigin = new Point(x, y),
                    RadiusX = farR,
                    RadiusY = farR * 0.92
                };
                far.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(80 * power, 0, 120), r, g, b), 0));
                far.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(34 * power, 0, 60), r, g, b), 0.40));
                far.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 1));
                far.Freeze();
                dc.DrawEllipse(far, null, new Point(x, y), farR, farR * 0.92);

                // 2. the tight halo: a real point of light stays bright most of the way out
                double haloR = 2.6 + power * 18;
                var halo = new RadialGradientBrush
                {
                    Center = new Point(x, y),
                    GradientOrigin = new Point(x, y),
                    RadiusX = haloR,
                    RadiusY = haloR
                };
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(215 * power, 0, 240), r, g, b), 0.16));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(120 * power, 0, 150), r, g, b), 0.38));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(44 * power, 0, 60), r, g, b), 0.68));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 1));
                halo.Freeze();
                dc.DrawEllipse(halo, null, new Point(x, y), haloR, haloR);

                // 3. the core: white hot in the middle, tinting at the edge
                double core = 0.9 + power * 1.2;
                dc.DrawEllipse(Solid(255, 255, 255, 255), null, new Point(x, y), core, core);

                // 4. the spike: bright stars throw a thin cross of light, as a fibre catches the eye
                if (StarField.B[i] > 0.75)
                {
                    double len = 5 + power * 20;
                    var spikeV = new LinearGradientBrush(
                        Color.FromArgb(0, r, g, b), Color.FromArgb(0, r, g, b), 90);
                    spikeV.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 0));
                    spikeV.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(190 * power, 0, 230), r, g, b), 0.5));
                    spikeV.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 1));
                    spikeV.Freeze();
                    dc.DrawRectangle(spikeV, null, new Rect(x - 0.5, y - len, 1.0, len * 2));

                    var spikeH = new LinearGradientBrush(
                        Color.FromArgb(0, r, g, b), Color.FromArgb(0, r, g, b), 0);
                    spikeH.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 0));
                    spikeH.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(120 * power, 0, 150), r, g, b), 0.5));
                    spikeH.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 1));
                    spikeH.Freeze();
                    dc.DrawRectangle(spikeH, null, new Rect(x - len * 0.7, y - 0.45, len * 1.4, 0.9));
                }
            }

            // ---- the cabin the lights hang in
            // windscreen: night sky at the front, so the roof reads as overhead
            var sky = new LinearGradientBrush(Color.FromArgb(150, 4, 7, 16), Color.FromArgb(0, 4, 7, 16), 90);
            sky.Freeze();
            dc.DrawRectangle(sky, null, new Rect(0, 0, w, h * 0.11));

            // the A-pillars sweeping down each side: this is what makes it read as a car interior
            var pillar = Solid(190, 15, 16, 21);
            var edgeL = new StreamGeometry();
            using (var c = edgeL.Open())
            {
                c.BeginFigure(new Point(-1, h * 0.70), true, true);
                c.LineTo(new Point(w * 0.062, h * 0.40), true, false);
                c.LineTo(new Point(w * 0.030, h * 0.378), true, false);
                c.LineTo(new Point(-1, h * 0.66), true, false);
            }
            edgeL.Freeze();
            dc.DrawGeometry(pillar, null, edgeL);

            var edgeR = new StreamGeometry();
            using (var c = edgeR.Open())
            {
                c.BeginFigure(new Point(w + 1, h * 0.70), true, true);
                c.LineTo(new Point(w * 0.938, h * 0.40), true, false);
                c.LineTo(new Point(w * 0.970, h * 0.378), true, false);
                c.LineTo(new Point(w + 1, h * 0.66), true, false);
            }
            edgeR.Freeze();
            dc.DrawGeometry(pillar, null, edgeR);

            // the catch-light along each pillar, where the roof light rims the trim
            var rimL = new Pen(Solid(70, 205, 215, 240), 0.9);
            dc.DrawLine(rimL, new Point(w * 0.062, h * 0.40), new Point(w * 0.030, h * 0.378));
            dc.DrawLine(rimL, new Point(w * 0.938, h * 0.40), new Point(w * 0.970, h * 0.378));

            // the rear-view mirror, hanging where it always does
            dc.DrawLine(new Pen(Solid(120, 40, 44, 52), 2.2), new Point(w * 0.5, h * 0.018), new Point(w * 0.5, h * 0.052));
            var mirror = new StreamGeometry();
            using (var c = mirror.Open())
            {
                c.BeginFigure(new Point(w * 0.5 - w * 0.085, h * 0.050), true, true);
                c.LineTo(new Point(w * 0.5 + w * 0.085, h * 0.050), true, false);
                c.LineTo(new Point(w * 0.5 + w * 0.062, h * 0.098), true, false);
                c.LineTo(new Point(w * 0.5 - w * 0.062, h * 0.098), true, false);
            }
            mirror.Freeze();
            var mirrorFill = new LinearGradientBrush(Color.FromArgb(190, 26, 30, 38), Color.FromArgb(150, 17, 20, 27), 90);
            mirrorFill.Freeze();
            dc.DrawGeometry(mirrorFill, new Pen(Solid(200, 52, 58, 70), 1), mirror);

            // warm spill from the dash, catching the underside of the roof
            var spill = new LinearGradientBrush(
                Color.FromArgb(0, 0, 0, 0), Color.FromArgb((byte)Math.Clamp(20 * bright, 0, 34), 232, 214, 190), 270);
            spill.Freeze();
            dc.DrawRectangle(spill, null, new Rect(0, h * 0.40, w, h * 0.60));

            dc.Pop();

            // ---- the case: only the edges get tinted, so the little screen stays exactly as bright
            var shade = new RadialGradientBrush
            {
                Center = new Point(w * 0.5, h * 0.5),
                GradientOrigin = new Point(w * 0.5, h * 0.5),
                RadiusX = w * 0.80,
                RadiusY = h * 0.72
            };
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.58));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(104, 10, 12, 18), 1));
            shade.Freeze();
            dc.DrawGeometry(shade, null, rim);

            var rimPen = new LinearGradientBrush
            {
                StartPoint = new Point(0.1, 0),
                EndPoint = new Point(0.8, 1)
            };
            rimPen.GradientStops.Add(new GradientStop(Color.FromArgb(215, 222, 232, 250), 0));
            rimPen.GradientStops.Add(new GradientStop(Color.FromArgb(92, 120, 140, 180), 0.5));
            rimPen.GradientStops.Add(new GradientStop(Color.FromArgb(150, 178, 192, 228), 1));
            rimPen.Freeze();
            dc.DrawGeometry(null, new Pen(rimPen, 1.6), rim);
            dc.DrawGeometry(null, new Pen(Solid(30, 255, 255, 255), 1), Egg(w, h, 4.0, 138, 100));

            // the glass lies over the whole face, top shoulder included, so the board and its
            // chip read as being under one continuous piece of material
            dc.PushClip(rim);
            var sheen = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(24, 245, 255, 255), 0);
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(26, 245, 255, 255), 0.5));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            sheen.Freeze();
            dc.PushTransform(new RotateTransform(-38, w * 0.28, h * 0.08));
            dc.DrawRoundedRectangle(sheen, null, new Rect(-w * 0.42, -h * 0.34, w * 1.60, h * 1.30), 40, 40);
            dc.Pop();

            // a soft reflection pooling down the face, so nothing below the screen looks bare
            var cover = new LinearGradientBrush(Color.FromArgb(0, 236, 250, 255), Color.FromArgb(16, 236, 250, 255), 90);
            cover.GradientStops.Add(new GradientStop(Color.FromArgb(10, 236, 250, 255), 0));
            cover.GradientStops.Add(new GradientStop(Color.FromArgb(9, 236, 250, 255), 0.52));
            cover.GradientStops.Add(new GradientStop(Color.FromArgb(2, 236, 250, 255), 0.80));
            cover.GradientStops.Add(new GradientStop(Color.FromArgb(0, 236, 250, 255), 1));
            cover.Freeze();
            dc.DrawGeometry(cover, null, rim);

            // the crisp edge where the material ends, following the rim
            var edge = Solid(34, 226, 245, 250);
            dc.DrawGeometry(null, new Pen(edge, 1.4), Egg(w, h, 1.2, 141, 103));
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
            double cy = h * 0.688;
            double cw = w * 0.185;
            double ch = h * 0.048;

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


        /// <summary>
        /// The model plate etched into the top of the shell. Letters are drawn one at a time with
        /// extra tracking, because a machined engraving is spaced wider than running text, and it
        /// is built from three passes - a lit top edge, a shadow underneath, and the frosty body -
        /// so it reads as cut into the plastic instead of printed on it.
        /// </summary>
        private void DrawEngraving(DrawingContext dc, double w, double h)
        {
            const string text = "TP-64  HANDHELD";
            double size = Math.Clamp(w * 0.0195, 6.8, 12.0);
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                FontWeights.SemiBold, FontStretches.Normal);
            double tracking = size * 0.16;

            var widths = new double[text.Length];
            double total = 0;
            for (int i = 0; i < text.Length; i++)
            {
                var m = new FormattedText(text[i].ToString(), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, face, size, Brushes.White, _pixelsPerDip);
                widths[i] = m.WidthIncludingTrailingWhitespace;
                total += widths[i];
            }
            total += tracking * (text.Length - 1);

            // a hairline rule either side, the way a device brand is usually framed
            double rule = Math.Clamp(size * 1.25, 6, 18);
            double gap = size * 1.4;
            // sits under the top screws, in the clear plastic band above the screen
            double lineY = h * 0.0415;
            var ruleBrush = new SolidColorBrush(Color.FromArgb(105, 226, 246, 244));
            ruleBrush.Freeze();
            var rulePen = new Pen(ruleBrush, 0.9);
            double left = w * 0.5 - total / 2;
            double right = left + total;
            dc.DrawLine(rulePen, new Point(left - gap - rule, lineY), new Point(left - gap, lineY));
            dc.DrawLine(rulePen, new Point(right + gap, lineY), new Point(right + gap + rule, lineY));

            var body = new SolidColorBrush(Color.FromArgb(158, 232, 250, 248));
            var shade = new SolidColorBrush(Color.FromArgb(74, 0, 14, 16));
            var lit = new SolidColorBrush(Color.FromArgb(92, 255, 255, 255));
            body.Freeze(); shade.Freeze(); lit.Freeze();

            var sample = new FormattedText("T", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                face, size, Brushes.White, _pixelsPerDip);
            double centerY = lineY + size * 0.34;

            void Pass(Brush brush, double dy)
            {
                double x = left;
                for (int i = 0; i < text.Length; i++)
                {
                    var ft = new FormattedText(text[i].ToString(), CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, face, size, brush, _pixelsPerDip);
                    dc.DrawText(ft, new Point(x, centerY - sample.Height / 2 + dy));
                    x += widths[i] + tracking;
                }
            }

            Pass(lit, -0.75);
            Pass(shade, 0.85);
            Pass(body, 0);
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