using System;
using System.Collections.Generic;
using System.Linq;

namespace TeluzaPets.Core
{
    public enum ItemKind { Food, Toy, Care }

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
    }

    public static class GameData
    {
        public static readonly Dictionary<string, SpeciesDef> Species = new();
        public static readonly List<ItemDef> Items = new();
        public static readonly List<AchievementDef> Achievements = new();

        public const double EggSeconds = 45;
        public const double BabySeconds = 15 * 60;
        public const double ChildSeconds = 90 * 60;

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

            AddItem("ball", "Bouncy Ball", "\u25CF", "#7FD7FF", "A classic. Never gets old.",
                ItemKind.Toy, 18, joy: 16, energy: -4, tag: "TOY");
            AddItem("yarn", "Yarn Ball", "\u2248", "#C3A6FF", "Unravels into an afternoon of fun.",
                ItemKind.Toy, 26, joy: 20, energy: -6, tag: "TOY");
            AddItem("musicbox", "Music Box", "\u266A", "#7FE7B7", "Plays a tiny tune that lifts the mood.",
                ItemKind.Toy, 38, joy: 25, energy: -2, tag: "TOY");
            AddItem("robot", "Pocket Robot", "\u25A3", "#9BB7FF", "Beep boop. Best friend protocol engaged.",
                ItemKind.Toy, 52, joy: 30, energy: -3, tag: "TOY");

            AddItem("soap", "Bubble Soap", "\u2727", "#8FE3FF", "A warm bubble bath. Squeaky clean.",
                ItemKind.Care, 8, hygiene: 42, joy: 3, tag: "CARE");
            AddItem("coffee", "Pet Latte", "\u2615", "#D9A066", "A tiny pick-me-up, no jitters allowed.",
                ItemKind.Care, 9, energy: 30, joy: 2, tag: "CARE");
            AddItem("meds", "Medicine", "\u271A", "#FF8F8F", "For the sniffles. Tastes awful, works great.",
                ItemKind.Care, 16, health: 20, cures: true, tag: "CARE");

            Achievements.AddRange(new[]
            {
                new AchievementDef { Id = "first_meal", Name = "First Bite", Desc = "Feed your pet for the first time.", Icon = "\u2726" },
                new AchievementDef { Id = "chef", Name = "Snack Master", Desc = "Serve 10 meals.", Icon = "\u25A3" },
                new AchievementDef { Id = "playtime", Name = "Playtime", Desc = "Play 10 times.", Icon = "\u266A" },
                new AchievementDef { Id = "sparkling", Name = "Sparkling Clean", Desc = "Clean your pet 10 times.", Icon = "\u2261" },
                new AchievementDef { Id = "grown", Name = "All Grown Up", Desc = "Raise a pet to adulthood.", Icon = "\u2665" },
                new AchievementDef { Id = "perfect", Name = "Perfect Care", Desc = "Get every stat to 90 or higher.", Icon = "\u25CE" },
                new AchievementDef { Id = "rich", Name = "Coin Collector", Desc = "Hold 100 coins at once.", Icon = "\u25CF" },
                new AchievementDef { Id = "nightowl", Name = "Night Owl", Desc = "Pet your buddy after midnight.", Icon = "\u263E" },
                new AchievementDef { Id = "survivor", Name = "Brave Little One", Desc = "Cure a sickness.", Icon = "\u271A" },
                new AchievementDef { Id = "bestfriend", Name = "Best Friend", Desc = "Pet your buddy 100 times.", Icon = "\u2665" },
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
            if (ageSeconds < ChildSeconds) return "child";
            return "adult";
        }

        public static string StageName(string stageId) => stageId switch
        {
            "egg" => "Egg",
            "baby" => "Baby",
            "child" => "Child",
            _ => "Adult"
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