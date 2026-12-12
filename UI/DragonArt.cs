using System;
using System.Windows;
using System.Windows.Media;

namespace TeluzaPets.UI
{
    /// <summary>
    /// The dragon's own parts. A dragon was only a ball with nubs on its head: now it has a long
    /// muzzle with a little nose leaf, big swept-back horns, side fins, spread wings, a tail that ends
    /// in a ringed spade, and clawed feet. Everything grows with k: 0 is the baby that just hatched,
    /// 1 is full grown, so the same drawing covers every stage.
    /// </summary>
    public static class DragonArt
    {
        /// <summary>Paints a shape with a fill only, so no stroke can widen or blur it.</summary>
        public static void Fill(DrawingContext dc, Brush brush, Geometry geo) =>
            dc.DrawDrawing(new GeometryDrawing(brush, null, geo));

        /// <summary>The muzzle: wide at the cheeks, sloping down and in to a soft round snout.</summary>
        public static void Muzzle(DrawingContext dc, double cx, double cy, double s, Brush mask, Pen edge, double k)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(cx - s * 0.50, cy + s * 0.68), true, true);
                c.QuadraticBezierTo(new Point(cx - s * 0.54, cy + s * 0.14), new Point(cx - s * 0.24, cy + s * 0.22), true, false);
                c.QuadraticBezierTo(new Point(cx, cy + s * (0.30 + 0.06 * k)), new Point(cx + s * 0.24, cy + s * 0.22), true, false);
                c.QuadraticBezierTo(new Point(cx + s * 0.54, cy + s * 0.14), new Point(cx + s * 0.50, cy + s * 0.68), true, false);
                c.QuadraticBezierTo(new Point(cx, cy + s * 0.88), new Point(cx - s * 0.50, cy + s * 0.68), true, false);
            }
            dc.DrawGeometry(mask, edge, g);
        }

        /// <summary>Nostrils on the muzzle, two soft slits.</summary>
        public static void Nostrils(DrawingContext dc, double cx, double cy, double s, Brush brush)
        {
            dc.DrawEllipse(brush, null, new Point(cx - s * 0.095, cy + s * 0.40), s * 0.032, s * 0.022);
            dc.DrawEllipse(brush, null, new Point(cx + s * 0.095, cy + s * 0.40), s * 0.032, s * 0.022);
        }

        /// <summary>
        /// A big swept-back horn: a broad base, a curve that carries it up and out, and a rounded,
        /// slightly hooked tip. dir is -1 for the left horn and +1 for the right.
        /// </summary>
        public static void Horn(DrawingContext dc, double x, double y, double s, int dir, Brush shell, Brush shade, Pen edge)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                // root at the head, wide
                c.BeginFigure(new Point(x - dir * s * 0.15, y + s * 0.20), true, true);
                // up the inside of the horn
                c.QuadraticBezierTo(new Point(x + dir * s * 0.02, y - s * 0.16),
                                     new Point(x + dir * s * 0.20, y - s * 0.40), true, false);
                // over the rounded tip
                c.QuadraticBezierTo(new Point(x + dir * s * 0.36, y - s * 0.56),
                                     new Point(x + dir * s * 0.30, y - s * 0.30), true, false);
                // back down the outside, flaring to the root
                c.QuadraticBezierTo(new Point(x + dir * s * 0.26, y - s * 0.04),
                                     new Point(x + dir * s * 0.22, y + s * 0.20), true, false);
            }
            dc.DrawGeometry(shell, edge, g);

            // a band near the root reads as a ridge, the way a young dragon's horn grows in rings
            var band = new StreamGeometry();
            using (var c = band.Open())
            {
                c.BeginFigure(new Point(x - dir * s * 0.11, y + s * 0.12), false, false);
                c.QuadraticBezierTo(new Point(x + dir * s * 0.03, y + s * 0.02),
                                     new Point(x + dir * s * 0.20, y + s * 0.10), true, false);
            }
            dc.DrawGeometry(null, new Pen(shade, Math.Max(1, s * 0.02))
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, band);
        }

        /// <summary>A fin along the cheek: a little translucent sail with ribs.</summary>
        public static void Fin(DrawingContext dc, double cx, double cy, double s, int side, Brush film, Pen edge, Pen rib)
        {
            double sx = cx + side * s * 0.66;
            double sy = cy + s * 0.10;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(sx, sy), true, true);
                c.QuadraticBezierTo(new Point(sx + side * s * 0.20, sy - s * 0.10),
                                     new Point(sx + side * s * 0.25, sy + s * 0.08), true, false);
                c.QuadraticBezierTo(new Point(sx + side * s * 0.14, sy + s * 0.19),
                                     new Point(sx - side * s * 0.02, sy + s * 0.14), true, false);
            }
            dc.DrawGeometry(film, edge, g);
            dc.DrawLine(rib, new Point(sx, sy + s * 0.03), new Point(sx + side * s * 0.22, sy + s * 0.05));
            dc.DrawLine(rib, new Point(sx, sy + s * 0.03), new Point(sx + side * s * 0.16, sy + s * 0.16));
        }
    }
}