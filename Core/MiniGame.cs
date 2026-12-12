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
        public static readonly string[] Games = { "snack", "gems", "coffee", "truck" };

        /// <summary>The name shown on the cabinet marquee.</summary>
        public static string TitleOf(string game) => game switch
        {
            "gems" => "STAR SWEEP",
            "coffee" => "COFFEE DODGE",
            "truck" => "FOOD TRUCK",
            _ => "SNACK CATCH"
        };

        /// <summary>One line of how to play, shown under the marquee.</summary>
        public static string HintOf(string game) => game switch
        {
            "gems" => "sweep up every star: they all count",
            "coffee" => "keep clear of the cups, they bite",
            "truck" => "serve the order before the patience runs out",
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
            _ => Over && Score >= 25
        };

        public int Coins => Game switch
        {
            "gems" => Score + (Perfect ? 12 : 0),
            "coffee" => 8 + (Perfect ? 10 : 0),
            "truck" => Score * 2 + (Perfect ? 14 : 0),
            _ => Score + (Perfect ? 9 : 0)
        };

        public int Joy => 6 + Score * (Game == "truck" ? 1 : 2) + (Perfect ? 8 : 0);

        private readonly Random _rnd = new();
        private readonly List<string> _log = new();
        private double _spawn;

        public void Update(double dt)
        {
            if (Over) return;
            dt = Math.Clamp(dt, 0, 0.1);

            if (Game == "gems") { UpdateGems(dt); return; }
            if (Game == "coffee") { UpdateCoffee(dt); return; }
            if (Game == "truck") { UpdateTruck(dt); return; }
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
        }
    }
}
