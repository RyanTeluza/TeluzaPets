using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TeluzaPets.UI;

namespace TeluzaPets.Core
{
    /// <summary>One thing to catch in the mini game.</summary>
    public sealed class PixelDrop
    {
        public double X;          // 0..1 across the frame
        public double Y;          // 0..1 down the frame
        public double Vy;         // units per second
        public bool Bad;          // coffee: costs a heart
        public bool Slice;        // slice of cake: small coin
        public bool Gem;          // star candy: big coin
        public double Sparkle;    // 1 -> 0 while it pops
        public bool Popped;
        public Color Color;
    }


    /// <summary>A wall in Bumper Bounce, scrolling left toward the pod.</summary>
    public sealed class PodGap
    {
        public double X;          // 1.05 entering from the right, 0 at the pod's column
        public double Hole;       // 0..1 down the frame, the centre of the gap to thread
        public int Id;
        public bool Scored;
    }

    /// <summary>A note on the Beat Drop runway.</summary>
    public sealed class BeatNote
    {
        public double At;         // seconds into the round
        public int Lane;          // 0..2, matching the A, B and C buttons
        public bool Hit;
        public bool Missed;
        /// <summary>true once the note's moment has arrived, so it can start costing hearts</summary>
        public bool Missable;
    }

    /// <summary>
    /// "Snack Catch": goodies fall, the basket follows your cursor. Cake and candy are worth coins,
    /// coffee costs a heart. Ten misses in a row is fine, running out of hearts is the end.
    /// </summary>
    public sealed class MiniGame
    {
        public const double FrameSeconds = 22;

        /// <summary>Which of the arcade cabinets is loaded.</summary>
        public string Game { get; set; } = "snack";

        /// <summary>The cabinets, in the order the machine cycles through them.</summary>
        public static readonly string[] Games = { "snack", "gems", "coffee", "truck", "bump", "rhythm" };

        /// <summary>The name shown on the cabinet marquee.</summary>
        public static string TitleOf(string game) => game switch
        {
            "gems" => "STAR SWEEP",
            "coffee" => "COFFEE DODGE",
            "truck" => "FOOD TRUCK",
            "bump" => "BUMPER BOUNCE",
            "rhythm" => "BEAT DROP",
            _ => "SNACK CATCH"
        };

        /// <summary>One line of how to play, shown under the marquee.</summary>
        public static string HintOf(string game) => game switch
        {
            "gems" => "sweep up every star: they all count",
            "coffee" => "keep clear of the cups, they bite",
            "truck" => "serve the order before the patience runs out",
            "bump" => "keep the pod bouncing, never let it drop",
            "rhythm" => "hit the lane on the beat, not off it",
            _ => "move to catch the treats"
        };

        public List<PixelDrop> Drops { get; } = new();
        public double Basket { get; set; } = 0.5;      // 0..1
        public int Score { get; private set; }
        public int Hearts { get; private set; } = 3;
        public double Left { get; private set; } = FrameSeconds;
        public bool Over { get; private set; }
        public bool Perfect => Game switch
        {
            "gems" => Over && Score >= 30,
            "coffee" => Over && Hearts > 0,
            "bump" => Over && Hearts > 0,
            "rhythm" => Over && Hearts > 0 && Score >= 15,
            _ => Over && Score >= 25
        };

        public int Coins => Game switch
        {
            "gems" => Score + (Perfect ? 12 : 0),
            "coffee" => 8 + (Perfect ? 10 : 0),
            "truck" => Score * 2 + (Perfect ? 14 : 0),
            "bump" => Score + (Perfect ? 12 : 0),
            "rhythm" => Score + (Perfect ? 15 : 0),
            _ => Score + (Perfect ? 9 : 0)
        };

        public int Joy => 6 + Score * (Game == "truck" ? 1 : 2) + (Perfect ? 8 : 0);

        // ---------------------------------------------------------------- Bumper Bounce
        public const double BumpGravity = 2.60;
        public const double BumpFlap = 0.72;
        public const double BumpPipeWidth = 0.16;
        private const double BumpPipeGap = 0.40;

        /// <summary>Half the height of the hole the pod threads, as the rules see it.</summary>
        public const double BumpPipeGapHalf = BumpPipeGap / 2;

        /// <summary>
        /// Distance between walls in frame units. The pod's column is BumpPipeWidth plus its own
        /// width, so anything tighter would force it to thread two holes at once.
        /// </summary>
        public const double BumpWallSpacing = 0.42;

        /// <summary>Bumper Bounce: where the pod is (0 top .. 1 floor) and how fast it is going.</summary>
        public double PodY { get; private set; } = 0.42;
        public double PodVy { get; private set; }
        public bool PodCrashed { get; private set; }
        public List<PodGap> Gaps { get; } = new();
        private int _nextGapId;

        // ---------------------------------------------------------------- Beat Drop
        /// <summary>How long before a note reaches the line that it is drawn, and how loose the window is.</summary>
        public const double BeatLead = 2.2;
        public const double BeatWindow = 0.22;

        public List<BeatNote> Notes { get; } = new();
        public double BeatClock { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        private double _nextNote;

        private readonly Random _rnd = new();
        private readonly List<string> _log = new();

        /// <summary>Recent gameplay events, used by the sweep to see what a round actually did.</summary>
        public IReadOnlyList<string> DebugLog => _log;

        private double _spawn;

        public void Update(double dt)
        {
            if (Over) return;
            dt = Math.Clamp(dt, 0, 0.1);

            if (Game == "gems") { UpdateGems(dt); return; }
            if (Game == "coffee") { UpdateCoffee(dt); return; }
            if (Game == "truck") { UpdateTruck(dt); return; }
            if (Game == "bump") { UpdateBump(dt); return; }
            if (Game == "rhythm") { UpdateRhythm(dt); return; }
            Left -= dt;
            _spawn -= dt;

            double pace = 0.62 + (1 - Left / FrameSeconds) * 0.55;   // speeds up as the frame goes
            if (_spawn <= 0 && Left > 0.6)
            {
                _spawn = Math.Max(0.24, 0.72 - (1 - Left / FrameSeconds) * 0.36);
                var kind = _rnd.NextDouble();
                var d = new PixelDrop
                {
                    X = 0.12 + _rnd.NextDouble() * 0.76,
                    Y = -0.05,
                    Vy = pace * (0.55 + _rnd.NextDouble() * 0.30),
                    Bad = kind < 0.22,
                    Slice = kind >= 0.22 && kind < 0.72,
                    Gem = kind >= 0.72
                };
                d.Color = d.Bad ? ColorUtil.Parse("#C48A6A")
                    : d.Gem ? ColorUtil.Parse("#FFD166")
                    : ColorUtil.Parse("#FFB3D1");
                Drops.Add(d);
            }

            foreach (var d in Drops)
            {
                if (d.Popped)
                {
                    d.Sparkle -= dt * 3.6;
                    continue;
                }
                d.Y += d.Vy * dt;
                if (d.Y >= 0.86)
                {
                    d.Popped = true;
                    d.Sparkle = 1;
                    if (Math.Abs(d.X - Basket) < 0.17 && d.Y < 1.08)
                    {
                        if (d.Bad)
                        {
                            Hearts--;
                            _log.Add("-coffee");
                            if (Hearts <= 0) Over = true;
                        }
                        else
                        {
                            Score += d.Gem ? 3 : 1;
                            _log.Add(d.Gem ? "+3" : "+1");
                        }
                    }
                }
            }
            Drops.RemoveAll(d => d.Sparkle <= 0 && d.Popped);

            if (Left <= 0) Over = true;
        }

// ---------------------------------------------------------------- Food Truck
        /// <summary>The dishes the truck serves, in the order the kitchen shows them.</summary>
        public static readonly string[] Dishes = { "burger", "fries", "shake" };

        /// <summary>A customer queueing at the counter with an order and a patience meter.</summary>
        public sealed class Customer
        {
            public string Want = "burger";
            public double Patience = 1;     // 1 -> 0, order goes cold at 0
            public double Age;              // seconds in the queue, for the walk-in slide
            public string Mood = "ok";      // ok | cross | served
            public double Served;           // seconds since served, for the pop
        }

        public List<Customer> Customers { get; } = new();

        /// <summary>Which dish the cook has in hand; set by the A/B/C buttons.</summary>
        public string Plating { get; set; } = "burger";

        /// <summary>How many orders were served down the counter.</summary>
        public int Served { get; private set; }

        private double _arrive;
        private const int CounterSlots = 3;

        private void UpdateTruck(double dt)
        {
            Left -= dt;
            _arrive -= dt;

            // customers walk in faster as the shift goes on, but never past three at the counter
            double rush = 1 - Left / FrameSeconds;
            if (_arrive <= 0 && Left > 0.8 && Customers.Count(c => c.Mood == "ok") < CounterSlots)
            {
                _arrive = Math.Max(0.85, 2.3 - rush * 1.2);
                Customers.Add(new Customer
                {
                    Want = Dishes[_rnd.Next(Dishes.Length)],
                    Patience = 1
                });
                _log.Add("in");
            }

            // patience drains faster in the lunch rush
            double drain = 0.055 + rush * 0.055;
            for (int i = Customers.Count - 1; i >= 0; i--)
            {
                var c = Customers[i];
                c.Age += dt;

                if (c.Mood == "served")
                {
                    c.Served += dt;
                    if (c.Served > 0.9) Customers.RemoveAt(i);
                    continue;
                }

                c.Patience -= dt * drain;
                if (c.Patience <= 0)
                {
                    // walked off hungry: the queue loses a heart, not a coin
                    c.Mood = "cross";
                    c.Served = 0;
                    Hearts--;
                    _log.Add("-cold");
                    if (Hearts <= 0) Over = true;
                }
            }

            if (Left <= 0) Over = true;
        }

        /// <summary>The A/B/C buttons plate a dish; the front of the queue takes it if it matches.</summary>
        public bool Plate(string dish)
        {
            if (Over) return false;
            Plating = dish;
            var first = Customers.FirstOrDefault(c => c.Mood == "ok");
            if (first == null || first.Want != dish) { _log.Add("miss"); return false; }

            first.Mood = "served";
            first.Served = 0;
            Served++;
            Score++;
            _log.Add("+" + dish);
            return true;
        }

        /// <summary>
        /// Star Sweep: only stars fall, and every one you catch counts for more than a snack would.
        /// There are no hearts to lose, so it is a straight race for the biggest haul.
        /// </summary>
        private void UpdateGems(double dt)
        {
            Left -= dt;
            _spawn -= dt;

            double pace = 0.70 + (1 - Left / FrameSeconds) * 0.85;
            if (_spawn <= 0 && Left > 0.5)
            {
                _spawn = Math.Max(0.13, 0.34 - (1 - Left / FrameSeconds) * 0.20);
                var d = new PixelDrop
                {
                    X = 0.10 + _rnd.NextDouble() * 0.80,
                    Y = -0.05,
                    Vy = pace * (0.60 + _rnd.NextDouble() * 0.45),
                    Gem = true,
                    Color = ColorUtil.Parse(_rnd.NextDouble() < 0.5 ? "#FFD166" : "#8BE9FD")
                };
                Drops.Add(d);
            }

            foreach (var d in Drops)
            {
                if (d.Popped)
                {
                    d.Sparkle -= dt * 3.6;
                    continue;
                }
                d.Y += d.Vy * dt;
                if (d.Y >= 0.86)
                {
                    d.Popped = true;
                    d.Sparkle = 1;
                    if (Math.Abs(d.X - Basket) < 0.20)
                    {
                        Score += 2;
                        _log.Add("+2");
                    }
                }
            }
            Drops.RemoveAll(d => d.Sparkle <= 0 && d.Popped);

            if (Left <= 0) Over = true;
        }

        /// <summary>
        /// Coffee Dodge: the cups come thick and fast and there is nothing to catch. Survive the
        /// whole frame without three hits and you keep the coins; getting hit is the only score loss.
        /// </summary>
        private void UpdateCoffee(double dt)
        {
            Left -= dt;
            _spawn -= dt;

            double pace = 0.78 + (1 - Left / FrameSeconds) * 1.05;
            if (_spawn <= 0 && Left > 0.4)
            {
                _spawn = Math.Max(0.17, 0.44 - (1 - Left / FrameSeconds) * 0.24);
                var d = new PixelDrop
                {
                    X = 0.10 + _rnd.NextDouble() * 0.80,
                    Y = -0.05,
                    Vy = pace * (0.60 + _rnd.NextDouble() * 0.40),
                    Bad = true,
                    Color = ColorUtil.Parse("#C48A6A")
                };
                Drops.Add(d);
            }

            foreach (var d in Drops)
            {
                if (d.Popped)
                {
                    d.Sparkle -= dt * 3.6;
                    continue;
                }
                d.Y += d.Vy * dt;
                if (d.Y >= 0.86)
                {
                    d.Popped = true;
                    d.Sparkle = 1;
                    if (Math.Abs(d.X - Basket) < 0.15)
                    {
                        Hearts--;
                        _log.Add("-coffee");
                        if (Hearts <= 0) Over = true;
                    }
                }
            }
            Drops.RemoveAll(d => d.Sparkle <= 0 && d.Popped);

            if (Left <= 0) Over = true;
        }

        public void Finish()
        {
            Over = true;
        }

        /// <summary>Deals a fresh round, keeping score, hearts and the clock.</summary>
        public void Play()
        {
            Drops.Clear();
            Score = 0;
            Hearts = 3;
            Left = FrameSeconds;
            Over = false;
            _spawn = 0.2;
            Basket = 0.5;
            _log.Clear();

            // Bumper Bounce starts from rest in the middle of the screen
            PodY = 0.5;
            PodVy = 0;
            PodCrashed = false;
            Gaps.Clear();

            // Beat Drop starts a fresh song, so a replay is a new arrangement
            Notes.Clear();
            BeatClock = 0;
            _nextNote = 0;
            Combo = 0;
            BestCombo = 0;
        }
        private void UpdateBump(double dt)
        {
            Left -= dt;

            PodVy += BumpGravity * dt;
            PodY += PodVy * dt;

            // the ceiling and the floor are solid
            if (PodY < 0 || PodY > 1)
            {
                _log.Add(PodY < 0 ? "-ceiling" : "-floor");
                PodY = Math.Clamp(PodY, 0.03, 0.97);
                PodCrashed = true;
                Hearts = 0;
                Over = true;
                return;
            }

            double speed = 0.34 + (1 - Left / FrameSeconds) * 0.24;

            // the round opens with a beat of empty sky, so the first wall is never a blind jump
            if ((Gaps.Count > 0 || Left < FrameSeconds - 0.9) &&
                // far enough behind that the pod clears one wall before the next reaches it
                (Gaps.Count == 0 || Gaps[Gaps.Count - 1].X < 1.06 - BumpWallSpacing))
            {
                // the next wall follows close enough behind that the pod can still reach its hole
                double previous = Gaps.Count > 0 ? Gaps[Gaps.Count - 1].Hole : 0.5;
                Gaps.Add(new PodGap
                {
                    X = 1.06,
                    // holes never jump further than the pod can climb or fall between walls
                    Hole = Math.Clamp(previous + (_rnd.NextDouble() - 0.5) * 0.34, 0.20, 0.80),
                    Id = _nextGapId++
                });
                _log.Add("gap");
            }

            foreach (var gap in Gaps) gap.X -= dt * speed;
            Gaps.RemoveAll(g => g.X < -0.15);

            const double podHalf = 0.035;
            foreach (var gap in Gaps)
            {
                bool inColumn = Math.Abs(gap.X - 0.5) < BumpPipeWidth / 2 + podHalf;
                if (inColumn)
                {
                    // inside the wall's column: alive only if the pod is inside that wall's hole
                    if (Math.Abs(PodY - gap.Hole) > BumpPipeGapHalf - podHalf * 0.9)
                    {
                        PodCrashed = true;
                        Hearts = 0;
                        Over = true;
                        _log.Add("-crash");
                        return;
                    }
                }
                else if (!gap.Scored && gap.X < 0.5 - BumpPipeWidth / 2 - podHalf)
                {
                    // threaded cleanly
                    gap.Scored = true;
                    Score++;
                    _log.Add("+1");
                }
            }

            if (Left <= 0) Over = true;
        }

        /// <summary>Bumper Bounce's only control: one press, one kick upward.</summary>
        public bool Flap()
        {
            if (Over || PodCrashed) return false;
            PodVy = -BumpFlap;
            _log.Add("flap");
            return true;
        }

        // ---------------------------------------------------------------- Beat Drop

        /// <summary>
        /// Beat Drop: notes ride a runway toward the hit line and each one belongs to a lane, which is
        /// one of the A/B/C buttons. A note that reaches the line unhit, or a tap with nothing there,
        /// both cost a heart, so the only way through is to keep time rather than mash.
        /// </summary>
        private void UpdateRhythm(double dt)
        {
            Left -= dt;
            BeatClock += dt;

            // the song is laid out ahead of time so the runway can draw what is coming. Note that
            // At is an absolute time from the start of the round, which is what the runway and Hit()
            // both compare against.
            while (_nextNote < FrameSeconds - 0.8 && Notes.Count < 24)
            {
                _nextNote += 0.52 + _rnd.NextDouble() * 0.22;
                Notes.Add(new BeatNote { At = _nextNote, Lane = _rnd.Next(0, 3) });
            }

            foreach (var n in Notes)
            {
                if (n.Hit || n.Missed) continue;
                // A note becomes missable only once its own moment has arrived and its window has
                // closed. The whole song is laid out up front, so testing "clock > note time" alone
                // would fail every future note in the very first frame of the round.
                if (!n.Missable && BeatClock >= n.At) n.Missable = true;
                if (n.Missable && BeatClock > n.At + BeatWindow)
                {
                    n.Missed = true;
                    Combo = 0;
                    Hearts--;
                    _log.Add("-late");
                    if (Hearts <= 0) { Over = true; break; }
                }
            }

            if (Left <= 0) Over = true;
        }

        /// <summary>Beat Drop's control: hit lane 0, 1 or 2, matching A, B and C on the case.</summary>
        public bool Hit(int lane)
        {
            if (Over) return false;

            BeatNote? best = null;
            double bestDelta = double.MaxValue;
            foreach (var n in Notes)
            {
                if (n.Hit || n.Missed || n.Lane != lane) continue;
                double delta = Math.Abs(n.At - BeatClock);
                if (delta < bestDelta) { bestDelta = delta; best = n; }
            }

            if (best == null || bestDelta > BeatWindow)
            {
                // a tap with nothing under it still costs a heart, so mashing is not a strategy
                Combo = 0;
                Hearts--;
                _log.Add("-early");
                if (Hearts <= 0) Over = true;
                return false;
            }

            best.Hit = true;
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            // a long streak is worth more, capped so one clean verse cannot carry the whole round
            int gain = 1 + Math.Min(Combo / 8, 2);
            Score += gain;
            _log.Add("+" + gain);
            return true;
        }
    }
}
