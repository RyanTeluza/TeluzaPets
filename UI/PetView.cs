using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TeluzaPets.Core;

namespace TeluzaPets.UI
{
    public sealed class PetView : FrameworkElement
    {
        private sealed class Particle
        {
            public double X, Y, VX, VY, Life, MaxLife, Size, Rot;
            public string Kind = "heart";
            public Color Color;
        }

        private static readonly Geometry HeartGeo = Geometry.Parse(
            "M50,88 C20,64 6,46 6,30 C6,14 22,8 34,8 C43,8 48,13 50,18 C52,13 57,8 66,8 C78,8 94,14 94,30 C94,46 80,64 50,88 Z");

        private PetState _pet = new();
        private AppSettings _settings = new();
        private readonly Random _rnd = new();
        private readonly List<Particle> _parts = new();

        private double _t;
        private double _blinkTimer = 3;
        private double _blinkT;
        private double _eatLeft;
        private string _eatGlyph = "";
        private Color _eatColor = Colors.White;
        private double _msgLeft;
        private string _msg = "";
        private double _ambientTimer = 1.5;

        private SpeciesDef _species = GameData.SpeciesOf("mochi");
        private SolidColorBrush _body = Brushes.White, _accent = Brushes.White,
            _belly = Brushes.White, _blush = Brushes.White, _dark = Brushes.Black,
            _mark = Brushes.White;
        /// <summary>none | spots | stars | stripes | patch</summary>
        private string _pattern = "none";
        private Color _bodyReal = Color.FromRgb(143, 227, 196);
        /// <summary>How thick the pet's dark outlines are, in pixels, for the size it is drawn at.</summary>
        private double _outline = 1;
        private LinearGradientBrush _bodyGrad = new();
        private LinearGradientBrush _bgDay = new(), _bgNight = new();

        private static readonly double[] StarX = new double[28];
        private static readonly double[] StarY = new double[28];
        private static readonly double[] StarP = new double[28];
        private static readonly double[] StarS = new double[28];

        static PetView()
        {
            var r = new Random(12345);
            for (int i = 0; i < StarX.Length; i++)
            {
                StarX[i] = r.NextDouble();
                StarY[i] = r.NextDouble() * 0.75;
                StarP[i] = r.NextDouble() * Math.PI * 2;
                StarS[i] = 0.6 + r.NextDouble() * 1.3;
            }
            HeartGeo.Freeze();
        }

        public PetView()
        {
            HeartGeo.Freeze();
            RefreshTheme();
            _bgDay = new LinearGradientBrush(
                ColorUtil.Parse("#0B2017", Colors.Black),
                ColorUtil.Parse("#06110C", Colors.Black), 90);
            _bgNight = new LinearGradientBrush(
                ColorUtil.Parse("#071421", Colors.Black),
                ColorUtil.Parse("#040A11", Colors.Black), 90);
            _bgDay.Freeze();
            _bgNight.Freeze();
        }

        public void Bind(PetState pet, AppSettings settings)
        {
            _pet = pet;
            _settings = settings;
            RefreshTheme();
            InvalidateVisual();
        }

        public void RefreshTheme()
        {
            _species = GameData.SpeciesOf(_pet.Species);

            // the colourway decides the actual colours; species supplies the shape
            var (bodyColor, accentColor, bellyColor, blushColor, pattern) =
                Looks.Resolve(_pet.Species, _pet.Variant);
            _pattern = pattern;
            _bodyReal = bodyColor;
            _body = new SolidColorBrush(bodyColor);
            _body.Freeze();
            _accent = new SolidColorBrush(accentColor);
            _accent.Freeze();
            _belly = new SolidColorBrush(bellyColor);
            _belly.Freeze();
            _blush = new SolidColorBrush(blushColor);
            _blush.Freeze();
            _dark = ColorUtil.WithAlpha(ColorUtil.Shade(bodyColor, -0.55), 255);
            _mark = ColorUtil.WithAlpha(ColorUtil.Shade(bodyColor, 0.34), 205);

            _bodyGrad = new LinearGradientBrush(ColorUtil.Shade(bodyColor, 0.30), bodyColor, 90);
            _bodyGrad.Freeze();
            InvalidateVisual();
        }

        /// <summary>Picks up a replacement pet object (after the welcome screen hands out an egg).</summary>
        public void Rebind() => Bind(_pet, _settings);

        public void ResetForNewPet()
        {
            _parts.Clear();
            _eatLeft = 0;
            _msgLeft = 0;
            _t = 0;
            RefreshTheme();
        }

        // ------------------------------------------------------------------ title screen + hatch
        /// <summary>The front door drawn on the glass, or null when a buddy is on screen.</summary>
        public TitleScreen? MenuScreen { get; set; }

        private double _hatchLeft;

        /// <summary>Raised the moment the hatch animation finishes, so the buddy can be born on cue.</summary>
        public event Action? Hatched;

        /// <summary>A hatch in progress on the glass: the egg wobbles, cracks, and the buddy steps out.</summary>
        public bool Hatching => _hatchLeft > 0;

        public void ShowMenuScreen()
        {
            _parts.Clear();
            _msgLeft = 0;
            _hatchLeft = 0;
            InvalidateVisual();
        }

        public void ShowPetScreen()
        {
            MenuScreen = null;
            InvalidateVisual();
        }

        /// <summary>Rolls the hatch animation for the egg that was just picked.</summary>
        public void PlayHatchAnimation()
        {
            MenuScreen = null;
            _hatchLeft = 3.4;
            _parts.Clear();
            InvalidateVisual();
            Sparkle("#BFF6DD", 10);
        }

        public void Advance(double dt)
        {
            dt = Math.Clamp(dt, 0, 0.12);
            _t += dt;

            if (MenuScreen != null)
            {
                MenuScreen.Advance(dt);
                InvalidateVisual();
            }

            if (_hatchLeft > 0)
            {
                double before = _hatchLeft;
                _hatchLeft = Math.Max(0, _hatchLeft - dt);
                // the crack moment gets a little spray of shell bits
                if (before > 1.5 && _hatchLeft <= 1.5) Sparkle("#FFF6E2", 14);
                if (_hatchLeft == 0 && before > 0)
                {
                    Sparkle("#8CFFC9", 12);
                    Hatched?.Invoke();
                }
                InvalidateVisual();
            }

            // power-down fade: the LCD dims over ~1.4s instead of snapping to black
            double target = _powerOff ? 0 : 1;
            if (Math.Abs(_powerLevel - target) > 0.001)
            {
                _powerLevel += Math.Sign(target - _powerLevel) * Math.Min(Math.Abs(target - _powerLevel), dt / 1.4);
                InvalidateVisual();
            }
            else _powerLevel = target;

            _blinkTimer -= dt;
            if (_blinkTimer <= 0)
            {
                _blinkT = 0.14;
                _blinkTimer = 2.2 + _rnd.NextDouble() * 3.6;
            }
            if (_blinkT > 0) _blinkT = Math.Max(0, _blinkT - dt);

            if (_eatLeft > 0) _eatLeft = Math.Max(0, _eatLeft - dt);
            if (_msgLeft > 0) _msgLeft = Math.Max(0, _msgLeft - dt);

            if (_settings.Particles)
            {
                _ambientTimer -= dt;
                if (_ambientTimer <= 0 && !_pet.Asleep && !_pet.IsEgg)
                {
                    _ambientTimer = 1.4 + _rnd.NextDouble() * 2.2;
                    if (_pet.Mood == "happy")
                    {
                        Spawn("spark", ColorUtil.Parse("#FFD166", Colors.Gold), 4);
                    }
                }
            }

            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                var p = _parts[i];
                p.Life -= dt;
                p.X += p.VX * dt;
                p.Y += p.VY * dt;
                if (p.Kind == "heart") p.VY += 14 * dt;
                else if (p.Kind == "bubble") p.X += Math.Sin(p.Life * 9 + p.Rot) * 12 * dt;
                if (p.Life <= 0) _parts.RemoveAt(i);
            }

            InvalidateVisual();
        }

        public void PetIt()
        {
            for (int i = 0; i < 3; i++) Spawn("heart", ColorUtil.Parse("#FF8FB1", Colors.Pink), 12);
        }

        public void Eat(string glyph, string colorHex)
        {
            _eatGlyph = glyph;
            _eatColor = ColorUtil.Parse(colorHex, Colors.White);
            _eatLeft = 1.5;
            Spawn("spark", _eatColor, 5);
        }

        public void ClearMessage()
        {
            _msgLeft = 0;
            _msg = "";
            InvalidateVisual();
        }

        public void Sparkle(string colorHex, int count = 9)
        {
            Spawn("spark", ColorUtil.Parse(colorHex, Colors.Gold), count);
        }

        public void Bubbles()
        {
            Spawn("bubble", ColorUtil.Parse("#9FE8FF", Colors.LightBlue), 10);
        }

        /// <summary>Seconds left on the current eat/pick animation (0 when idle).</summary>
        public double EatLeft => _eatLeft;

        /// <summary>How many effects are alive on screen, so a test can prove an animation fired.</summary>
        public int LiveParticles => _parts.Count;

        public void ShowMessage(string text, double seconds = 3.5)
        {
            _msg = text ?? "";
            _msgLeft = seconds;
            InvalidateVisual();
        }

        private void Spawn(string kind, Color color, int count)
        {
            var sp = GameData.SpeciesOf(_pet.Species);
            double sx = 16, sy = 16;
            for (int i = 0; i < count; i++)
            {
                double baseY = kind == "spark" ? ActualHeight * 0.36 : ActualHeight * 0.46;
                _parts.Add(new Particle
                {
                    Kind = kind,
                    X = sx + ActualWidth * 0.5 + (_rnd.NextDouble() - 0.5) * ActualWidth * 0.45,
                    Y = sy + baseY + (_rnd.NextDouble() - 0.4) * ActualHeight * 0.22,
                    VX = (_rnd.NextDouble() - 0.5) * (kind == "bubble" ? 16 : 34),
                    VY = kind == "bubble" ? -20 - _rnd.NextDouble() * 20 : -26 - _rnd.NextDouble() * 22,
                    MaxLife = kind == "spark" ? 0.7 + _rnd.NextDouble() * 0.5 : 1.0 + _rnd.NextDouble() * 0.8,
                    Life = 1,
                    Size = kind == "heart" ? 8 + _rnd.NextDouble() * 6
                         : kind == "bubble" ? 2.5 + _rnd.NextDouble() * 3.5
                         : 2.5 + _rnd.NextDouble() * 2.5,
                    Rot = _rnd.NextDouble() * 6.28,
                    Color = color
                });
            }
            foreach (var p in _parts) p.Life = p.MaxLife;
            InvalidateVisual();
        }

        public bool ForceNight { get; set; }

        /// <summary>When the device is powered off the LCD goes dark and the pet sleeps.</summary>
        public bool PowerOff
        {
            get => _powerOff;
            set
            {
                if (_powerOff == value) return;
                _powerOff = value;
                if (value) _powerLevel = 1;
                InvalidateVisual();
            }
        }

        private bool _powerOff;
        private double _powerLevel = 1;

        private void DrawPowerOff(DrawingContext dc, double w, double h)
        {
            double k = Math.Clamp(1 - _powerLevel, 0, 1);
            var black = new SolidColorBrush(Color.FromRgb(12, 22, 20));
            black.Freeze();
            dc.PushOpacity(k);
            dc.DrawRoundedRectangle(black, null, new Rect(0, 0, w, h), 18, 18);

            // what is still on the glass when the lights are out
            double a = Math.Max(0, Math.Min(1, _powerLevel));
            // what is still on the glass when the lights are out: the buddy, on a dark screen
            if (!_pet.IsEgg)
            {
                dc.PushOpacity(0.34 * a);
                DrawPet(dc, w, h, true);
                dc.Pop();
            }

            // slow scanline shimmer so the dark screen still looks "on"
            var sheen = new LinearGradientBrush(Color.FromArgb(0, 140, 240, 210), Color.FromArgb(0, 0, 0, 0),
                90);
            sheen.Freeze();
            double y = (h * ((_t * 0.06) % 1));
            var band = new LinearGradientBrush(Color.FromArgb(0, 120, 220, 200),
                Color.FromArgb(0, 0, 0, 0), 90);
            band.GradientStops.Insert(1, new GradientStop(Color.FromArgb((byte)(34 * a), 120, 220, 200), 0.5));
            band.Freeze();
            dc.PushOpacity(a);
            dc.DrawRectangle(band, null, new Rect(0, y, w, 2));
            dc.Pop();

            // a tiny standby light
            double cx = w - 16, cy = 14;
            var dot = new SolidColorBrush(Color.FromArgb((byte)(70 * a), 140, 255, 190));
            dot.Freeze();
            dc.DrawEllipse(dot, null, new Point(cx, cy), 1.8, 1.8);
            dc.Pop();
        }

        // ------------------------------------------------------------------ the grave
        /// <summary>
        /// The little stone that replaces the buddy when they have gone. Carved with who they were,
        /// how long they lasted, and the last line they left behind.
        /// </summary>
        private void DrawGrave(DrawingContext dc, double w, double h, bool night)
        {
            double floor = h * 0.78;
            double cw = w * 0.52, ch = h * 0.42;
            double cx = w * 0.5, top = floor - ch;

            // a soft mound of earth around the stone
            dc.DrawEllipse(SolidBrush(Color.FromArgb(80, 0, 0, 0)), null, new Point(cx, floor + 2), cw * 0.78, ch * 0.16);

            // the stone: a rounded slab with a little arched top
            var stone = new LinearGradientBrush(
                night ? Color.FromRgb(0x4A, 0x52, 0x5C) : Color.FromRgb(0x7A, 0x84, 0x90),
                night ? Color.FromRgb(0x2E, 0x35, 0x3E) : Color.FromRgb(0x52, 0x5B, 0x67), 90);
            stone.Freeze();
            var slab = new StreamGeometry();
            using (var g = slab.Open())
            {
                g.BeginFigure(new Point(cx - cw / 2, floor), true, true);
                g.LineTo(new Point(cx - cw / 2, top + ch * 0.22), true, false);
                g.QuadraticBezierTo(new Point(cx - cw / 2, top), new Point(cx - cw * 0.12, top), true, false);
                g.QuadraticBezierTo(new Point(cx + cw / 2, top), new Point(cx + cw / 2, top + ch * 0.22), true, false);
                g.LineTo(new Point(cx + cw / 2, floor), true, false);
            }
            slab.Freeze();
            var outline = new Pen(SolidBrush(night ? Color.FromRgb(0x1A, 0x20, 0x28) : Color.FromRgb(0x3A, 0x42, 0x4C)), 1.2);
            outline.Freeze();
            dc.DrawGeometry(stone, outline, slab);

            // a tuft of grass at the foot and a tiny flower
            for (int i = 0; i < 5; i++)
            {
                double gx = cx - cw * 0.5 + i * cw * 0.25 + Math.Sin(i * 1.7) * 3;
                var pen = new Pen(Hal(night ? "#2E6B52" : "#2F8F68", 220), 1.4);
                pen.Freeze();
                dc.DrawLine(pen, new Point(gx, floor + ch * 0.06), new Point(gx + Math.Sin(i) * 2.5, floor - 2 - ch * 0.05));
            }
            dc.DrawEllipse(SolidBrush(Color.FromRgb(0xFF, 0xC8, 0x6B)), null, new Point(cx - cw * 0.34, floor - 3), 2.2, 2.2);

            // name and dates, carved in a lighter shade
            Color ink = night ? Color.FromRgb(0xE6, 0xEE, 0xF4) : Color.FromRgb(0x1B, 0x22, 0x2A);
            double nameY = top + ch * 0.24;
            var name = Txt(_pet.Name.Length > 14 ? _pet.Name[..14] : _pet.Name, 13, SolidBrush(ink),
                FontWeights.Bold, "Segoe UI");
            name.MaxTextWidth = cw * 0.86;
            dc.DrawText(name, new Point(cx - name.Width / 2, nameY));

            string age = GameData.FormatAge(_pet.AgeSeconds);
            var dates = Txt("lived " + age, 8.5, ColorUtil.WithAlpha(ink, 190), FontWeights.Normal, "Segoe UI");
            dates.MaxTextWidth = cw * 0.86;
            dc.DrawText(dates, new Point(cx - dates.Width / 2, nameY + 17));

            // last words, wrapped by hand to fit the stone
            string words = _pet.Epitaph ?? "";
            double wrapW = cw * 0.78;
            var lines = new System.Collections.Generic.List<string>();
            var current = "";
            foreach (var word in words.Split(' '))
            {
                string trial = current.Length == 0 ? word : current + " " + word;
                var ft = Txt(trial, 8.5, SolidBrush(ink), FontWeights.Normal, "Segoe UI");
                ft.MaxTextWidth = wrapW;
                if (ft.Width > wrapW && current.Length > 0)
                {
                    lines.Add(current);
                    current = word;
                }
                else current = trial;
            }
            if (current.Length > 0) lines.Add(current);
            if (lines.Count > 4) lines.RemoveRange(4, lines.Count - 4);

            double y = nameY + 30;
            foreach (var line in lines)
            {
                var ft = Txt(line, 8.5, ColorUtil.WithAlpha(ink, 225), FontWeights.Normal, "Segoe UI");
                ft.MaxTextWidth = wrapW;
                dc.DrawText(ft, new Point(cx - ft.Width / 2, y));
                y += 11;
            }

            // a slow candle glow so the screen never looks switched off
            double flicker = 0.55 + Math.Sin(_t * 3.1) * 0.12 + Math.Sin(_t * 7.7) * 0.05;
            var glow = new RadialGradientBrush(
                Color.FromArgb((byte)(70 * flicker), 0xFF, 0xD1, 0x8A),
                Color.FromArgb(0, 0, 0, 0));
            glow.Freeze();
            dc.DrawEllipse(glow, null, new Point(cx + cw * 0.42, floor - ch * 0.30), ch * 0.30, ch * 0.30);
            dc.DrawRectangle(SolidBrush(Color.FromRgb(0xF6, 0xF1, 0xE4)), null,
                new Rect(cx + cw * 0.42 - 2, floor - ch * 0.24, 4, 11));
            dc.DrawEllipse(SolidBrush(Color.FromRgb(0xFF, 0xE2, 0x8A)), null, new Point(cx + cw * 0.42, floor - ch * 0.26), 1.6, 2.2);
        }

        private static Brush SolidBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 20) return;

            bool night = _settings.DayNight && (ForceNight ||
                         DateTime.Now.Hour >= 20 || DateTime.Now.Hour < 7);

            if (_powerOff)
            {
                DrawPowerOff(dc, w, h);
                return;
            }

            // the machine's own front door takes over the whole glass
            if (MenuScreen != null)
            {
                var clip = new RectangleGeometry(new Rect(0, 0, w, h), 18, 18);
                dc.PushClip(clip);
                MenuScreen.Draw(dc, w, h);
                dc.Pop();
                return;
            }

            var roomClip = new RectangleGeometry(new Rect(0, 0, w, h), 18, 18);
            dc.PushClip(roomClip);
            DrawRoom(dc, w, h, night);
            if (night) DrawStars(dc, w, h);
            dc.Pop();

            if (_pet.Dead)
            {
                DrawGrave(dc, w, h, night);
                DrawFooter(dc, w, h);
                return;
            }

            // the header goes on first so the buddy is never hidden behind its own name
            DrawFooter(dc, w, h);

            if (_pet.IsEgg || (_hatchLeft > 1.6))
            {
                DrawHatchingEgg(dc, w, h, night);
            }
            else
            {
                DrawPet(dc, w, h, night);
            }

            DrawParticles(dc);

            if (_settings.ShowBars) DrawBars(dc, w, h);

            if (_eatLeft > 0 && _eatGlyph.Length > 0)
            {
                double alpha = Math.Min(1, _eatLeft / 0.5);
                var ft = Txt(_eatGlyph, 22, ColorUtil.WithAlpha(_eatColor, (byte)(alpha * 255)), FontWeights.Normal, "Segoe UI");
                double ex = w * 0.5 + PetSize(w, h) * 0.62;
                double ey = h * 0.52 + Math.Sin(_t * 9) * 3;
                dc.DrawText(ft, new Point(ex - ft.Width / 2, ey));
            }

            if (_pet.Asleep && !_pet.IsEgg)
            {
                DrawZzz(dc, w, h);
            }

            if (_msgLeft > 0 && _msg.Length > 0)
            {
                DrawMessage(dc, w, h, _msg, Math.Min(1, _msgLeft / 0.4));
            }
        }


        /// <summary>The egg on the glass: it wobbles, then cracks, then the buddy steps out of it.</summary>
        private void DrawHatchingEgg(DrawingContext dc, double w, double h, bool night)
        {
            if (_hatchLeft <= 0) { DrawEgg(dc, w, h); return; }

            double progress = 1 - _hatchLeft / 3.4;              // 0 at the start, 1 when done
            double cx = w * 0.5, cy = h * 0.52;
            double size = PetSize(w, h) * 1.15;

            // the wobble gets wilder the closer it gets
            double shake = Math.Sin(_t * (6 + progress * 16)) * (1.5 + progress * 5);
            dc.PushTransform(new TranslateTransform(shake, 0));

            // the shell
            var shell = new LinearGradientBrush(Color.FromRgb(0xFF, 0xF6, 0xE2), Color.FromRgb(0xEC, 0xFF, 0xF4), 90);
            shell.Freeze();
            dc.DrawEllipse(shell, null, new Point(cx, cy), size * 0.42, size * 0.55);

            // cracks, growing with progress
            // jagged cracks: a few short zig-zags spreading out from the middle
            var crack = new Pen(new SolidColorBrush(Color.FromArgb((byte)(170 + 80 * progress), 0x2E, 0x4A, 0x3C)), 1.6);
            crack.Freeze();
            int cracks = (int)Math.Ceiling(progress * 4);
            for (int i = 0; i < cracks; i++)
            {
                double a = i * 1.9 + 0.4;
                double px = cx + Math.Cos(a) * size * 0.05;
                double py = cy + Math.Sin(a) * size * 0.05;
                var figure = new StreamGeometry();
                using (var g = figure.Open())
                {
                    g.BeginFigure(new Point(px, py), false, false);
                    double len = size * (0.16 + progress * 0.20);
                    for (int step = 1; step <= 4; step++)
                    {
                        double wobble = (step % 2 == 0 ? 0.25 : -0.25);
                        double ang = a + wobble;
                        g.LineTo(new Point(px + Math.Cos(ang) * len * step / 4, py + Math.Sin(ang) * len * step / 4 * 1.5), true, false);
                    }
                }
                figure.Freeze();
                dc.DrawGeometry(null, crack, figure);
            }

            // near the end the lid lifts and the buddy peeks out
            if (progress > 0.72)
            {
                double lift = (progress - 0.72) / 0.28;
                dc.PushOpacity(Math.Min(1, lift * 1.4));
                DrawPet(dc, w, h, night);
                dc.Pop();
            }
            else
            {
                // the shell shakes harder and a bright seam glows along the middle
                var seam = new Pen(new SolidColorBrush(Color.FromArgb((byte)(180 * progress), 0x8C, 0xFF, 0xC9)), 2);
                seam.Freeze();
                dc.DrawLine(seam, new Point(cx - size * 0.34, cy), new Point(cx + size * 0.34, cy));
            }

            dc.Pop();

            var hint = Txt("it's coming...", Math.Min(w * 0.05, 11), ColorUtil.WithAlpha(Color.FromRgb(0xBF, 0xF6, 0xDD), 200), FontWeights.SemiBold, "Consolas");
            dc.DrawText(hint, new Point(w / 2 - hint.Width / 2, h * 0.86));
        }

        // ------------------------------------------------------------------ rooms
        /// <summary>Which room the buddy lives in: painted behind everything else on the LCD.</summary>
        private void DrawRoom(DrawingContext dc, double w, double h, bool night)
        {
            string room = _settings?.Room ?? "room_meadow";
            double floor = h * 0.66;

            switch (room)
            {
                case "room_cabin": DrawCabin(dc, w, h, night, floor); return;
                case "room_starship": DrawStarship(dc, w, h, night, floor); return;
                case "room_aquarium": DrawAquarium(dc, w, h, night, floor); return;
                case "room_sakura": DrawSakura(dc, w, h, night, floor); return;
                default:
                    // the friendly default meadow: soft sky, a couple of rolling hills
                    dc.DrawRectangle(night
                        ? Grad("#10233A", "#081420")
                        : Grad("#123A2C", "#0A2018"), null, new Rect(0, 0, w, h));
                    double bob = Math.Sin(_t * 0.35) * 3;
                    dc.DrawEllipse(night ? Hal("#14304A", 200) : Hal("#1B5340", 210), null,
                        new Point(w * 0.2, h * 0.62 + bob), w * 0.5, h * 0.14);
                    dc.DrawEllipse(night ? Hal("#1A3C58", 170) : Hal("#226A4E", 180), null,
                        new Point(w * 0.85, h * 0.68 - bob), w * 0.45, h * 0.12);
                    // a few little flowers and grass tufts, so the buddy has somewhere to sit
                    for (int i = 0; i < 7; i++)
                    {
                        double fx = w * (0.06 + i * 0.13);
                        double fy = h * 0.74 + Math.Sin(i * 2.1) * h * 0.03;
                        string c = i % 3 == 0 ? "#FFD166" : i % 3 == 1 ? "#FFB3C9" : "#BFF6DD";
                        dc.DrawEllipse(Hal(c, (byte)(night ? 90 : 150)), null, new Point(fx, fy), 1.8, 1.8);
                    }
                    return;
            }
        }

        private void DrawCabin(DrawingContext dc, double w, double h, bool night, double floor)
        {
            // log walls, warm lamp light and a rainy window
            dc.DrawRectangle(Grad("#3B2A20", "#241A14"), null, new Rect(0, 0, w, h));
            for (double y = h * 0.06; y < floor; y += h * 0.075)
                dc.DrawRectangle(Hal("#000000", 46), null, new Rect(0, y, w, 2.5));
            dc.DrawRectangle(Grad("#4A3427", "#33231A"), null, new Rect(0, floor, w, h - floor));
            for (double x = -h; x < w; x += w * 0.16)
            {
                var plank = new StreamGeometry();
                using (var c = plank.Open())
                {
                    c.BeginFigure(new Point(x, floor), false, false);
                    c.LineTo(new Point(x + h * 0.22, h), true, false);
                }
                plank.Freeze();
                dc.DrawGeometry(null, new Pen(Hal("#000000", 40), 1.4), plank);
            }
            dc.DrawRectangle(Hal("#000000", 70), null, new Rect(0, floor - 1, w, 3));

            // window with rain
            double wx = w * 0.70, wy = h * 0.16, ww = w * 0.24, wh = h * 0.20;
            dc.DrawRoundedRectangle(Grad("#1D3550", "#101E2E"), null, new Rect(wx, wy, ww, wh), 3, 3);
            for (int i = 0; i < 9; i++)
            {
                double t = (_t * 0.6 + i * 0.37) % 1;
                dc.DrawRectangle(Hal("#8FC7E8", 110), null,
                    new Rect(wx + 3 + (i * 37 % 100) / 100.0 * (ww - 6), wy + t * wh, 1, 3.4));
            }
            var frame = new Pen(Hal("#6B4A33", 255), 2.2);
            dc.DrawRoundedRectangle(null, frame, new Rect(wx, wy, ww, wh), 3, 3);
            dc.DrawLine(frame, new Point(wx + ww / 2, wy), new Point(wx + ww / 2, wy + wh));
            dc.DrawLine(frame, new Point(wx, wy + wh / 2), new Point(wx + ww, wy + wh / 2));
            double lampGlow = night ? 0.55 : 0.28;
            dc.DrawEllipse(Rad("#FFC27A", (byte)(lampGlow * 255)), null,
                new Point(wx + ww / 2, wy + wh / 2), ww * 0.42, wh * 0.44);
            dc.DrawRectangle(Hal("#7A5334", 220), null, new Rect(wx, wy + wh - 1, ww, 3));

            // warm fire glow, low and left
            double flick = 0.6 + Math.Sin(_t * 7.3) * 0.12 + Math.Sin(_t * 3.1) * 0.08;
            dc.DrawEllipse(Rad("#FFB066", (byte)(70 * flick)), null,
                new Point(w * 0.22, floor + h * 0.05), w * 0.20, h * 0.11);
            dc.DrawRectangle(Hal("#1B120D", 255), null, new Rect(w * 0.09, floor - h * 0.02, w * 0.26, h * 0.10));
            for (int i = 0; i < 3; i++)
            {
                double f = 0.75 + Math.Sin(_t * (5.4 + i) + i * 1.7) * 0.22;
                dc.DrawEllipse(Rad(i == 0 ? "#FF9A4D" : i == 1 ? "#FFC46B" : "#FFE9A8", (byte)(200 * f)), null,
                    new Point(w * (0.18 + i * 0.032), floor + h * 0.055 - i * 2), w * (0.014 + i * 0.006), h * (0.026 - i * 0.004));
            }
            // a little shelf and a mug
            dc.DrawRoundedRectangle(Hal("#5A3E2B", 255), null, new Rect(w * 0.06, h * 0.14, w * 0.20, 3), 1.5, 1.5);
            dc.DrawRoundedRectangle(Hal("#C96F5A", 255), null, new Rect(w * 0.09, h * 0.115, 7, 7), 2, 2);
            dc.DrawRoundedRectangle(Hal("#7FB7D9", 255), null, new Rect(w * 0.15, h * 0.11, 6, 8), 2, 2);
        }

        private void DrawStarship(DrawingContext dc, double w, double h, bool night, double floor)
        {
            dc.DrawRectangle(Grad("#0D1B2E", "#0A1220"), null, new Rect(0, 0, w, h));
            // star field drifting slowly
            for (int i = 0; i < 26; i++)
            {
                double sx = (StarX[i] + _t * 0.012) % 1;
                double a = 0.35 + Math.Sin(_t * 1.4 + StarP[i]) * 0.25;
                dc.DrawRectangle(Rad("#D6E8FF", (byte)(a * 255)), null,
                    new Rect(sx * w, StarY[i] * h * 0.8 + 6, StarS[i], StarS[i]));
            }
            // planet
            dc.DrawEllipse(Grad("#5B7FB0", "#2A3E5E"), null, new Point(w * 0.18, h * 0.34), w * 0.11, w * 0.11);

            // the porthole frame over the right shoulder, the pet stands on the deck
            double px = w * 0.80, py = h * 0.30, pr = w * 0.20;
            dc.DrawEllipse(Hal("#0B1320", 255), new Pen(Hal("#45607F", 255), 3.2), new Point(px, py), pr, pr);
            dc.DrawEllipse(null, new Pen(Hal("#2C3F57", 255), 1), new Point(px, py), pr * 0.8, pr * 0.8);

            // console panel
            dc.DrawRoundedRectangle(Hal("#16222F", 255), new Pen(Hal("#2E455C", 255), 1),
                new Rect(w * 0.05, floor - h * 0.02, w * 0.36, h * 0.12), 6, 6);
            for (int i = 0; i < 4; i++)
            {
                double blink = 0.45 + Math.Sin(_t * (2.2 + i * 0.8) + i) * 0.45;
                string col = i % 2 == 0 ? "#7FE7B7" : "#8FD3FF";
                dc.DrawEllipse(Rad(col, (byte)(blink * 255)), null,
                    new Point(w * (0.10 + i * 0.065), floor + h * 0.035), 2.4, 2.4);
            }
            // deck line
            dc.DrawRectangle(Hal("#000000", 90), null, new Rect(0, floor, w, 2));
            dc.DrawRectangle(Grad("#16212E", "#101A24"), null, new Rect(0, floor + 2, w, h - floor));
        }

        private void DrawAquarium(DrawingContext dc, double w, double h, bool night, double floor)
        {
            dc.DrawRectangle(Grad(night ? "#0B2733" : "#0F3A44", night ? "#06151E" : "#0A2A33"), null, new Rect(0, 0, w, h));
            // light shafts from above
            for (int i = 0; i < 4; i++)
            {
                var beam = new StreamGeometry();
                using (var c = beam.Open())
                {
                    double x = w * (0.12 + i * 0.24) + Math.Sin(_t * 0.4 + i) * 6;
                    c.BeginFigure(new Point(x, 0), true, true);
                    c.LineTo(new Point(x + w * 0.07, 0), true, false);
                    c.LineTo(new Point(x + w * 0.16, floor + h * 0.1), true, false);
                    c.LineTo(new Point(x + w * 0.01, floor + h * 0.1), true, false);
                }
                beam.Freeze();
                dc.DrawGeometry(Rad("#9BE8FF", 20), null, beam);
            }
            // sand
            dc.DrawRectangle(Grad("#3A3222", "#221E15"), null, new Rect(0, floor, w, h - floor));
            for (int i = 0; i < 5; i++)
            {
                double sway = Math.Sin(_t * (1.1 + i * 0.2) + i) * 4;
                double bx = w * (0.08 + i * 0.21);
                var weed = new StreamGeometry();
                using (var c = weed.Open())
                {
                    c.BeginFigure(new Point(bx, h), false, false);
                    c.BezierTo(new Point(bx + sway, floor + h * 0.04), new Point(bx - sway, floor - h * 0.05),
                        new Point(bx + sway * 1.6, floor - h * 0.09), true, false);
                }
                weed.Freeze();
                dc.DrawGeometry(null, new Pen(Hal("#3FA88A", 220), 2.4), weed);
            }
            // drifting fish
            for (int i = 0; i < 4; i++)
            {
                double t = (_t * (0.06 + i * 0.015) + i * 0.28) % 1;
                double fx = (i % 2 == 0 ? t : 1 - t) * w;
                double fy = h * (0.16 + i * 0.11) + Math.Sin(_t * 1.3 + i) * 3;
                string col = i % 2 == 0 ? "#FFB27A" : "#8FE3C4";
                dc.DrawEllipse(Hal(col, 190), null, new Point(fx, fy), 4.2, 2.6);
                var tail = new StreamGeometry();
                using (var c = tail.Open())
                {
                    double dir = i % 2 == 0 ? -1 : 1;
                    c.BeginFigure(new Point(fx + dir * 4, fy), true, true);
                    c.LineTo(new Point(fx + dir * 8, fy - 3), true, false);
                    c.LineTo(new Point(fx + dir * 8, fy + 3), true, false);
                }
                tail.Freeze();
                dc.DrawGeometry(Hal(col, 160), null, tail);
            }
            // bubbles
            for (int i = 0; i < 7; i++)
            {
                double t = (_t * 0.22 + i * 0.16) % 1;
                double bxp = w * (0.15 + (i * 53 % 100) / 100.0 * 0.7) + Math.Sin(_t * 2 + i) * 3;
                dc.DrawEllipse(null, new Pen(Hal("#BFEFFF", (byte)(140 * (1 - t))), 1),
                    new Point(bxp, h - t * (h * 0.8)), 1.6 + i % 3, 1.6 + i % 3);
            }
            // gravel line
            dc.DrawRectangle(Hal("#000000", 60), null, new Rect(0, floor, w, 2));
        }

        private void DrawSakura(DrawingContext dc, double w, double h, bool night, double floor)
        {
            dc.DrawRectangle(Grad(night ? "#1A1B33" : "#22304A", night ? "#0E1220" : "#16243A"), null, new Rect(0, 0, w, h));
            dc.DrawEllipse(Rad("#FFF3E0", night ? (byte)150 : (byte)90), null, new Point(w * 0.78, h * 0.13), 13, 13);
            // softly lit ground
            dc.DrawRectangle(Grad("#2B3A36", "#1B2724"), null, new Rect(0, floor, w, h - floor));
            // branches
            var branch = new Pen(Hal("#3A2A28", 230), 2.6);
            dc.DrawGeometry(null, branch, Bezier(
                new Point(-4, h * 0.10), new Point(w * 0.12, h * 0.14), new Point(w * 0.18, h * 0.20), new Point(w * 0.30, h * 0.17)));
            dc.DrawGeometry(null, branch, Bezier(
                new Point(w * 0.02, h * 0.05), new Point(w * 0.14, h * 0.04), new Point(w * 0.22, h * 0.09), new Point(w * 0.34, h * 0.05)));
            // blossom clusters
            string[] petalCols = { "#FFC4D6", "#FFB3C9", "#FFE0EA" };
            for (int i = 0; i < 16; i++)
            {
                double bx = w * (0.02 + (i * 37 % 100) / 100.0 * 0.36);
                double by = h * (0.03 + (i * 61 % 100) / 100.0 * 0.19);
                dc.DrawEllipse(Hal(petalCols[i % 3], 220), null, new Point(bx, by), 3.4, 3.0);
            }
            // drifting petals
            for (int i = 0; i < 14; i++)
            {
                double t = (_t * 0.05 + i * 0.071) % 1;
                double px = (w * (i * 0.131 % 1.0) + Math.Sin(_t * 0.8 + i) * 16) % w;
                double py = t * h;
                double rot = _t * 1.6 + i;
                var pc = new MatrixTransform(Math.Cos(rot), Math.Sin(rot) * 0.5, -Math.Sin(rot) * 0.5, Math.Cos(rot), 0, 0);
                dc.PushTransform(pc);
                dc.DrawEllipse(Hal("#FFC4D6", (byte)(120 + 90 * Math.Sin(i + _t))), null, new Point(px, py), 2.4, 1.4);
                dc.Pop();
            }
            // stone lantern
            double lx = w * 0.86, ly = floor + h * 0.03;
            dc.DrawRectangle(Hal("#5A6058", 255), null, new Rect(lx - 4, ly - 12, 8, 12));
            dc.DrawRoundedRectangle(Hal("#6C756A", 255), null, new Rect(lx - 7, ly - 18, 14, 7), 2, 2);
            dc.DrawEllipse(Rad("#FFD9A0", night ? (byte)200 : (byte)120), null, new Point(lx, ly - 15), 9, 7);
        }

        private static StreamGeometry Bezier(Point a, Point b, Point c, Point d)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(a, false, false);
                ctx.BezierTo(b, c, d, true, false);
            }
            g.Freeze();
            return g;
        }

        private static Brush Grad(string top, string bottom)
        {
            var b = new LinearGradientBrush(ColorUtil.Parse(top, Colors.Black), ColorUtil.Parse(bottom, Colors.Black), 90);
            b.Freeze();
            return b;
        }

        private static SolidColorBrush Hal(string hex, byte alpha)
        {
            return ColorUtil.WithAlpha(ColorUtil.Parse(hex, Colors.Black), alpha);
        }

        private static SolidColorBrush Rad(string hex, byte alpha) => Hal(hex, alpha);

        private double PetSize(double w, double h)
        {
            double stage = _pet.StageId switch
            {
                "egg" => 0.66,
                "baby" => 0.74,
                "child" => 0.88,
                _ => 1.0
            };
            return Math.Min(w, h) * 0.42 * stage * Math.Clamp(_settings.PetScale, 0.7, 1.3);
        }

        /// <summary>
        /// The five vitals, along the bottom of the glass under the buddy. The labels are whole
        /// words rather than three letter codes, and the bars are tall enough to read across a desk.
        /// </summary>
        private void DrawBars(DrawingContext dc, double w, double h)
        {
            double pad = 12, gap = 7;
            double bw = (w - pad * 2 - gap * 4) / 5.0;
            if (bw < 10) return;

            var stats = new (string Label, double Value, Color Color)[]
            {
                ("FOOD", _pet.Fullness, ColorUtil.Parse("#FFB86B", Colors.Orange)),
                ("JOY", _pet.Joy, ColorUtil.Parse("#FF8FB1", Colors.Pink)),
                ("POWER", _pet.Energy, ColorUtil.Parse("#7FD7FF", Colors.LightBlue)),
                ("HYGIENE", _pet.Hygiene, ColorUtil.Parse("#B3A6FF", Colors.MediumPurple)),
                ("HEALTH", _pet.Health, ColorUtil.Parse("#7FE7B7", Colors.MintCream))
            };

            double barH = 6.5;
            double labelH = 11;
            double barY = h - 20 - barH;
            double labelY = barY - labelH - 1;

            for (int i = 0; i < stats.Length; i++)
            {
                double x = pad + i * (bw + gap);
                var (label, value, color) = stats[i];
                bool low = value < 20;
                if (low)
                {
                    double pulse = 0.55 + 0.45 * Math.Sin(_t * 6 + i);
                    color = ColorUtil.Shade(ColorUtil.Parse("#FF6B6B", Colors.Red), pulse * 0.15);
                }

                // the word: sized to the column, shrunk only if the column is genuinely too narrow
                double size = Math.Clamp(bw / 5.2, 7.5, 10.5);
                var ft = Txt(label, size, ColorUtil.WithAlpha(ColorUtil.Parse(low ? "#FFC2C2" : "#E4FFF9", Colors.White), 235), FontWeights.Bold);
                while (ft.Width > bw && size > 5.5)
                {
                    size -= 0.4;
                    ft = Txt(label, size, ColorUtil.WithAlpha(ColorUtil.Parse(low ? "#FFC2C2" : "#E4FFF9", Colors.White), 235), FontWeights.Bold);
                }
                dc.DrawText(ft, new Point(x + (bw - ft.Width) / 2, labelY));

                // the bar: a trough, then the fill, both rounded so they read at small sizes
                dc.DrawRoundedRectangle(ColorUtil.WithAlpha(Colors.White, 30),
                    new Pen(ColorUtil.WithAlpha(Colors.White, 26), 1),
                    new Rect(x, barY, bw, barH), barH / 2, barH / 2);

                double fill = Math.Clamp(value / 100.0, 0, 1);
                if (fill > 0.004)
                {
                    double fw = Math.Max(barH, bw * fill);
                    dc.DrawRoundedRectangle(ColorUtil.WithAlpha(color, 245), null,
                        new Rect(x, barY, fw, barH), barH / 2, barH / 2);
                }
            }
        }

        private void DrawStars(DrawingContext dc, double w, double h)
        {
            for (int i = 0; i < StarX.Length; i++)
            {
                double tw = 0.35 + 0.45 * (0.5 + 0.5 * Math.Sin(_t * 0.8 + StarP[i]));
                var c = Color.FromArgb((byte)(tw * 180), 190, 230, 255);
                dc.DrawEllipse(new SolidColorBrush(c), null,
                    new Point(StarX[i] * w, StarY[i] * h), StarS[i], StarS[i]);
            }

            var moon = Color.FromArgb(70, 220, 240, 255);
            dc.DrawEllipse(new SolidColorBrush(moon), null, new Point(w * 0.88, h * 0.15), 8, 8);
            dc.DrawEllipse(nightBrush, null, new Point(w * 0.90, h * 0.135), 7, 7);
        }

        private static readonly SolidColorBrush nightBrush = new(Color.FromArgb(255, 7, 18, 26));

        private void DrawEgg(DrawingContext dc, double w, double h)
        {
            double s = PetSize(w, h);
            double cx = w / 2, cy = h * 0.55;
            double wobble = Math.Sin(_t * 2.4) * 3.5;

            dc.PushTransform(new RotateTransform(wobble, cx, cy));

            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(30, 0, 0, 0)), null,
                new Point(cx + 2, cy + s * 0.95), s * 0.52, s * 0.10);

            var eggBrush = new LinearGradientBrush(
                Color.FromRgb(255, 250, 238), Color.FromRgb(226, 212, 186), 90);
            dc.DrawEllipse(eggBrush, new Pen(new SolidColorBrush(Color.FromRgb(200, 185, 158)), 1),
                new Point(cx, cy), s * 0.62, s * 0.76);

            var spot = new SolidColorBrush(Color.FromArgb(70, 143, 227, 196));
            var spots = new[]
            {
                (-0.28, -0.30, 0.10), (0.24, -0.14, 0.13), (-0.18, 0.16, 0.09),
                (0.28, 0.30, 0.08), (0.02, -0.44, 0.06)
            };
            foreach (var (dx, dy, r) in spots)
            {
                dc.DrawEllipse(spot, null, new Point(cx + dx * s, cy + dy * s), r * s, r * s);
            }

            if (_pet.AgeSeconds > 30)
            {
                var crack = new Pen(new SolidColorBrush(Color.FromArgb(150, 120, 108, 88)), 1.4);
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx - s * 0.16, cy - s * 0.10), false, false);
                    c.LineTo(new Point(cx - s * 0.02, cy + s * 0.02), true, false);
                    c.LineTo(new Point(cx + s * 0.10, cy - s * 0.08), true, false);
                    c.LineTo(new Point(cx + s * 0.20, cy + s * 0.03), true, false);
                }
                dc.DrawGeometry(null, crack, g);
            }

            dc.Pop();

            string hint = _pet.AgeSeconds > 33 ? "almost hatching..." : "shh... it's an egg";
            if (_msgLeft <= 0)
            {
                DrawTextCentered(dc, hint, 8.5,
                    ColorUtil.WithAlpha(ColorUtil.Parse("#8ED9B4", Colors.White), 190), w / 2, cy + s * 0.95);
            }
        }

        private void DrawPet(DrawingContext dc, double w, double h, bool night)
        {
            double s = PetSize(w, h);
            if (s < 4) return;
            _outline = Math.Max(1, s * 0.014);

            double cx = w / 2;
            double bob;
            double lift = 0;
            if (_pet.Asleep)
            {
                // asleep: drifts up and hovers there with a slow, deep breath
                bob = Math.Sin(_t * 1.15) * s * 0.045;
                lift = -s * 0.10;
            }
            else
            {
                bob = Math.Sin(_t * 2.15) * s * 0.035;
                if (_pet.Mood == "happy")
                {
                    bob += Math.Max(0, Math.Sin(_t * 4.2)) * s * 0.02;
                }
            }
            double cy = h * 0.50 + bob + lift;

            var bodyColor = ColorUtil.Parse(_species.Body, Color.FromRgb(143, 227, 196));

            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(36, 0, 0, 0)), null,
                new Point(cx, cy + s * 0.86), s * 0.60, s * 0.11);

            if (_species.Ears == "dragon")
            {
                // spread wings behind the body, and the cheek fins that make the silhouette read as a
                // dragon rather than a cat with nubs
                double grown = Math.Clamp((StageStep - 1) / 1.0, 0, 1);
                DrawWings(dc, cx, cy, s, 3 + (int)Math.Round(grown * 2));
            }
            DrawTail(dc, cx, cy, s);
            DrawEars(dc, cx, cy, s);
            DrawFeet(dc, cx, cy, s);

            // a dragon is not a ball: its head narrows into a long muzzle, drawn as part of the body so
            // the outline is continuous, and the cheek fins sit on top of it
            double grow = Math.Clamp((StageStep - 1) / 1.0, 0, 1);
            var bodyEdge = new Pen(_accent, Math.Max(1, s * 0.012));
            if (_species.Ears == "dragon")
            {
                var (hull, hullEdge) = DragonOutline(dc, cx, cy, s, grow, bodyEdge);
                dc.DrawGeometry(_bodyGrad, hullEdge, hull);
            }
            else
            {
                var bodyEllipse = new EllipseGeometry(new Point(cx, cy), s * 0.78, s * 0.73);
                dc.DrawGeometry(_bodyGrad, bodyEdge, bodyEllipse);
            }
            DrawPattern(dc, cx, cy, s);

            if (_species.Ears == "dragon")
            {
                var film = ColorUtil.WithAlpha(ColorUtil.Parse(_species.Accent, Colors.Teal), 210);
                var ribPen = new Pen(ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, -0.30), 170), Math.Max(1, s * 0.012));
                var finEdge = new Pen(_dark, Math.Max(1, s * 0.014));
                for (int side = -1; side <= 1; side += 2)
                    DragonArt.Fin(dc, cx, cy, s, side, film, finEdge, ribPen);
            }

            DrawArms(dc, cx, cy, s);

            var bellyColor = _belly is SolidColorBrush sb ? sb.Color : Colors.White;
            dc.DrawEllipse(ColorUtil.WithAlpha(bellyColor, 215), null,
                new Point(cx, cy + s * 0.18), s * 0.44, s * 0.36);

            DrawFace(dc, cx, cy, s);

            if (_pet.Hygiene < 35)
            {
                var dirt = new SolidColorBrush(Color.FromArgb(
                    (byte)(_pet.Hygiene < 20 ? 120 : 70), 96, 78, 52));
                dc.DrawEllipse(dirt, null, new Point(cx - s * 0.42, cy - s * 0.22), s * 0.07, s * 0.05);
                dc.DrawEllipse(dirt, null, new Point(cx + s * 0.36, cy + s * 0.34), s * 0.055, s * 0.04);
                dc.DrawEllipse(dirt, null, new Point(cx + s * 0.18, cy - s * 0.40), s * 0.045, s * 0.035);
            }

            if (_pet.StageId == "adult" && _pet.CareScore >= 70)
            {
                DrawCrown(dc, cx, cy - s * 0.78, s);
            }

            if (_pet.Sick)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(34, 120, 255, 170)), null,
                    new Point(cx, cy), s * 0.79, s * 0.74);
                DrawSweat(dc, cx + s * 0.66, cy - s * 0.42, s);
            }

            _ = bodyColor;
        }

        /// <summary>
        /// A dragon's head and muzzle as one outline: a round head whose lower half swells out into a
        /// long snout, so the silhouette is a dragon's and not a circle with a blob stuck on it. The
        /// muzzle grows longer and more angular as the pet does.
        /// </summary>
        private (StreamGeometry Hull, Pen Edge) DragonOutline(DrawingContext dc, double cx, double cy, double s,
                                                               double k, Pen bodyEdge)
        {
            double halfW = s * (0.78 + 0.02 * k);
            double halfH = s * 0.73;
            double snoutW = s * (0.44 + 0.07 * k);
            double snoutDrop = s * (0.48 + 0.12 * k);

            var hull = new StreamGeometry();
            using (var c = hull.Open())
            {
                // start at the left cheek, sweep over the top of the head, down the right cheek
                c.BeginFigure(new Point(cx - halfW, cy + s * 0.10), true, true);
                c.ArcTo(new Point(cx, cy - halfH), new Size(halfW, halfH), 0, false,
                         SweepDirection.Counterclockwise, true, false);
                c.ArcTo(new Point(cx + halfW, cy + s * 0.10), new Size(halfW, halfH), 0, false,
                         SweepDirection.Counterclockwise, true, false);
                // right jaw sweeps out and down into the muzzle
                c.QuadraticBezierTo(new Point(cx + snoutW * 1.18, cy + s * 0.34),
                                     new Point(cx + snoutW, cy + snoutDrop * 0.78), true, false);
                // round the nose, and a soft chin tucked under it
                c.ArcTo(new Point(cx - snoutW, cy + snoutDrop * 0.78),
                         new Size(snoutW, s * 0.30), 0, false, SweepDirection.Counterclockwise, true, false);
                c.QuadraticBezierTo(new Point(cx, cy + snoutDrop + s * 0.10),
                                     new Point(cx - snoutW, cy + snoutDrop * 0.78), true, false);
                // left jaw back up to the cheek
                c.QuadraticBezierTo(new Point(cx - snoutW * 1.18, cy + s * 0.34),
                                     new Point(cx - halfW, cy + s * 0.10), true, false);
            }
            hull.Freeze();

            // the same outline, as the stroke: a pen made from the geometry traces its border exactly
            var edge = bodyEdge.Clone();
            edge.Brush = bodyEdge.Brush;
            edge.Thickness = bodyEdge.Thickness;
            return (hull, new Pen(edge.Brush, edge.Thickness));
        }

        /// <summary>The colourway's markings, clipped to the body so nothing pokes out at the edges.</summary>
        private void DrawPattern(DrawingContext dc, double cx, double cy, double s)
        {
            if (_pattern == "none") return;
            dc.PushClip(new EllipseGeometry(new Point(cx, cy), s * 0.78, s * 0.73));
            switch (_pattern)
            {
                case "spots":
                {
                    // three soft spots, one clipped by the shoulder for a friendlier face
                    dc.DrawEllipse(_mark, null, new Point(cx - s * 0.58, cy - s * 0.06), s * 0.17, s * 0.17);
                    dc.DrawEllipse(_mark, null, new Point(cx + s * 0.46, cy + s * 0.44), s * 0.12, s * 0.12);
                    dc.DrawEllipse(_mark, null, new Point(cx + s * 0.12, cy - s * 0.60), s * 0.10, s * 0.09);
                    break;
                }
                case "stars":
                {
                    var star = new Pen(new SolidColorBrush(ColorUtil.Shade(_bodyReal, 0.55)), Math.Max(1.0, s * 0.008));
                    Point[] pts = { new(cx - s * 0.50, cy - s * 0.28), new(cx + s * 0.52, cy + s * 0.02),
                                    new(cx - s * 0.18, cy + s * 0.52), new(cx + s * 0.26, cy - s * 0.60) };
                    foreach (var p in pts) DrawSparkle(dc, p.X, p.Y, s * 0.085, star);
                    break;
                }
                case "stripes":
                {
                    // soft, translucent bands: markings, not bars
                    var stripe = new Pen(ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, -0.20), 115), s * 0.055);
                    for (int i = 0; i < 3; i++)
                    {
                        double y = cy - s * 0.34 + i * s * 0.17;
                        dc.DrawLine(stripe, new Point(cx - s * 0.80, y - s * 0.10),
                                            new Point(cx + s * 0.80, y + s * 0.10));
                    }
                    break;
                }
                case "patch":
                {
                    dc.DrawEllipse(ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, 0.42), 150), null,
                        new Point(cx - s * 0.40, cy - s * 0.30), s * 0.34, s * 0.30);
                    dc.DrawEllipse(ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, -0.12), 90), null,
                        new Point(cx + s * 0.44, cy + s * 0.30), s * 0.24, s * 0.20);
                    break;
                }
            }
            dc.Pop();
        }

        private static void DrawSparkle(DrawingContext dc, double x, double y, double r, Pen pen)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x, y - r), false, false);
                c.LineTo(new Point(x, y + r), true, false);
                c.BeginFigure(new Point(x - r, y), false, false);
                c.LineTo(new Point(x + r, y), true, false);
                c.BeginFigure(new Point(x - r * 0.5, y - r * 0.5), false, false);
                c.LineTo(new Point(x + r * 0.5, y + r * 0.5), true, false);
                c.BeginFigure(new Point(x + r * 0.5, y - r * 0.5), false, false);
                c.LineTo(new Point(x - r * 0.5, y + r * 0.5), true, false);
            }
            dc.DrawGeometry(null, pen, g);
        }

        private void DrawTail(DrawingContext dc, double cx, double cy, double s)
        {
            switch (_species.Tail)
            {
                case "puff":
                    dc.DrawEllipse(_belly, new Pen(_accent, Math.Max(1, s * 0.012)),
                        new Point(cx + s * 0.70, cy + s * 0.30), s * 0.17, s * 0.17);
                    break;
                case "curl":
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx + s * 0.72, cy + s * 0.42), false, false);
                        c.BezierTo(
                            new Point(cx + s * 1.02, cy + s * 0.52),
                            new Point(cx + s * 1.01, cy + s * 0.02),
                            new Point(cx + s * 0.82, cy + s * 0.10), true, false);
                    }
                    dc.DrawGeometry(null, new Pen(_accent, Math.Max(1.2, s * 0.085))
                    {
                        StartLineCap = PenLineCap.Round,
                        EndLineCap = PenLineCap.Round
                    }, g);
                    break;
                }
                case "thin" when _species.Ears == "dragon":
                {
                    // a dragon's tail: layered plates, a creamy spike on the end, and a ring of soft
                    // scales where it leaves the body
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx + s * 0.60, cy + s * 0.42), false, false);
                        c.BezierTo(
                            new Point(cx + s * 0.98, cy + s * 0.44),
                            new Point(cx + s * 0.96, cy - s * 0.02),
                            new Point(cx + s * 1.04, cy - s * 0.16), true, false);
                    }
                    dc.DrawGeometry(null, new Pen(ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, -0.18), 240),
                        Math.Max(1.2, s * 0.075))
                    { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);

                    // the ring
                    var scale = ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, 0.28), 220);
                    for (int i = 0; i < 2; i++)
                        dc.DrawEllipse(scale, null, new Point(cx + s * (0.78 + i * 0.17), cy + s * 0.31 - i * 0.06),
                            s * 0.055, s * 0.045);

                    // a spade of plates, tipped with the belly's cream
                    double flick = Math.Sin(_t * 2.6) * s * 0.03;
                    var tip = new Point(cx + s * 1.06, cy - s * 0.22 + flick);
                    var spade = new StreamGeometry();
                    using (var c = spade.Open())
                    {
                        c.BeginFigure(new Point(tip.X - s * 0.14, tip.Y + s * 0.13), true, true);
                        c.QuadraticBezierTo(new Point(tip.X - s * 0.02, tip.Y + s * 0.02),
                                             new Point(tip.X + s * 0.13, tip.Y + s * 0.10), true, false);
                        c.LineTo(new Point(tip.X + s * 0.04, tip.Y - s * 0.17), true, false);
                        c.LineTo(new Point(tip.X - s * 0.05, tip.Y - s * 0.06), true, false);
                    }
                    dc.DrawGeometry(ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, 0.20), 245),
                        new Pen(_dark, Math.Max(1, s * 0.012)), spade);
                    break;
                }
                case "thin":
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx + s * 0.72, cy + s * 0.40), false, false);
                        c.BezierTo(
                            new Point(cx + s * 1.05, cy + s * 0.35),
                            new Point(cx + s * 0.95, cy - s * 0.18),
                            new Point(cx + s * 1.08, cy - s * 0.24), true, false);
                    }
                    dc.DrawGeometry(null, new Pen(_accent, Math.Max(1.2, s * 0.07))
                    {
                        StartLineCap = PenLineCap.Round,
                        EndLineCap = PenLineCap.Round
                    }, g);
                    if (_species.Ears == "dragon")
                    {
                        // arrow-head spade, flicking with the same beat as the body
                        double flick = Math.Sin(_t * 2.6) * s * 0.03;
                        var tip = new Point(cx + s * 1.08, cy - s * 0.24 + flick);
                        var spade = new StreamGeometry();
                        using (var c = spade.Open())
                        {
                            c.BeginFigure(new Point(tip.X - s * 0.10, tip.Y + s * 0.10), true, true);
                            c.LineTo(new Point(tip.X + s * 0.09, tip.Y - s * 0.02), true, false);
                            c.LineTo(new Point(tip.X + s * 0.02, tip.Y - s * 0.14), true, false);
                            c.LineTo(new Point(tip.X - s * 0.04, tip.Y - s * 0.04), true, false);
                        }
                        dc.DrawGeometry(_accent, new Pen(_dark, Math.Max(1, s * 0.012)), spade);
                    }
                    else
                    {
                        dc.DrawEllipse(_accent, null, new Point(cx + s * 1.08, cy - s * 0.25), s * 0.06, s * 0.06);
                    }
                    break;
                }
            }
        }

        /// <summary>0 for an egg, 1 as a baby up to 2 for an adult: lets one drawing grow with the pet.</summary>
        private double StageStep => _pet.StageId switch
        {
            "egg" => 0,
            "baby" => 1,
            "child" => 1.5,
            "teen" => 1.75,
            _ => 2
        };

        private void DrawEars(DrawingContext dc, double cx, double cy, double s)
        {
            double wiggle = Math.Sin(_t * 2.7) * 3.0;
            double border = Math.Max(1, s * 0.014);
            switch (_species.Ears)
            {
                case "dragon":
                {
                    // big swept-back horns, creamy like the belly, with a shaded ridge: unmistakably a
                    // dragon even as a baby, and they keep growing from there
                    double k = Math.Clamp((StageStep - 1) / 1.0, 0, 1);
                    var shell = new SolidColorBrush(ColorUtil.Shade(
                        ColorUtil.Parse(_species.Belly, Colors.White), -0.04));
                    shell.Freeze();
                    var shade = new SolidColorBrush(ColorUtil.Shade(
                        ColorUtil.Parse(_species.Belly, Colors.White), -0.34));
                    shade.Freeze();
                    var edge = new Pen(_dark, Math.Max(1, s * 0.016));

                    double rootY = cy - s * (0.48 + 0.06 * k);
                    double reachX = s * (0.42 + 0.20 * k);
                    double reachY = s * (0.50 + 0.34 * k);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var g = new StreamGeometry();
                        using (var c = g.Open())
                        {
                            double x = cx + side * s * 0.34;
                            // wide root, up the inner edge, over a hooked tip, back down the outside
                            c.BeginFigure(new Point(x - side * s * 0.13, rootY + s * 0.16), true, true);
                            // the inside edge leans out early, then the tip carries on outward
                            c.QuadraticBezierTo(new Point(x + side * s * 0.12, rootY - reachY * 0.62),
                                                 new Point(x + side * reachX * 0.62, rootY - reachY * 0.95), true, false);
                            // a short, rounded, slightly hooked tip
                            c.QuadraticBezierTo(new Point(x + side * reachX * 1.02, rootY - reachY * 10 / 16),
                                                 new Point(x + side * reachX * 0.96, rootY - reachY * 0.70), true, false);
                            // outside edge falls away gradually to the root
                            c.QuadraticBezierTo(new Point(x + side * reachX * 0.52, rootY - reachY * 0.18),
                                                 new Point(x + side * s * 0.20, rootY + s * 0.16), true, false);
                        }
                        dc.DrawGeometry(shell, edge, g);

                        // one ridge line near the root, so the horn reads as growing in rings
                        var band = new StreamGeometry();
                        using (var c = band.Open())
                        {
                            double x = cx + side * s * 0.34;
                            c.BeginFigure(new Point(x - side * s * 0.10, rootY + s * 0.10), false, false);
                            c.QuadraticBezierTo(new Point(x + side * s * 0.06, rootY - reachY * 0.16),
                                                 new Point(x + side * s * 0.22, rootY + s * 0.08), true, false);
                        }
                        dc.DrawGeometry(null, new Pen(shade, Math.Max(1, s * 0.022))
                        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, band);

                        // a gem set in the horn, the way the old carvings had one at each brow
                        // set into the inner edge of the horn, where a brow stone would sit
                        var gemCenter = new Point(cx + side * reachX * 0.34, rootY - reachY * 0.60);
                        double gemR = s * (0.040 + 0.014 * k);
                        dc.DrawEllipse(ColorUtil.WithAlpha(Color.FromRgb(255, 214, 120), 80), null,
                            gemCenter, gemR * 1.8, gemR * 1.8);
                        var gem = new RadialGradientBrush(Color.FromRgb(255, 241, 190), Color.FromRgb(226, 168, 52));
                        gem.Freeze();
                        dc.DrawEllipse(gem, new Pen(_dark, Math.Max(1, s * 0.009)), gemCenter, gemR, gemR * 1.08);
                    }

                    // a ridge of little plates from the horns down the crown
                    for (int i = -1; i <= 1; i++)
                    {
                        var spike = new StreamGeometry();
                        double bx = cx + i * s * 0.13;
                        double by = cy - s * 0.68;
                        using (var c = spike.Open())
                        {
                            c.BeginFigure(new Point(bx - s * 0.05, by + s * 0.05), true, true);
                            c.LineTo(new Point(bx, by - s * (0.06 + 0.05 * k)), true, false);
                            c.LineTo(new Point(bx + s * 0.05, by + s * 0.05), true, false);
                        }
                        dc.DrawGeometry(shade, new Pen(_dark, Math.Max(0.8, s * 0.008)), spike);
                    }
                    break;
                }
                case "cat":
                {
                    // a baby's ears are still short; they lengthen into proper cat ears as it grows
                    double grow = 0.80 + 0.24 * Math.Clamp((StageStep - 1) / 1.0, 0, 1);
                    DrawTriEar(dc, cx - s * 0.43, cy - s * (0.55 + 0.04 * (grow - 0.8)), s * 0.42 * grow, s * 0.50 * grow, -18 + wiggle);
                    DrawTriEar(dc, cx + s * 0.43, cy - s * (0.55 + 0.04 * (grow - 0.8)), s * 0.42 * grow, s * 0.50 * grow, 18 - wiggle);
                    break;
                }
                case "bunny":
                {
                    double grow = 0.72 + 0.34 * Math.Clamp((StageStep - 1) / 1.0, 0, 1);
                    DrawBunnyEar(dc, cx - s * 0.26, cy - s * (0.62 + 0.14 * (grow - 0.72) / 0.34), s * grow, -12 + wiggle * 0.5);
                    DrawBunnyEar(dc, cx + s * 0.26, cy - s * (0.62 + 0.14 * (grow - 0.72) / 0.34), s * grow, 12 - wiggle * 0.5);
                    break;
                }
                case "round":
                {
                    double grow = 0.82 + 0.22 * Math.Clamp((StageStep - 1) / 1.0, 0, 1);
                    dc.DrawEllipse(_body, new Pen(_accent, Math.Max(1, s * 0.012)),
                        new Point(cx - s * 0.50, cy - s * 0.48), s * 0.20 * grow, s * 0.20 * grow);
                    dc.DrawEllipse(_body, new Pen(_accent, Math.Max(1, s * 0.012)),
                        new Point(cx + s * 0.50, cy - s * 0.48), s * 0.20 * grow, s * 0.20 * grow);
                    break;
                }
                case "antenna":
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx + s * 0.02, cy - s * 0.66), false, false);
                        c.QuadraticBezierTo(
                            new Point(cx + s * 0.02, cy - s * 0.95),
                            new Point(cx + s * 0.18, cy - s * 0.98), true, false);
                    }
                    dc.DrawGeometry(null, new Pen(_accent, Math.Max(1.2, s * 0.045))
                    {
                        StartLineCap = PenLineCap.Round,
                        EndLineCap = PenLineCap.Round
                    }, g);
                    var glow = new SolidColorBrush(Color.FromArgb(70, 255, 226, 122));
                    dc.DrawEllipse(glow, null, new Point(cx + s * 0.19, cy - s * 0.99), s * 0.13, s * 0.13);
                    dc.DrawEllipse(ColorUtil.Brush("#FFE27A"), null,
                        new Point(cx + s * 0.19, cy - s * 0.99), s * 0.075, s * 0.075);
                    break;
                }
                case "horns":
                    DrawHorn(dc, cx - s * 0.34, cy - s * 0.62, s, -1);
                    DrawHorn(dc, cx + s * 0.34, cy - s * 0.62, s, 1);
                    break;
            }
        }

        private void DrawTriEar(DrawingContext dc, double x, double y, double w, double h, double angle)
        {
            dc.PushTransform(new RotateTransform(angle, x, y));
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x - w / 2, y + h / 2), true, true);
                c.LineTo(new Point(x, y - h / 2), true, false);
                c.LineTo(new Point(x + w / 2, y + h / 2), true, false);
            }
            dc.DrawGeometry(_body, new Pen(_accent, 1), g);

            var inner = new StreamGeometry();
            using (var c = inner.Open())
            {
                c.BeginFigure(new Point(x - w * 0.22, y + h * 0.34), true, true);
                c.LineTo(new Point(x, y - h * 0.16), true, false);
                c.LineTo(new Point(x + w * 0.22, y + h * 0.34), true, false);
            }
            dc.DrawGeometry(ColorUtil.WithAlpha(ColorUtil.Parse(_species.Blush, Colors.Pink), 150), null, inner);
            dc.Pop();
        }

        private void DrawBunnyEar(DrawingContext dc, double x, double y, double s, double angle)
        {
            dc.PushTransform(new RotateTransform(angle, x, y));
            dc.DrawEllipse(_body, new Pen(_accent, Math.Max(1, s * 0.012)),
                new Point(x, y), s * 0.145, s * 0.31);
            dc.DrawEllipse(ColorUtil.WithAlpha(ColorUtil.Parse(_species.Blush, Colors.Pink), 120), null,
                new Point(x, y), s * 0.075, s * 0.22);
            dc.Pop();
        }

        private void DrawHorn(DrawingContext dc, double x, double y, double s, int dir)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x - s * 0.055, y + s * 0.14), true, true);
                c.QuadraticBezierTo(
                    new Point(x + dir * s * 0.02, y - s * 0.34),
                    new Point(x + dir * s * 0.13, y - s * 0.30), true, false);
                c.LineTo(new Point(x + s * 0.055, y + s * 0.14), true, false);
            }
            dc.DrawGeometry(_accent, new Pen(_dark, 1), g);
        }        /// <summary>Bat wings behind the body: small tucked fins on a baby, spread wings as it grows.</summary>
        private void DrawWings(DrawingContext dc, double cx, double cy, double s, int arcs)
        {
            double k = Math.Clamp((StageStep - 1) / 1.0, 0, 1);
            double shoulderX = s * 0.26;
            // the wings sprout from the shoulders, low enough to show behind the head
            double shoulderY = cy + s * 0.06;
            // a baby keeps them tucked: everything scales out as it grows up
            double reach = 0.62 + 0.62 * k;
            double lift = 0.52 + 0.40 * k;
            double flare = 0.70 + 0.50 * k;
            double drop = 0.30 - 0.14 * k;
            double flap = _pet.Asleep ? 0.25 : 1.0;
            double beat = Math.Sin(_t * 2.6) * 4.0 * flap;
            var skin = ColorUtil.WithAlpha(ColorUtil.Shade(_bodyReal, 0.40), 240);
            var rib = new Pen(ColorUtil.WithAlpha(ColorUtil.Shade(ColorUtil.Parse(_species.Belly, Colors.White), -0.25), 160),
                Math.Max(1, s * 0.013));
            var edge = new Pen(_dark, Math.Max(1, s * 0.015));

            for (int side = -1; side <= 1; side += 2)
            {
                double sx = cx + side * shoulderX;
                dc.PushTransform(new RotateTransform(beat * side, sx, shoulderY));
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(sx, shoulderY), true, true);
                    // up and out to the tip
                    c.QuadraticBezierTo(
                        new Point(sx + side * s * reach * 0.62, shoulderY - s * lift * 1.18),
                        new Point(sx + side * s * reach, shoulderY - s * lift), true, false);
                    // outer edge with a scallop
                    c.QuadraticBezierTo(
                        new Point(sx + side * s * flare * 1.18, shoulderY - s * lift * 0.52),
                        new Point(sx + side * s * flare, shoulderY + s * drop), true, false);
                    // back in along the body
                    c.QuadraticBezierTo(
                        new Point(sx + side * s * 0.14, shoulderY + s * (drop + 0.12)),
                        new Point(sx, shoulderY + s * 0.10), true, false);
                }
                dc.DrawGeometry(skin, edge, g);

                // ribs fanning out from the shoulder along the wing edge, more of them as it grows up
                // points on the outer edge: tip, then two spots along the tip -> flare curve
                Point p0 = new Point(sx + side * s * reach, shoulderY - s * lift);
                Point pc = new Point(sx + side * s * flare * 1.18, shoulderY - s * lift * 0.52);
                Point p1 = new Point(sx + side * s * flare, shoulderY + s * drop);
                Point Edge(double t) => new Point(
                    (1 - t) * (1 - t) * p0.X + 2 * (1 - t) * t * pc.X + t * t * p1.X,
                    (1 - t) * (1 - t) * p0.Y + 2 * (1 - t) * t * pc.Y + t * t * p1.Y);
                // pull each rib a little in from the edge so it always sits on the membrane
                var hinge = new Point(sx, shoulderY);
                Point Inset(Point edge) => new Point(
                    hinge.X + (edge.X - hinge.X) * 0.80,
                    hinge.Y + (edge.Y - hinge.Y) * 0.80);
                var tips = new[] { Inset(Edge(0.26)), Inset(Edge(0.58)), Inset(Edge(0.98)) };
                int n = Math.Min(arcs, tips.Length);
                for (int i = 0; i < n; i++) dc.DrawLine(rib, new Point(sx, shoulderY), tips[i]);
                dc.Pop();
            }
        }

        private void DrawFeet(DrawingContext dc, double cx, double cy, double s)
        {
            var edge = new Pen(_dark, Math.Max(1, s * 0.012));
            for (int side = -1; side <= 1; side += 2)
            {
                double fx = cx + side * s * 0.30;
                double fy = cy + s * 0.70;

                if (_species.Ears != "dragon")
                {
                    dc.DrawEllipse(_accent, null, new Point(fx, fy), s * 0.21, s * 0.10);
                    continue;
                }

                // a little clawed foot: a soft pad, three toes, and a nail on each
                dc.DrawEllipse(_accent, edge, new Point(fx, fy), s * 0.20, s * 0.10);
                for (int toe = -1; toe <= 1; toe++)
                {
                    var tip = new Point(fx + toe * s * 0.10, fy + s * 0.09);
                    dc.DrawEllipse(_accent, edge, tip, s * 0.065, s * 0.055);
                    var nail = new StreamGeometry();
                    using (var c = nail.Open())
                    {
                        c.BeginFigure(new Point(tip.X - s * 0.018, tip.Y + s * 0.035), true, true);
                        c.LineTo(new Point(tip.X + toe * s * 0.012, tip.Y + s * 0.075), true, false);
                        c.LineTo(new Point(tip.X + s * 0.018, tip.Y + s * 0.035), true, false);
                    }
                    dc.DrawGeometry(ColorUtil.WithAlpha(ColorUtil.Parse(_species.Belly, Colors.White), 240), null, nail);
                }
            }
        }

        private void DrawArms(DrawingContext dc, double cx, double cy, double s)
        {
            double wave = Math.Sin(_t * 2.4) * 6;
            dc.PushTransform(new RotateTransform(18 + wave, cx - s * 0.70, cy + s * 0.10));
            dc.DrawEllipse(_body, new Pen(_accent, 1), new Point(cx - s * 0.70, cy + s * 0.10), s * 0.11, s * 0.17);
            dc.Pop();
            dc.PushTransform(new RotateTransform(-18 - wave, cx + s * 0.70, cy + s * 0.10));
            dc.DrawEllipse(_body, new Pen(_accent, 1), new Point(cx + s * 0.70, cy + s * 0.10), s * 0.11, s * 0.17);
            dc.Pop();
        }

        private void DrawFace(DrawingContext dc, double cx, double cy, double s)
        {
            bool asleep = _pet.Asleep;
            string mood = _pet.Mood;
            double blink = _blinkT > 0 ? Math.Sin((1 - _blinkT / 0.14) * Math.PI) : 0;
            double eyeY = cy - s * 0.06;
            double eyeDX = s * 0.25;
            double eyeR = s * 0.095;

            var eyeBrush = Color.FromRgb(18, 34, 27);

            if (asleep)
            {
                var pen = new Pen(new SolidColorBrush(eyeBrush), Math.Max(1.4, s * 0.022))
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                DrawArc(dc, cx - eyeDX, eyeY, eyeR * 0.85, pen, true);
                DrawArc(dc, cx + eyeDX, eyeY, eyeR * 0.85, pen, true);
            }
            else if (mood == "sick")
            {
                var pen = new Pen(new SolidColorBrush(eyeBrush), Math.Max(1.3, s * 0.02))
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                DrawCrossEye(dc, cx - eyeDX, eyeY, eyeR, pen);
                DrawCrossEye(dc, cx + eyeDX, eyeY, eyeR, pen);
            }
            else
            {
                // the eyes on the dragon are drawn below, over its mask
                if (_species.Ears == "dragon" && StageStep < 1.4)
                {
                    // a soft warm mask across the eyes, so the face is two tones like a hatchling's
                    var maskGeo = new StreamGeometry();
                    using (var c = maskGeo.Open())
                    {
                        c.BeginFigure(new Point(cx - s * 0.50, cy - s * 0.20), true, true);
                        c.QuadraticBezierTo(new Point(cx, cy - s * 0.50), new Point(cx + s * 0.50, cy - s * 0.20), true, false);
                        c.QuadraticBezierTo(new Point(cx + s * 0.34, cy + s * 0.02), new Point(cx, cy + s * 0.06), true, false);
                        c.QuadraticBezierTo(new Point(cx - s * 0.34, cy + s * 0.02), new Point(cx - s * 0.50, cy - s * 0.20), true, false);
                    }
                    var maskBrush = ColorUtil.WithAlpha(ColorUtil.Shade(ColorUtil.Parse(_species.Accent, Colors.Teal), 0.30), 95);
                    dc.DrawGeometry(maskBrush, null, maskGeo);
                }
                double ry = Math.Max(0.6, eyeR * (1 - blink * 0.92));
                dc.DrawEllipse(new SolidColorBrush(eyeBrush), null,
                    new Point(cx - eyeDX, eyeY), eyeR, ry);
                dc.DrawEllipse(new SolidColorBrush(eyeBrush), null,
                    new Point(cx + eyeDX, eyeY), eyeR, ry);

                if (blink < 0.5)
                {
                    dc.DrawEllipse(Brushes.White, null,
                        new Point(cx - eyeDX + eyeR * 0.32, eyeY - ry * 0.36), eyeR * 0.30, ry * 0.30);
                    dc.DrawEllipse(Brushes.White, null,
                        new Point(cx + eyeDX + eyeR * 0.32, eyeY - ry * 0.36), eyeR * 0.30, ry * 0.30);
                }

                if (_species.Ears == "dragon")
                {
                    // a terracotta brow ridge and a heavy lid: the sleepy-eyed dragon look
                    var scale = ColorUtil.Brush(_species.Accent, Colors.Teal);
                    var lid = new Pen(new SolidColorBrush(eyeBrush), Math.Max(1.2, s * 0.017))
                    { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    // babies and kids keep big bright eyes: the heavy lid is a grown dragon's look
                    bool drowsy = _pet.StageId == "teen" || _pet.StageId == "adult";
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (!drowsy) break;
                        double ex = cx + side * eyeDX;
                        var ridge = new StreamGeometry();
                        using (var c = ridge.Open())
                        {
                            c.BeginFigure(new Point(ex - eyeR * 1.25, eyeY - ry * 0.95), false, false);
                            c.QuadraticBezierTo(new Point(ex - side * eyeR * 0.10, eyeY - ry * 1.75),
                                                new Point(ex + side * eyeR * 1.30, eyeY - ry * 0.62), true, false);
                        }
                        dc.DrawGeometry(null, new Pen(scale, Math.Max(1.8, s * 0.026))
                        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, ridge);

                        var lidGeo = new StreamGeometry();
                        using (var c = lidGeo.Open())
                        {
                            c.BeginFigure(new Point(ex - eyeR * 0.72, eyeY + ry * 0.50), false, false);
                            c.QuadraticBezierTo(new Point(ex, eyeY + ry * 1.02), new Point(ex + side * eyeR * 0.90, eyeY + ry * 0.42), true, false);
                        }
                        dc.DrawGeometry(null, lid, lidGeo);
                    }
                }
            }

            if (_species.Ears == "dragon")
            {
                // snout: soft muzzle, two nostrils, and cheeks warm from breathing little puffs
                dc.DrawEllipse(ColorUtil.WithAlpha(ColorUtil.Parse(_species.Belly, Colors.White), 150), null,
                    new Point(cx, cy + s * 0.26), s * 0.30, s * 0.17);
                var nostril = ColorUtil.Brush(_species.Accent, Colors.Teal);
                dc.DrawEllipse(nostril, null, new Point(cx - s * 0.09, cy + s * 0.22), s * 0.028, s * 0.020);
                dc.DrawEllipse(nostril, null, new Point(cx + s * 0.09, cy + s * 0.22), s * 0.028, s * 0.020);
            }

            // blush
            dc.DrawEllipse(ColorUtil.WithAlpha(ColorUtil.Parse(_species.Blush, Colors.Pink), 120), null,
                new Point(cx - s * 0.45, cy + s * 0.13), s * 0.11, s * 0.06);
            dc.DrawEllipse(ColorUtil.WithAlpha(ColorUtil.Parse(_species.Blush, Colors.Pink), 120), null,
                new Point(cx + s * 0.45, cy + s * 0.13), s * 0.11, s * 0.06);

            if (_species.Ears == "cat" && !asleep)
            {
                var whisker = new Pen(new SolidColorBrush(Color.FromArgb(130, 40, 68, 56)), Math.Max(0.9, s * 0.010))
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        var a = new Point(cx + side * s * 0.30, cy + s * (0.24 + i * 0.035));
                        var b = new Point(cx + side * (s * 0.46 + s * 0.20), cy + s * (0.20 + i * 0.075));
                        dc.DrawLine(whisker, a, b);
                    }
                }
            }

            double mouthY = cy + s * 0.20;
            var penMouth = new Pen(new SolidColorBrush(eyeBrush), Math.Max(1.4, s * 0.022))
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            if (asleep)
            {
                dc.DrawEllipse(null, penMouth, new Point(cx, mouthY + s * 0.03), s * 0.035, s * 0.03);
            }
            else if (_eatLeft > 0)
            {
                double open = 0.05 + 0.03 * Math.Abs(Math.Sin(_t * 12));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 90, 40, 50)), penMouth,
                    new Point(cx, mouthY + s * 0.04), s * open, s * open * 0.9);
            }
            else if (mood == "sad" || mood == "hungry")
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx - s * 0.08, mouthY + s * 0.05), false, false);
                    c.QuadraticBezierTo(new Point(cx, mouthY - s * 0.01), new Point(cx + s * 0.08, mouthY + s * 0.05), true, false);
                }
                dc.DrawGeometry(null, penMouth, g);
            }
            else if (mood == "sick")
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx - s * 0.09, mouthY), false, false);
                    c.QuadraticBezierTo(new Point(cx - s * 0.03, mouthY + s * 0.04), new Point(cx, mouthY), true, false);
                    c.QuadraticBezierTo(new Point(cx + s * 0.03, mouthY - s * 0.04), new Point(cx + s * 0.09, mouthY), true, false);
                }
                dc.DrawGeometry(null, penMouth, g);
            }
            else if (_species.Ears == "dragon")
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx - s * 0.075, mouthY + s * 0.01), false, false);
                    c.QuadraticBezierTo(new Point(cx, mouthY + s * 0.085), new Point(cx + s * 0.075, mouthY + s * 0.01), true, false);
                }
                dc.DrawGeometry(null, penMouth, g);
                var fang = new StreamGeometry();
                using (var c = fang.Open())
                {
                    c.BeginFigure(new Point(cx + s * 0.022, mouthY + s * 0.048), true, true);
                    c.LineTo(new Point(cx + s * 0.055, mouthY + s * 0.042), true, false);
                    c.LineTo(new Point(cx + s * 0.038, mouthY + s * 0.105), true, false);
                }
                dc.DrawGeometry(Brushes.White, null, fang);
            }
            else
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx - s * 0.10, mouthY), false, false);
                    c.QuadraticBezierTo(new Point(cx, mouthY + s * 0.09), new Point(cx + s * 0.10, mouthY), true, false);
                }
                dc.DrawGeometry(null, penMouth, g);
            }
        }

        private static void DrawArc(DrawingContext dc, double x, double y, double r, Pen pen, bool closedUp)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                if (closedUp)
                {
                    c.BeginFigure(new Point(x - r, y), false, false);
                    c.QuadraticBezierTo(new Point(x, y - r * 1.1), new Point(x + r, y), true, false);
                }
                else
                {
                    c.BeginFigure(new Point(x - r, y), false, false);
                    c.QuadraticBezierTo(new Point(x, y + r * 1.1), new Point(x + r, y), true, false);
                }
            }
            dc.DrawGeometry(null, pen, g);
        }

        private static void DrawCrossEye(DrawingContext dc, double x, double y, double r, Pen pen)
        {
            dc.DrawLine(pen, new Point(x - r * 0.7, y - r * 0.7), new Point(x + r * 0.7, y + r * 0.7));
            dc.DrawLine(pen, new Point(x + r * 0.7, y - r * 0.7), new Point(x - r * 0.7, y + r * 0.7));
        }

        private void DrawCrown(DrawingContext dc, double cx, double y, double s)
        {
            var g = new StreamGeometry();
            double w = s * 0.52, h = s * 0.26;
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(cx - w / 2, y + h / 2), true, true);
                c.LineTo(new Point(cx - w / 2, y - h * 0.35), true, false);
                c.LineTo(new Point(cx - w * 0.24, y + h * 0.05), true, false);
                c.LineTo(new Point(cx, y - h * 0.62), true, false);
                c.LineTo(new Point(cx + w * 0.24, y + h * 0.05), true, false);
                c.LineTo(new Point(cx + w / 2, y - h * 0.35), true, false);
                c.LineTo(new Point(cx + w / 2, y + h / 2), true, false);
            }
            var fill = new SolidColorBrush(Color.FromRgb(255, 209, 102));
            dc.DrawGeometry(fill, new Pen(new SolidColorBrush(Color.FromRgb(196, 148, 44)), 1), g);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 244, 200)), null,
                new Point(cx, y + h * 0.08), s * 0.045, s * 0.045);
        }

        private void DrawSweat(DrawingContext dc, double x, double y, double s)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x, y - s * 0.10), true, true);
                c.QuadraticBezierTo(new Point(x + s * 0.09, y + s * 0.02), new Point(x, y + s * 0.08), true, false);
                c.QuadraticBezierTo(new Point(x - s * 0.09, y + s * 0.02), new Point(x, y - s * 0.10), true, false);
            }
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(200, 140, 210, 255)), null, g);
        }

        private void DrawZzz(DrawingContext dc, double w, double h)
        {
            double s = PetSize(w, h);
            for (int i = 0; i < 3; i++)
            {
                double phase = (_t * 0.7 + i * 0.33) % 1.0;
                double size = 8 + i * 3.5 + phase * 3;
                double x = w * 0.5 + s * 0.62 + phase * 10;
                double y = h * 0.42 - s * 0.15 - phase * s * 0.55;
                byte alpha = (byte)(200 * (1 - phase));
                var ft = Txt("z", size, ColorUtil.WithAlpha(ColorUtil.Parse("#BFF6DD", Colors.White), alpha), FontWeights.Bold);
                dc.DrawText(ft, new Point(x, y));
            }
        }

        private void DrawParticles(DrawingContext dc)
        {
            foreach (var p in _parts)
            {
                double life = Math.Clamp(p.Life / p.MaxLife, 0, 1);
                if (p.Kind == "heart")
                {
                    double size = p.Size * (0.7 + 0.3 * life);
                    dc.PushTransform(new TransformGroup
                    {
                        Children =
                        {
                            new ScaleTransform(size / 100.0, size / 100.0),
                            new TranslateTransform(p.X - size / 2, p.Y - size / 2)
                        }
                    });
                    dc.DrawGeometry(ColorUtil.WithAlpha(p.Color, (byte)(220 * life)), null, HeartGeo);
                    dc.Pop();
                }
                else if (p.Kind == "spark")
                {
                    var c = ColorUtil.WithAlpha(p.Color, (byte)(230 * life));
                    dc.DrawEllipse(c, null, new Point(p.X, p.Y), p.Size, p.Size);
                }
                else
                {
                    var c = ColorUtil.WithAlpha(p.Color, (byte)(150 * life));
                    dc.DrawEllipse(null, new Pen(c, 1),
                        new Point(p.X, p.Y), p.Size, p.Size);
                }
            }
        }

        private void DrawMessage(DrawingContext dc, double w, double h, string text, double alpha)
        {
            var ft = Txt(text, 9, ColorUtil.WithAlpha(ColorUtil.Parse("#D9FFEE", Colors.White), (byte)(255 * alpha)), FontWeights.Bold);
            double maxW = w - 24;
            ft.MaxTextWidth = maxW;
            double pillW = Math.Min(maxW, ft.Width + 18);
            double pillH = 21;
            // the bars own the bottom of the glass; the message floats just above them
            double y = _settings.ShowBars ? h - 78 : h - 44;
            var rect = new Rect((w - pillW) / 2, y, pillW, pillH);
            dc.DrawRoundedRectangle(
                ColorUtil.WithAlpha(ColorUtil.Parse("#08170F", Colors.Black), (byte)(220 * alpha)),
                new Pen(ColorUtil.WithAlpha(ColorUtil.Parse("#2E5C46", Colors.Green), (byte)(230 * alpha)), 1),
                rect, 10, 10);
            ft.MaxTextWidth = pillW - 12;
            dc.DrawText(ft, new Point(rect.X + (pillW - ft.Width) / 2, y + (pillH - ft.Height) / 2));
        }

        /// <summary>Who the buddy is and what you have: a header above the buddy, not a footer under it.</summary>
        private void DrawFooter(DrawingContext dc, double w, double h)
        {
            var mint = ColorUtil.Parse("#BFF6DD", Colors.White);
            string name = _pet.Name.Length > 10 ? _pet.Name[..10] : _pet.Name;
            string left = _pet.Dead
                ? name.ToUpperInvariant() + " \u00B7 " + "RESTING".ToUpperInvariant()
                : name.ToUpperInvariant() + " \u00B7 " + _pet.StageName.ToUpperInvariant();

            double top = 22;
            var ftLeft = Txt(left, 10.5, ColorUtil.WithAlpha(mint, 235), FontWeights.Bold);
            dc.DrawText(ftLeft, new Point(14, top));
            // a small job tag floats above the name, so you can see the buddy is at work
            var job = GameData.JobOf(_pet.JobId);
            if (job != null && !_pet.Dead && GameData.CanWork(_pet.StageId))
            {
                bool sleeping = _pet.Asleep;
                string tag = job.Icon + "  " + job.Name.ToUpperInvariant();
                var ftJob = Txt(tag, 7, ColorUtil.WithAlpha(ColorUtil.Parse(job.Color, Colors.White), (byte)(sleeping ? 150 : 225)), FontWeights.Bold);
                double tw = ftJob.Width + 14, th = 14;
                double tx = 14, ty = top + 15;
                var col = ColorUtil.Parse(job.Color, Colors.White);
                dc.DrawRoundedRectangle(
                    ColorUtil.WithAlpha(ColorUtil.Parse("#08170F", Colors.Black), 200),
                    new Pen(ColorUtil.WithAlpha(col, sleeping ? (byte)90 : (byte)170), 1),
                    new Rect(tx, ty, tw, th), 7, 7);
                dc.DrawText(ftJob, new Point(tx + 7, ty + (th - ftJob.Height) / 2));
            }

            var ftRight = Txt("\u25CE " + _pet.Coins, 10.5, ColorUtil.WithAlpha(ColorUtil.Parse("#FFD166", Colors.Gold), 250), FontWeights.Bold);
            dc.DrawText(ftRight, new Point(w - 14 - ftRight.Width, top));
        }

        /// <summary>
        /// Small type on a busy little screen needs an edge, so labels are drawn with a soft dark
        /// halo underneath. Nothing else changed: this is still Consolas at the same sizes.
        /// </summary>
        private void DrawLabel(DrawingContext dc, FormattedText ft, Point at, double size)
        {
            var shadow = Txt(ft.Text, size, ColorUtil.WithAlpha(ColorUtil.Parse("#04120A", Colors.Black), 220), FontWeights.Bold);
            dc.DrawText(shadow, new Point(at.X + 0.7, at.Y + 0.8));
            dc.DrawText(ft, at);
        }

        private FormattedText Txt(string text, double size, Brush brush, FontWeight weight, string font = "Consolas")
        {
            return new FormattedText(
                text,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily(font), FontStyles.Normal, weight, FontStretches.Normal),
                size,
                brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        private void DrawTextCentered(DrawingContext dc, string text, double size, Brush brush, double cx, double y)
        {
            var ft = Txt(text, size, brush, FontWeights.Bold);
            dc.DrawText(ft, new Point(cx - ft.Width / 2, y));
        }
    }
}