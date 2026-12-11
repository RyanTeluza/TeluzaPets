using System;
using System.IO;
using System.Text.Json;

namespace TeluzaPets.Core
{
    public sealed class AppSettings
    {
        public bool AlwaysOnTop { get; set; } = true;
        public bool ClickThrough { get; set; }
        public bool Sound { get; set; } = true;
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

        public void Normalize()
        {
            Opacity = Math.Clamp(Opacity, 0.55, 1.0);
            PetScale = Math.Clamp(PetScale, 0.7, 1.3);
        }
    }

    public sealed class SaveFile
    {
        public int Version { get; set; } = 1;
        public PetState Pet { get; set; } = new();
        public AppSettings Settings { get; set; } = new();

        /// <summary>False when the device was switched off; it comes back up that way.</summary>
        public bool Powered { get; set; } = true;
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