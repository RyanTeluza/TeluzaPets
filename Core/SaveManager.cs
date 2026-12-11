using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TeluzaPets.Core
{
    public sealed class AppSettings
    {
        public bool AlwaysOnTop { get; set; } = true;
        public bool ClickThrough { get; set; }
        /// <summary>Master switch for audio. Effects and the lullaby have their own volumes.</summary>
        public bool Sound { get; set; } = true;
        public double EffectsVolume { get; set; } = 0.75;
        public double MusicVolume { get; set; } = 0.5;
        public bool Muted { get; set; }
        public bool ShowBars { get; set; } = true;
        public bool DayNight { get; set; } = true;
        public bool Notifications { get; set; } = true;
        public bool AutoStart { get; set; }
        public bool Particles { get; set; } = true;
        public bool TrayIcon { get; set; } = true;
        public bool CheckUpdates { get; set; } = true;
        public double Opacity { get; set; } = 1.0;
        public double PetScale { get; set; } = 1.0;
        public bool HasPosition { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }

        /// <summary>The device can be stretched anywhere between these bounds, keeping its egg shape.</summary>
        public const double MinScale = 0.8;
        public const double MaxScale = 1.8;
        public double WindowScale { get; set; } = 1.0;

        /// <summary>Size the device had last time, so a resize keeps it centred.</summary>
        public double LastWidth { get; set; }
        public double LastHeight { get; set; }

        /// <summary>Room background drawn behind the buddy.</summary>
        public string Room { get; set; } = "room_meadow";

        /// <summary>True once the player has pressed PLAY and seen their buddy this session.</summary>
        public bool Started { get; set; }
        public string PlayerName { get; set; } = "";

        public void Normalize()
        {
            Opacity = Math.Clamp(Opacity, 0.55, 1.0);
            PetScale = Math.Clamp(PetScale, 0.7, 1.3);
            WindowScale = Math.Clamp(WindowScale, MinScale, MaxScale);
            EffectsVolume = Math.Clamp(EffectsVolume, 0.0, 1.0);
            MusicVolume = Math.Clamp(MusicVolume, 0.0, 1.0);
        }

        /// <summary>The current audio levels, ready for <see cref="Sound.Apply"/>.</summary>
        public Sound.Mix AudioMix => new()
        {
            Effects = Sound,
            EffectsVolume = EffectsVolume,
            MusicVolume = MusicVolume,
            Muted = Muted
        };
    }

    public sealed class SaveFile
    {
        public int Version { get; set; } = 1;
        public PetState Pet { get; set; } = new();
        public AppSettings Settings { get; set; } = new();

        /// <summary>False when the device was switched off; it comes back up that way.</summary>
        public bool Powered { get; set; } = true;

        /// <summary>The buddies that grew up and moved out. Their wages land here, not in a pet's pocket.</summary>
        public int Bank { get; set; }

        /// <summary>Every buddy that has passed on, newest last, keeping the words on their stone.</summary>
        public List<GraveRecord> Graves { get; set; } = new();

        /// <summary>
        /// Everything that would start over: buddies, coins, homes, gardens, worlds. "Continue" keeps this.
        /// </summary>
        public int RunSlot { get; set; }
    }

    /// <summary>One gravestone in the garden behind the machine.</summary>
    public sealed class GraveRecord
    {
        public string Name { get; set; } = "";
        public string Species { get; set; } = "mochi";
        public string Variant { get; set; } = "natural";
        public long DiedUnix { get; set; }
        public long AgeSeconds { get; set; }
        public string Reason { get; set; } = "";
        public string Epitaph { get; set; } = "";
        public bool Remembered { get; set; }
    }

    public static class SaveManager
    {
        public static string Dir
        {
            get
            {
                var custom = Environment.GetEnvironmentVariable("TELUZAPETS_DATA");
                if (!string.IsNullOrWhiteSpace(custom)) return custom;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TeluzaPets");
            }
        }

        public static string SavePath => Path.Combine(Dir, "save.json");
        public static string BackupPath => Path.Combine(Dir, "save.backup.json");
        public static string ModsDir => Path.Combine(Dir, "mods");
        public static string BundledModsDir => Path.Combine(AppContext.BaseDirectory, "mods");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static SaveFile Load(out bool isNew)
        {
            isNew = !File.Exists(SavePath);
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(ModsDir);

            foreach (var path in new[] { SavePath, BackupPath })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var json = File.ReadAllText(path);
                    var file = JsonSerializer.Deserialize<SaveFile>(json, JsonOptions);
                    if (file != null)
                    {
                        file.Pet ??= new PetState();
                        file.Settings ??= new AppSettings();
                        file.Pet.Inventory ??= new();
                        file.Pet.Achieved ??= new();
                        file.Pet.TriedVariants ??= new();
                        file.Pet.RaisedSpecies ??= new();
                        file.Pet.OwnedRooms ??= new();
                        file.Graves ??= new();
                        if (string.IsNullOrWhiteSpace(file.Settings.Room)) file.Settings.Room = "room_meadow";
                        if (string.IsNullOrWhiteSpace(file.Pet.Variant)) file.Pet.Variant = "natural";
                        file.Settings.Normalize();
                        file.Pet.Clamp();
                        return file;
                    }
                }
                catch (Exception ex)
                {
                    Log("Load failed for " + path + ": " + ex.Message);
                }
            }

            return new SaveFile();
        }

        public static void Save(SaveFile file)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var json = JsonSerializer.Serialize(file, JsonOptions);
                var tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(SavePath)) File.Copy(SavePath, BackupPath, true);
                File.Move(tmp, SavePath, true);
            }
            catch (Exception ex)
            {
                Log("Save failed: " + ex);
            }
        }

        public static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(Path.Combine(Dir, "error.log"),
                    DateTime.Now.ToString("s") + "  " + message + Environment.NewLine);
            }
            catch { }
        }
    }
}