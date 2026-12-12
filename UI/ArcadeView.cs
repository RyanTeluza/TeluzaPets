using System;
using System.Collections.Generic;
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
            bool truck = g.Game == "truck";

            bool bump = g.Game == "bump";
            bool rhythm = g.Game == "rhythm";
            var bg = new LinearGradientBrush(
                ColorUtil.Parse(sweep ? "#0B1226" : dodge ? "#2A1208" : truck ? "#2B1A08" : bump ? "#0A1A2C" : rhythm ? "#1C0A24" : "#0C2418"),
                ColorUtil.Parse(sweep ? "#050810" : dodge ? "#120704" : truck ? "#140B04" : bump ? "#03060F" : rhythm ? "#0A0410" : "#071510"), 90);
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

            if (truck)
            {
                DrawTruckScene(dc, g, w, h, floorY);
                DrawTruckHud(dc, g, w, h);
                DrawOverlay(dc, g, w, h);
                return;
            }

            if (bump)
            {
                DrawBumpScene(dc, g, w, h, floorY);
                DrawBumpHud(dc, g, w, h);
                DrawOverlay(dc, g, w, h);
                return;
            }

            if (rhythm)
            {
                DrawRhythmScene(dc, g, w, h, floorY);
                DrawRhythmHud(dc, g, w, h);
                DrawOverlay(dc, g, w, h);
                return;
            }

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


        // ---------------------------------------------------------------- Bumper Bounce scene
        private static void DrawBumpScene(DrawingContext dc, Core.MiniGame g, double w, double h, double floorY)
        {
            double top = 12, span = floorY - top;

            // the walls, each a column with one hole to thread
            foreach (var gap in g.Gaps)
            {
                double x = 12 + gap.X * (w - 24);
                if (x < -20 || x > w + 20) continue;
                double half = Core.MiniGame.BumpPipeWidth / 2 * (w - 24);
                double holeY = top + gap.Hole * span;
                double holeHalf = Core.MiniGame.BumpPipeGapHalf * span;

                var wall = new LinearGradientBrush(ColorUtil.Parse("#3FD6B0"), ColorUtil.Parse("#1F7F72"), 0);
                wall.Freeze();

                // upper and lower blocks, meeting the edges of the frame
                dc.DrawRoundedRectangle(wall, null,
                    new Rect(x - half, -10, half * 2, holeY - holeHalf + 10), 5, 5);
                dc.DrawRoundedRectangle(wall, null,
                    new Rect(x - half, holeY + holeHalf, half * 2, floorY - (holeY + holeHalf) + 14), 5, 5);

                // the lip of each hole catches the light
                var lip = new Pen(new SolidColorBrush(Color.FromArgb(210, 176, 255, 231)), 1.2);
                dc.DrawLine(lip, new Point(x - half, holeY - holeHalf), new Point(x + half, holeY - holeHalf));
                dc.DrawLine(lip, new Point(x - half, holeY + holeHalf), new Point(x + half, holeY + holeHalf));
            }

            // the pod: a little round buddy with a tail
            double px = w * 0.5;
            double py = top + Math.Clamp(g.PodY, 0, 1) * span;
            var podBody = new SolidColorBrush(g.PodCrashed ? ColorUtil.Parse("#C96A5E") : ColorUtil.Parse("#FFD166"));
            podBody.Freeze();
            var podEdge = new Pen(new SolidColorBrush(ColorUtil.Parse("#8A5C33")), 1.2);
            dc.DrawEllipse(podBody, podEdge, new Point(px, py), 7.5, 7.5);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(230, 30, 26, 20)), null, new Point(px + 2.4, py - 1.6), 1.5, 1.7);
            dc.DrawGeometry(podBody, podEdge, Triangle(new Point(px - 7, py), new Point(px - 13, py - 3), new Point(px - 7, py + 4)));
        }

        private static void DrawBumpHud(DrawingContext dc, Core.MiniGame g, double w, double h)
        {
            DrawText(dc, "SCORE " + g.Score.ToString("00"), 9,
                new SolidColorBrush(Color.FromArgb(210, 191, 246, 221)), new Point(10, 8));
            DrawText(dc, "BUMPER BOUNCE", 8,
                new SolidColorBrush(Color.FromArgb(200, 160, 246, 225)), new Point(10, h - 18));
            DrawText(dc, "A = flap", 7,
                new SolidColorBrush(Color.FromArgb(150, 191, 246, 221)), new Point(w - 52, h - 18));
        }

        // ---------------------------------------------------------------- Beat Drop scene
        private static void DrawRhythmScene(DrawingContext dc, Core.MiniGame g, double w, double h, double floorY)
        {
            double lineY = floorY - 16;
            double[] laneX = { w * 0.25, w * 0.5, w * 0.75 };

            // the lane rails running up the runway
            var rail = new Pen(new SolidColorBrush(Color.FromArgb(60, 214, 160, 255)), 1);
            for (int i = 0; i < 3; i++)
                dc.DrawLine(rail, new Point(laneX[i], 16), new Point(laneX[i], lineY));

            // the hit line, glowing
            var hitGlow = new LinearGradientBrush(
                Color.FromArgb(0, 255, 209, 102), Color.FromArgb(190, 255, 209, 102), 90);
            hitGlow.Freeze();
            dc.DrawRectangle(hitGlow, null, new Rect(8, lineY - 1.5, w - 16, 3));

            foreach (var n in g.Notes)
            {
                if (n.Hit || n.Missed) continue;
                double ahead = n.At - g.BeatClock;
                if (ahead > Core.MiniGame.BeatLead || ahead < -0.4) continue;

                // slides down the lane toward the line; 1 at the top of the runway, 0 on the line
                double t = Math.Clamp(ahead / Core.MiniGame.BeatLead, -0.2, 1);
                double y = lineY - t * (lineY - 20);

                var note = new SolidColorBrush(n.Lane == 0 ? ColorUtil.Parse("#FF8FB1")
                    : n.Lane == 1 ? ColorUtil.Parse("#8BE9FD")
                    : ColorUtil.Parse("#B9F27C"));
                note.Freeze();

                // brighter as it nears the line, so the timing is readable at a glance
                double heat = 1 - Math.Clamp(t, 0, 1);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(60 + 120 * heat), 255, 255, 255)), null,
                    new Point(laneX[n.Lane], y), 9, 9);
                dc.DrawEllipse(note, null, new Point(laneX[n.Lane], y), 6, 6);
            }
        }

        private static void DrawRhythmHud(DrawingContext dc, Core.MiniGame g, double w, double h)
        {
            DrawText(dc, "SCORE " + g.Score.ToString("00"), 9,
                new SolidColorBrush(Color.FromArgb(210, 224, 191, 255)), new Point(10, 8));
            DrawText(dc, g.Combo > 1 ? "COMBO x" + g.Combo : "BEAT DROP", 8,
                new SolidColorBrush(Color.FromArgb(200, 214, 160, 255)), new Point(10, h - 18));
            DrawText(dc, "A B C = lanes", 7,
                new SolidColorBrush(Color.FromArgb(150, 214, 160, 255)), new Point(w - 62, h - 18));

            // the three buttons under their lanes, so it is obvious which key hits which line
            string[] labels = { "A", "B", "C" };
            for (int i = 0; i < 3; i++)
            {
                double x = w * 0.25 + i * w * 0.25;
                var key = new SolidColorBrush(Color.FromArgb(150, 214, 160, 255));
                key.Freeze();
                dc.DrawRoundedRectangle(key, null, new Rect(x - 10, h * 0.855, 20, 11), 3, 3);
                var ink = new SolidColorBrush(Color.FromArgb(235, 24, 8, 32));
                ink.Freeze();
                DrawText(dc, labels[i], 8, ink, new Point(x - 3, h * 0.855 + 2));
            }
        }

        private static Geometry Triangle(Point a, Point b, Point c)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(a, true, true);
                ctx.LineTo(b, true, false);
                ctx.LineTo(c, true, false);
            }
            geo.Freeze();
            return geo;
        }

        // ---------------------------------------------------------------- Food Truck scene
        private static void DrawTruckScene(DrawingContext dc, Core.MiniGame g, double w, double h, double floorY)
        {
            // the truck's awning across the top of the frame
            var awning = new LinearGradientBrush(ColorUtil.Parse("#E2614A"), ColorUtil.Parse("#B23A28"), 90);
            awning.Freeze();
            for (int i = 0; i < 8; i++)
            {
                double aw = w / 8.0;
                Brush stripe = i % 2 == 0 ? awning : new SolidColorBrush(ColorUtil.Parse("#F4EAD6"));
                dc.DrawRectangle(stripe, null, new Rect(i * aw, 0, aw, 16));
            }
            var trim = new SolidColorBrush(ColorUtil.Parse("#7E2A1C"));
            dc.DrawRectangle(trim, null, new Rect(0, 16, w, 2));

            // the counter the customers stand at
            var counter = new LinearGradientBrush(ColorUtil.Parse("#8A5A32"), ColorUtil.Parse("#5B3A1F"), 90);
            counter.Freeze();
            dc.DrawRectangle(counter, null, new Rect(0, floorY - 8, w, h - floorY + 8));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(90, 255, 235, 205)), null,
                new Rect(0, floorY - 8, w, 2));

            // the queue, laid out left to right; served and cross customers leave
            var live = new List<Core.MiniGame.Customer>();
            foreach (var c in g.Customers)
                if (c.Mood == "ok" || c.Mood == "cross") live.Add(c);

            int slots = 3;
            for (int i = 0; i < live.Count && i < slots; i++)
            {
                var c = live[i];
                double cx = w * (0.20 + i * 0.30);
                double baseY = floorY - 10;

                if (c.Mood == "cross")
                {
                    // storming off: a puff where they stood
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 255, 170, 140)), null,
                        new Point(cx, baseY - 14), 12, 12);
                    dc.DrawText(Text("!", 12, new SolidColorBrush(ColorUtil.Parse("#FF9A7B"))),
                        new Point(cx - 3, baseY - 34));
                    continue;
                }

                // a simple customer: head, body, and the order held up like a ticket
                var skin = new SolidColorBrush(ColorUtil.Parse(i == 0 ? "#FFD9B8" : i == 1 ? "#C99A72" : "#F2C6A0"));
                var body = new SolidColorBrush(ColorUtil.Parse(i == 0 ? "#5AA9E6" : i == 1 ? "#B07BD6" : "#6FCF97"));
                dc.DrawRoundedRectangle(body, null, new Rect(cx - 11, baseY - 20, 22, 20), 6, 6);
                dc.DrawEllipse(skin, new Pen(new SolidColorBrush(Color.FromArgb(120, 30, 20, 12)), 1),
                    new Point(cx, baseY - 28), 9, 9);

                // patience bar above the head
                double pw = 26;
                double px = cx - pw / 2, py = baseY - 47;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(120, 20, 12, 8)), null,
                    new Rect(px, py, pw, 4), 2, 2);
                var pc = c.Patience > 0.5 ? ColorUtil.Parse("#7BD88F")
                       : c.Patience > 0.25 ? ColorUtil.Parse("#FFD166")
                       : ColorUtil.Parse("#FF7B6B");
                var pcb = new SolidColorBrush(pc);
                pcb.Freeze();
                dc.DrawRoundedRectangle(pcb, null, new Rect(px, py, Math.Max(1, pw * Math.Clamp(c.Patience, 0, 1)), 4), 2, 2);

                // what they ordered, on a little ticket
                double ty = baseY - 40;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(225, 253, 246, 227)), null,
                    new Rect(cx - 13, ty, 26, 18), 3, 3);
                DrawDish(dc, c.Want, cx, ty + 9, 6);

                // a tick when the order lands
                if (c.Mood == "served")
                    dc.DrawText(Text("✓", 11, new SolidColorBrush(ColorUtil.Parse("#7BD88F"))),
                        new Point(cx - 4, ty - 15));
            }

            // the cook's current plate, bottom left of the counter
            double plateX = 22, plateY = floorY + 6;
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(60, 255, 240, 220)), null,
                new Point(plateX, plateY), 13, 13);
            DrawDish(dc, g.Plating, plateX, plateY, 7);

            // the three order buttons, along the bottom
            for (int i = 0; i < 3; i++)
            {
                double bx = w * (0.40 + i * 0.19);
                bool sel = g.Plating == Core.MiniGame.Dishes[i];
                var ring = new SolidColorBrush(sel ? ColorUtil.Parse("#FFD166") : Color.FromArgb(90, 255, 236, 205));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 28, 16, 10)), new Pen(ring, sel ? 2 : 1),
                    new Point(bx, plateY), 11, 11);
                DrawDish(dc, Core.MiniGame.Dishes[i], bx, plateY, 6);
                dc.DrawText(Text(((char)('A' + i)).ToString(), 7,
                    new SolidColorBrush(Color.FromArgb(190, 255, 236, 205))), new Point(bx - 2, plateY + 13));
            }
        }

        private static void DrawTruckHud(DrawingContext dc, Core.MiniGame g, double w, double h)
        {
            DrawText(dc, "SERVED " + g.Served.ToString("00"), 9,
                new SolidColorBrush(Color.FromArgb(220, 255, 236, 205)), new Point(10, 24));
            DrawText(dc, Math.Max(0, g.Left).ToString("0.0") + "s", 9,
                new SolidColorBrush(Color.FromArgb(160, 255, 236, 205)), new Point(w - 42, 24));
            for (int i = 0; i < 3; i++)
            {
                var c = i < g.Hearts ? ColorUtil.Parse("#FF8FB1") : ColorUtil.Parse("#5A4638");
                DrawHeart(dc, w - 14 - i * 13, 46, 5, c);
            }
            DrawText(dc, Core.MiniGame.TitleOf(g.Game), 8,
                new SolidColorBrush(Color.FromArgb(200, 255, 209, 122)), new Point(10, h - 18));
        }

        private static void DrawOverlay(DrawingContext dc, Core.MiniGame g, double w, double h)
        {
            if (!g.Over) return;
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(150, 12, 6, 3)), null,
                new Rect(0, 0, w, h), 18, 18);
            DrawText(dc, g.Perfect ? "PERFECT!" : "NICE TRY", 15,
                new SolidColorBrush(ColorUtil.Parse(g.Perfect ? "#FFD166" : "#BFF6DD")),
                new Point(w / 2 - (g.Perfect ? 40 : 32), h / 2 - 18));
            DrawText(dc, "served " + g.Served, 10,
                new SolidColorBrush(Color.FromArgb(200, 191, 246, 221)), new Point(w / 2 - 24, h / 2 + 6));
            DrawText(dc, "+" + g.Coins + " coins", 9,
                new SolidColorBrush(ColorUtil.Parse("#FFD166")), new Point(w / 2 - 26, h / 2 + 24));
        }

        private static void DrawDish(DrawingContext dc, string dish, double x, double y, double r)
        {
            switch (dish)
            {
                case "fries":
                    var box = new SolidColorBrush(ColorUtil.Parse("#E0574A"));
                    box.Freeze();
                    dc.DrawRoundedRectangle(box, null, new Rect(x - r * 0.8, y - r * 0.1, r * 1.6, r * 1.2), 1.5, 1.5);
                    for (int i = -1; i <= 1; i++)
                        dc.DrawLine(new Pen(new SolidColorBrush(ColorUtil.Parse("#F6C948")), 1.6),
                            new Point(x + i * r * 0.42, y - r * 0.1), new Point(x + i * r * 0.5, y - r * 1.05));
                    break;
                case "shake":
                    var cup = new StreamGeometry();
                    using (var c = cup.Open())
                    {
                        c.BeginFigure(new Point(x - r * 0.55, y - r * 0.85), true, true);
                        c.LineTo(new Point(x + r * 0.55, y - r * 0.85), true, false);
                        c.LineTo(new Point(x + r * 0.35, y + r * 0.95), true, false);
                        c.LineTo(new Point(x - r * 0.35, y + r * 0.95), true, false);
                    }
                    dc.DrawGeometry(new SolidColorBrush(ColorUtil.Parse("#F6A6C1")), null, cup);
                    dc.DrawEllipse(new SolidColorBrush(ColorUtil.Parse("#FFF2F7")), null,
                        new Point(x, y - r * 0.85), r * 0.55, r * 0.3);
                    break;
                default:  // burger
                    dc.DrawEllipse(new SolidColorBrush(ColorUtil.Parse("#E0A458")), null,
                        new Point(x, y - r * 0.45), r * 0.95, r * 0.55);
                    dc.DrawRoundedRectangle(new SolidColorBrush(ColorUtil.Parse("#8CC152")), null,
                        new Rect(x - r * 0.95, y - r * 0.15, r * 1.9, r * 0.4), 1, 1);
                    dc.DrawRoundedRectangle(new SolidColorBrush(ColorUtil.Parse("#7A4A2A")), null,
                        new Rect(x - r * 0.85, y + r * 0.15, r * 1.7, r * 0.45), 2, 2);
                    dc.DrawEllipse(new SolidColorBrush(ColorUtil.Parse("#D99A52")), null,
                        new Point(x, y + r * 0.62), r * 0.9, r * 0.4);
                    break;
            }
        }

        private static FormattedText Text(string text, double size, Brush brush) =>
            new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                size, brush, 1.0);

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
