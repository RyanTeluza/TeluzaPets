using System;
using System.Collections.Generic;
using System.Linq;

namespace TeluzaPets.Core
{
    public enum ItemKind { Food, Toy, Care, Decor }

    /// <summary>A little job a teen or adult buddy can hold down for pocket money.</summary>
    public sealed class JobDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Icon { get; set; } = "\u2692";
        public string Color { get; set; } = "#7FE7B7";
        public string Desc { get; set; } = "";
        /// <summary>youngest stage that can take this job: teen or adult</summary>
        public string Stage { get; set; } = "teen";
        public int PayPerHour { get; set; } = 10;
        /// <summary>coins paid out per whole hour of work</summary>
        public int ShiftBonus { get; set; }
    }

    public sealed class SpeciesDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Desc { get; set; } = "";
        public string Body { get; set; } = "#8FE3C4";
        public string Accent { get; set; } = "#4FB493";
        public string Belly { get; set; } = "#E4FFF5";
        public string Blush { get; set; } = "#FF9FB2";
        /// <summary>round | cat | bunny | antenna | horns</summary>
        public string Ears { get; set; } = "round";
        /// <summary>puff | curl | thin | none</summary>
        public string Tail { get; set; } = "puff";
    }

    public sealed class ItemDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Icon { get; set; } = "\u25CF";
        public string Color { get; set; } = "#7FE7B7";
        public string Desc { get; set; } = "";
        public ItemKind Kind { get; set; } = ItemKind.Food;
        public int Price { get; set; }
        public double Fullness { get; set; }
        public double Joy { get; set; }
        public double Energy { get; set; }
        public double Hygiene { get; set; }
        public double Health { get; set; }
        public bool Cures { get; set; }
        public string Tag { get; set; } = "";
    }

    public sealed class AchievementDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Desc { get; set; } = "";
        public string Icon { get; set; } = "\u2726";
        /// <summary>Coins handed over the first time this unlocks.</summary>
        public int Reward { get; set; } = 15;
        /// <summary>Lifetime goal for progressive achievements (0 means simple).</summary>
        public int Goal { get; set; }
    }

    public static class GameData
    {
        public static readonly Dictionary<string, SpeciesDef> Species = new();
        public static readonly List<ItemDef> Items = new();
        public static readonly List<AchievementDef> Achievements = new();
        public static readonly List<JobDef> Jobs = new();

        public const double EggSeconds = 45;
        public const double BabySeconds = 15 * 60;
        public const double TeenSeconds = 45 * 60;
        public const double ChildSeconds = 90 * 60;

        /// <summary>Wages stop piling up after this long, so a job never becomes a jackpot.</summary>
        public const double MaxJobHours = 8;

        private static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            AddSpecies("mochi", "Mochi", "A squishy rice-cake blob. Loves snacks and head pats.",
                "#8FE3C4", "#4FB493", "#E4FFF5", "#FF9FB2", "round", "puff");
            AddSpecies("neko", "Neko", "A warm little cat with a curl in its tail.",
                "#FFC49B", "#E08D5F", "#FFF0E0", "#FF8FA3", "cat", "curl");
            AddSpecies("usagi", "Usagi", "A lavender bunny that bounces when happy.",
                "#D4C2FF", "#8F7AD6", "#F6EEFF", "#FFA6C9", "bunny", "puff");
            AddSpecies("drago", "Drago", "A tiny dragon with little wings. Mostly harmless. Mostly.",
                "#7BD3A8", "#2E7D63", "#E3FFD9", "#FFB08A", "dragon", "spade");
            AddSpecies("piyo", "Piyo", "A round songbird with an antenna that glows.",
                "#FFE27A", "#E8B93B", "#FFF8D9", "#FFA6A6", "antenna", "puff");

            AddItem("kibble", "Kibble", "\u25A3", "#E3B778", "Basic but filling. A reliable standby.",
                ItemKind.Food, 3, fullness: 10, joy: 1, tag: "MEAL");
            AddItem("berry", "Starberry", "\u273F", "#FF8FA3", "Sweet little berries. Always a hit.",
                ItemKind.Food, 6, fullness: 16, joy: 4, tag: "SNACK");
            AddItem("noodles", "Warm Noodles", "\u2261", "#F2C14E", "A cozy bowl of noodles. Restores a little pep.",
                ItemKind.Food, 11, fullness: 24, joy: 7, energy: 6, tag: "MEAL");
            AddItem("sushi", "Sushi Roll", "\u25B2", "#FF9E7A", "A fancy treat for a very good pet.",
                ItemKind.Food, 15, fullness: 30, joy: 10, health: 2, tag: "TREAT");
            AddItem("cake", "Slice of Cake", "\u25C6", "#FFB3D1", "Joy now, tummy ache later.",
                ItemKind.Food, 12, fullness: 16, joy: 16, health: -4, tag: "TREAT");
            AddItem("starcandy", "Star Candy", "\u2726", "#FFD166", "Sparkly sugar. Gives a little zoom.",
                ItemKind.Food, 10, fullness: 6, joy: 14, energy: 8, tag: "SNACK");
            AddItem("onigiri", "Onigiri", "\u25C7", "#F3F6F0", "A perfect little rice ball. Very comforting.",
                ItemKind.Food, 8, fullness: 18, joy: 5, tag: "MEAL");
            AddItem("jam", "Berry Jam Toast", "\u2660", "#E86A82", "Crunchy, sweet and a little bit messy.",
                ItemKind.Food, 9, fullness: 15, joy: 11, tag: "SNACK");
            AddItem("ramen", "Steaming Ramen", "\u3194", "#FFB86B", "A whole bowl. Naps guaranteed afterwards.",
                ItemKind.Food, 20, fullness: 34, joy: 13, energy: 4, tag: "MEAL");
            AddItem("dumpling", "Dumpling", "\u29BF", "#F6CF9A", "Pillowy and warm. Sneak it to them whole.",
                ItemKind.Food, 13, fullness: 26, joy: 12, tag: "MEAL");
            AddItem("pudding", "Custard Pudding", "\u25E1", "#FFE08A", "Wobbles when you poke it. So does the pet.",
                ItemKind.Food, 14, fullness: 14, joy: 19, energy: 3, tag: "TREAT");
            AddItem("cookie", "Star Cookie", "\u2727", "#D9B67E", "Baked this morning. Their favourite shape.",
                ItemKind.Food, 7, fullness: 12, joy: 9, tag: "SNACK");
            AddItem("smoothie", "Berry Smoothie", "\u25CB", "#B787E8", "Cold, sweet and full of pep.",
                ItemKind.Food, 16, fullness: 12, joy: 12, energy: 14, tag: "DRINK");
            AddItem("chamomile", "Chamomile Tea", "\u268B", "#D7E7A6", "Warm and sleepy. Perfect before a nap.",
                ItemKind.Food, 11, fullness: 6, joy: 8, energy: 10, health: 3, tag: "DRINK");
            AddItem("honeycomb", "Honeycomb", "\u2BD0", "#FFC849", "Sticky fingers, very happy buddy.",
                ItemKind.Food, 22, fullness: 12, joy: 22, energy: 6, health: 4, tag: "TREAT");
            AddItem("truffle", "Cocoa Truffle", "\u25CF", "#8A5A44", "A fancy little cube of joy.",
                ItemKind.Food, 24, fullness: 8, joy: 26, energy: 4, tag: "TREAT");
            AddItem("feast", "Tiny Feast", "\u265B", "#FF9E7A", "Three courses for a very special day.",
                ItemKind.Food, 40, fullness: 45, joy: 30, energy: 10, health: 6, tag: "MEAL");

            AddItem("ball", "Bouncy Ball", "\u25CF", "#7FD7FF", "A classic. Never gets old.",
                ItemKind.Toy, 18, joy: 16, energy: -4, tag: "TOY");
            AddItem("yarn", "Yarn Ball", "\u2248", "#C3A6FF", "Unravels into an afternoon of fun.",
                ItemKind.Toy, 26, joy: 20, energy: -6, tag: "TOY");
            AddItem("musicbox", "Music Box", "\u266A", "#7FE7B7", "Plays a tiny tune that lifts the mood.",
                ItemKind.Toy, 38, joy: 25, energy: -2, tag: "TOY");
            AddItem("robot", "Pocket Robot", "\u25A3", "#9BB7FF", "Beep boop. Best friend protocol engaged.",
                ItemKind.Toy, 52, joy: 30, energy: -3, tag: "TOY");
            AddItem("kite", "Paper Kite", "\u25CA", "#FFB3D1", "Lets you both feel the wind for a minute.",
                ItemKind.Toy, 22, joy: 18, energy: -3, tag: "TOY");
            AddItem("bubbles", "Bubble Wand", "\u25CB", "#8FE3FF", "Endless bubbles and one very confused pet.",
                ItemKind.Toy, 30, joy: 22, energy: -3, hygiene: -3, tag: "TOY");
            AddItem("lasso", "Lasso Rope", "\u2312", "#C8A46A", "Flick it, hop over it, repeat forever.",
                ItemKind.Toy, 44, joy: 24, energy: -7, tag: "TOY");
            AddItem("keyboard", "Toy Piano", "\u266C", "#B6E3A0", "Presents a tiny concert. Ears may not survive.",
                ItemKind.Toy, 62, joy: 32, energy: -4, tag: "TOY");
            AddItem("cloud", "Dream Cloud", "\u2601", "#DCE9FF", "A soft place to flop and sigh happily.",
                ItemKind.Toy, 75, joy: 30, energy: 12, tag: "TOY");
            AddItem("gacha", "Gacha Capsule", "\u25C8", "#FF9FB2", "A mystery toy every time you crack it open.",
                ItemKind.Toy, 34, joy: 20, energy: -2, tag: "TOY");

            AddItem("soap", "Bubble Soap", "\u2727", "#8FE3FF", "A warm bubble bath. Squeaky clean.",
                ItemKind.Care, 8, hygiene: 42, joy: 3, tag: "CARE");
            AddItem("coffee", "Pet Latte", "\u2615", "#D9A066", "A tiny pick-me-up, no jitters allowed.",
                ItemKind.Care, 9, energy: 30, joy: 2, tag: "CARE");
            AddItem("meds", "Medicine", "\u271A", "#FF8F8F", "For the sniffles. Tastes awful, works great.",
                ItemKind.Care, 16, health: 20, cures: true, tag: "CARE");
            AddItem("comb", "Fine Comb", "\u2263", "#C9A8FF", "Tangles out in seconds. Polished and proud.",
                ItemKind.Care, 10, hygiene: 22, joy: 4, tag: "CARE");
            AddItem("cocoa", "Cocoa Mug", "\u2615", "#C48A6A", "Warm hands, warm heart, quick nap.",
                ItemKind.Care, 12, energy: 24, health: 3, joy: 3, tag: "CARE");
            AddItem("bandage", "Strip Plaster", "\u2716", "#F7F7F7", "Patches up the scrapes from playing too hard.",
                ItemKind.Care, 11, health: 14, joy: 2, tag: "CARE");
            AddItem("elixir", "Rainbow Elixir", "\u2697", "#9BF2FF", "One sip and every bar tops up. Very rare.",
                ItemKind.Care, 70, fullness: 30, joy: 30, energy: 40, hygiene: 20, health: 30, cures: true, tag: "CARE");
            AddItem("starcream", "Starlight Cream", "\u2727", "#CFA9FF", "Smells like the night sky. Sleepy and lovely.",
                ItemKind.Care, 20, energy: 20, joy: 6, tag: "CARE");
            AddItem("giftwrap", "Wrapped Gift", "\u25B0", "#FFD166", "Open it and see. Either a treasure or socks.",
                ItemKind.Care, 30, joy: 30, tag: "GIFT");

            AddItem("room_meadow", "Meadow Nook", "\u2698", "#8FE3C4", "The classic: soft grass, warm sky, one happy buddy.",
                ItemKind.Decor, 0, tag: "ROOM");
            AddItem("room_cabin", "Cozy Cabin", "\u2302", "#D9A066", "A tiny wooden cabin with a crackling fire and rain on the window.",
                ItemKind.Decor, 260, tag: "ROOM");
            AddItem("room_starship", "Star Cabin", "\u2726", "#9BD1FF", "A porthole view of deep space and a very calm control panel.",
                ItemKind.Decor, 420, tag: "ROOM");
            AddItem("room_aquarium", "Aquarium Lounge", "\u2652", "#6FE3FF", "Blub blub. Fish drift by while your buddy naps.",
                ItemKind.Decor, 560, tag: "ROOM");
            AddItem("room_sakura", "Sakura Garden", "\u2740", "#FFB3D1", "Petals on the breeze and lanterns in the branches.",
                ItemKind.Decor, 700, tag: "ROOM");

            Jobs.AddRange(new[]
            {
                new JobDef { Id = "flyers", Name = "Flyer Round", Icon = "\u2709", Color = "#9BD1FF", Stage = "teen",
                    Desc = "Post flyers around town. Slow, steady pocket money.", PayPerHour = 11 },
                new JobDef { Id = "lemonade", Name = "Lemonade Stand", Icon = "\u2668", Color = "#FFD166", Stage = "teen",
                    Desc = "Sunny work. Tips are better when your buddy is happy.", PayPerHour = 15, ShiftBonus = 4 },
                new JobDef { Id = "cafe", Name = "Cafe Barista", Icon = "\u2615", Color = "#E3B778", Stage = "adult",
                    Desc = "Steam, foam and friendly hellos all afternoon.", PayPerHour = 26, ShiftBonus = 8 },
                new JobDef { Id = "books", Name = "Bookshop Clerk", Icon = "\u2630", Color = "#C2A8FF", Stage = "adult",
                    Desc = "Quiet shelves, warm lamps, very content buddy.", PayPerHour = 23 },
                new JobDef { Id = "arcadejob", Name = "Arcade Attendant", Icon = "\u25B6", Color = "#7FE7B7", Stage = "adult",
                    Desc = "Refill the machines and hand out the prizes.", PayPerHour = 32, ShiftBonus = 10 }
            });

            Achievements.AddRange(new[]
            {
                new AchievementDef { Id = "first_meal", Name = "First Bite", Desc = "Feed your pet for the first time.", Icon = "\u2726", Reward = 10, Goal = 1 },
                new AchievementDef { Id = "chef", Name = "Snack Master", Desc = "Serve 10 meals.", Icon = "\u25A3", Reward = 20, Goal = 10 },
                new AchievementDef { Id = "playtime", Name = "Playtime", Desc = "Play 10 times.", Icon = "\u266A", Reward = 20, Goal = 10 },
                new AchievementDef { Id = "sparkling", Name = "Sparkling Clean", Desc = "Clean your pet 10 times.", Icon = "\u2261", Reward = 20, Goal = 10 },
                new AchievementDef { Id = "grown", Name = "All Grown Up", Desc = "Raise a pet to adulthood.", Icon = "\u2665", Reward = 40, Goal = 1 },
                new AchievementDef { Id = "perfect", Name = "Perfect Care", Desc = "Get every stat to 90 or higher.", Icon = "\u25CE", Reward = 40, Goal = 1 },
                new AchievementDef { Id = "rich", Name = "Coin Collector", Desc = "Hold 250 coins at once.", Icon = "\u25CF", Reward = 30, Goal = 1 },
                new AchievementDef { Id = "tycoon", Name = "Coin Tycoon", Desc = "Hold 1000 coins at once.", Icon = "\u25C9", Reward = 100, Goal = 1 },
                new AchievementDef { Id = "nightowl", Name = "Night Owl", Desc = "Pet your buddy after midnight.", Icon = "\u263E", Reward = 15, Goal = 1 },
                new AchievementDef { Id = "earlybird", Name = "Early Bird", Desc = "Say hello before 7 in the morning.", Icon = "\u2600", Reward = 15, Goal = 1 },
                new AchievementDef { Id = "survivor", Name = "Brave Little One", Desc = "Cure a sickness.", Icon = "\u271A", Reward = 20, Goal = 1 },
                new AchievementDef { Id = "bestfriend", Name = "Best Friend", Desc = "Pet your buddy 100 times.", Icon = "\u2665", Reward = 40, Goal = 100 },
                new AchievementDef { Id = "soulmate", Name = "Inseparable", Desc = "Pet your buddy 500 times.", Icon = "\u2764", Reward = 90, Goal = 500 },
                new AchievementDef { Id = "hatcher", Name = "New Beginnings", Desc = "Welcome a fresh egg.", Icon = "\u25EF", Reward = 10, Goal = 1 },
                new AchievementDef { Id = "hatch5", Name = "Egg Family", Desc = "Raise 5 buddies from eggs.", Icon = "\u2698", Reward = 60, Goal = 5 },
                new AchievementDef { Id = "hatch10", Name = "Egg Enthusiast", Desc = "Raise 10 buddies from eggs.", Icon = "\u2698", Reward = 130, Goal = 10 },
                new AchievementDef { Id = "hatch25", Name = "Hatchery", Desc = "Raise 25 buddies from eggs.", Icon = "\u2698", Reward = 400, Goal = 25 },
                new AchievementDef { Id = "streak5", Name = "On a Roll", Desc = "Raise 5 buddies back to back.", Icon = "\u2933", Reward = 50, Goal = 5 },
                new AchievementDef { Id = "streak10", Name = "Unstoppable", Desc = "Raise 10 buddies back to back.", Icon = "\u21AF", Reward = 120, Goal = 10 },
                new AchievementDef { Id = "streak20", Name = "Legendary Streak", Desc = "Raise 20 buddies back to back.", Icon = "\u265B", Reward = 300, Goal = 20 },
                new AchievementDef { Id = "gamer", Name = "Arcade Regular", Desc = "Finish 10 mini games.", Icon = "\u25B6", Reward = 25, Goal = 10 },
                new AchievementDef { Id = "highscore", Name = "High Score", Desc = "Score 25 or more in one mini game.", Icon = "\u2605", Reward = 35, Goal = 1 },
                new AchievementDef { Id = "cab_snack", Name = "Snack Catcher", Desc = "Play Snack Catch 5 times.", Icon = "\u25A3", Reward = 15, Goal = 5 },
                new AchievementDef { Id = "cab_gems", Name = "Star Sweeper", Desc = "Play Star Sweep 5 times.", Icon = "\u2605", Reward = 15, Goal = 5 },
                new AchievementDef { Id = "cab_coffee", Name = "Well Caffeinated", Desc = "Play Coffee Dodge 5 times.", Icon = "\u2615", Reward = 15, Goal = 5 },
                new AchievementDef { Id = "cab_truck", Name = "Lunch Rush", Desc = "Play Food Truck 5 times.", Icon = "\u26A1", Reward = 15, Goal = 5 },
                new AchievementDef { Id = "cab_bump", Name = "Bumper Buddy", Desc = "Play Bumper Bounce 5 times.", Icon = "\u25D8", Reward = 20, Goal = 5 },
                new AchievementDef { Id = "cab_rhythm", Name = "On The Beat", Desc = "Play Beat Drop 5 times.", Icon = "\u266B", Reward = 20, Goal = 5 },
                new AchievementDef { Id = "arcade_owner", Name = "Arcade Owner", Desc = "Play every cabinet at least once.", Icon = "\u2693", Reward = 50, Goal = 6 },
                new AchievementDef { Id = "variants", Name = "Fashion Show", Desc = "Try 4 different colourways on one buddy.", Icon = "\u25D0", Reward = 30, Goal = 4 },
                new AchievementDef { Id = "catalog", Name = "Buddy Catalog", Desc = "Raise 3 different species.", Icon = "\u2630", Reward = 40, Goal = 3 },
                new AchievementDef { Id = "first_job", Name = "First Shift", Desc = "Take a job with a teen or adult buddy.", Icon = "\u2692", Reward = 25, Goal = 1 },
                new AchievementDef { Id = "wages", Name = "Payday", Desc = "Earn 500 coins from working.", Icon = "\u25CE", Reward = 80, Goal = 500 },
                new AchievementDef { Id = "decorator", Name = "Interior Decorator", Desc = "Buy your buddy a new room.", Icon = "\u2302", Reward = 35, Goal = 1 },
            });
        }

        private static void AddSpecies(string id, string name, string desc,
            string body, string accent, string belly, string blush, string ears, string tail)
        {
            Species[id] = new SpeciesDef
            {
                Id = id, Name = name, Desc = desc, Body = body, Accent = accent,
                Belly = belly, Blush = blush, Ears = ears, Tail = tail
            };
        }

        private static void AddItem(string id, string name, string icon, string color, string desc,
            ItemKind kind, int price, double fullness = 0, double joy = 0, double energy = 0,
            double hygiene = 0, double health = 0, bool cures = false, string tag = "")
        {
            Items.Add(new ItemDef
            {
                Id = id, Name = name, Icon = icon, Color = color, Desc = desc, Kind = kind,
                Price = price, Fullness = fullness, Joy = joy, Energy = energy,
                Hygiene = hygiene, Health = health, Cures = cures, Tag = tag
            });
        }

        public static SpeciesDef SpeciesOf(string id)
        {
            EnsureLoaded();
            if (Species.TryGetValue(id, out var s)) return s;
            return Species["mochi"];
        }

        public static ItemDef? FindItem(string id)
        {
            EnsureLoaded();
            return Items.FirstOrDefault(i => i.Id == id);
        }

        public static string StageOf(double ageSeconds)
        {
            if (ageSeconds < EggSeconds) return "egg";
            if (ageSeconds < BabySeconds) return "baby";
            if (ageSeconds < TeenSeconds) return "child";
            if (ageSeconds < ChildSeconds) return "teen";
            return "adult";
        }

        public static string StageName(string stageId) => stageId switch
        {
            "egg" => "Egg",
            "baby" => "Baby",
            "child" => "Child",
            "teen" => "Teen",
            _ => "Adult"
        };

        /// <summary>Ordering helper: does this stage allow working?</summary>
        public static bool CanWork(string stageId) => stageId == "teen" || stageId == "adult";

        public static JobDef? JobOf(string? id)
        {
            EnsureLoaded();
            if (string.IsNullOrWhiteSpace(id)) return null;
            return Jobs.FirstOrDefault(j => j.Id == id);
        }

        /// <summary>Jobs a buddy at this stage could take, best paying last.</summary>
        public static List<JobDef> JobsFor(string stageId) =>
            Jobs.Where(j => j.Stage == stageId || (j.Stage == "teen" && stageId == "adult"))
                .OrderBy(j => j.PayPerHour)
                .ToList();

        public static IEnumerable<ItemDef> DecorItems()
        {
            EnsureLoaded();
            return Items.Where(i => i.Kind == ItemKind.Decor);
        }

        // ------------------------------------------------------------------ last words
        /// <summary>
        /// A line for the stone. The same buddy picks the same line forever (<paramref name="seed"/>),
        /// so a grave found while scrolling back through the garden never changes its words.
        /// </summary>
        public static string Epitaph(string reason, int careMistakes, double ageHours, int seed)
        {
            var lines = reason switch
            {
                "hungry" => HungryLines,
                "sick" => SickLines,
                "dirty" => DirtyLines,
                "lonely" => LonelyLines,
                "old" => OldLines,
                _ => TiredLines
            };
            string line = lines[Math.Abs(seed) % lines.Count];
            if (careMistakes >= 12 || ageHours < 6)
            {
                string[] extra = reason switch
                {
                    "hungry" => new[] { "The bowl was never empty in their dreams.", "At least the treats were nice to look at.", "They kept saying your name between the hunger pains." },
                    "sick" => new[] { "A little medicine would have gone a long way.", "Sniffles turn into something else, eventually." },
                    "dirty" => new[] { "Bubbles were always one klick away.", "They smelled like care instructions nobody read." },
                    _ => new[] { "No one noticed the little hands waving.", "Silence was their favourite, and then their only, companion." }
                };
                if (careMistakes >= 12) line = extra[0];
                else if (ageHours < 6) line = extra[1];
            }
            return line;
        }

        private static readonly List<string> HungryLines = new()
        {
            "Why did you let me starve?",
            "I waited by the bowl. The bowl waited for you.",
            "You fed the arcade more than me.",
            "In my last hour I dreamt of a single berry.",
            "The snacks were right there. Right. There.",
            "My tummy grumbled until it stopped.",
            "Gone. Like the last fry in the bag.",
            "R.I.P. - Really In Pursuit of dinner.",
            "Tell my kibble I loved it.",
            "Left on read by the dinner bell."
        };

        private static readonly List<string> SickLines = new()
        {
            "You knew I was sick.",
            "The medicine sat in the bag, brand new.",
            "I sneezed. You laughed. I went.",
            "Fever dreams of better vet visits.",
            "A hero that let it all burn.",
            "Here lies a cough that never got treated."
        };

        private static readonly List<string> DirtyLines = new()
        {
            "You never flicked the bubbles on. Bubbles, honestly.",
            "Grubby, unrecognizable, at peace.",
            "I asked for a scrub seven times.",
            "Bath time was one button. One.",
            "Dirt found a home. So did I."
        };

        private static readonly List<string> LonelyLines = new()
        {
            "You left for a while. I stopped waiting.",
            "All that remained was dust and a couple of app notifications.",
            "Play was on the B button. B for Bye.",
            "I watched the door until the door stopped mattering.",
            "R.I.P. - Really Ignored Poorly."
        };

        private static readonly List<string> OldLines = new()
        {
            "A long and happy life, until the stats took you.",
            "They were old. They were tired. They were loved.",
            "Gone the way all tiny screen buddies go: at 100% battery.",
            "Survived a thousand naps. Died on the thousand-and-first stat drop."
        };

        private static readonly List<string> TiredLines = new()
        {
            "Too tired to even complain.",
            "They gave it a heroic try, they really did.",
            "R.I.P. - Resting Is Perpetual."
        };

        public static string FormatAge(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.TotalMinutes < 1) return "just now";
            if (t.TotalHours < 1) return $"{(int)t.TotalMinutes}m";
            if (t.TotalDays < 1) return $"{(int)t.TotalHours}h {t.Minutes:00}m";
            return $"{(int)t.TotalDays}d {t.Hours}h";
        }
    }
}