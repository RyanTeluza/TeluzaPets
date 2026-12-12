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
        public long LastGraduatedUnix { get; set; }

        public int Meals { get; set; }
        public int Plays { get; set; }
        public int Cleans { get; set; }
        public int Pettings { get; set; }
        public int CareMistakes { get; set; }

        /// <summary>colourway of the buddy (classic, spot, star, stripe, patch)</summary>
        public string Variant { get; set; } = "natural";

        // ---- the long game
        /// <summary>how many buddies have been raised to adulthood</summary>
        public int Hatches { get; set; }
        /// <summary>buddies raised one after another without a break</summary>
        public int Streak { get; set; }
        public int BestStreak { get; set; }
        /// <summary>care mistakes cleaned up by finishing a buddy on a good note</summary>
        public int CleanHatches { get; set; }
        public int MiniGames { get; set; }
        public int MiniWins { get; set; }
        public int BestScore { get; set; }
        /// <summary>rounds finished in each cabinet, keyed by Game id, so each one is tracked apart</summary>
        public Dictionary<string, int> CabinetPlays { get; set; } = new();
        /// <summary>best score reached in each cabinet</summary>
        public Dictionary<string, int> CabinetBest { get; set; } = new();
        public int TotalCoinsEarned { get; set; }

        // ---- working life
        /// <summary>job the buddy is holding down, or empty</summary>
        public string JobId { get; set; } = "";
        public long JobStartedUnix { get; set; }
        /// <summary>fractional wages waiting to round up into a coin</summary>
        public double JobWages { get; set; }
        public int JobCoinsEarned { get; set; }
        public int JobsTaken { get; set; }
        public List<string> TriedVariants { get; set; } = new();
        /// <summary>room backgrounds that have been bought (the meadow is always free)</summary>
        public List<string> OwnedRooms { get; set; } = new();
        public List<string> RaisedSpecies { get; set; } = new();

        public Dictionary<string, int> Inventory { get; set; } = new();
        public List<string> Achieved { get; set; } = new();

        [JsonIgnore] public string VariantName => Looks.VariantName(Species, Variant);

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

            // 48 hours of catching up, so a weekend away is not a mystery, it is a funeral
            double delta = Math.Clamp(now - LastTickUnix, 0, 48 * 3600);
            LastTickUnix = now;
            if (delta < 1) return;

            // A long absence is a single tick, but it should feel like all the little ticks that were
            // missed: the buddy empties the bowl first, then only the starving damage is left.
            bool catchingUp = delta > 120 && !Asleep;
            double startHealth = Health;
            double startFullness = Fullness;
            bool startHappy = Fullness > 50 && Joy > 50 && Hygiene > 50 && Energy > 20;
            bool startDirtyOrLonely = Fullness < 15 || Hygiene < 15 || Joy < 10;
            bool wasSick = Sick;
            double skippedDamage = 0;
            double extraMistakes = 0;
            double healthBefore = Health;

            AgeSeconds += delta;
            double m = delta / 60.0;
            double slow = Asleep ? 0.35 : 1.0;

            Fullness -= 0.34 * m * slow;
            Joy -= 0.26 * m * slow;
            Hygiene -= 0.14 * m * slow;

            // energy is the resource the player spends on games and romps, so it has to last a
            // session: at 0.12/min an idle buddy takes about 14 hours to run flat, and one arcade
            // game costs roughly 20 minutes' worth instead of half an hour.
            if (Asleep) Energy += 30.0 * m;
            else Energy -= 0.12 * m;

            // wages tick in while the buddy is on shift, softened by how well they are doing
            var job = GameData.JobOf(JobId);
            if (job != null && GameData.CanWork(StageId))
            {
                double worked = Math.Min(delta, GameData.MaxJobHours * 3600);
                double happy = (Fullness > 35 && Joy > 35 && !Sick) ? 1.0 : 0.55;
                double shift = Math.Min(worked, 3600) / 3600.0 * job.ShiftBonus;
                JobWages += (worked / 3600.0) * job.PayPerHour * happy + shift * happy;
                int paid = (int)JobWages;
                if (paid > 0)
                {
                    JobWages -= paid;
                    Coins += paid;
                    JobCoinsEarned += paid;
                    TotalCoinsEarned += paid;
                }
            }
            bool neglected = Fullness < 15 || Hygiene < 15 || Joy < 10;
            bool starving = Fullness < 5;
            // a starving buddy loses health quickly enough that a few careless hours matter
            if (Sick) { Health -= 0.55 * m; if (catchingUp) skippedDamage += 0.55 * m; }
            else if (starving) { Health -= 1.2 * m; if (catchingUp) skippedDamage += 1.2 * m; }
            else if (neglected) { Health -= 0.30 * m; if (catchingUp) skippedDamage += 0.30 * m; }
            else if (Fullness > 50 && Joy > 50 && Hygiene > 50 && Energy > 20) Health += 0.06 * m;
            // a tick that stands in for many missed ones still has to pay a little for being skimpily fed
            else if (m > 5) Health -= Math.Min(0.20, 0.004 * m);

            Clamp();

            if (catchingUp && skippedDamage > 0)
            {
                // they were alone for a long time: one tick of damage is not their whole story
                Health = CatchUpHealth(startHealth, startFullness, delta / 60.0, wasSick ? 1 : 0,
                    startDirtyOrLonely, startHappy);
                // the careless hours still count against them
                if (Health <= 0) extraMistakes += Math.Max(1, Math.Floor((delta / 60.0) / 60.0));
            }

            if (Health <= 0 && !Dead)
            {
                // no food left in the bowl, no light left in the screen
                DeathReason = Sick ? "sick" : Fullness < 5 ? "hungry" : Hygiene < 10 ? "dirty"
                    : Joy < 12 ? "lonely" : AgeSeconds > 14 * 24 * 3600 ? "old" : "tired";
                Starve(now, (int)now);
            }

            if (!catchingUp && !Sick && !Asleep && Hygiene < 22 && Fullness < 40 &&
                Random.Shared.NextDouble() < 0.004 * m)
            {
                Sick = true;
            }

            // a full sleep from empty is about three minutes, and it tops out at 99 so the buddy
            // cannot nap every ten seconds that the bar touches the top
            if (Asleep && (Energy >= 99.0 || now - SleepStartedUnix > 10 * 3600))
            {
                Asleep = false;
            }

            if ((Fullness < 2 || Hygiene < 2) && now - LastMistakeUnix > 600)
            {
                CareMistakes++;
                LastMistakeUnix = now;

                // while the machine sat closed they kept leaving the bowl empty, hour after hour
                if (catchingUp && (Fullness < 2 || Hygiene < 2))
                    extraMistakes = Math.Max(0, Math.Floor(delta / 3600.0) - 1);
            }
            CareMistakes += (int)extraMistakes;
        }

        // ------------------------------------------------------------------ dying
        /// <summary>How many hours without food it takes before a starving buddy stops being okay.</summary>
        public const double StarveHours = 7;

        /// <summary>A buddy that has passed on only keeps company with the gravestone.</summary>
        public bool Dead { get; set; }
        public long DiedUnix { get; set; }

        /// <summary>Why they went: hungry, sick, dirty, lonely, old, or just worn out.</summary>
        public string DeathReason { get; set; } = "";

        /// <summary>The line carved into the stone.</summary>
        public string Epitaph { get; set; } = "";

        /// <summary>
        /// Puts this buddy to rest. The care mistakes and the age only decide which set of last
        /// words fits best.
        /// </summary>
        public void Starve(long nowUnix, int seed)
        {
            if (Dead) return;
            Dead = true;
            DiedUnix = nowUnix;
            Health = 0;
            Asleep = false;

            int mistakes = CareMistakes;
            string reason =
                Sick ? "sick" :
                Fullness < 5 ? "hungry" :
                Hygiene < 10 ? "dirty" :
                Joy < 12 ? "lonely" :
                AgeSeconds > 14 * 24 * 3600 ? "old" : "tired";

            DeathReason = reason;
            Epitaph = GameData.Epitaph(reason, mistakes, AgeSeconds / 3600.0, seed);
        }

        /// <summary>
        /// Health after a long absence. The buddy spends their first minutes emptying the bowl, then
        /// sits at zero food chipping away at their health. This walks that timeline so a weekend
        /// away reads the same as leaving the machine on for a weekend.
        /// </summary>
        private static double CatchUpHealth(double startHealth, double startFullness, double minutes, int sick,
            bool dirtyOrLonely, bool happy)
        {
            if (minutes <= 0) return startHealth;
            // while there is still food the buddy holds on at the neglected rate
            double foodMinutes = Math.Max(0, startFullness) / 0.34;
            double neglected;
            double afterMinutes = Math.Max(0, minutes - foodMinutes);

            if (happy) neglected = 0;                       // everything was in order: they just got lonely for the machine
            else if (dirtyOrLonely)
            {
                // a full bowl does not make up for a filthy room or a broken heart: it hurts the
                // whole time they were alone, not only once the food ran out
                neglected = minutes * 0.30;
                afterMinutes = 0;
            }
            else neglected = Math.Min(minutes, foodMinutes) * 0.30;

            // once starving, health only holds while they are asleep (a nap is not a meal, so it is
            // counted as awake effort too - one gentle rule is easier to understand than two)
            double starveRate = sick > 0 ? 0.55 : 1.2;
            double starved = afterMinutes * starveRate;

            double health = startHealth - neglected - starved;
            return Math.Max(0, health);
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
            Try("rich", Coins >= 250);
            Try("tycoon", Coins >= 1000);
            Try("nightowl", localNow.Hour >= 0 && localNow.Hour < 4 && Pettings > 0);
            Try("earlybird", localNow.Hour >= 5 && localNow.Hour < 7 && Pettings > 0);
            Try("survivor", CuredOnce);
            Try("first_job", JobsTaken >= 1);
            Try("wages", JobCoinsEarned >= 500);
            Try("bestfriend", Pettings >= 100);
            Try("soulmate", Pettings >= 500);

            Try("hatcher", Hatches >= 1);
            Try("hatch5", Hatches >= 5);
            Try("hatch10", Hatches >= 10);
            Try("hatch25", Hatches >= 25);
            Try("streak5", Math.Max(Streak, BestStreak) >= 5);
            Try("streak10", Math.Max(Streak, BestStreak) >= 10);
            Try("streak20", Math.Max(Streak, BestStreak) >= 20);
            Try("gamer", MiniGames >= 10);
            Try("highscore", BestScore >= 25);

            // each cabinet pays for learning it, and one pays for playing every one of them
            Try("cab_snack", CabinetPlays.GetValueOrDefault("snack") >= 5);
            Try("cab_gems", CabinetPlays.GetValueOrDefault("gems") >= 5);
            Try("cab_coffee", CabinetPlays.GetValueOrDefault("coffee") >= 5);
            Try("cab_truck", CabinetPlays.GetValueOrDefault("truck") >= 5);
            Try("cab_bump", CabinetPlays.GetValueOrDefault("bump") >= 5);
            Try("cab_rhythm", CabinetPlays.GetValueOrDefault("rhythm") >= 5);
            Try("arcade_owner", MiniGame.Games.All(id => CabinetPlays.GetValueOrDefault(id) >= 1));
            Try("variants", TriedVariants.Count >= 4);
            Try("catalog", RaisedSpecies.Count >= 3);
            Try("decorator", OwnedRooms.Count >= 1);

            // every unlock pays out once, on the spot
            foreach (var def in unlocked) Coins += def.Reward;
            Clamp();
            return unlocked;
        }

        /// <summary>Called when a buddy was grown up. Rewards the streak, then starts a fresh egg of the same species.</summary>
        public int CompleteLife()
        {
            Hatches++;
            if (CareMistakes == 0) CleanHatches++;

            // a break of two days lets the streak rest instead of breaking it
            bool freshStart = LastGraduatedUnix > 0 &&
                              DateTimeOffset.UtcNow.ToUnixTimeSeconds() - LastGraduatedUnix > 2 * 24 * 3600;
            if (freshStart) Streak = 0;

            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);
            LastGraduatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            if (!RaisedSpecies.Contains(Species)) RaisedSpecies.Add(Species);

            // bonus = 40 + 10 per streak step, capped so it always still feels like a treat
            int bonus = Math.Min(400, 35 + 15 * Streak);
            Coins += bonus;
            return bonus;
        }

        public void MarkVariantTried()
        {
            if (string.IsNullOrWhiteSpace(Variant)) Variant = "natural";
            if (!TriedVariants.Contains(Variant)) TriedVariants.Add(Variant);
        }

        public void AddCoins(int amount)
        {
            Coins += amount;
            if (amount > 0) TotalCoinsEarned += amount;
            Clamp();
        }
    }
}