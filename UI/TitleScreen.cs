using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TeluzaPets.Core;

namespace TeluzaPets.UI
{
    /// <summary>
    /// The little machine's own front door, drawn on the LCD: a spinning egg, the game's name, and
    /// "PRESS A TO START". Everything in the game happens on the glass, so the menu lives there too.
    /// </summary>
    public sealed class TitleScreen
    {
        private readonly Func<int> _eggs;
        private readonly Func<int> _best;
        /// <summary>Somewhere to write a number on the title screen so odd states are easy to spot.</summary>
        private double _t;
        private double _pulse;

        public TitleScreen(MainWindowAccess owner)
        {
            _eggs = () => owner.EggsPeeled;
            _best = () => owner.BestStreak;
            Owner = owner;
        }

        public object Owner { get; }

        public void Advance(double dt)
        {
            _t += dt;
            _pulse = (Math.Sin(_t * 2.6) + 1) / 2;
        }

        public void Draw(DrawingContext dc, double w, double h)
        {
            if (w < 40 || h < 40) return;
            h = Math.Max(h, 200);     // the LCD is a short strip; lay the rows out as if there were room

            // midnight sky with a few drifting stars
            var sky = new LinearGradientBrush(Color.FromRgb(0x05, 0x14, 0x0F), Color.FromRgb(0x02, 0x08, 0x06), 90);
            sky.Freeze();
            dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));

            for (int i = 0; i < 26; i++)
            {
                double sx = (i * 97.3 + _t * (4 + i % 3)) % (w + 20) - 10;
                double sy = (i * 53.7) % (h * 0.92) + 4;
                double tw = (Math.Sin(_t * 1.4 + i) + 1) / 2;
                var star = new SolidColorBrush(Color.FromArgb((byte)(50 + 130 * tw), 0xBF, 0xF6, 0xDD));
                star.Freeze();
                double r = (i % 4 == 0) ? 1.3 : 0.8;
                dc.DrawEllipse(star, null, new Point(sx, sy), r, r);
            }

            // the hills the buddy will live on, low enough to leave the text room
            var hill = new SolidColorBrush(Color.FromRgb(0x0B, 0x24, 0x1B));
            hill.Freeze();
            dc.DrawEllipse(hill, null, new Point(w * 0.25, h * 1.02), w * 0.62, h * 0.13);
            var hill2 = new SolidColorBrush(Color.FromRgb(0x08, 0x1A, 0x14));
            hill2.Freeze();
            dc.DrawEllipse(hill2, null, new Point(w * 0.82, h * 1.05), w * 0.6, h * 0.12);

            // a bobbing egg, glowing softly
            double bob = Math.Sin(_t * 2.0) * Math.Min(3, h * 0.012);
            var cy = new Point(w / 2, h * 0.47 + bob);
            double ew = Math.Min(w * 0.115, 34);
            double eh = ew * 1.3;
            var glow = new RadialGradientBrush(
                Color.FromArgb((byte)(70 + 40 * _pulse), 0x8C, 0xFF, 0xC9),
                Color.FromArgb(0, 0x8C, 0xFF, 0xC9));
            dc.DrawEllipse(glow, null, cy, ew * 2.1, eh * 1.9);

            var shell = new LinearGradientBrush(Color.FromRgb(0xFF, 0xF6, 0xE2), Color.FromRgb(0xEC, 0xFF, 0xF4), 90);
            shell.Freeze();
            var egg = new EllipseGeometry(cy, ew, eh);
            dc.DrawGeometry(shell, null, egg);

            // its little paw print, wobbling
            var dot = new SolidColorBrush(Color.FromRgb(0xE8, 0xA9, 0x7C));
            dot.Freeze();
            for (int i = 0; i < 4; i++)
            {
                double a = i * Math.PI * 2 / 4 + _t * 0.6;
                dc.DrawEllipse(dot, null, new Point(cy.X + Math.Cos(a) * ew * 0.22, cy.Y + Math.Sin(a) * eh * 0.16), ew * 0.06, ew * 0.06);
            }

            // the name, in big friendly letters (the LCD is a short, wide strip: keep rows compact)
            double titleSize = Math.Min(w * 0.085, 19);
            var title = Title("T E L U Z A S   P E T", titleSize, Color.FromRgb(0xDC, 0xFF, 0xEE));
            dc.DrawText(title, new Point(w / 2 - title.Width / 2, 6));
            var sub = Title("S I M U L A T O R", Math.Min(w * 0.046, 11), Color.FromRgb(0x7B, 0xD3, 0xA8));
            dc.DrawText(sub, new Point(w / 2 - sub.Width / 2, 5 + titleSize * 1.25));

            // the call to action, pulsing like a real console title screen
            {
                byte alpha = (byte)(140 + 110 * _pulse);
                var brush = new SolidColorBrush(Color.FromArgb(alpha, 0x8C, 0xFF, 0xC9));
                var text = new FormattedText("PRESS  A  TO  START", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    Math.Min(w * 0.048, 12), brush, 1.0);
                dc.DrawText(text, new Point(w / 2 - text.Width / 2, h * 0.765 - text.Height / 2));

                var hint = new FormattedText("C · care menu    ·    a random egg is waiting",
                    CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), Math.Min(w * 0.032, 8),
                    new SolidColorBrush(Color.FromArgb(150, 0xBF, 0xF6, 0xDD)), 1.0);
                dc.DrawText(hint, new Point(w / 2 - hint.Width / 2, h * 0.875 - hint.Height / 2));
            }

            // a tiny footer, the way a real boot screen has one
            var foot = new FormattedText("v" + AppVersion() + "  ·  eggs peeled: " + _eggs(),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Consolas"),
                Math.Min(w * 0.026, 7), new SolidColorBrush(Color.FromArgb(110, 0x7B, 0xD3, 0xA8)), 1.0);
            dc.DrawText(foot, new Point(w - foot.Width - 6, h - foot.Height - 2));
        }

        private static string AppVersion()
        {
            try { return typeof(TitleScreen).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"; }
            catch { return "1.0.0"; }
        }

        private static FormattedText Title(string text, double size, Color colour)
        {
            var t = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                size, new SolidColorBrush(colour), 1.0);
            return t;
        }
    }

    public interface MainWindowAccess
    {
        int EggsPeeled { get; }
        int BestStreak { get; }
    }
}