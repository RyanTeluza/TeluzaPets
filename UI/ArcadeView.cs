using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TeluzaPets.Core;

namespace TeluzaPets.UI
{
    /// <summary>The LCD view of the snack arcade: falling treats and a hungry basket.</summary>
    public sealed class ArcadeView : FrameworkElement
    {
        private MiniGame _game = new();

        public void Bind(MiniGame game)
        {
            _game = game;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 40 || h < 40) return;

            // the little arcade cabinet backdrop
            var g = _game;
            bool sweep = g.Game == "gems";
            bool dodge = g.Game == "coffee";

            var bg = new LinearGradientBrush(
                ColorUtil.Parse(sweep ? "#0B1226" : dodge ? "#2A1208" : "#0C2418"),
                ColorUtil.Parse(sweep ? "#050810" : dodge ? "#120704" : "#071510"), 90);
            bg.Freeze();
            dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, w, h), 18, 18);
            double floorY = h * 0.88;

            // stars in the cabinet
            for (int i = 0; i < 16; i++)
            {
                double sx = ((i * 37) % 100) / 100.0 * w;
                double sy = ((i * 53) % 62) / 100.0 * h;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(36 + (i % 4) * 22), 190, 255, 220)),
                    null, new Point(sx, sy), 1.1, 1.1);
            }

            // the floor line
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(90, 127, 231, 183)), 1),
                new Point(10, floorY + 12), new Point(w - 10, floorY + 12));

            // falling goodies
            var glyphPen = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255));
            foreach (var d in g.Drops)
            {
                var brush = new SolidColorBrush(d.Color);
                brush.Freeze();
                double x = 12 + d.X * (w - 24);
                double y = 8 + d.Y * (h - 16);
                double r = d.Gem ? 7 : 6;

                if (d.Popped)
                {
                    double k = Math.Clamp(d.Sparkle, 0, 1);
                    dc.DrawEllipse(null, new Pen(brush, 1.4), new Point(x, floorY), 6 + 16 * (1 - k) * 2, 4 + 8 * (1 - k));
                    continue;
                }

                if (d.Bad)
                {
                    // coffee cup
                    dc.DrawRoundedRectangle(brush, null, new Rect(x - r * 0.8, y - r * 0.5, r * 1.6, r * 1.1), 2, 2);
                    dc.DrawLine(new Pen(brush, 2), new Point(x + r * 0.9, y - r * 0.2), new Point(x + r * 1.4, y - r * 0.2));
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), null,
                        new Point(x, y - r * 1.1), r * 0.9, r * 0.5);
                }
                else if (d.Gem)
                {
                    // star candy
                    DrawStar(dc, x, y, r * 1.15, brush);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 255, 209, 102)), null,
                        new Point(x, y), r * 2.0, r * 2.0);
                }
                else
                {
                    // cake slice
                    var geo = new StreamGeometry();
                    using (var c = geo.Open())
                    {
                        c.BeginFigure(new Point(x - r, y + r), true, true);
                        c.LineTo(new Point(x + r, y + r), true, false);
                        c.LineTo(new Point(x, y - r), true, false);
                    }
                    dc.DrawGeometry(brush, null, geo);
                }
                _ = glyphPen;
            }

            // the basket: a woven half-oval that follows the cursor
            double bx = 14 + Math.Clamp(g.Basket, 0, 1) * (w - 28);
            double by = floorY;
            var basket = new LinearGradientBrush(ColorUtil.Parse("#E3B778"), ColorUtil.Parse("#B07B45"), 90);
            basket.Freeze();
            var bowl = new StreamGeometry();
            using (var c = bowl.Open())
            {
                c.BeginFigure(new Point(bx - 16, by - 4), true, true);
                c.QuadraticBezierTo(new Point(bx, by + 22), new Point(bx + 16, by - 4), true, false);
            }
            dc.DrawGeometry(basket, new Pen(new SolidColorBrush(ColorUtil.Parse("#8A5C33")), 1.2), bowl);
            dc.DrawLine(new Pen(new SolidColorBrush(ColorUtil.Parse("#8A5C33")), 1.2),
                new Point(bx - 16, by - 4), new Point(bx + 16, by - 4));

            // the marquee, telling you which of the cabinets this is
            var marquee = new SolidColorBrush(Color.FromArgb(200,
                (byte)(sweep ? 160 : 191), 246, (byte)(sweep ? 255 : 221)));
            DrawText(dc, MiniGame.TitleOf(g.Game), 8, marquee, new Point(10, h - 18));

            // hud
            string hud = "SCORE " + g.Score.ToString("00");
            DrawText(dc, hud, 9, new SolidColorBrush(Color.FromArgb(210, 191, 246, 221)), new Point(10, 8));

            string time = Math.Max(0, g.Left).ToString("0.0") + "s";
            DrawText(dc, time, 9, new SolidColorBrush(Color.FromArgb(160, 191, 246, 221)), new Point(w - 42, 8));

            if (!sweep)
            {
                for (int i = 0; i < 3; i++)
                {
                    var c = i < g.Hearts ? ColorUtil.Parse("#FF8FB1") : ColorUtil.Parse("#4A5F58");
                    DrawHeart(dc, w - 14 - i * 13, 34, 5, c);
                }
            }

            if (g.Over)
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(150, 4, 12, 8)), null,
                    new Rect(0, 0, w, h), 18, 18);
                DrawText(dc, g.Perfect ? "PERFECT!" : "NICE TRY", 15,
                    new SolidColorBrush(ColorUtil.Parse(g.Perfect ? "#FFD166" : "#BFF6DD")),
                    new Point(w / 2 - (g.Perfect ? 40 : 32), h / 2 - 18));
                DrawText(dc, "score " + g.Score, 10,
                    new SolidColorBrush(Color.FromArgb(200, 191, 246, 221)), new Point(w / 2 - 22, h / 2 + 6));
                DrawText(dc, "+" + g.Coins + " coins", 9,
                    new SolidColorBrush(ColorUtil.Parse("#FFD166")), new Point(w / 2 - 26, h / 2 + 24));
            }
        }

        private static void DrawText(DrawingContext dc, string text, double size, Brush brush, Point at)
        {
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                size, brush, 1.0);
            dc.DrawText(ft, at);
        }

        private static void DrawStar(DrawingContext dc, double x, double y, double r, Brush brush)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open())
            {
                for (int i = 0; i < 10; i++)
                {
                    double ang = -Math.PI / 2 + i * Math.PI / 5;
                    double rad = i % 2 == 0 ? r : r * 0.45;
                    var p = new Point(x + Math.Cos(ang) * rad, y + Math.Sin(ang) * rad);
                    if (i == 0) c.BeginFigure(p, true, true);
                    else c.LineTo(p, true, false);
                }
            }
            dc.DrawGeometry(brush, null, geo);
        }

        private static void DrawHeart(DrawingContext dc, double x, double y, double r, Color color)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open())
            {
                c.BeginFigure(new Point(x, y + r), true, true);
                c.QuadraticBezierTo(new Point(x - r * 1.6, y - r * 0.3), new Point(x - r * 0.7, y - r), true, false);
                c.QuadraticBezierTo(new Point(x - r * 0.15, y - r * 1.2), new Point(x, y - r * 0.35), true, false);
                c.QuadraticBezierTo(new Point(x + r * 0.15, y - r * 1.2), new Point(x + r * 0.7, y - r), true, false);
                c.QuadraticBezierTo(new Point(x + r * 1.6, y - r * 0.3), new Point(x, y + r), true, false);
            }
            dc.DrawGeometry(new SolidColorBrush(color), null, geo);
        }

        /// <summary>A little burst of coins for the basket, played when the round pays out.</summary>
        public void SpawnPayout()
        {
            InvalidateVisual();
        }

        /// <summary>Follows the mouse across the LCD, clamped to the frame.</summary>
        public void TrackPointer(Point p)
        {
            if (ActualWidth < 40) return;
            _game.Basket = Math.Clamp((p.X - 14) / Math.Max(1, ActualWidth - 28), 0, 1);
        }
    }
}
