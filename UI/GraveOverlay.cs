using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace TeluzaPets.UI
{
    /// <summary>
    /// The little graveyard that settles over the screen when a buddy has gone: grass at the foot of
    /// the glass, a few flowers, and a name underneath. The stone and its carved words are drawn by
    /// <see cref="PetView"/> on top of this.
    /// </summary>
    public sealed class GraveOverlay : FrameworkElement
    {
        /// <summary>Name carved on the stone.</summary>
        public string BuddyName { get; set; } = "";

        private double _t;

        public void Advance(double dt)
        {
            _t += dt;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 20) return;

            bool night = DateTime.Now.Hour >= 20 || DateTime.Now.Hour < 7;
            double floor = h * 0.78;

            // a quiet sky: nothing here moves fast
            var sky = new LinearGradientBrush(
                night ? Color.FromRgb(0x0B, 0x14, 0x1C) : Color.FromRgb(0x10, 0x22, 0x1A),
                night ? Color.FromRgb(0x06, 0x0B, 0x10) : Color.FromRgb(0x08, 0x12, 0x0E), 90);
            sky.Freeze();
            dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));

            // two soft hills behind the stone
            var far = new SolidColorBrush(Color.FromArgb(90, 0x14, 0x30, 0x26));
            far.Freeze();
            dc.DrawEllipse(far, null, new Point(w * 0.15, floor - h * 0.02), w * 0.55, h * 0.10);
            dc.DrawEllipse(far, null, new Point(w * 0.9, floor), w * 0.5, h * 0.09);

            // the earth, darker than the grass above it
            var earth = new LinearGradientBrush(Color.FromRgb(0x1A, 0x2A, 0x22), Color.FromRgb(0x08, 0x10, 0x0C), 90);
            earth.Freeze();
            var mound = new StreamGeometry();
            using (var g = mound.Open())
            {
                g.BeginFigure(new Point(0, floor - h * 0.02), true, true);
                g.QuadraticBezierTo(new Point(w * 0.5, floor - h * 0.10), new Point(w, floor - h * 0.02), true, false);
                g.LineTo(new Point(w, h), true, false);
                g.LineTo(new Point(0, h), true, false);
            }
            mound.Freeze();
            dc.DrawGeometry(earth, null, mound);

            // grass blades along the ridge, swaying very gently
            var blade = new Pen(new SolidColorBrush(Color.FromArgb(190, 0x2A, 0x6B, 0x51)), 1.2);
            blade.Freeze();
            for (int i = 0; i < 26; i++)
            {
                double x = w * (i / 25.0) + Math.Sin(i * 1.7) * 2;
                double y = floor - h * 0.02 + Math.Sin(i * 0.9) * h * 0.03;
                double sway = Math.Sin(_t * 0.9 + i) * 1.6;
                dc.DrawLine(blade, new Point(x, y), new Point(x + sway, y - 5 - (i % 3) * 2));
            }

            // a few little flowers by the stone
            Color[] petals =
            {
                Color.FromRgb(0xFF, 0xC8, 0x6B), Color.FromRgb(0xFF, 0xB3, 0xC9), Color.FromRgb(0xBF, 0xF6, 0xDD)
            };
            for (int i = 0; i < 5; i++)
            {
                double fx = w * (0.10 + i * 0.19) + Math.Sin(i * 2.3) * 4;
                double fy = floor + h * 0.035 + Math.Cos(i * 1.9) * 3;
                var petal = new SolidColorBrush(petals[i % 3]);
                petal.Freeze();
                for (int p = 0; p < 5; p++)
                {
                    double a = p * Math.PI * 2 / 5 + i;
                    dc.DrawEllipse(petal, null, new Point(fx + Math.Cos(a) * 2.2, fy + Math.Sin(a) * 2.2), 1.5, 1.5);
                }
                var centre = new SolidColorBrush(Color.FromArgb(230, 0xFF, 0xE2, 0x8A));
                centre.Freeze();
                dc.DrawEllipse(centre, null, new Point(fx, fy), 1.4, 1.4);
            }

            // the name, quietly, so it is readable even on a tiny glass
            if (!string.IsNullOrEmpty(BuddyName))
            {
                var name = new FormattedText(
                    BuddyName, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 10, new SolidColorBrush(Color.FromArgb(200, 0xBF, 0xF6, 0xDD)),
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(name, new Point(w / 2 - name.Width / 2, h * 0.91));
            }
        }
    }
}
