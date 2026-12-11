using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace TeluzaPets.Core
{
    public sealed class PetState
    {
        public string Name { get; set; } = "Mochi";
        public string Species { get; set; } = "mochi";
        public long BornUnix { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public long LastTickUnix { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public double AgeSeconds { get; set; }

        public double Fullness { get; set; } = 82;
        public double Joy { get; set; } = 82;
        public double Energy { get; set; } = 82;
        public double Hygiene { get; set; } = 82;
        public double Health { get; set; } = 100;

        public int Coins { get; set; } = 30;
        public bool Asleep { get; set; }
        public long SleepStartedUnix { get; set; }
        public bool Sick { get; set; }
        public bool CuredOnce { get; set; }
        public long LastMistakeUnix { get; set; }

        public int Meals { get; set; }
        public int Plays { get; set; }
        public int Cleans { get; set; }
        public int Pettings { get; set; }
        public int CareMistakes { get; set; }

        public Dictionary<string, int> Inventory { get; set; } = new();
        public List<string> Achieved { get; set; } = new();

        [JsonIgnore] public string StageId => GameData.StageOf(AgeSeconds);
        [JsonIgnore] public string StageName => GameData.StageName(StageId);
        [JsonIgnore] public bool IsEgg => StageId == "egg";

        [JsonIgnore]
        public double CareScore
        {
            get
            {
                double avg = (Fullness + Joy + Energy + Hygiene + Health) / 5.0;
                return Math.Clamp(avg - CareMistakes * 1.5, 0, 100);
            }
        }

        [JsonIgnore]
        public string Mood
        {
            get
            {
                if (Sick) return "sick";
                if (Asleep) return "asleep";
                if (Fullness < 20) return "hungry";
                if (Energy < 15) return "tired";
                if (Joy < 20) return "sad";
                if (Hygiene < 25) return "dirty";
                if (Joy > 75 && Fullness > 55) return "happy";
                return "ok";
            }
        }

        [JsonIgnore]
        public string MoodLabel => Mood switch
        {
            "sick" => "feeling poorly",
            "asleep" => "fast asleep",
            "hungry" => "hungry",
            "tired" => "sleepy",
            "sad" => "a bit lonely",
            "dirty" => "grubby",
            "happy" => "delighted",
            _ => "content"
        };

        public void Tick(DateTime utcNow)
        {
            long now = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
            if (LastTickUnix <= 0) LastTickUnix = now;

            double delta = Math.Clamp(now - LastTickUnix, 0, 8 * 3600);
            LastTickUnix = now;
            if (delta < 1) return;

            AgeSeconds += delta;
            double m = delta / 60.0;
            double slow = Asleep ? 0.35 : 1.0;

            Fullness -= 0.34 * m * slow;
            Joy -= 0.26 * m * slow;
            Hygiene -= 0.14 * m * slow;

            // a nap refills fast enough to watch (about 13 minutes from empty to full)
            if (Asleep) Energy += 7.5 * m;
            else Energy -= 0.30 * m;

            bool neglected = Fullness < 15 || Hygiene < 15 || Joy < 10;
            if (Sick) Health -= 0.55 * m;
            else if (neglected) Health -= 0.30 * m;
            else if (Fullness > 50 && Joy > 50 && Hygiene > 50 && Energy > 20) Health += 0.06 * m;

            Clamp();

            if (!Sick && !Asleep && Hygiene < 22 && Fullness < 40 &&
                Random.Shared.NextDouble() < 0.004 * m)
            {
                Sick = true;
            }

            if (Asleep && (Energy >= 99.5 || now - SleepStartedUnix > 10 * 3600))
            {
                Asleep = false;
            }

            if ((Fullness < 2 || Hygiene < 2) && now - LastMistakeUnix > 600)
            {
                CareMistakes++;
                LastMistakeUnix = now;
            }
        }

        public void Clamp()
        {
            Fullness = Math.Clamp(Fullness, 0, 100);
            Joy = Math.Clamp(Joy, 0, 100);
            Energy = Math.Clamp(Energy, 0, 100);
            Hygiene = Math.Clamp(Hygiene, 0, 100);
            Health = Math.Clamp(Health, 0, 100);
        }

        public void Apply(ItemDef item)
        {
            Fullness += item.Fullness;
            Joy += item.Joy;
            Energy += item.Energy;
            Hygiene += item.Hygiene;
            Health += item.Health;
            Clamp();
        }

        public void ToggleSleep(DateTime utcNow)
        {
            Asleep = !Asleep;
            if (Asleep)
            {
                SleepStartedUnix = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
                if (Energy > 99) Energy = 99;
            }
            LastTickUnix = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        }

        public List<AchievementDef> CheckAchievements(DateTime localNow)
        {
            var unlocked = new List<AchievementDef>();

            void Try(string id, bool condition)
            {
                if (!condition || Achieved.Contains(id)) return;
                var def = GameData.Achievements.FirstOrDefault(a => a.Id == id);
                if (def == null) return;
                Achieved.Add(id);
                unlocked.Add(def);
            }

            Try("first_meal", Meals >= 1);
            Try("chef", Meals >= 10);
            Try("playtime", Plays >= 10);
            Try("sparkling", Cleans >= 10);
            Try("grown", StageId == "adult");
            Try("perfect", Fullness >= 90 && Joy >= 90 && Energy >= 90 && Hygiene >= 90 && Health >= 90);
            Try("rich", Coins >= 100);
            Try("nightowl", localNow.Hour >= 0 && localNow.Hour < 4 && Pettings > 0);
            Try("survivor", CuredOnce);
            Try("bestfriend", Pettings >= 100);
            return unlocked;
        }
    }
}