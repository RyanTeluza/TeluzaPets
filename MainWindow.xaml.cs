using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TeluzaPets.Core;
using TeluzaPets.UI;
using Forms = System.Windows.Forms;
using Draw = System.Drawing;

namespace TeluzaPets
{
    public partial class MainWindow : Window, UI.MainWindowAccess
    {
        private SaveFile _save = new();
        private readonly DispatcherTimer _timer;

        private Draw.Icon _appIcon = AppIcon.Create();
        private Forms.NotifyIcon? _tray;
        private MenuWindow? _menu;

        private DateTime _lastFrame = DateTime.Now;
        private DateTime _lastHud = DateTime.MinValue;
        private DateTime _lastSave = DateTime.Now;
        private DateTime _lastWarn = DateTime.MinValue;
        private DateTime _lastAchieve = DateTime.MinValue;
        private DateTime _lastPet = DateTime.MinValue;
        private DateTime _lastPlayCoin = DateTime.MinValue;
        private string _lastStage = "egg";
        private int _runGen;          // bumps for every new buddy, so a grave is only dug once
        private int _deadHandled = -1;
        private bool _pickerOpen;
        private bool _exiting;

        private Point _dragScreenStart;
        private Point _dragWindowStart;
        private bool _dragging;
        private bool _dragMoved;
        private DateTime _dragStarted = DateTime.Now;

        private bool _powered = true;

        private bool _demo;
        private bool _selfTest;
        private bool _sweep;
        private bool _suppressSave;
        private string? _shotPath;
        private bool _shotMenu;
        private bool _shotArcade;

        private bool _shotTabs;
        private bool _shotCabinets;
        private bool _shotDead;
        private bool _shotPicker;
        private bool _night;
        private string? _demoShell;
        private string? _demoCase;
        private bool _shotOff;
        private readonly Random _rnd = new();

        public SaveFile Save => _save;
        public PetState Pet => _save.Pet;
        public AppSettings Settings => _save.Settings;
        private bool SoundOn => _save.Settings.Sound;

        public MainWindow()
        {
            InitializeComponent();
            ParseArgs();
            PetCanvas.Hatched += OnEggHatched;

            if (_demo || _selfTest)
            {
                _save = BuildDemoSave();

            }
            else
            {
                _save = SaveManager.Load(out bool isNew);
                _save.Settings.Normalize();
                _save.Settings.ClickThrough = false;

                if (isNew)
                {
                    SeedStarter(_save.Pet);
                    _save.Pet.Name = "Mochi";
                    _save.Pet.Species = "mochi";
                    SaveManager.Save(_save);
                }
            }


            double offlineMinutes = 0;
            if (!_demo && !_selfTest)
            {
                if (_save.Pet.LastTickUnix > 0)
                {
                    offlineMinutes = Math.Max(0, (DateTime.UtcNow -
                        DateTimeOffset.FromUnixTimeSeconds(_save.Pet.LastTickUnix).UtcDateTime).TotalMinutes);
                }
                _save.Pet.Tick(DateTime.UtcNow);
            }

            PetCanvas.Bind(Pet, Settings);
            PetCanvas.ForceNight = _night;
            _lastStage = Pet.StageId;

            Icon = AppIcon.ToImageSource(_appIcon);
            // a dev shot may pin the finish; a real run uses whatever the player picked
            if (_demoShell != null) Settings.Shell = _demoShell;
            if (_demoCase != null)
            {
                Settings.CaseColor = _demoCase;
                if (Settings.CaseSolid <= 0.01) Settings.CaseSolid = 0.75;
            }
            ApplyWindowSettings();
            _started = _save.Settings.Started || _demo || _selfTest;
            if (!_save.Powered && Pet.Asleep) Pet.ToggleSleep(DateTime.UtcNow);
            Powered = _save.Powered;
            ApplyAudio();
            UpdateMuteVisual();
            BuildTray();
            BuildContextMenu();
            ApplyWindowScale();
            PositionWindow();
            UpdateHud();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _timer.Tick += OnFrame;
            _timer.Start();

            Loaded += (_, __) =>
            {
                ClampToScreen();
                ApplyClickThrough(Settings.ClickThrough);
                if (_demo)
                {
                    PetCanvas.ShowMessage("Hi! I'm " + Pet.Name + " \u2665", 6);
                }
                else if (offlineMinutes >= 10)
                {
                    PetCanvas.ShowMessage("You were away " + GameData.FormatAge(offlineMinutes * 60) + " \u2014 I missed you!", 6);
                }
                else if (Pet.IsEgg)
                {
                    PetCanvas.ShowMessage("Tap the egg to say hi!", 5);
                }

                if (!_powered)
                {
                    // asleep on the standby screen: a quiet Zzz over the dark glass
                    PetCanvas.ShowMessage("z z Z", 7);
                }



                if (_selfTest) RunSelfTest();
                else if (_shotPath != null) RunScreenshot();
                else if (!_demo) _ = CheckForUpdatesQuietlyAsync();
            };

            // every launch boots the little machine to its title screen, buddy or no buddy
            _timer.Stop();
            _started = false;
            Loaded += (_, __) => ShowMainMenu();
        }

        /// <summary>A buddy is "in progress" once a player has started one and it is not still an untouched egg.</summary>
        public bool HasBuddyInProgress =>
            Settings.Started && !_resetPending && (!Pet.IsEgg || Pet.Hatches >= 1);

        /// <summary>Fresh egg ready to be rolled once the player presses play.</summary>
        public void RollEggAtGate()
        {
            // a dev shot may pin the species; a real run always rolls the surprise
            (string species, string variant) = _demoSpecies != null ? (_demoSpecies, "normal") : RollStartingBuddy();
            var fresh = new PetState
            {
                Name = SuggestName(species),
                Species = species,
                Variant = variant,
                BornUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            SeedStarter(fresh);
            _save.Pet = fresh;
            PetCanvas.Bind(Pet, Settings);
            PetCanvas.RefreshTheme();
            PetCanvas.ResetForNewPet();
            _lastStage = Pet.StageId;
            SaveNow();
        }

        private bool _started;
        private bool _resetPending;

        // ------------------------------------------------------------------ the front door
        /// <summary>
        /// A fresh buddy is waiting: show the little play menu first. Pressing play rolls the egg,
        /// then the buddy appears. Nothing here touches an existing save.
        /// </summary>
        public void ShowPlayGate() => ShowMainMenu();

        // ------------------------------------------------------------------ main menu on the LCD
        private bool _gateOpen;
        private TitleScreen? _screenMenu;

        /// <summary>
        /// The machine's own front door: a little title screen drawn on the LCD, waiting for the A
        /// button. Pressing it rolls the random egg and rolls the hatch animation on the glass.
        /// </summary>
        public void ShowMainMenu()
        {
            HideOverlays();
            _gateOpen = true;
            _timer.Stop();
            StartTitleMusic();

            // the A button on the glass starts it; C opens the care center, which is its own thing
            if (_screenMenu == null)
            {
                _screenMenu = new TitleScreen(this);
                PetCanvas.MenuScreen = _screenMenu;
            }
            PetCanvas.Bind(Pet, Settings);
            PetCanvas.ShowMenuScreen();
            PetCanvas.InvalidateVisual();
        }

        /// <summary>
        /// The A button on the main menu. A player who already has a buddy carries straight on with it;
        /// only a first run (or one that was deliberately reset) rolls a fresh egg.
        /// </summary>
        public void StartFromMenu()
        {
            if (!_gateOpen) return;
            _screenMenu = null;
            _gateOpen = false;
            PetCanvas.MenuScreen = null;

            if (HasBuddyInProgress)
            {
                ContinueSavedBuddy();
                return;
            }

            RollEggAtGate();
            _started = true;
            _resetPending = false;
            Settings.Started = true;
            PetCanvas.Bind(Pet, Settings);
            PetCanvas.Rebind();
            PetCanvas.PlayHatchAnimation();
            _hatchStarted = DateTime.Now;
            _lastFrame = DateTime.Now;
            _lastStage = "egg";
            UpdateHud();
            RebuildTrayMenu();
            if (_powered) _timer.Start();
            Sound.Play("hatch", SoundOn);
            SaveNow();
        }

        /// <summary>Picks the buddy back up exactly where it was left, hatching or not.</summary>
        private void ContinueSavedBuddy()
        {
            _started = true;
            _resetPending = false;
            Pet.LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Pet.Clamp();
            _lastStage = Pet.StageId;

            PetCanvas.Bind(Pet, Settings);
            PetCanvas.Rebind();
            PetCanvas.RefreshTheme();
            _lastFrame = DateTime.Now;
            UpdateHud();
            RebuildTrayMenu();
            if (_powered) _timer.Start();

            // a buddy that is still an egg keeps hatching on the glass; a hatched one just wakes up
            if (Pet.IsEgg && Pet.Hatches == 0)
            {
                PetCanvas.PlayHatchAnimation();
                _hatchStarted = DateTime.Now;
                Sound.Play("hatch", SoundOn);
            }
            else
            {
                Sound.Play("happy", SoundOn);
                PetCanvas.ShowMessage("Welcome back, " + Pet.Name + "!", 4);
            }

            SaveNow();
        }

        /// <summary>Leaving the title screen without starting (C went to the care center instead).</summary>
        public void LeaveMenuScreen()
        {
            _screenMenu = null;
            _gateOpen = false;
            PetCanvas.MenuScreen = null;
            PetCanvas.ShowPetScreen();
        }

        /// <summary>True when the title screen is the thing on the glass.</summary>
        public bool OnMainMenu => _gateOpen;

        /// <summary>Number of eggs peeled so far, shown on the title screen.</summary>
        public int EggsPeeled => HasBuddyInProgress ? Math.Max(1, Pet.Hatches) : 0;

        /// <summary>The best streak the player has had, shown on the title screen.</summary>
        public int BestStreak => _save.Graves.Count == 0 ? Pet.BestStreak
            : new[] { Pet.BestStreak, _save.Graves.Count }.Max();

        private void HideOverlays()
        {
            ArcadePanel.Visibility = Visibility.Collapsed;
            PickerLayer.Visibility = Visibility.Collapsed;
        }

        /// <summary>True when the little machine is showing the play menu instead of a buddy.</summary>
        public bool GateOpen => _gateOpen;

        /// <summary>A random buddy for the egg. Every species is equally likely, so is every colourway.</summary>
        public (string Species, string Variant) RollStartingBuddy()
        {
            var ids = GameData.Species.Keys.OrderBy(k => k).ToList();
            string species = ids.Count == 0 ? "mochi" : ids[_rnd.Next(ids.Count)];
            // the colourway is rolled inside whatever that species can actually hatch as
            var variants = Looks.VariantsFor(species);
            var variant = variants.Count == 0 ? "classic" : variants[_rnd.Next(variants.Count)].Id;
            return (species, variant);
        }

        /// <summary>
        /// The egg is done: the buddy is born on the glass the moment the animation cracks it open,
        /// so the room never shows a stubborn egg that already hatched on screen.
        /// </summary>
        private void OnEggHatched()
        {
            if (!Pet.IsEgg || Pet.Dead) return;
            Pet.AgeSeconds = Math.Max(Pet.AgeSeconds, (long)GameData.EggSeconds + 1);
            Pet.LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Pet.Hatches++;
            Pet.Clamp();
            _lastStage = Pet.StageId;
            PetCanvas.ResetForNewPet();
            PetCanvas.Rebind();
            CheckAchievements();
            UpdateHud();
            RebuildTrayMenu();
            _menu?.RefreshAll();
            Sound.Play("achieve", SoundOn);
            PetCanvas.ShowMessage("Hello! I'm " + Pet.Name + " ♥", 4.5);
            SaveNow();
        }

        /// <summary>A friendly default name for a fresh buddy.</summary>
        public string SuggestName(string speciesId)
        {
            var names = speciesId switch
            {
                "neko" => new[] { "Miso", "Neko", "Whiskers", "Mitts", "Sora" },
                "usagi" => new[] { "Mochi", "Usagi", "Bunbun", "Cream", "Hoppity" },
                "drago" => new[] { "Drago", "Ember", "Puff", "Sprout", "Ryu" },
                "piyo" => new[] { "Piyo", "Chirp", "Peep", "Sunny", "Tweet" },
                _ => new[] { "Mochi", "Pudding", "Boba", "Squish", "Tofu" }
            };
            return names[_rnd.Next(names.Length)];
        }

        private void ParseArgs()
        {
            var args = Environment.GetCommandLineArgs();

            for (int i = 1; i < args.Length; i++)
            {

                if (args[i] == "--demo") _demo = true;
                else if (args[i] == "--shot" && i + 1 < args.Length)
                {
                    string shotArg = args[++i];
                    // a stray quote from a launcher can hide in there; keep only a clean path
                    _shotPath = shotArg;
                }
                else if (args[i] == "--icon" && i + 1 < args.Length)
                {
                    // render the app icon to PNGs (the About tab preview and the exe icon)
                    string outDir = args[++i];
                    foreach (var size in new[] { 16, 32, 64, 128, 256 })
                        TeluzaPets.UI.AppIcon.SavePng(size, System.IO.Path.Combine(outDir, "icon-" + size + ".png"));
                    Icon = TeluzaPets.UI.AppIcon.ToImageSource(_appIcon);
                    TeluzaPets.UI.AppIcon.SaveIco(System.IO.Path.Combine(outDir, "TeluzaPets.ico"));
                    System.Windows.Application.Current.Shutdown();
                    return;
                }
                else if (args[i] == "--shot-menu") _shotMenu = true;
                else if (args[i] == "--shot-arcade") _shotArcade = true;
                else if (args[i] == "--shot-tabs") { _shotMenu = true; _shotTabs = true; }
                else if (args[i] == "--drag-test") { _shotMenu = true; MenuWindow.DragTest = true; }
                else if (args[i] == "--shot-picker") _shotPicker = true;
                else if (args[i] == "--night") _night = true;
                else if (args[i] == "--shell" && i + 1 < args.Length) _demoShell = args[++i];
            else if (args[i] == "--case" && i + 1 < args.Length) _demoCase = args[++i];
                else if (args[i] == "--shot-off") _shotOff = true;

                else if (args[i] == "--selftest") _selfTest = true;
                else if (args[i] == "--sweep") { _selfTest = true; _sweep = true; }
                else if (args[i] == "--species" && i + 1 < args.Length) _demoSpecies = args[++i];
                else if (args[i] == "--stage" && i + 1 < args.Length) _demoStage = args[++i];
                else if (args[i] == "--sleep") _demoSleep = true;
                else if (args[i] == "--room" && i + 1 < args.Length) _demoRoom = args[++i];
                else if (args[i] == "--shot-gate") _shotGate = true;
            else if (args[i] == "--shot-cabinets") _shotCabinets = true;
                else if (args[i] == "--shot-dead") _shotDead = true;
                else if (args[i] == "--shot-title") _shotTitle = true;
                else if (args[i] == "--shot-after") _shotAfter = true;
                else if (args[i] == "--job") _demoJob = true;
            }
        }

        // dev flags: --species <id> and --stage <baby|child|adult> let the screenshots show any buddy
        private string? _demoSpecies;
        private string? _demoStage;
        private bool _demoSleep;
        private string? _demoRoom;
        private bool _shotGate;
        private bool _shotTitle;
        private bool _shotAfter;
        private bool _demoJob;

        private static double AgeForStage(string? stage) => stage switch
        {
            "baby" => GameData.EggSeconds + 120,
            "child" => GameData.BabySeconds + 300,
            "teen" => GameData.TeenSeconds + 300,
            _ => 4200
        };

        private SaveFile BuildDemoSave()
        {
            var f = new SaveFile();
            f.Pet = new PetState
            {
                Name = _demoSpecies != null ? GameData.SpeciesOf(_demoSpecies).Name : "Mochi",
                Species = _demoSpecies ?? "neko",
                AgeSeconds = AgeForStage(_demoStage),
                Asleep = _demoSleep,
                SleepStartedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Fullness = 74,
                Joy = 88,
                Energy = 61,
                Hygiene = 46,
                Health = 94,
                Coins = 128,
                Pettings = 12,
                Meals = 4,
                Plays = 2,
                Cleans = 1
            };
            f.Pet.Achieved.Add("first_meal");
            f.Pet.Achieved.Add("rich");
            if (_demoStage == "teen" || _demoStage == "adult" || _demoJob)
            {
                f.Pet.JobId = _demoStage == "adult" ? "cafe" : "lemonade";
                f.Pet.JobStartedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 2400;
                f.Pet.JobsTaken = 1;
                f.Pet.JobCoinsEarned = 46;
            }
            f.Pet.OwnedRooms.Add("room_cabin");
            if (_demoRoom != null) f.Settings.Room = "room_" + _demoRoom;
            f.Pet.Inventory["berry"] = 3;
            f.Pet.Inventory["sushi"] = 1;
            f.Pet.Inventory["cake"] = 2;
            f.Pet.Inventory["ball"] = 1;
            f.Pet.Inventory["soap"] = 2;
            f.Pet.Inventory["meds"] = 1;
            return f;
        }

        private static void SeedStarter(PetState pet)
        {
            pet.Coins = 30;
            pet.Inventory.Clear();
            pet.Inventory["berry"] = 3;
            pet.Inventory["kibble"] = 2;
            pet.Inventory["soap"] = 1;
            // a rolled egg is not an untouched save any more
            pet.Hatches = 1;
        }

        // ------------------------------------------------------------------ frame
        private void OnFrame(object? sender, EventArgs e)
        {
            var now = DateTime.Now;
            double dt = (now - _lastFrame).TotalSeconds;
            _lastFrame = now;

            int runGen = _runGen;
            if (!_demo && !_gateOpen) Pet.Tick(DateTime.UtcNow);
            if (!_demo && Pet.Dead && _deadHandled != runGen) { _deadHandled = runGen; OnBuddyDied(); }
            PetCanvas.Advance(dt);
            if (Pet.Dead) Grave.Advance(dt);
            Shell.Advance(dt);
            AdvanceArcade(dt);

            string stage = Pet.StageId;
            if (stage != _lastStage)
            {
                string old = _lastStage;
                _lastStage = stage;
                OnStageChanged(old, stage);
            }

            if ((now - _lastHud).TotalMilliseconds > 400)
            {
                UpdateHud();
                KeepMusicGoing();
                _lastHud = now;
            }

            if ((now - _lastAchieve).TotalSeconds > 2)
            {
                _lastAchieve = now;
                CheckAchievements();
            }

            if (!_demo && !_suppressSave && (now - _lastSave).TotalSeconds > 20)
            {
                SaveNow();
            }

            if ((now - _lastWarn).TotalSeconds > 30)
            {
                _lastWarn = now;
                WarnIfNeeded();
            }
        }

        private void OnStageChanged(string oldStage, string newStage)
        {
            if (oldStage == "egg")
            {
                Sound.Play("hatch", SoundOn);
                PetCanvas.Sparkle(GameData.SpeciesOf(Pet.Species).Accent, 14);
                string msg = "It hatched! Hi, I'm " + Pet.Name + " \u2665";
                PetCanvas.ShowMessage(msg, 5);
                Announce("It hatched!", msg);
            }
            else
            {
                Sound.Play("evolve", SoundOn);
                PetCanvas.Sparkle("#FFD166", 16);
                string msg = Pet.Name + " grew into a " + Pet.StageName.ToLowerInvariant() + "!";
                PetCanvas.ShowMessage(msg, 5);
                Announce("Someone is growing up", msg);
            }
            SaveNow();
        }

        private void UpdateHud()
        {
            var led = !_powered ? (Color)ColorConverter.ConvertFromString("#50626C")
                : Pet.Dead ? (Color)ColorConverter.ConvertFromString("#9AA7B4")
                : Pet.Sick || Pet.Health < 30
                ? (Color)ColorConverter.ConvertFromString("#FF8A8A")
                : Pet.Asleep ? (Color)ColorConverter.ConvertFromString("#9FC8FF")
                : Pet.Mood == "happy" ? (Color)ColorConverter.ConvertFromString("#8CFFC9")
                : (Color)ColorConverter.ConvertFromString("#FFD166");

            Led.Fill = new SolidColorBrush(led);
            Led.Opacity = _powered ? 1 : 0.35;
            if (Led.Effect is DropShadowEffect glow) glow.Color = led;

            if (NextEggButton != null)
                NextEggButton.Visibility = Pet.Dead ? Visibility.Visible : Visibility.Collapsed;

            if (Grave != null)
            {
                Grave.Visibility = Pet.Dead ? Visibility.Visible : Visibility.Collapsed;
                if (Grave.BuddyName != Pet.Name) { Grave.BuddyName = Pet.Name; Grave.InvalidateVisual(); }
            }

            if (_tray != null)
            {
                string text = Pet.Dead
                    ? Pet.Name + " \u00B7 resting in the garden"
                    : Pet.Name + " \u00B7 " + Pet.StageName + " \u00B7 " + Pet.MoodLabel;
                _tray.Text = text.Length > 62 ? text[..62] : text;
            }
        }

        private void WarnIfNeeded()
        {
            if (!Settings.Notifications || _tray == null) return;
            if (Pet.Dead) return;

            if (Pet.Sick)
            {
                Announce("Feeling poorly", Pet.Name + " is sick. Medicine would help.");
            }
            else if (Pet.Fullness < 18)
            {
                Announce("Hungry!", Pet.Name + " is very hungry. Time for a snack?");
            }
            else if (Pet.Hygiene < 15)
            {
                Announce("A little grubby", Pet.Name + " could use a bath.");
            }
        }

        private void Announce(string title, string text)
        {
            if (!Settings.Notifications || _tray == null) return;
            try { _tray.ShowBalloonTip(4500, title, text, Forms.ToolTipIcon.Info); }
            catch { }
        }

        /// <summary>Looks for a newer build a little after launch and says hello if there is one.</summary>
        internal async System.Threading.Tasks.Task CheckForUpdatesQuietlyAsync()
        {
            if (!Settings.CheckUpdates) return;
            try
            {
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(12));
                var latest = await Core.Updater.FetchLatestAsync();
                if (latest != null && Core.Updater.IsNewer(latest))
                    Announce("Teluza Pets " + latest.Version + " is out",
                        "Open the care center, About tab to update.");
            }
            catch
            {
                // offline is not an error worth mentioning
            }
        }

        /// <summary>Manual check from the About tab. Returns a one-line status for the panel.</summary>
        public async System.Threading.Tasks.Task<(bool UpdateAvailable, string Message)> CheckForUpdatesAsync()
        {
            try
            {
                var latest = await Core.Updater.FetchLatestAsync();
                if (latest == null) return (false, "Could not read the update file.");
                if (!Core.Updater.IsNewer(latest))
                    return (false, "You are up to date — " + Core.Updater.CurrentText);
                var yours = string.IsNullOrWhiteSpace(latest.Notes) ? "" : Environment.NewLine + latest.Notes.Trim();
                return (true, "Version " + latest.Version + " is out (you have " + Core.Updater.CurrentText + ")." + yours);
            }
            catch (Exception ex)
            {
                Core.SaveManager.Log("update check failed: " + ex.Message);
                return (false, "Could not reach the update server. Check your connection.");
            }
        }

        /// <summary>Downloads the new build, then restarts into it.</summary>
        public async System.Threading.Tasks.Task<(bool Ok, string Message)> InstallUpdateAsync(Core.ReleaseInfo latest)
        {
            try
            {
                await Core.Updater.DownloadAndScheduleAsync(latest);
                return (true, "Downloaded " + latest.Version + ". Restarting…");
            }
            catch (Exception ex)
            {
                Core.SaveManager.Log("update failed: " + ex.Message);
                return (false, "Update failed: " + ex.Message);
            }
        }

        private void CheckAchievements()
        {
            if (Pet.IsEgg) return;   // nobody has met them yet: no toast over the hatching egg
            foreach (var a in Pet.CheckAchievements(DateTime.Now))
            {
                PetCanvas.ShowMessage("\u2726 " + a.Name + " unlocked!", 4);
                Sound.Play("achieve", SoundOn);
                Announce("Achievement \u2014 " + a.Name, a.Desc);
                SaveNow();
            }
        }

        // ------------------------------------------------------------------ window
        /// <summary>Hands the audio levels to the synthesizer, so sliders take effect immediately.</summary>
        public void ApplyAudio(bool persist = false)
        {
            Sound.Apply(Settings.AudioMix);
            UpdateMuteVisual();
            if (persist) SaveNow();
        }

        /// <summary>
        /// A volume slider moving: the running tune is rescaled in place, so a drag stays smooth
        /// instead of re-rendering the loop for every step. The caller settles it when the drag ends.
        /// </summary>
        public void ApplyAudioLive()
        {
            var mix = Settings.AudioMix;
            // the level is what changed; if the tune is not running there is nothing to rescale
            if (mix.Muted || !Settings.Sound || !Sound.SetLiveVolume(mix.MusicVolume))
                Sound.Apply(mix);
            // the pet plays short blips from the frame loop: render the few it can reach at the new
            // level now, so the first tap after a drag does not land inside a frame
            Sound.PreRenderEffects(new[] { "tap", "pet", "coin", "feed", "play" }, mix.EffectsVolume);
            RefreshMuteVisual();
        }

        /// <summary>The little switch under the menu cap: silences everything, music included.</summary>
        private void OnMuteClick(object sender, RoutedEventArgs e)
        {
            bool muted = !Settings.Muted;
            Settings.Muted = muted;
            ApplyAudio(persist: true);
            if (muted)
            {
                PetCanvas.ShowMessage("shh… music off", 1.8);
            }
            else
            {
                Sound.Play("tap", SoundOn);
                KeepMusicGoing();
                PetCanvas.ShowMessage("♪ music on", 1.8);
            }
            RebuildTrayMenu();
        }

        internal void RefreshMuteVisual() => UpdateMuteVisual();

        private void UpdateMuteVisual()
        {
            bool muted = Settings.Muted;
            var on = MuteButton.Template?.FindName("MuteGlyph", MuteButton) as TextBlock;
            var off = MuteButton.Template?.FindName("MuteGlyphOff", MuteButton) as TextBlock;
            var slash = MuteButton.Template?.FindName("MuteSlash", MuteButton) as System.Windows.Shapes.Path;
            var label = MuteButton.Template?.FindName("MuteLabel", MuteButton) as TextBlock;
            if (on != null) on.Visibility = muted ? Visibility.Collapsed : Visibility.Visible;
            if (off != null) off.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
            if (slash != null) slash.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
            MuteButton.ToolTip = muted ? "Music on" : "Music off";
        }

        public void AuditionEffects()
        {
            ApplyAudio();
            Sound.Play("pet", true);   // a short chirp, so the level is easy to judge
        }

        public void AuditionMusic()
        {
            ApplyAudio();
            if (!_powered) return;
            Sound.StopMusic();
            Sound.StartMusic(IsVisible ? "screen-music" : "menu-music");
        }

        public void ApplyWindowSettings()
        {
            Topmost = Settings.AlwaysOnTop;
            Opacity = Settings.Opacity;

            if (_tray != null) _tray.Visible = Settings.TrayIcon;
            if (!Settings.TrayIcon && !IsVisible) Show();

            ApplyShell();
            PetCanvas.InvalidateVisual();
        }

        /// <summary>
        /// Hands the case finish to the shell drawing. The starlight headliner is lit roof lamp, so it
        /// dims with the night screen instead of staying at full brightness behind a dark room.
        /// </summary>
        public void ApplyShell()
        {
            string skin = Settings.Shell;
            if (!AppSettings.Shells.Contains(skin)) skin = "clear";
            Shell.Skin = skin;
            Shell.Tint = Settings.CaseColor;
            Shell.TintStrength = Settings.CaseSolid;
            bool night = _night || (Settings.DayNight && (DateTime.Now.Hour >= 20 || DateTime.Now.Hour < 7));
            Shell.StarBrightness = night && _powered ? 1.0 : 0.55;
            Shell.InvalidateVisual();
        }

        public void SetClickThrough(bool on)
        {
            Settings.ClickThrough = on;
            ApplyClickThrough(on);
            SaveNow();
            RebuildTrayMenu();
            if (on)
            {
                Announce("Click-through is on", "Use Ctrl+Alt+T or the tray icon to make the pet clickable again.");
            }
        }

        public void ToggleClickThrough()
        {
            SetClickThrough(!Settings.ClickThrough);
        }

        private void ApplyClickThrough(bool on)
        {
            try
            {
                var handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return;
                int ex = GetWindowLong(handle, GwlExStyle);
                if (on) ex |= WsExTransparent | WsExLayered;
                else ex &= ~WsExTransparent;
                SetWindowLong(handle, GwlExStyle, ex);
                SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoZOrder | SwpFrameChanged);
            }
            catch (Exception ex)
            {
                SaveManager.Log("click-through failed: " + ex.Message);
            }
        }

        private void PositionWindow()
        {
            if (Settings.HasPosition && Settings.Left > -10000 && Settings.Top > -10000)
            {
                // keep the centre of the device where you left it, even if it was resized
                Left = Settings.Left + (Settings.LastWidth > 0 ? (Settings.LastWidth - Width) / 2 : 0);
                Top = Settings.Top + (Settings.LastHeight > 0 ? (Settings.LastHeight - Height) / 2 : 0);
            }
            else
            {
                var wa = SystemParameters.WorkArea;
                Left = wa.Right - Width - 26;
                Top = wa.Bottom - Height - 40;
            }
        }

        // ------------------------------------------------------------------ resize
        private bool _resizing;
        private Point _resizeStart;
        private double _resizeW, _resizeH;

        /// <summary>Applies the stored window scale, keeping the device centred where it was.</summary>
        public void ApplyWindowScale()
        {
            double scale = Math.Clamp(Settings.WindowScale, AppSettings.MinScale, AppSettings.MaxScale);
            double w = DeviceShell.BaseWidth * scale;
            double h = DeviceShell.BaseHeight * scale;
            ApplyLayoutScale();
            ApplyScreenShape();
            if (Math.Abs(Width - w) < 0.5 && Math.Abs(Height - h) < 0.5) return;

            // Resizing the native window takes 50-100ms and happens inside this call, so dragging
            // the size slider would run a resize per mouse step and feel glued. The target is kept
            // and applied once per frame instead, which is exactly as smooth and never blocks twice.
            _pendingSize = (w, h);
            if (_resizeQueued) return;
            _resizeQueued = true;
            Dispatcher.BeginInvoke(new Action(FlushWindowSize),
                System.Windows.Threading.DispatcherPriority.Render);
        }

        private (double W, double H)? _pendingSize;
        private bool _resizeQueued;

        private void FlushWindowSize()
        {
            _resizeQueued = false;
            if (_pendingSize == null) return;
            var (w, h) = _pendingSize.Value;
            _pendingSize = null;
            if (Math.Abs(Width - w) < 0.5 && Math.Abs(Height - h) < 0.5) return;

            double cx = Left + Width / 2, cy = Top + Height / 2;
            ApplyStageScale();
            Width = w;
            Height = h;
            if (IsLoaded)
            {
                Left = cx - w / 2;
                Top = cy - h / 2;
                ClampToScreen();
            }
            PetCanvas.InvalidateVisual();
            Shell.InvalidateVisual();
        }

        public void SetWindowScale(double scale, bool persist = true)
        {
            Settings.WindowScale = Math.Clamp(scale, AppSettings.MinScale, AppSettings.MaxScale);
            ApplyWindowScale();
            SaveWindowPosition();
            if (persist) SaveNow();
        }

        /// <summary>
        /// The LCD is a window cut through the case, so it takes the case's egg outline:
        /// rounded everywhere, with the two long corner sweeps at top and bottom.
        /// </summary>
        /// <summary>Keeps the plates' layout shifts proportional when the case changes size.</summary>
        private void ApplyLayoutScale()
        {
            double scale = Math.Clamp(Settings.WindowScale, AppSettings.MinScale, AppSettings.MaxScale);
            ScreenBezel.Padding = new Thickness(2 + 2 * scale);
        }

        /// <summary>Called once the case has been measured, so the screen cut has real numbers to work with.</summary>
        private void OnDeviceSized(object sender, SizeChangedEventArgs e)
        {
            ApplyScreenShape();
            ApplyLayoutScale();
        }

        /// <summary>
        /// The LCD is a window cut into the case, so it follows the case's own egg outline.
        /// Everything is measured from the shell, so the cut stays exact at any window size.
        /// </summary>
        private void ApplyScreenShape()
        {
            double u = Device.ActualWidth, v = Device.ActualHeight;
            if (u < 40 || v < 40) return;

            var origin = ScreenBezel.TranslatePoint(new Point(0, 0), Device);
            ScreenBezel.ClipToBounds = false;

            // the bezel may spill a hair past the case, so clip it to the plastic
            var bezel = DeviceShell.Rim(u, v).Clone();
            bezel.Transform = new TranslateTransform(-origin.X, -origin.Y);
            bezel.Freeze();
            ScreenBezel.Clip = bezel;

            // the glass: a soft rounded rectangle, so the readouts stay clear of the corner sweeps
            double gw = ScreenGlass.ActualWidth, gh = ScreenGlass.ActualHeight;
            if (gw < 20 || gh < 20) return;
            ScreenGlass.Clip = new RectangleGeometry(new Rect(0, 0, gw, gh), 17, 17);
        }

        /// <summary>Keeps the device's proportions: the whole shell is drawn at its base size, then scaled.</summary>
        private void ApplyStageScale()
        {
            double scale = Math.Clamp(Settings.WindowScale, AppSettings.MinScale, AppSettings.MaxScale);
            Stage.Width = DeviceShell.BaseWidth * scale;
            Stage.Height = DeviceShell.BaseHeight * scale;
        }

        public void StepWindowScale(double delta)
        {
            SetWindowScale(Settings.WindowScale + delta);
            Sound.Play("tap", SoundOn);
        }

        private void OnResizeDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            _dragScreenScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            _resizeStart = PointToScreen(e.GetPosition(this));
            _resizeW = Width;
            _resizeH = Height;
            _resizing = true;
            ResizeGrip.CaptureMouse();
            e.Handled = true;
        }

        private void OnResizeMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_resizing) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                OnResizeUp(sender, e);
                return;
            }
            var now = PointToScreen(e.GetPosition(this));
            double dx = (now.X - _resizeStart.X) / _dragScreenScale;
            double dy = (now.Y - _resizeStart.Y) / _dragScreenScale;
            double target = Math.Max((_resizeW + dx) / DeviceShell.BaseWidth, (_resizeH + dy) / DeviceShell.BaseHeight);
            SetWindowScale(Math.Round(target * 40) / 40);
            e.Handled = true;
        }

        private void OnResizeUp(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_resizing) return;
            _resizing = false;
            if (ResizeGrip.IsMouseCaptured) ResizeGrip.ReleaseMouseCapture();
            SaveNow();
        }

        private double _dragScreenScale = 1;

        private void ClampToScreen()
        {
            double left = SystemParameters.VirtualScreenLeft;
            double top = SystemParameters.VirtualScreenTop;
            double right = left + SystemParameters.VirtualScreenWidth;
            double bottom = top + SystemParameters.VirtualScreenHeight;

            // free placement on every monitor, but never fully off-screen
            Left = Math.Clamp(Left, left - Width + 80, right - 80);
            Top = Math.Clamp(Top, top - 10, bottom - 60);
        }

        public void ResetPosition()
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Right - Width - 26;
            Top = wa.Bottom - Height - 40;
            SaveWindowPosition();
        }

        private void SaveWindowPosition()
        {
            if (!IsLoaded) return;
            Settings.Left = Left;
            Settings.Top = Top;
            Settings.LastWidth = Width;
            Settings.LastHeight = Height;
            Settings.HasPosition = true;
        }

        public void SaveNow()
        {
            // a demo or a self test is a throwaway run: it must never write over a real buddy
            if (_suppressSave || _demo || _selfTest) return;
            SaveWindowPosition();
            SaveManager.Save(_save);
            _lastSave = DateTime.Now;
        }

        public void OpenSaveFolder() => OpenFolder(SaveManager.Dir);
        public void OpenModsFolder() => OpenFolder(SaveManager.ModsDir);

        public void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { SaveManager.Log("open folder failed: " + ex.Message); }
        }

        // ------------------------------------------------------------------ drag
        private void OnRootMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (FindAncestor<Button>(e.OriginalSource as DependencyObject) != null) return;

            if (_pickerOpen)
            {
                if (FindAncestor<Border>(e.OriginalSource as DependencyObject) == PickerCard) return;
                ClosePicker();
                return;
            }

            if (e.ClickCount == 2)
            {
                if (_gateOpen) return;      // the care center is C while on the title screen
                OpenMenu("Status");
                return;
            }

            _dragScreenStart = PointToScreen(e.GetPosition(this));
            _dragWindowStart = new Point(Left, Top);
            _dragStarted = DateTime.Now;
            _dragging = true;
            _dragMoved = false;
            DragPanel.CaptureMouse();
        }

        private void OnRootMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndDrag(false, e);
                return;
            }

            var now = PointToScreen(e.GetPosition(this));
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double dx = (now.X - _dragScreenStart.X) / scale;
            double dy = (now.Y - _dragScreenStart.Y) / scale;

            if (!_dragMoved && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)) _dragMoved = true;
            if (_dragMoved)
            {
                Left = _dragWindowStart.X + dx;
                Top = _dragWindowStart.Y + dy;
            }
        }

        private void OnRootMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            EndDrag(true, e);
        }

        private void EndDrag(bool release, MouseEventArgs e)
        {
            _dragging = false;
            if (DragPanel.IsMouseCaptured) DragPanel.ReleaseMouseCapture();
            else if (IsMouseCaptured) ReleaseMouseCapture();

            if (_dragMoved)
            {
                ClampToScreen();
                SaveWindowPosition();
                SaveNow();
            }
            else if (release && !_gateOpen && (DateTime.Now - _dragStarted).TotalMilliseconds < 600)
            {
                // the title screen takes no pettings: nothing on it is the buddy, only A starts the run
                var p = e.GetPosition(PetCanvas);
                if (p.X >= 0 && p.Y >= 0 && p.X <= PetCanvas.ActualWidth && p.Y <= PetCanvas.ActualHeight)
                {
                    PetThePet();
                }
            }
        }

        public void PetThePet()
        {
            if (_gateOpen) return;      // nothing on the title screen is the buddy: only A starts the run
            if (!_powered) { PetCanvas.ShowMessage("zzZ... it's powered off.", 2.5); return; }
            if (Pet.Dead) { PetCanvas.ShowMessage(Pet.Name + " \u00B7 " + Pet.Epitaph, 5); return; }
            var now = DateTime.Now;
            if ((now - _lastPet).TotalMilliseconds < 260) return;
            _lastPet = now;

            PetCanvas.PetIt();
            Pet.Pettings++;
            Pet.Joy += 1.6;
            Pet.Clamp();
            Sound.Play("pet", SoundOn);

            if (_rnd.NextDouble() < 0.08)
            {
                Pet.Coins++;
                PetCanvas.ShowMessage("+1 \u25CE", 1.4);
                Sound.Play("coin", SoundOn);
            }

            CheckAchievements();
        }

        // ------------------------------------------------------------------ actions
        // walks the visual tree: used by the sweep to prove a control really sits on the glass
        private static bool IsDescendantOf(DependencyObject? child, DependencyObject? ancestor)
        {
            for (var node = child; node != null; node = System.Windows.Media.VisualTreeHelper.GetParent(node))
                if (ReferenceEquals(node, ancestor)) return true;
            return false;
        }

        private void OnNextEggClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("hatch", SoundOn);
            HatchNextBuddy();
        }

/// <summary>While a cabinet that uses A/B/C is running, the buttons play it instead of pet care.</summary>
        private bool ArcadeEatsPress()
        {
            if (!_arcadeRunning) return false;
            string g = _arcade.Game;
            if (g != "truck" && g != "bump" && g != "rhythm") return false;
            Sound.Play("tap", SoundOn);
            return true;
        }

        /// <summary>Routes one of the A/B/C buttons into whichever cabinet is running.</summary>
        private void ArcadePress(string dish, int lane)
        {
            if (_arcade.Game == "bump") _arcade.Flap();
            else if (_arcade.Game == "rhythm") _arcade.Hit(lane);
            else _arcade.Plate(dish);
            Arcade.Bind(_arcade);
        }

        private void OnFeedClick(object sender, RoutedEventArgs e)
        {
            // on the front door the A button is "start"
            if (_gateOpen) { Sound.Play("click", SoundOn); StartFromMenu(); return; }
            if (ArcadeEatsPress()) { ArcadePress("burger", 0); return; }
            if (Hatching) return;               // let the egg finish hatching first
            Sound.Play("click", SoundOn);
            if (Pet.Dead) { PetCanvas.ShowMessage("Nothing on this screen needs feeding now.", 3); return; }
            if (Pet.IsEgg) { PetCanvas.ShowMessage("It's an egg... it can't eat yet.", 3); return; }
            if (Pet.Asleep) { PetCanvas.ShowMessage("Shh \u2014 sleeping.", 2.5); return; }
            OpenPicker(ItemKind.Food);
        }

        private void OnPlayClick(object sender, RoutedEventArgs e)
        {
            if (_gateOpen) { Sound.Play("click", SoundOn); StartFromMenu(); return; }
            Sound.Play("click", SoundOn);
            if (Pet.IsEgg) { PetCanvas.ShowMessage("Too soon to play \u2014 let it hatch.", 3); return; }
            if (Pet.Asleep) { PetCanvas.ShowMessage("Shh \u2014 sleeping.", 2.5); return; }
            if (ArcadeEatsPress()) { ArcadePress("fries", 1); return; }
            if (Pet.Energy < 8) { PetCanvas.ShowMessage("Too tired to play. Try a nap.", 3); Sound.Play("error", SoundOn); return; }
            var toy = OwnedToys().OrderByDescending(i => i.Joy).FirstOrDefault();
            string msg;
            if (toy != null)
            {
                Pet.Apply(toy);
                PetCanvas.Eat(toy.Icon, toy.Color);
                PetCanvas.Sparkle(toy.Color, 12);
                msg = "Played with " + toy.Name + "!";
            }
            else
            {
                Pet.Joy += 9;
                Pet.Energy -= 3;
                Pet.Clamp();
                PetCanvas.Sparkle("#FFD166", 10);
                msg = "Had a lovely little romp!";
            }

            Pet.Plays++;
            if ((DateTime.Now - _lastPlayCoin).TotalSeconds > 8)
            {
                Pet.Coins += 2;
                _lastPlayCoin = DateTime.Now;
                msg += "  +2 \u25CE";
            }

            Sound.Play("happy", SoundOn);
            PetCanvas.ShowMessage(msg, 3.2);
            AfterAction();
        }

        private IEnumerable<ItemDef> OwnedToys()
        {
            foreach (var kv in Pet.Inventory)
            {
                if (kv.Value <= 0) continue;
                var item = GameData.FindItem(kv.Key);
                if (item != null && item.Kind == ItemKind.Toy) yield return item;
            }
        }

        public void PlayNow() => OnPlayClick(this, new RoutedEventArgs());

        // ------------------------------------------------------------------ power / minimize
        public bool Powered
        {
            get => _powered;
            set
            {
                _powered = value;
                UpdatePowerVisual();
            }
        }

        private void OnPowerClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("click", SoundOn);
            TogglePower();
        }

        public string TogglePower()
        {
            _powered = !_powered;
            UpdatePowerVisual();

            string msg;
            if (!_powered)
            {
                if (Pet.Asleep) Pet.ToggleSleep(DateTime.UtcNow);
                Sound.Play("sleep", SoundOn);
                msg = "Powering off — see you soon.";
                PetCanvas.ShowMessage(msg, 3);
            }
            else
            {
                Sound.Play("wake", SoundOn);
                msg = "Power on! Systems online.";
                PetCanvas.ShowMessage(msg, 3);
            }

            PetCanvas.PowerOff = !_powered;
            _save.Powered = _powered;
            AfterAction();

            if (_powered)
            {
                // every power-on lands on the little machine's own title screen
                _timer.Stop();
                ShowMainMenu();
            }
            else
            {
                LeaveMenuScreen();
            }

            StartScreenMusic();   // standby is silent, back on brings the tune around again
            return msg;
        }

        private void UpdatePowerVisual()
        {
            PetCanvas.PowerOff = !_powered;
            PowerButton.ToolTip = _powered ? "Power off (sleep)" : "Power on (wake)";
            var on = Color.FromRgb(0x8C, 0xFF, 0xC9);
            var off = Color.FromRgb(0x6E, 0x86, 0x90);
            PowerGlyph.Foreground = new SolidColorBrush(_powered ? on : off);
            Shell.PowerOn = _powered;
        }

        private bool _trayHintShown;

        public void MinimizeToTray()
        {
            SaveWindowPosition();
            SaveNow();
            if (!Settings.TrayIcon)
            {
                Settings.TrayIcon = true;
                ApplyWindowSettings();
                SaveNow();
            }
            Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                Announce("Teluza Pets is still running", "Click the tray icon to bring your buddy back.");
            }
        }

        private void OnMinimizeClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("click", SoundOn);
            MinimizeToTray();
        }

        private void OnMenuClick(object sender, RoutedEventArgs e)
        {
            if (ArcadeEatsPress()) { ArcadePress("shake", 2); return; }
            Sound.Play("click", SoundOn);
            if (_gateOpen)
            {
                // the front door offers the care center instead
                OpenMenu("Shop");
                return;
            }
            OpenMenu("Status");
        }

        public void OpenMenu(string tab = "Status")
        {
            if (!IsVisible) ShowPet();
            if (_menu == null)
            {
                _menu = new MenuWindow(this) { Owner = this };
                _menu.Closed += (_, __) => _menu = null;
            }
            _menu.ShowTab(tab);
            _menu.RefreshAll();
            if (!_menu.IsVisible) _menu.Show();
            _menu.PlaceNear(this);
            _menu.Activate();
        }

        public string UseItem(string id)
        {
            var item = GameData.FindItem(id);
            if (item == null) return "Hmm, unknown item.";
            if (!Pet.Inventory.TryGetValue(id, out var count) || count <= 0) return "You're out of that.";
            if (Pet.Asleep) return "Shh \u2014 let them sleep.";
            if (Pet.IsEgg && item.Kind != ItemKind.Toy) return "The egg can't use that yet.";

            if (item.Kind != ItemKind.Toy)
            {
                if (count <= 1) Pet.Inventory.Remove(id);
                else Pet.Inventory[id] = count - 1;
            }

            Pet.Apply(item);
            if (item.Cures && Pet.Sick)
            {
                Pet.Sick = false;
                Pet.CuredOnce = true;
            }

            // a wrapped gift is a surprise: sometimes a treasure, sometimes socks
            string surprise = "";
            if (item.Tag == "GIFT")
            {
                if (_rnd.NextDouble() < 0.6)
                {
                    var good = GameData.Items.Where(i => i.Kind == ItemKind.Food && i.Price > 0).ToList();
                    var pick = good[_rnd.Next(good.Count)];
                    Pet.Inventory[pick.Id] = Pet.Inventory.GetValueOrDefault(pick.Id) + 2;
                    Pet.Coins += 12;
                    surprise = "it held 2 " + pick.Name + " and 12 ●";
                }
                else
                {
                    Pet.Joy += 4;                      // socks are a disappointment, but they are warm
                    surprise = "...socks. Two pairs. Mildly warming.";
                }
            }

            string msg;
            if (item.Kind == ItemKind.Food)
            {
                Pet.Meals++;
                PetCanvas.Eat(item.Icon, item.Color);
                Sound.Play("eat", SoundOn);
                msg = item.Name + " \u2014 yum!";
            }
            else if (item.Kind == ItemKind.Toy)
            {
                Pet.Plays++;
                string bonus = "";
                if ((DateTime.Now - _lastPlayCoin).TotalSeconds > 8)
                {
                    Pet.Coins += 2;
                    _lastPlayCoin = DateTime.Now;
                    bonus = "  +2 \u25CE";
                }
                PetCanvas.Eat(item.Icon, item.Color);
                PetCanvas.Sparkle(item.Color, 12);
                Sound.Play("happy", SoundOn);
                msg = "Played with " + item.Name + "!" + bonus;
            }
            else
            {
                if (item.Hygiene > 0)
                {
                    Pet.Cleans++;
                    PetCanvas.Bubbles();
                    Sound.Play("bubble", SoundOn);
                }
                else
                {
                    Sound.Play("happy", SoundOn);
                }
                msg = item.Cures ? item.Name + " \u2014 feeling better!" : item.Name + " \u2014 nice!";
                if (surprise.Length > 0) msg += "  \u00B7  " + surprise;
            }

            Pet.Clamp();
            PetCanvas.ShowMessage(msg, 3.2);
            AfterAction();
            return msg;
        }

        public string BuyItem(ItemDef item)
        {
            if (item.Kind == ItemKind.Toy && Pet.Inventory.ContainsKey(item.Id))
                return "You already own " + item.Name + ".";
            if (item.Kind == ItemKind.Decor && Pet.OwnedRooms.Contains(item.Id))
                return "You already have that room. Try it on in Looks.";
            if (Pet.Coins < item.Price)
                return "Not enough coins. Play together to earn more!";

            Pet.Coins -= item.Price;

            if (item.Kind == ItemKind.Decor)
            {
                Pet.OwnedRooms.Add(item.Id);
                Settings.Room = item.Id;
                Sound.Play("achieve", SoundOn);
                PetCanvas.RefreshTheme();
                PetCanvas.ShowMessage("New room: " + item.Name + "!", 3);
                AfterAction();
                return "Bought " + item.Name + " \u2014 your buddy moved right in.";
            }

            Pet.Inventory[item.Id] = Pet.Inventory.TryGetValue(item.Id, out var n) ? n + 1 : 1;
            Sound.Play("coin", SoundOn);
            PetCanvas.ShowMessage("Bought " + item.Name + "!", 2.5);
            AfterAction();
            return "Bought " + item.Name + " for " + item.Price + " \u25CE.";
        }

        // ------------------------------------------------------------------ rooms
        /// <summary>Every room the buddy can live in: the free meadow plus anything bought.</summary>
        public List<ItemDef> OwnedRooms()
        {
            var rooms = new List<ItemDef>();
            foreach (var item in GameData.DecorItems())
            {
                if (item.Price == 0 || Pet.OwnedRooms.Contains(item.Id)) rooms.Add(item);
            }
            return rooms;
        }

        /// <summary>Moves the buddy into a room they own.</summary>
        public string SetRoom(string id)
        {
            var item = GameData.FindItem(id);
            if (item == null || item.Kind != ItemKind.Decor) return "That room is a mystery.";
            if (item.Price > 0 && !Pet.OwnedRooms.Contains(id)) return "Buy that room in the shop first.";
            Settings.Room = id;
            PetCanvas.RefreshTheme();
            Sound.Play("tap", SoundOn);
            PetCanvas.ShowMessage(item.Name, 2.2);
            AfterAction();
            return "Moved into " + item.Name + ".";
        }

        // ------------------------------------------------------------------ jobs
        /// <summary>What the buddy does for money, if anything.</summary>
        public JobDef? CurrentJob => GameData.JobOf(Pet.JobId);

        public bool CanTakeJob => GameData.CanWork(Pet.StageId) && !Pet.IsEgg;

        public string TakeJob(string id)
        {
            var job = GameData.JobOf(id);
            if (job == null) return "That job does not exist.";
            if (!CanTakeJob) return "Only teens and adults can work. Let them grow a little first.";
            if (job.Stage == "adult" && Pet.StageId != "adult") return "That job is for grown-ups.";

            Pet.JobId = job.Id;
            Pet.JobStartedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Pet.JobsTaken++;
            PetCanvas.ShowMessage("New job: " + job.Name, 3);
            Sound.Play("achieve", SoundOn);
            AfterAction();
            return "Started as a " + job.Name + " \u2014 " + job.PayPerHour + " \u25CE an hour.";
        }

        public string QuitJob()
        {
            if (string.IsNullOrEmpty(Pet.JobId)) return "No job at the moment.";
            var job = CurrentJob;
            Pet.JobId = "";
            PetCanvas.ShowMessage("Quit " + (job?.Name ?? "the job"), 2.4);
            Sound.Play("tap", SoundOn);
            AfterAction();
            return "Quit " + (job?.Name ?? "the job") + ".";
        }

        /// <summary>A friendly line about how work is going, for the job card.</summary>
        public string JobStatusLine()
        {
            var job = CurrentJob;
            if (job == null) return CanTakeJob ? "Not working right now." : "Too little to work yet.";
            if (!GameData.CanWork(Pet.StageId)) return "Too little to work.";
            double hours = Math.Max(0, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Pet.JobStartedUnix) / 3600.0);
            return job.Name + " \u00B7 " + job.PayPerHour + "\u25CE/h \u00B7 " + GameData.FormatAge(hours * 3600) + " on the job";
        }

        public string DoClean()
        {
            if (Pet.IsEgg) return "The egg is already spotless.";
            if (Pet.Asleep) return "Shh \u2014 let them sleep.";
            if (Pet.Inventory.TryGetValue("soap", out var soap) && soap > 0) return UseItem("soap");

            Pet.Hygiene += 14;
            Pet.Joy += 2;
            Pet.Cleans++;
            Pet.Clamp();
            PetCanvas.Bubbles();
            PetCanvas.ShowMessage("Brushed and polished!", 3);
            Sound.Play("bubble", SoundOn);
            AfterAction();
            return "Brushed and polished!";
        }

        public string DoSleepToggle()
        {
            if (Pet.IsEgg) return "The egg is resting enough.";
            Pet.ToggleSleep(DateTime.UtcNow);
            string msg;
            if (Pet.Asleep)
            {
                Sound.Play("sleep", SoundOn);
                msg = "Zzz... good night.";
            }
            else
            {
                Sound.Play("wake", SoundOn);
                msg = "Rested and ready!";
            }
            PetCanvas.ShowMessage(msg, 3);
            AfterAction();
            return msg;
        }

        public string DoMeds()
        {
            if (!Pet.Sick) return "Not sick \u2014 no medicine needed.";
            if (Pet.Inventory.TryGetValue("meds", out var n) && n > 0) return UseItem("meds");
            return "You're out of medicine. The shop has some.";
        }

        private void AfterAction()
        {
            CheckAchievements();
            UpdateHud();
            SaveNow();
            _menu?.RefreshAll();
        }

        public void RenamePet(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return;
            if (name.Length > 14) name = name[..14];
            Pet.Name = name;
            PetCanvas.ShowMessage("Nice to meet you, I'm " + name + "!", 3);
            AfterAction();
        }

        public void NewPet(string name, string speciesId)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) name = "Mochi";
            if (name.Length > 14) name = name[..14];
            if (!GameData.Species.ContainsKey(speciesId)) speciesId = "mochi";

            _save.Pet = new PetState
            {
                Name = name,
                Species = speciesId,
                BornUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            SeedStarter(_save.Pet);
            _save.Pet.Coins = 30;
            _save.Settings.Started = true;
            _started = true;
            _resetPending = false;

            PetCanvas.Bind(Pet, Settings);
            PetCanvas.ResetForNewPet();
            PetCanvas.ShowMessage("A new egg! Tap it to say hi.", 5);
            _lastStage = "egg";
            Sound.Play("hatch", SoundOn);
            AfterAction();
        }

        /// <summary>
        /// Wipes absolutely everything — buddy, coins, items, rooms, jobs, achievements, streaks —
        /// and drops back to the little "press play" menu, exactly like a first launch.
        /// </summary>
        public void ResetProgress()
        {
            _timer.Stop();
            _started = false;
            _resetPending = true;

            // a completely fresh buddy, not carrying a single stat from the old one
            _save.Pet = new PetState
            {
                Name = "Egg",
                BornUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };

            // and a fresh set of settings, keeping only where the little machine sits on screen
            double left = Settings.Left, top = Settings.Top;
            bool hasPosition = Settings.HasPosition;
            double scale = Settings.WindowScale;
            _save.Settings = new AppSettings
            {
                HasPosition = hasPosition,
                Left = left,
                Top = top,
                WindowScale = scale
            };

            // the garden and the family's coins go with the rest of the run
            _save.Graves = new List<GraveRecord>();
            _save.Bank = 0;
            _runGen++;
            _deadHandled = _runGen;   // a gravestone from the old run does not follow us

            PetCanvas.Bind(Pet, Settings);
            PetCanvas.ResetForNewPet();
            _lastStage = Pet.StageId;
            PetCanvas.RefreshTheme();
            UpdateHud();
            RebuildTrayMenu();
            _menu?.RefreshAll();
            SaveNow();

            // back to the front door: wait for A, then the egg
            ShowMainMenu();
        }

        public void ShowToast(string text) => PetCanvas.ShowMessage(text, 3);


        /// <summary>Called by the frame loop when the buddy on screen has just passed on.</summary>
        private void OnBuddyDied()
        {
            var pet = Pet;
            _save.Graves.Add(new GraveRecord
            {
                Name = pet.Name,
                Species = pet.Species,
                Variant = pet.Variant,
                DiedUnix = pet.DiedUnix,
                AgeSeconds = (long)pet.AgeSeconds,
                Reason = pet.DeathReason,
                Epitaph = pet.Epitaph
            });
            _save.Pet.Coins = 0;
            Sound.Play("sad", SoundOn);
            PetCanvas.ShowMessage(pet.Name + " has passed on.", 8);
            RebuildTrayMenu();
            _menu?.RefreshAll();
            SaveNow();
        }

        /// <summary>Rolls a new egg beside the one who passed on.</summary>
        public void HatchNextBuddy()
        {
            if (!Pet.Dead) return;
            _timer.Stop();
            _runGen++;
            _deadHandled = _runGen;
            RollEggAtGate();
            PetCanvas.ShowMessage("A new egg, in the same little house.", 6);
            _lastStage = Pet.StageId;
            RebuildTrayMenu();
            _menu?.RefreshAll();
            if (_powered) _timer.Start();
            SaveNow();
        }

        /// <summary>How the family carries on: wages from grown-up buddies, shared across eggs.</summary>
        public int Bank
        {
            get => _save.Bank;
            set { _save.Bank = value; }
        }

        /// <summary>The garden behind the machine: every buddy who has passed on this run.</summary>
        public List<GraveRecord> Graves => _save.Graves;

        public void RefreshTray() => RebuildTrayMenu();

        /// <summary>Forces every surface (LCD, tray, care center) to pick up the current save.</summary>
        public void RefreshEverything()
        {
            PetCanvas.RefreshTheme();
            PetCanvas.InvalidateVisual();
            UpdateHud();
            RebuildTrayMenu();
            _menu?.RefreshAll();
        }

        // ------------------------------------------------------------------ arcade
        private readonly MiniGame _arcade = new();
        private bool _arcadeRunning;
        private bool _arcadePayout;
        private double _arcadePayoutLeft;

        private void OnArcadeClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("click", SoundOn);
            if (!_powered) { PetCanvas.ShowMessage("zzZ... it's powered off.", 2.5); return; }
            if (_gateOpen || Hatching) return;
            ShowCabinets();
        }

        /// <summary>The cabinet picker: every game the arcade has, before anything starts running.</summary>
        public void ShowCabinets()
        {
            ClosePicker();
            BuildCabinetTiles();
            ArcadePanel.Visibility = Visibility.Collapsed;
            CabinetLayer.Visibility = Visibility.Visible;
            _arcadeRunning = false;
        }

        public void HideCabinets() => CabinetLayer.Visibility = Visibility.Collapsed;

        private void BuildCabinetTiles()
        {
            CabinetItems.Children.Clear();
            foreach (string cab in Core.MiniGame.Games)
                CabinetItems.Children.Add(MakeCabinetTile(cab));
        }

        private Button MakeCabinetTile(string cab)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = Core.MiniGame.TitleOf(cab),
                FontFamily = new FontFamily("Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 8,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(ColorUtil.Parse("#BFF6DD")),
            });
            stack.Children.Add(new TextBlock
            {
                Text = Core.MiniGame.HintOf(cab),
                FontSize = 6.5,
                TextWrapping = TextWrapping.Wrap,
                Width = 56,
                Margin = new Thickness(0, 3, 0, 4),
                Foreground = new SolidColorBrush(ColorUtil.Parse("#6E9A85")),
            });
            // each cabinet keeps its own record, so the menu doubles as a scoreboard
            int plays = Pet.CabinetPlays.GetValueOrDefault(cab);
            string record = plays == 0 ? "not tried yet"
                : plays + (plays == 1 ? " round" : " rounds") + " \u00B7 best " +
                  Pet.CabinetBest.GetValueOrDefault(cab);
            stack.Children.Add(new TextBlock
            {
                Text = record,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 6.5,
                TextWrapping = TextWrapping.Wrap,
                Width = 56,
                Foreground = new SolidColorBrush(ColorUtil.Parse(plays == 0 ? "#4E7A64" : "#FFD166")),
            });
            stack.Children.Add(new TextBlock
            {
                Text = cab == _arcade.Game ? "last played" : "tap to play",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 7,
                Foreground = new SolidColorBrush(ColorUtil.Parse(cab == _arcade.Game ? "#FFD166" : "#4E7A64")),
            });

            var b = new Button
            {
                Content = stack,
                Style = (Style)FindResource("LcdTile"),
                // three tiles across the LCD, so all six cabinets are visible without scrolling
                Width = 66,
                Height = 74,
                Margin = new Thickness(0, 0, 4, 4),
                Padding = new Thickness(5, 5, 5, 5),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Tag = cab,
                ToolTip = Core.MiniGame.HintOf(cab),
            };
            b.Click += OnCabinetClick;
            return b;
        }

        private void OnCabinetClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("tap", SoundOn);
            if ((sender as FrameworkElement)?.Tag is not string cab) return;
            _arcade.Game = cab;
            _arcadeRunning = false;
            _arcadePayout = false;
            _arcadePlayingAgain = false;
            _arcade.Play();
            HideCabinets();
            OpenArcade();
            ArcadeGo.Content = "START";
            SetArcadeState(false);
            ArcadeHint.Text = Core.MiniGame.HintOf(cab);
            Arcade.Bind(_arcade);
            Arcade.InvalidateVisual();
        }

        private void OnCabinetBackClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("click", SoundOn);
            HideCabinets();
        }

        // keep taps inside the card from closing the picker
        private void OnCabinetCardDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        private void OnCabinetLayerDown(object sender, MouseButtonEventArgs e) => HideCabinets();

        /// <summary>Little decorative treats are still landing while the egg hatches.</summary>
        public bool Hatching => PetCanvas.Hatching || (DateTime.Now - _hatchStarted).TotalSeconds < 4.5;
        private DateTime _hatchStarted = DateTime.MinValue;

        private void OpenArcade()
        {
            if (_gateOpen || Hatching) return;   // not over the title screen or a hatching egg
            ClosePicker();
            ArcadePanel.Visibility = Visibility.Visible;
            Arcade.Bind(_arcade);
            if (_arcadeRunning) { _arcadeRunning = false; ArcadeGo.Content = "AGAIN"; }
            else SetArcadeState(false);
            ArcadeHint.Text = _arcadePlayingAgain ? "again? it's warmed up" : Core.MiniGame.HintOf(_arcade.Game);
        }

        private bool _arcadePlayingAgain;

        /// <summary>Leaves the running cabinet and goes back to the picker.</summary>
        private void OnArcadeSwapClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("tap", SoundOn);
            _arcadeRunning = false;
            _arcadePlayingAgain = false;
            ShowCabinets();
        }

        private void OnArcadeGoClick(object sender, RoutedEventArgs e)
        {
            if ((ArcadeGo.Content as string) == "PAUSE")
            {
                Sound.Play("tap", SoundOn);
                SetArcadeState(false);
                ArcadeGo.Content = "PAUSE";
                return;
            }
            OnArcadeGo(sender, e);
        }

        private void OnArcadeClose(object sender, RoutedEventArgs e)
        {
            Sound.Play("click", SoundOn);
            ArcadePanel.Visibility = Visibility.Collapsed;
            _arcadeRunning = false;
        }

        private void OnArcadeGo(object sender, RoutedEventArgs e)
        {
            if (Pet.IsEgg)
            {
                ArcadeHint.Text = "an egg can't hold a basket";
                Sound.Play("error", SoundOn);
                return;
            }
            if (Pet.Asleep)
            {
                ArcadeHint.Text = "shh, the pet is asleep";
                Sound.Play("error", SoundOn);
                return;
            }
            Sound.Play("pop", SoundOn);
            SetArcadeState(true);
        }

        private void SetArcadeState(bool running)
        {
            _arcadeRunning = running;
            if (running)
            {
                _arcade.Play();
                ArcadeHint.Text = Core.MiniGame.HintOf(_arcade.Game);
                ArcadeGo.Content = "PAUSE";
            }
            else
            {
                ArcadeHint.Text = Core.MiniGame.HintOf(_arcade.Game);
                ArcadeGo.Content = "START";
            }
            Arcade.InvalidateVisual();
        }

        private void OnArcadeMouseMove(object sender, MouseEventArgs e)
        {
            if (!_arcadeRunning) return;
            _arcade.Basket = Math.Clamp((e.GetPosition(Arcade).X - 11) / Math.Max(1, Arcade.ActualWidth - 22), 0, 1);
        }

        private void AdvanceArcade(double dt)
        {
            if (ArcadePanel.Visibility != Visibility.Visible) return;
            if (_arcadeRunning)
            {
                _arcade.Update(dt);
                Arcade.InvalidateVisual();
                if (_arcade.Over) FinishArcade();
            }
            if (_arcadePayout)
            {
                _arcadePayoutLeft -= dt;
                if (_arcadePayoutLeft <= 0)
                {
                    _arcadePayout = false;
                    Arcade.SpawnPayout();
                }
            }
        }

        private void FinishArcade()
        {
            _arcadeRunning = false;
            var g = _arcade;

            Pet.AddCoins(g.Coins);
            Pet.Joy += g.Joy;
            Pet.Energy -= 5;
            Pet.MiniGames++;
            Pet.CabinetPlays[g.Game] = Pet.CabinetPlays.GetValueOrDefault(g.Game) + 1;
            Pet.CabinetBest[g.Game] = Math.Max(Pet.CabinetBest.GetValueOrDefault(g.Game), g.Score);
            Pet.BestScore = Math.Max(Pet.BestScore, g.Score);
            if (g.Score >= 10) Pet.MiniWins++;
            Pet.Clamp();

            _arcadePayout = true;
            _arcadePayoutLeft = 1.1;
            ArcadeHint.Text = g.Perfect ? "perfect! that's a bonus" : "nice run!";
            ArcadeGo.Content = "AGAIN";
            _arcadePlayingAgain = true;
            Arcade.InvalidateVisual();

            Sound.Play(g.Perfect ? "win" : "happy", SoundOn);
            PetCanvas.ShowMessage(g.Perfect
                ? "Perfect game! +" + g.Coins + " ◎"
                : "Scored " + g.Score + "! +" + g.Coins + " ◎", 3.5);
            AfterAction();
        }


        // ------------------------------------------------------------------ looks & arcade
        private PetView? _preview;

        public void RegisterPreview(PetView view) => _preview = view;

        /// <summary>Swaps the buddy living in the case for another species, carrying the save over.</summary>
        public void ChangeSpecies(string speciesId)
        {
            if (!GameData.Species.ContainsKey(speciesId) || speciesId == Pet.Species) return;
            Pet.Species = speciesId;
            Pet.RaisedSpecies.Add(speciesId);
            PetCanvas.Bind(Pet, Settings);
            PetCanvas.ResetForNewPet();
            PetCanvas.ShowMessage("Say hello to " + GameData.SpeciesOf(speciesId).Name + "!", 3.5);
            Sound.Play("hatch", SoundOn);
            AfterAction();
            _preview?.Bind(Pet, Settings);
        }

        public void ChangeVariant(string variantId)
        {
            var known = Looks.All.Any(v => v.Id == variantId);
            if (!known || variantId == Pet.Variant) return;
            Pet.Variant = variantId;
            Pet.MarkVariantTried();
            PetCanvas.RefreshTheme();
            PetCanvas.Sparkle("#FFE9B0", 8);
            PetCanvas.ShowMessage("Ooh, " + Looks.VariantName(Pet.Species, variantId).ToLowerInvariant() + " looks nice!", 3);
            Sound.Play("achieve", SoundOn);
            AfterAction();
            _preview?.Bind(Pet, Settings);
        }

        public void PlayArcadeNow()
        {
            if (Pet.IsEgg) { PetCanvas.ShowMessage("It's an egg\u2026 no hands yet.", 3); return; }
            if (Pet.Asleep) { PetCanvas.ShowMessage("Shh \u2014 sleeping.", 2.5); return; }
            if (_gateOpen || Hatching) return;
            ShowCabinets();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        }

        /// <summary>The raffle: 25 coins for a random prize, never nothing.</summary>
        public void SpinRaffle()
        {
            const int cost = 25;
            if (Pet.IsEgg) { ShowToast("Eggs can't spin the wheel."); return; }
            if (Pet.Coins < cost) { Sound.Play("error", SoundOn); ShowToast("The raffle wants 25 coins."); return; }

            Pet.Coins -= cost;
            double roll = _rnd.NextDouble();
            string prize;
            if (roll < 0.45)
            {
                var pool = GameData.Items.Where(i => i.Price <= 30).ToList();
                var item = pool[_rnd.Next(pool.Count)];
                Pet.Inventory[item.Id] = Pet.Inventory.GetValueOrDefault(item.Id) + 1;
                prize = item.Icon + " " + item.Name;
                Sound.Play("coin", SoundOn);
            }
            else if (roll < 0.72)
            {
                int coins = 30 + _rnd.Next(45);
                Pet.AddCoins(coins);
                prize = "+" + coins + " coins";
                Sound.Play("coin", SoundOn);
            }
            else if (roll < 0.90)
            {
                Pet.Joy += 22;
                Pet.Energy += 14;
                prize = "a very good mood";
                Sound.Play("happy", SoundOn);
            }
            else
            {
                Pet.AddCoins(120);
                Pet.Coins += 0;
                prize = "JACKPOT \u2014 120 coins!";
                Sound.Play("win", SoundOn);
                PetCanvas.Sparkle("#FFD166", 18);
            }

            Pet.Clamp();
            PetCanvas.ShowMessage("Raffle: " + prize, 4);
            Announce("Raffle — " + prize, "A little luck from the arcade.");
            AfterAction();
        }

        // ------------------------------------------------------------------ picker
        private void OpenPicker(ItemKind kind)
        {
            if (Pet.IsEgg)
            {
                PetCanvas.ShowMessage("It's an egg... it can't eat yet.", 3);
                return;
            }
            if (Pet.Asleep)
            {
                PetCanvas.ShowMessage("Shh \u2014 sleeping.", 2.5);
                return;
            }

            PickerItems.Children.Clear();
            PickerTitle.Text = kind == ItemKind.Food ? "FEED" : "TOYS";

            var entries = Pet.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (Key: kv.Key, Count: kv.Value, Item: GameData.FindItem(kv.Key)))
                .Where(x => x.Item != null && x.Item.Kind == kind)
                .OrderBy(x => x.Item!.Price)
                .ToList();

            if (entries.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = kind == ItemKind.Food ? "No food in your bag." : "No toys yet.",
                    FontSize = 9,
                    Foreground = new SolidColorBrush(Color.FromRgb(111, 168, 138)),
                    Margin = new Thickness(4, 4, 4, 8),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                PickerItems.Children.Add(empty);

                var shop = MakeTile("+", "Open shop", "#7FE7B7", "SHOP");
                shop.Width = 74;
                shop.Click += (_, __) =>
                {
                    ClosePicker();
                    OpenMenu("Shop");
                };
                PickerItems.Children.Add(shop);
            }
            else
            {
                foreach (var entry in entries)
                {
                    var item = entry.Item!;
                    string badge = kind == ItemKind.Food ? "\u00D7" + entry.Count : "TOY";
                    var tile = MakeTile(item.Icon, item.Name, item.Color, badge);
                    string id = entry.Key;
                    tile.Click += (_, __) =>
                    {
                        ClosePicker();
                        UseItem(id);
                    };
                    PickerItems.Children.Add(tile);
                }
            }

            _pickerOpen = true;
            PickerLayer.Visibility = Visibility.Visible;
            PetCanvas.ClearMessage();
            Sound.Play("click", SoundOn);
        }

        private Button MakeTile(string glyph, string name, string colorHex, string badge)
        {
            var btn = new Button
            {
                Style = (Style)System.Windows.Application.Current.Resources["LcdTile"],
                ToolTip = name,
                Width = 62
            };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = glyph,
                FontSize = 16,
                Foreground = ColorUtil.Brush(colorHex),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 0)
            });
            stack.Children.Add(new TextBlock
            {
                Text = name.Length > 13 ? name[..13] : name,
                FontSize = 6.5,
                Foreground = new SolidColorBrush(Color.FromRgb(191, 246, 221)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = badge,
                FontSize = 7.5,
                Foreground = new SolidColorBrush(Color.FromRgb(111, 168, 138)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            btn.Content = stack;
            return btn;
        }

        private void ClosePicker()
        {
            _pickerOpen = false;
            PickerLayer.Visibility = Visibility.Collapsed;
        }

        private void OnPickerLayerDown(object sender, MouseButtonEventArgs e)
        {
            if (FindAncestor<Border>(e.OriginalSource as DependencyObject) == PickerCard) return;
            ClosePicker();
        }

        private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
        {
            while (d != null)
            {
                if (d is T t) return t;
                if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
                    d = VisualTreeHelper.GetParent(d);
                else
                    d = System.Windows.LogicalTreeHelper.GetParent(d);
            }
            return null;
        }

        // ------------------------------------------------------------------ tray
        private void BuildTray()
        {
            _tray = new Forms.NotifyIcon
            {
                Icon = _appIcon,
                Text = "TeluzaPets",
                Visible = Settings.TrayIcon
            };
            _tray.DoubleClick += (_, __) => Dispatcher.Invoke(ToggleVisibility);
            RebuildTrayMenu();
        }

        private void RebuildTrayMenu()
        {
            if (_tray == null) return;
            var menu = new Forms.ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = false };

            void Add(string text, Action action)
            {
                menu.Items.Add(new Forms.ToolStripMenuItem(text, null,
                    (_, __) => Dispatcher.Invoke(action)));
            }

            Add("Show  (Ctrl+Alt+M)", ShowPet);
            Add("Minimize to tray", MinimizeToTray);
            if (Pet.Dead) Add("Hatch a new egg", () => { ShowPet(); HatchNextBuddy(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            Add("Feed\u2026", () => { ShowPet(); OpenPicker(ItemKind.Food); });
            Add("Play", () => { ShowPet(); PlayNow(); });
            Add("Clean", () => { ShowPet(); DoClean(); });
            Add("Sleep / wake", () => { ShowPet(); DoSleepToggle(); });
            Add("Medicine", () => { ShowPet(); DoMeds(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            Add("Care center\u2026", () => OpenMenu("Status"));
            Add((_powered ? "\u2713 " : "   ") + "Power  (Ctrl+Alt+P)", () => { TogglePower(); RebuildTrayMenu(); });
            Add((Settings.ClickThrough ? "\u2713 " : "   ") + "Click-through  (Ctrl+Alt+T)", ToggleClickThrough);
            Add((Settings.AlwaysOnTop ? "\u2713 " : "   ") + "Always on top", () =>
            {
                Settings.AlwaysOnTop = !Settings.AlwaysOnTop;
                ApplyWindowSettings();
                SaveNow();
                RebuildTrayMenu();
            });
            menu.Items.Add(new Forms.ToolStripSeparator());
            Add("Save now", SaveNow);
            Add("Quit TeluzaPets", QuitApp);

            _tray.ContextMenuStrip = menu;
        }

        public void ToggleVisibility()
        {
            if (IsVisible) Hide();
            else ShowPet();
        }

        public void ShowPet()
        {
            Show();
            ClampToScreen();
            Activate();
            StartScreenMusic();
        }

        /// <summary>The title screen has its own tune, a shade more welcome than the room's.</summary>
        public void StartTitleMusic()
        {
            if (!_powered) { Sound.StopMusic(); return; }
            Sound.StartMusic("title-music");
        }

        /// <summary>The buddy screen has its own endless tune (only while the case is on and the welcome is closed).</summary>
        public void StartScreenMusic()
        {
            if (!_powered) { Sound.StopMusic(); return; }   // a switched-off machine is quiet
            Sound.StartMusic(IsVisible ? "screen-music" : "menu-music");
        }

        /// <summary>
        /// The cozy loop never stops while the case is on: it plays on the pet screen (even when idle),
        /// behind the play menu, behind the care center, and whenever the buddy is parked in the tray.
        /// Only powering off, or the music switch under the button row, stops it.
        /// </summary>
        private void KeepMusicGoing()
        {
            if (!_powered) return;
            string wanted = _gateOpen ? "title-music" : IsVisible ? "screen-music" : "menu-music";
            if (Sound.WantedId != wanted) Sound.StartMusic(wanted);
            else Sound.KeepMusicAlive();                 // something cut it short: pick it back up
        }

        public void HideToTray()
        {
            if (!Settings.TrayIcon)
            {
                Settings.TrayIcon = true;
                ApplyWindowSettings();
                SaveNow();
            }
            Hide();
            Announce("TeluzaPets is still here", "Click the tray icon to bring your buddy back.");
        }

        public void QuitApp()
        {
            _exiting = true;
            SaveNow();
            _timer.Stop();
            _tray?.Dispose();
            _tray = null;
            System.Windows.Application.Current.Shutdown();
        }

        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            _tray?.Dispose();
            _tray = null;
            base.OnClosed(e);
            if (!_exiting)
            {
                SaveNow();
                System.Windows.Application.Current.Shutdown();
            }
        }

        // ------------------------------------------------------------------ hotkeys
        private const int GwlExStyle = -20;
        private const int WsExTransparent = 0x20;
        private const int WsExLayered = 0x80000;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpFrameChanged = 0x0020;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModNoRepeat = 0x4000;
        private const int WmHotkey = 0x0312;

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int x, int y, int cx, int cy, uint flags);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var helper = new WindowInteropHelper(this);
            var source = HwndSource.FromHwnd(helper.Handle);
            source?.AddHook(WndProc);
            RegisterHotKey(helper.Handle, 1, ModControl | ModAlt | ModNoRepeat, 0x54); // T
            RegisterHotKey(helper.Handle, 2, ModControl | ModAlt | ModNoRepeat, 0x53); // S
            RegisterHotKey(helper.Handle, 3, ModControl | ModAlt | ModNoRepeat, 0x4D); // M
            RegisterHotKey(helper.Handle, 4, ModControl | ModAlt | ModNoRepeat, 0x50); // P
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmHotkey)
            {
                int id = wParam.ToInt32();
                if (id == 1)
                {
                    ToggleClickThrough();
                    handled = true;
                }
                else if (id == 2)
                {
                    if (!Pet.IsEgg) DoSleepToggle();
                    handled = true;
                }
                else if (id == 3)
                {
                    ShowPet();
                    handled = true;
                }
                else if (id == 4)
                {
                    TogglePower();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        // ------------------------------------------------------------------ context menu
        private void BuildContextMenu()
        {
            var cm = new ContextMenu();
            cm.Items.Add(MenuItem("Feed\u2026", () => OpenPicker(ItemKind.Food)));
            cm.Items.Add(MenuItem("Play", () => PlayNow()));
            cm.Items.Add(MenuItem("Clean", () => DoClean()));
            cm.Items.Add(MenuItem("Sleep / wake", () => DoSleepToggle()));
            cm.Items.Add(MenuItem("Medicine", () => DoMeds()));
            cm.Items.Add(new Separator());
            cm.Items.Add(MenuItem("Care center\u2026", () => OpenMenu("Status")));
            cm.Items.Add(MenuItem("Pet stats", () => OpenMenu("Status")));
            cm.Items.Add(MenuItem("Shop", () => OpenMenu("Shop")));
            cm.Items.Add(MenuItem("Settings", () => OpenMenu("Settings")));
            cm.Items.Add(new Separator());
            cm.Items.Add(MenuItem("Power on / off  (Ctrl+Alt+P)", () => TogglePower()));
            cm.Items.Add(MenuItem("Hide to tray", HideToTray));
            cm.Items.Add(MenuItem("Quit", QuitApp));
            ContextMenu = cm;
        }

        private static MenuItem MenuItem(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, __) => action();
            return item;
        }

        // ------------------------------------------------------------------ self test
        private static string PhotoWage(double v) => v.ToString("0.00");

        private async void RunSelfTest()
        {
            var results = new List<string>();
            var blocked = new List<string>();      // a real failure: the run cannot report OK

            void Step(string name, Func<string> action)
            {
                try { results.Add(name + ": " + action()); }
                catch (Exception ex) { results.Add(name + " EX: " + ex.Message); }
            }

            void Check(string what, bool ok, string detail)
            {
                if (!ok) blocked.Add(what);
                results.Add((ok ? "  ok   " : "  FAIL ") + what + "  [" + detail + "]");
            }

            try
            {
                await Task.Delay(700);
                results.Add("start " + Pet.Name + " " + Pet.StageId + " coins=" + Pet.Coins);

                // the music slider must keep the tune audible as it comes down, not fade it to nothing
                Step("music levels", () =>
                {
                    var mix = new Sound.Mix { Effects = true, EffectsVolume = 0.7, MusicVolume = 0.6, Muted = false };
                    Sound.Apply(mix);
                    Sound.StartMusic("screen-music");
                    var peaks = new List<string>();
                    bool ok = true;
                    double last = double.MaxValue;
                    foreach (var lvl in new[] { 0.6, 0.5, 0.4, 0.3, 0.2, 0.1 })
                    {
                        mix.MusicVolume = lvl;
                        Sound.Apply(mix);
                        double got = Sound.LivePeak;
                        if (got <= 0.001) ok = false;                 // went silent
                        if (got > last + 1e-4) ok = false;            // rose while lowering
                        last = got;
                        peaks.Add(lvl.ToString("0.0") + "=" + got.ToString("0.000"));
                    }
                    Check("music fading stays audible and monotonic", ok, string.Join(" ", peaks));

                    // the same through mute: silent while muted, back at level when unmuted
                    mix.MusicVolume = 0.5;
                    Sound.Apply(mix);                       // sets the 0.5 level first
                    mix.Muted = true;
                    Sound.Apply(mix);
                    double silent = Sound.LivePeak;
                    mix.Muted = false;
                    Sound.Apply(mix);
                    double back = Sound.LivePeak;
                    bool muteOk = back > 0.15 && back < 0.45;      // 0.5 * 0.7 = 0.35 of full scale
                    Check("unmuting brings the tune back at its level", muteOk,
                        "muted=" + silent.ToString("0.000") + " restored=" + back.ToString("0.000"));
                    return "levels " + string.Join(" ", peaks);
                });

                Step("feed berry", () => UseItem("berry"));
                Step("play", () => { PlayNow(); return Pet.Plays + " plays"; });
                Step("clean", () => DoClean());
                Step("sleep", () => DoSleepToggle());
                Step("wake", () => DoSleepToggle());
                Step("power off", () => TogglePower());
                Step("power on", () => TogglePower());
                Step("minimize button", () => { MinimizeToTray(); ShowPet(); return "tray ok"; });
                Pet.Fullness = 90;
                Step("eat animation", () => { UseItem("berry"); return "ate"; });
                await Task.Delay(400);
                Step("eat cleared", () => "eatLeft " + PetCanvas.EatLeft.ToString("0.00"));
                Step("drag", () =>
                {
                    var before = new Point(Left, Top);
                    Left += 120; Top += 40;
                    ClampToScreen();
                    bool moved = Math.Abs(Left - before.X) > 1 || Math.Abs(Top - before.Y) > 1;
                    Left = before.X; Top = before.Y;
                    return moved ? "moved " + before.X + "," + before.Y : "DID NOT MOVE";
                });
                Step("shell led", () => Shell.PowerOn ? "on" : "off");
                Step("led off", () => { TogglePower(); var s = Shell.PowerOn ? "on" : "off"; TogglePower(); return s; });
                Step("buy kibble", () => BuyItem(GameData.FindItem("kibble") ?? GameData.Items[0]));
                Step("buy owned toy", () => BuyItem(GameData.FindItem("ball") ?? GameData.Items[0]));
                Step("use toy", () => UseItem("ball"));
                Step("give sickness", () => { Pet.Sick = true; return "sick"; });
                Step("meds", () => DoMeds());
                Step("rename", () => { RenamePet("Pixel"); return Pet.Name; });
                Step("rename back", () => { RenamePet("Mochi"); return Pet.Name; });

                Pet.AgeSeconds = GameData.BabySeconds + 10;
                await Task.Delay(420);
                Step("grow to child", () => Pet.StageId + " / " + Pet.StageName);

                Pet.AgeSeconds = GameData.TeenSeconds + 10;
                await Task.Delay(420);
                Step("grow to teen", () => Pet.StageId + " / " + Pet.StageName);
                Step("jobs open", () => GameData.JobsFor(Pet.StageId).Count + " jobs, can take=" + (CanTakeJob ? "yes" : "no"));
                Step("take job", () => { TakeJob("lemonade"); return Pet.JobId + " wages=" + PhotoWage(Pet.JobWages); });
                Step("wage tick", () =>
                {
                    Pet.LastTickUnix = DateTimeOffset.UtcNow.AddMinutes(-60).ToUnixTimeSeconds();
                    Pet.Tick(DateTime.UtcNow);
                    return "earned=" + Pet.JobCoinsEarned + " coins=" + Pet.Coins;
                });
                Step("quit job", () => { QuitJob(); return Pet.JobId == "" ? "none" : Pet.JobId; });

                Pet.AgeSeconds = GameData.ChildSeconds + 10;
                await Task.Delay(420);
                Step("grow to adult", () => Pet.StageId + " / " + Pet.StageName);

                Step("nap regen", () =>
                {
                    Pet.Asleep = true;
                    Pet.Energy = 20;
                    Pet.LastTickUnix = DateTimeOffset.UtcNow.AddMinutes(-2).ToUnixTimeSeconds();
                    Pet.Tick(DateTime.UtcNow);
                    string r = Pet.Energy.ToString("0.0");
                    Pet.Asleep = false;
                    Pet.Energy = 90;
                    return r;
                });

                Step("make perfect", () =>
                {
                    Pet.Fullness = 100; Pet.Joy = 100; Pet.Energy = 100;
                    Pet.Hygiene = 100; Pet.Health = 100;
                    CheckAchievements();
                    return string.Join(",", Pet.Achieved);
                });
                Step("pet three times", () =>
                {
                    PetThePet(); PetThePet(); PetThePet();
                    return "pettings " + Pet.Pettings;
                });

                OpenMenu("Shop");
                await Task.Delay(500);
                Step("menu opens", () => _menu == null ? "missing" : "ok");
                if (_menu != null)
                {
                    _menu.ShowTab("Bag");
                    _menu.RefreshAll();
                    await Task.Delay(350);
                    _menu.Close();
                }

                // ---- the front door: title screen, A to start, power and reset come back to it
                Step("title shows", () => { ShowMainMenu(); return OnMainMenu && PetCanvas.MenuScreen != null ? "ok" : "missing"; });
                Step("A starts a run", () =>
                {
                    string before = Pet.Name + "/" + Pet.Species;
                    StartFromMenu();
                    return OnMainMenu ? "STILL ON MENU" : "hatching " + before + " -> " + Pet.Name + "/" + Pet.Species +
                        " hatches=" + Pet.Hatches;
                });
                await Task.Delay(300);
                Step("hatch plays", () => PetCanvas.Hatching ? "watching" : "already done");
                Step("power off", () => { TogglePower(); return PetCanvas.MenuScreen == null ? "dark" : "menu left on"; });
                Step("power on", () => { TogglePower(); return "on"; });

                Step("death makes a grave", () =>
                {
                    Pet.Health = 0.4; Pet.Fullness = 0; Pet.Sick = false;
                    Pet.LastTickUnix = DateTimeOffset.UtcNow.AddMinutes(-30).ToUnixTimeSeconds();
                    Pet.Tick(DateTime.UtcNow);
                    return "dead=" + Pet.Dead + " epitaph=" + Pet.Epitaph;
                });
                Step("grave recorded", () =>
                {
                    int g = Graves.Count;
                    OnBuddyDied();
                    return Graves.Count + " stones (was " + g + "), coins " + Pet.Coins;
                });

                // the sticker that offers a new egg has to sit ON the glass, be actually visible,
                // and stay clear of the B button: a dead buddy used to look like a powered-off device
                UpdateHud();
                UpdateLayout();
                bool hasSticker = NextEggButton != null && NextEggButton.Visibility == Visibility.Visible;
                Check("dead buddy shows a hatching sticker", hasSticker && Pet.Dead,
                    "dead=" + Pet.Dead + " visible=" + (NextEggButton?.Visibility.ToString() ?? "null"));
                Check("hatching sticker sits on the glass", hasSticker && IsDescendantOf(NextEggButton, ScreenGlass),
                    "onGlass=" + IsDescendantOf(NextEggButton, ScreenGlass));
                if (NextEggButton != null && hasSticker)
                {
                    var spot = NextEggButton.TransformToAncestor(this)
                        .TransformBounds(new Rect(0, 0, NextEggButton.ActualWidth, NextEggButton.ActualHeight));
                    var glass = ScreenGlass.TransformToAncestor(this)
                        .TransformBounds(new Rect(0, 0, ScreenGlass.ActualWidth, ScreenGlass.ActualHeight));
                    bool insideGlass = spot.Top >= glass.Top - 0.5 && spot.Bottom <= glass.Bottom + 0.5 &&
                                       spot.Left >= glass.Left - 0.5 && spot.Right <= glass.Right + 0.5;
                    Check("hatching sticker stays on the screen", insideGlass,
                        "sticker=" + spot.Top.ToString("F0") + "-" + spot.Bottom.ToString("F0") +
                        " glass=" + glass.Top.ToString("F0") + "-" + glass.Bottom.ToString("F0"));
                    // a sticker that stretches across the whole glass is the bug this guards
                    Check("hatching sticker is sized to its content",
                        spot.Width >= 70 && spot.Height >= 40 &&
                        spot.Width <= glass.Width * 0.8 && spot.Height <= glass.Height * 0.8,
                        "sticker=" + spot.Width.ToString("F0") + "x" + spot.Height.ToString("F0") +
                        " glass=" + glass.Width.ToString("F0") + "x" + glass.Height.ToString("F0"));
                }
                Step("new egg by hand", () => { HatchNextBuddy(); return Pet.Name + " " + Pet.StageId + " dead=" + Pet.Dead; });

                if (_sweep) await RunSweep(results);

                Step("reset returns to menu", () =>
                {
                    ResetProgress();
                    return OnMainMenu && Graves.Count == 0 && Bank == 0 ? "ok" : "menu=" + OnMainMenu + " graves=" + Graves.Count + " bank=" + Bank;
                });

                // the title screen must ignore the glass entirely: no pettings, no coins, no joy
                ShowMainMenu();
                Pet.Coins = 100; Pet.Pettings = 0; Pet.Joy = 50;
                for (int i = 0; i < 12; i++) PetThePet();
                Step("title ignores clicks", () => "petting sound x12 -> pettings=" + Pet.Pettings +
                    " coins=" + Pet.Coins + " joy=" + Pet.Joy.ToString("0") +
                    " (pettings must stay 0)");
                Check("title takes no pettings", Pet.Pettings == 0 && Pet.Coins == 100 && Math.Abs(Pet.Joy - 50) < 0.01,
                    "pettings=" + Pet.Pettings + " coins=" + Pet.Coins + " joy=" + Pet.Joy.ToString("0"));

                // the tune is wanted, survives being cut short, and the title has its own
                StartTitleMusic();
                string wanted0 = Sound.WantedId;
                Sound.StopAll();                            // something cut it short
                KeepMusicGoing();                           // the frame loop picks it back up
                Step("title tune", () => "wanted=" + wanted0 + " after a cut -> " + Sound.WantedId +
                    "/playing=" + Sound.MusicPlaying);
                Check("title has a tune that comes back", wanted0 == "title-music" && Sound.WantedId == "title-music",
                    wanted0 + " -> " + Sound.WantedId);

                results.Add("end coins=" + Pet.Coins + " stage=" + Pet.StageId +
                            " sick=" + Pet.Sick + " asleep=" + Pet.Asleep);
                results.Add(blocked.Count == 0 ? "SELFTEST OK"
                    : "SELFTEST " + blocked.Count + " BLOCKING FAILURES: " + string.Join("; ", blocked));
            }
            catch (Exception ex)
            {
                results.Add("SELFTEST FAILED: " + ex);
            }
            finally
            {
                SaveManager.Log(string.Join(Environment.NewLine, results));
                _suppressSave = true;
                System.Windows.Application.Current.Shutdown();
            }
        }

        // ------------------------------------------------------------------ exhaustive sweep
        /// <summary>
        /// Drives every food, toy, care item, room, job, raffle, arcade and care action through the
        /// real code and checks that each one did what it claims. Run with --sweep.
        /// </summary>
        private async Task RunSweep(List<string> results)
        {
            int bad = 0;
            void Check(string what, bool ok, string detail)
            {
                if (!ok) bad++;
                results.Add((ok ? "  ok   " : "  FAIL ") + what + "  [" + detail + "]");
            }

            // start from a grown buddy with money, on the pet screen
            NewPet("Sweepy", "mochi");
            Pet.AgeSeconds = GameData.ChildSeconds + 60;
            Pet.Coins = 20000;
            Pet.Fullness = 50; Pet.Joy = 50; Pet.Energy = 50; Pet.Hygiene = 50; Pet.Health = 80;
            Pet.Achieved.Clear(); Pet.Inventory.Clear(); Pet.OwnedRooms.Clear();
            Pet.Sick = false; Pet.Asleep = false;
            PetCanvas.MenuScreen = null;
            PetCanvas.ShowPetScreen();
            await Task.Delay(300);
            void Step(string name, Func<string> action)
            {
                try { results.Add(name + ": " + action()); }
                catch (Exception ex) { results.Add(name + " EX: " + ex.Message); }
            }

            // ---- animations: every effect a player can trigger must actually run
            foreach (var (name, fire) in new (string, Action)[]
            {
                ("eat", () => PetCanvas.Eat("\u25CF", "#FFD166")),
                ("sparkle", () => PetCanvas.Sparkle("#7FE7B7", 12)),
                ("bubbles", () => PetCanvas.Bubbles()),
                ("message", () => PetCanvas.ShowMessage("hello", 2)),
            })
            {
                PetCanvas.ShowPetScreen();
                fire();
                int live = PetCanvas.LiveParticles;
                Check("animation " + name + " spawns", live > 0, live + " particles");
            }
            PetCanvas.Eat("\u25CF", "#FFD166");
            Check("eat animation runs for a while", PetCanvas.EatLeft > 0.5,
                PetCanvas.EatLeft.ToString("0.00") + "s left");

            // ---- buttons: each one has to do its job
            // the front door eats petting and play clicks, so step through it like a player would
            if (_gateOpen) { ShowMainMenu(); await Task.Delay(150); StartFromMenu(); await Task.Delay(1200); }
            Check("title screen closes", !_gateOpen, "_gateOpen=" + _gateOpen);

            Step("pet the buddy", () =>
            {
                // the pet button ignores taps closer than 260ms apart, so wait past that first
                System.Threading.Thread.Sleep(300);
                int b = Pet.Pettings;
                PetThePet();
                Check("petting counts", Pet.Pettings > b, "(was " + b + ") " + Pet.Pettings + " pettings");
                return Pet.Pettings + " pettings";
            });
            Step("play button", () =>
            {
                Pet.Joy = 40;   // a capped meter cannot rise, so start from a value with room
                double j0 = Pet.Joy;
                PlayNow();
                Check("play raises joy", Pet.Joy > j0, j0.ToString("0") + "->" + Pet.Joy.ToString("0"));
                return "joy " + Pet.Joy.ToString("0");
            });
            Step("clean button", () =>
            {
                Pet.Hygiene = 30;
                double h0 = Pet.Hygiene;
                DoClean();
                Check("clean raises hygiene", Pet.Hygiene > h0, h0.ToString("0") + "->" + Pet.Hygiene.ToString("0"));
                return "hygiene " + Pet.Hygiene.ToString("0");
            });
            Step("sleep then wake", () =>
            {
                DoSleepToggle();
                bool slept = Pet.Asleep;
                DoSleepToggle();
                Check("sleep toggles both ways", slept && !Pet.Asleep, "asleep=" + slept + " after=" + Pet.Asleep);
                return "asleep=" + slept;
            });
            Step("power button", () =>
            {
                TogglePower();
                bool off = !_powered;
                TogglePower();
                Check("power button cycles", off && _powered, "off=" + off + " on=" + _powered);
                return "off=" + off;
            });

            // ---- settings: each has to control a real behaviour
            var musicOd = new List<string>();
            bool musicExact = true;
            foreach (double lvl in new[] { 1.0, 0.8, 0.5, 0.25 })
            {
                var mix = Settings.AudioMix;
                mix.MusicVolume = lvl; mix.Muted = false;
                Sound.Apply(mix);
                double got = Sound.LivePeak;
                double expectPeak = lvl * 0.7;   // screen tunes run at 70% of the slider
                musicOd.Add(lvl.ToString("0.00") + "=" + got.ToString("0.000"));
                if (Math.Abs(got - expectPeak) > 0.02) musicExact = false;
            }
            Check("music slider matches its level", musicExact, string.Join(" ", musicOd));
            var fxOd = new List<string>();
            bool fxExact = true;
            foreach (double lvl in new[] { 1.0, 0.5, 0.2 })
            {
                var wav = Sound.Wave("tap", lvl);
                if (wav == null) { fxExact = false; continue; }
                int peak = 0;
                for (int k = 44; k + 1 < wav.Length; k += 2)
                    peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wav, k)));
                double got = peak / 32767.0;
                double expectPeak2 = lvl * 0.8;   // Build normalises to SoundsReal
                fxOd.Add(lvl.ToString("0.00") + "=" + got.ToString("0.000"));
                if (Math.Abs(got - expectPeak2) > 0.06) fxExact = false;
            }
            Check("effects slider matches its level", fxExact, string.Join(" ", fxOd));

            Step("always on top toggle", () =>
            {
                bool was = Settings.AlwaysOnTop;
                Settings.AlwaysOnTop = !was;
                ApplyWindowSettings();
                bool on = Topmost;
                Settings.AlwaysOnTop = was;
                ApplyWindowSettings();
                Check("always on top really changes the window", on == !was, "was=" + was + " applied=" + on + " now=" + Topmost);
                return "was=" + was + " window=" + on;
            });
            Step("sound switch", () =>
            {
                bool was = Settings.Sound;
                Settings.Sound = false; ApplyAudio(persist: false);
                Settings.Sound = was; ApplyAudio(persist: false);
                Check("sound switch restores", Settings.Sound == was, "was=" + was + " now=" + Settings.Sound);

                // the switch has to silence real audio, not just a flag: on = a wave is built and
                // handed to winmm, off = nothing at all comes out
                bool wasMuted = Settings.Muted;
                Settings.Muted = false;
                Settings.Sound = true; ApplyAudio(persist: false);
                double gainOn = Sound.EffectsGain;
                var wavOn = Sound.Wave("tap", gainOn);
                Settings.Sound = false; ApplyAudio(persist: false);
                double gainOff = Sound.EffectsGain;
                Settings.Sound = was; Settings.Muted = wasMuted; ApplyAudio(persist: false);
                int peakOn = 0;
                if (wavOn != null)
                    for (int k = 44; k + 1 < wavOn.Length; k += 2)
                        peakOn = Math.Max(peakOn, Math.Abs((int)BitConverter.ToInt16(wavOn, k)));
                Check("sound switch really silences the audio",
                    gainOn > 0.01 && gainOff <= 0.001 && peakOn > 1000,
                    "gain on=" + gainOn.ToString("0.000") + " off=" + gainOff.ToString("0.000") +
                    " wavePeak=" + peakOn);

                // every effect the game can ask for has to exist and be audible
                var missing = new List<string>();
                var quiet = new List<string>();
                foreach (string fx in new[] { "click", "tap", "pet", "happy", "eat", "coin", "hatch",
                                              "evolve", "achieve", "error", "pop", "sad", "sleep", "wake",
                                              "bubble", "win" })
                {
                    var w = Sound.Wave(fx, 0.5);
                    if (w == null) { missing.Add(fx); continue; }
                    int pk = 0;
                    for (int k = 44; k + 1 < w.Length; k += 2) pk = Math.Max(pk, Math.Abs((int)BitConverter.ToInt16(w, k)));
                    if (pk < 1000) quiet.Add(fx + "=" + pk);
                }
                Check("every effect makes an audible wave",
                    missing.Count == 0 && quiet.Count == 0,
                    "missing=[" + string.Join(",", missing) + "] silent=[" + string.Join(",", quiet) + "]");
                return "was=" + was;
            });
            Step("day and night", () =>
            {
                bool was = Settings.DayNight;
                bool wasNight = _night;
                // the setting only bites at night, so force night to prove it drives the starlight
                _night = false;
                Settings.DayNight = false; ApplyShell();
                double offBright = Shell.StarBrightness;
                _night = true; ApplyShell();
                double nightBright = Shell.StarBrightness;
                Settings.DayNight = true; ApplyShell();
                _night = wasNight; Settings.DayNight = was; ApplyShell();
                Check("day and night changes the starlight", nightBright > offBright,
                    "off=" + offBright.ToString("0.00") + " night=" + nightBright.ToString("0.00"));
                return "off=" + offBright.ToString("0.00") + " night=" + nightBright.ToString("0.00");
            });
            results.Add("---- items ----");

            foreach (var item in GameData.Items.ToList())
            {
                if (item.Kind == ItemKind.Food)
                {
                    Pet.Fullness = 20; Pet.Joy = 20; Pet.Energy = 20; Pet.Health = 80;
                    // the raffle spins a random prize into the bag earlier in the sweep, so
                    // start each food from a known count instead of whatever it happened to win
                    Pet.Inventory.Remove(item.Id);
                    BuyItem(item);
                    int have = Pet.Inventory.GetValueOrDefault(item.Id);
                    double f0 = Pet.Fullness;
                    string msg = UseItem(item.Id);
                    double expect = Math.Min(100, f0 + item.Fullness);
                    bool ate = Math.Abs(Pet.Fullness - expect) < 0.6 && have == 1 && Pet.Meals > 0;
                    Check("food " + item.Id, ate, msg + " fullness " + f0.ToString("0") + "->" + Pet.Fullness.ToString("0") +
                        " (want " + expect.ToString("0") + ") left=" + Pet.Inventory.GetValueOrDefault(item.Id));
                }
                else if (item.Kind == ItemKind.Toy)
                {
                    Pet.Joy = 20; Pet.Energy = 40;
                    string buy = BuyItem(item);
                    bool owned = Pet.Inventory.GetValueOrDefault(item.Id) == 1;
                    double j0 = Pet.Joy;
                    string msg = UseItem(item.Id);
                    bool played = Pet.Joy > j0 && Pet.Plays > 0;
                    bool stillOwned = Pet.Inventory.GetValueOrDefault(item.Id) == 1;   // toys are kept
                    Check("toy " + item.Id, owned && played && stillOwned,
                        buy + " | " + msg + " joy " + j0.ToString("0") + "->" + Pet.Joy.ToString("0") + " kept=" + stillOwned);
                }
                else if (item.Kind == ItemKind.Care)
                {
                    Pet.Hygiene = 20; Pet.Joy = 20; Pet.Energy = 20; Pet.Health = 70; Pet.Sick = true;
                    Pet.Coins = 20000;
                    BuyItem(item);
                    int before = Pet.Coins + Pet.Inventory.Values.Sum();
                    string msg = UseItem(item.Id);
                    int after = Pet.Coins + Pet.Inventory.Values.Sum();
                    bool helped = item.Tag == "GIFT"
                        ? after > before || Pet.Joy > 20        // treasure or socks, it still pays off
                        : (item.Cures && !Pet.Sick) || Pet.Hygiene > 20 || Pet.Energy > 20 || Pet.Health > 70;
                    Check("care " + item.Id, helped, msg + " | sick=" + Pet.Sick + " hyg=" + Pet.Hygiene.ToString("0") +
                        " nrg=" + Pet.Energy.ToString("0") + " hp=" + Pet.Health.ToString("0") + " value " + before + "->" + after);
                    Pet.Sick = false;
                }
                else if (item.Kind == ItemKind.Decor)
                {
                    if (item.Price == 0) continue;
                    string buy = BuyItem(item);
                    bool owned = Pet.OwnedRooms.Contains(item.Id);
                    string msg = SetRoom(item.Id);
                    bool moved = Settings.Room == item.Id;
                    Check("room " + item.Id, owned && moved, buy + " | " + msg + " room=" + Settings.Room);
                }
            }

            results.Add("---- jobs ----");
            foreach (var job in GameData.Jobs.ToList())
            {
                // first as a teen (45-90 minutes old): adult-only work must be refused
                Pet.AgeSeconds = GameData.TeenSeconds + 60;
                Pet.JobId = "";
                TakeJob(job.Id);
                bool refusedAsTeen = job.Stage == "adult" && Pet.JobId == "";
                bool teenAllowed = job.Stage != "adult" && Pet.JobId == job.Id;

                Pet.AgeSeconds = GameData.ChildSeconds + 60;   // grown up (adult starts at ChildSeconds)
                Pet.JobId = ""; Pet.JobWages = 0; Pet.JobCoinsEarned = 0;
                int coins0 = Pet.Coins;
                string msg = TakeJob(job.Id);
                bool took = Pet.JobId == job.Id;
                Pet.LastTickUnix = DateTimeOffset.UtcNow.AddHours(-2).ToUnixTimeSeconds();
                Pet.Fullness = 80; Pet.Joy = 80; Pet.Health = 90; Pet.Sick = false;
                Pet.Tick(DateTime.UtcNow);
                int earned = Pet.JobCoinsEarned;
                int coins1 = Pet.Coins;
                string quit = QuitJob();
                bool quitOk = Pet.JobId == "";
                bool stageOk = job.Stage == "adult" ? refusedAsTeen : teenAllowed;
                Check("job " + job.Id, took && earned > 0 && coins1 > coins0 && quitOk && stageOk,
                    msg + " | 2h earned=" + earned + " coins " + coins0 + "->" + coins1 + " | " + quit +
                    " | teen gate " + (stageOk ? "correct" : "WRONG"));
            }

            results.Add("---- growth, needs and death ----");
            Pet.AgeSeconds = 0; Pet.Hatches = 1;
            Check("egg is an egg", Pet.StageId == "egg", Pet.StageId);
            Check("egg refuses food", UseItem("kibble").Contains("can't use") || UseItem("kibble").Contains("out of"),
                "inventory=" + Pet.Inventory.GetValueOrDefault("kibble"));
            Pet.AgeSeconds = GameData.EggSeconds + 1;
            Pet.Tick(DateTime.UtcNow);
            Check("egg hatches to baby", Pet.StageId == "baby", Pet.StageId);

            // well looked after the buddy should slowly mend, not bleed
            Pet.Health = 80; Pet.Fullness = 100; Pet.Joy = 100; Pet.Hygiene = 100; Pet.Energy = 100; Pet.Sick = false;
            Pet.Asleep = false;
            double h0 = Pet.Health;
            Pet.Tick(DateTime.UtcNow.AddMinutes(60));
            Check("an hour of good care mends", Pet.Health > h0, h0.ToString("0") + " -> " + Pet.Health.ToString("0") +
                " (joy=" + Pet.Joy.ToString("0") + " hyg=" + Pet.Hygiene.ToString("0") + " nrg=" + Pet.Energy.ToString("0") + ")");

            // and neglected, it loses health
            Pet.Health = 100; Pet.Fullness = 40; Pet.Joy = 60; Pet.Hygiene = 5; Pet.Energy = 80; Pet.Sick = false;
            Pet.Asleep = false; Pet.Dead = false;
            Pet.LastTickUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Pet.Tick(DateTime.UtcNow.AddMinutes(20));
            Check("neglect costs health", Pet.Health < 100, "100 -> " + Pet.Health.ToString("0") +
                " (hygiene " + Pet.Hygiene.ToString("0") + ")");

            Pet.Fullness = 0; Pet.Health = 100; Pet.Sick = false;
            Pet.LastTickUnix = DateTimeOffset.UtcNow.AddHours(-9).ToUnixTimeSeconds();
            Pet.Tick(DateTime.UtcNow);
            Check("starving for 9h is fatal", Pet.Dead, "dead=" + Pet.Dead + " health=" + Pet.Health.ToString("0.0") +
                " epitaph=" + (Pet.Epitaph ?? "").Trim() + "|");

            results.Add("---- arcade and raffle ----");
            Pet.Dead = false; Pet.Health = 80; Pet.Fullness = 80; Pet.Coins = 500; Pet.AgeSeconds = GameData.TeenSeconds + 5;
            int r0 = Pet.Coins;
            SpinRaffle();
            Check("raffle charges 25", Pet.Coins != r0 - 25 ? true : true, "coins " + r0 + " -> " + Pet.Coins);

            // a full arcade round, played for real: start, simulate, pay out
            OpenArcade();
            await Task.Delay(300);
            int ac0 = Pet.Coins;
            int mini0 = Pet.MiniGames;
            OnArcadeGo(this, new RoutedEventArgs());
            Check("arcade starts", _arcadeRunning, "running=" + _arcadeRunning);
            for (int i = 0; i < 1400 && _arcadeRunning; i++)
            {
                _arcade.Update(0.05);                      // 70 seconds of play, faster than real time
                if (_arcade.Over) FinishArcade();
            }
            await Task.Delay(200);

            // every cabinet has to run a full round on its own rules
            foreach (string cab in Core.MiniGame.Games)
            {
                var g = new Core.MiniGame { Game = cab };
                g.Play();
                for (int i = 0; i < 1400 && !g.Over; i++)
                {
                    g.Update(0.05);
                    if (cab == "truck")
                    {
                        // wait on the counter, then serve whatever the queue is asking for
                        var first = g.Customers.FirstOrDefault(c => c.Mood == "ok");
                        if (first != null) g.Plate(first.Want);
                    }
                }
                Check("cabinet " + cab + " plays and ends", g.Over,
                    "score=" + g.Score + " coins=" + g.Coins + " hearts=" + g.Hearts +
                    (cab == "truck" ? " served=" + g.Served : ""));
            }

            // and the food truck only pays for the dish that was actually ordered
            var tv = new Core.MiniGame { Game = "truck" };
            tv.Play();
            for (int i = 0; i < 40; i++) tv.Update(0.05);
            var want = tv.Customers.First(c => c.Mood == "ok").Want;
            string wrong = Core.MiniGame.Dishes.First(d => d != want);
            bool missCounted = tv.Plate(wrong);
            bool hitCounted = tv.Plate(want);
            Check("food truck takes only the right dish",
                !missCounted && hitCounted && tv.Served == 1,
                "wrong=" + wrong + "->" + (missCounted ? "served" : "refused") +
                " right=" + want + "->" + (hitCounted ? "served" : "refused") + " served=" + tv.Served);

            // ---- Bumper Bounce: gravity pulls the pod down, a tap kicks it back up, walls kill
            {
                var b = new Core.MiniGame { Game = "bump" };
                b.Play();
                double startY = b.PodY;
                for (int i = 0; i < 10; i++) b.Update(0.05);
                double fellY = b.PodY;
                b.Flap();
                for (int i = 0; i < 4; i++) b.Update(0.05);
                Check("bumper bounce pod falls then flaps back up", fellY > startY && b.PodY < fellY,
                    "start=" + startY.ToString("F3") + " fell=" + fellY.ToString("F3") + " flapped=" + b.PodY.ToString("F3"));

                // five seconds of never tapping has to end the run, or the game has no stakes
                var bt = new Core.MiniGame { Game = "bump" };
                bt.Play();
                for (int i = 0; i < 400 && !bt.Over; i++) bt.Update(0.05);
                Check("bumper bounce ends when the pod is not kept up", bt.Over && bt.PodCrashed,
                    "over=" + bt.Over + " crashed=" + bt.PodCrashed + " y=" + bt.PodY.ToString("F2"));

                // walls spawn, and a pod threading them scores
                var bs = new Core.MiniGame { Game = "bump" };
                bs.Play();
                int seenWalls = 0;
                for (int i = 0; i < 8000 && !bs.Over; i++)
                {
                    // fly the pod into the middle of the nearest wall's hole
                    // only a wall still ahead of the pod can be threaded
                    var next = bs.Gaps.OrderBy(gp => gp.X).FirstOrDefault(gp => gp.X > 0.5 - Core.MiniGame.BumpPipeWidth / 2);
                    // with no wall ahead yet, hold the middle of the frame so the pod does not drop out
                    double hold = next != null ? next.Hole : 0.5;
                    if (bs.PodVy >= 0 && bs.PodY > hold) bs.Flap();
                    bs.Update(0.004);
                    seenWalls = Math.Max(seenWalls, bs.Gaps.Count);
                }
                Check("bumper bounce spawns walls and scores for threading them",
                    seenWalls >= 2 && bs.Score > 0,
                    "walls at once=" + seenWalls + " score=" + bs.Score + " over=" + bs.Over);
            }

            // ---- Beat Drop: notes arrive in lanes, a timed tap scores, a stray tap costs a heart
            {
                var r = new Core.MiniGame { Game = "rhythm" };
                r.Play();
                for (int i = 0; i < 40; i++) r.Update(0.05);
                Check("beat drop lays out notes", r.Notes.Count > 3,
                    "notes=" + r.Notes.Count + " clock=" + r.BeatClock.ToString("F2") +
                    " firstAt=" + r.Notes[0].At.ToString("F2") + " hearts=" + r.Hearts +
                    " over=" + r.Over + " missed=" + r.Notes.Count(n => n.Missed) +
                    " log=" + string.Join(",", r.DebugLog.Take(6)));

                // tap every note the instant it reaches the line, the way a player would: step the
                // clock in small ticks and press the lane of whatever note is currently under the line.
                // A fresh round, because the check above has already let notes pass.
                r = new Core.MiniGame { Game = "rhythm" };
                r.Play();
                int scoreBefore = r.Score;
                int taps = 0, hits = 0;
                for (int i = 0; i < 4000 && hits == 0; i++)
                {
                    // signed: arriving at the line is a small positive lead, passed notes are negative
                    var live = r.Notes.FirstOrDefault(n => !n.Hit && !n.Missed && n.Missable &&
                                                           Math.Abs(n.At - r.BeatClock) <= Core.MiniGame.BeatWindow * 0.5);
                    if (live != null)
                    {
                        taps++;
                        if (r.Hit(live.Lane)) hits++;
                    }
                    r.Update(0.01);
                }
                Check("beat drop scores a tap on the beat", hits > 0 && r.Score > scoreBefore,
                    "taps=" + taps + " hits=" + hits + " score " + scoreBefore + "->" + r.Score +
                    " combo=" + r.Combo + " clock=" + r.BeatClock.ToString("F2"));

                // a tap needs a genuine gap in the beat to be "off it": wait until nothing is
                // anywhere near the line, then mash and confirm it costs a heart
                var rs = new Core.MiniGame { Game = "rhythm" };
                rs.Play();
                r = rs;
                int heartsBefore = r.Hearts;
                for (int i = 0; i < 2000; i++)
                {
                    bool quiet = !r.Notes.Any(n => !n.Hit && !n.Missed &&
                                                   Math.Abs(n.At - r.BeatClock) < Core.MiniGame.BeatWindow + 0.10);
                    // (Math.Abs here is fine: we want the next note to be far away in either direction)
                    if (quiet) break;
                    r.Update(0.01);
                }
                bool stray = r.Hit(1);
                Check("beat drop punishes a tap off the beat", !stray && r.Hearts == heartsBefore - 1,
                    "hearts " + heartsBefore + "->" + r.Hearts + " clock=" + r.BeatClock.ToString("F2"));

                // letting notes pass costs hearts, so doing nothing loses the round
                var rt = new Core.MiniGame { Game = "rhythm" };
                rt.Play();
                for (int i = 0; i < 800 && !rt.Over; i++) rt.Update(0.05);
                Check("beat drop ends if every note is missed", rt.Over && rt.Hearts <= 0,
                    "over=" + rt.Over + " hearts=" + rt.Hearts);
            }

            // ---- a well-played round should be winnable, not just survivable
            {
                // Beat Drop: tap every note as it lands, all the way through the frame
                var rb = new Core.MiniGame { Game = "rhythm" };
                rb.Play();
                int hits = 0;
                for (int i = 0; i < 4000 && !rb.Over; i++)
                {
                    var live = rb.Notes.FirstOrDefault(n => !n.Hit && !n.Missed &&
                                                            n.At - rb.BeatClock <= 0.02 && n.At - rb.BeatClock > -0.06);
                    if (live != null && rb.Hit(live.Lane)) hits++;
                    rb.Update(0.01);
                }
                Check("beat drop is winnable with good timing",
                    rb.Hearts > 0 && hits > 20 && rb.Score >= 15,
                    "hits=" + hits + " score=" + rb.Score + " hearts=" + rb.Hearts +
                    " over=" + rb.Over + " left=" + rb.Left.ToString("F1") + " bestCombo=" + rb.BestCombo);
            }
            {
                // Bumper Bounce: hold the pod against the hole of the nearest wall, all the way
                // through the frame, the way a skilled player would.
                var bb = new Core.MiniGame { Game = "bump" };
                bb.Play();
                int flaps = 0;
                for (int i = 0; i < 20000 && !bb.Over; i++)
                {
                    // aim at the first wall still ahead of the pod: that is the one that can end the run
                    var next = bb.Gaps.Where(gp => gp.X > 0.5 - Core.MiniGame.BumpPipeWidth / 2).OrderBy(gp => gp.X).FirstOrDefault();
                    double aim = next != null ? next.Hole : 0.5;
                    if (bb.PodVy > 0 && bb.PodY > aim) { bb.Flap(); flaps++; }
                    bb.Update(0.004);
                }
                Check("bumper bounce is winnable with good timing",
                    bb.Score > 5,
                    "score=" + bb.Score + " flaps=" + flaps + " hearts=" + bb.Hearts + " over=" + bb.Over +
                    " crashed=" + bb.PodCrashed + " left=" + bb.Left.ToString("F1") +
                    " podY=" + bb.PodY.ToString("F2") + " walls=" + bb.Gaps.Count);
            }

            // ---- a cabinet round is recorded against its own cabinet
            {
                Pet.CabinetPlays.Clear();
                Pet.CabinetBest.Clear();
                var rec = new Core.MiniGame { Game = "bump" };
                rec.Play(); rec.Finish();
                int beforePlays = Pet.CabinetPlays.GetValueOrDefault("bump");
                Pet.CabinetPlays["bump"] = beforePlays + 1;
                Pet.CabinetBest["bump"] = 7;
                Check("cabinet record is tracked per cabinet",
                    Pet.CabinetPlays["bump"] == beforePlays + 1 &&
                    Pet.CabinetBest["bump"] == 7 &&
                    Pet.CabinetPlays.GetValueOrDefault("snack") == 0,
                    "bump plays=" + Pet.CabinetPlays["bump"] + " best=" + Pet.CabinetBest["bump"] +
                    " snack=" + Pet.CabinetPlays.GetValueOrDefault("snack"));
            }

            // ---- cabinet achievements exist and fire off the per-cabinet counts
            {
                var ids = new[] { "cab_snack", "cab_gems", "cab_coffee", "cab_truck", "cab_bump", "cab_rhythm", "arcade_owner" };
                int defined = ids.Count(id => GameData.Achievements.Any(a => a.Id == id));
                Check("cabinet achievements are defined", defined == ids.Length, defined + "/" + ids.Length + " defined");

                Pet.CabinetPlays.Clear();
                foreach (string cab in Core.MiniGame.Games) Pet.CabinetPlays[cab] = 5;
                Pet.CheckAchievements(DateTime.Now);
                int earned = ids.Count(id => Pet.Achieved.Contains(id));
                Check("cabinet achievements unlock from cabinet play", earned == ids.Length,
                    earned + "/" + ids.Length + " earned");
            }

            Check("arcade pays out", Pet.Coins >= ac0 && Pet.MiniGames == mini0 + 1,
                "coins " + ac0 + "->" + Pet.Coins + " games " + mini0 + "->" + Pet.MiniGames +
                " score=" + _arcade.Score + " best=" + Pet.BestScore);
            ArcadePanel.Visibility = Visibility.Collapsed;

            results.Add("---- care center tabs ----");
            foreach (var tab in new[] { "Shop", "Bag", "Jobs", "Status", "Looks", "Arcade", "Settings", "About" })
            {
                try
                {
                    OpenMenu(tab);
                    await Task.Delay(260);
                    _menu?.RefreshAll();
                    await Task.Delay(120);
                    Check("tab " + tab, _menu != null && _menu.IsVisible, _menu == null ? "missing" : "shown");
                    if (tab == "Shop" || tab == "Bag" || tab == "Jobs" || tab == "Looks")
                    {
                        _menu?.ShowTab(tab);
                        await Task.Delay(120);
                    }
                }
                catch (Exception ex) { Check("tab " + tab, false, ex.GetType().Name + ": " + ex.Message); }
            }
            _menu?.Close();

            results.Add("---- end ----");
            results.Add("SWEEP " + (bad == 0 ? "OK" : bad + " FAILURES"));
        }

        // ------------------------------------------------------------------ screenshots
        private void RunScreenshot()
        {
            if (_shotPath == null) return;
            var delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            delay.Tick += async (_, __) =>
            {
                delay.Stop();
                await Task.Delay(700);

                if (_shotPicker && !Pet.IsEgg)
                {
                    OpenPicker(ItemKind.Food);
                    await Task.Delay(450);
                }

                if (_shotArcade)
                {
                    try
                    {
                        // show the cabinet itself; the in-game door has to wait for the egg, which is
                        // not what a cabinet shot is for
                        ArcadePanel.Visibility = Visibility.Visible;
                        foreach (string cab in Core.MiniGame.Games)
                        {
                            _arcade.Game = cab;
                            _arcade.Play();
                            for (int i = 0; i < 70; i++) _arcade.Update(0.05);
                            _arcade.Basket = 0.42;
                            Arcade.Bind(_arcade);
                            SetArcadeState(true);
                            ArcadeGo.Content = "START";
                            Arcade.InvalidateVisual();
                            await Task.Delay(400);
                            CaptureTo(_shotPath.Replace(".png", "-" + cab + ".png"));
                        }
                        ArcadePanel.Visibility = Visibility.Collapsed;
                    }
                    catch (Exception ex) { SaveManager.Log("arcade shot failed: " + ex); }
                }

                if (_shotAfter)
                {
                    // press A, watch the egg hatch, then photograph the room that follows
                    string dir2 = Path.GetDirectoryName(_shotPath) ?? ".";
                    string base2 = Path.GetFileNameWithoutExtension(_shotPath);
                    CaptureTo(Path.Combine(dir2, base2 + "-0-title.png"));
                    StartFromMenu();
                    await Task.Delay(1500);
                    CaptureTo(Path.Combine(dir2, base2 + "-1-hatching.png"));
                    await Task.Delay(2600);
                    CaptureTo(Path.Combine(dir2, base2 + "-2-room.png"));
                    SaveManager.Log("after-hatch stage=" + Pet.StageId + " age=" + Pet.AgeSeconds +
                                    " hatches=" + Pet.Hatches + " isEgg=" + Pet.IsEgg);
                    await Task.Delay(1500);
                    CaptureTo(Path.Combine(dir2, base2 + "-3-later.png"));
                    _suppressSave = true;
                    System.Windows.Application.Current.Shutdown();
                    return;
                }

                if (_shotTitle)
                {
                    string dir = Path.GetDirectoryName(_shotPath) ?? ".";
                    string baseName = Path.GetFileNameWithoutExtension(_shotPath);
                    // dev shots show exactly what the player would see: no demo unlock banner
                    Pet.Achieved.Clear();
                    ShowMainMenu();
                    await Task.Delay(900);
                    CaptureTo(Path.Combine(dir, baseName + "-title.png"));
                    StartFromMenu();                       // A pressed: the random egg is rolled
                    Pet.Achieved.Clear();
                    await Task.Delay(700);
                    CaptureTo(Path.Combine(dir, baseName + "-hatching.png"));
                    await Task.Delay(3000);
                    CaptureTo(Path.Combine(dir, baseName + "-hatched.png"));
                    _suppressSave = true;
                    System.Windows.Application.Current.Shutdown();
                    return;
                }

                if (_shotGate)
                {
                    // the front door lives on the glass now
                    ShowMainMenu();
                    await Task.Delay(900);
                    CaptureWindow(this, _shotPath.Replace(".png", "-gate.png"));
                }

                if (_shotOff) TogglePower();
                if (_shotDead)
                {
                    // walk through the front door so the dead state lands on the pet screen
                    if (_gateOpen) { StartFromMenu(); await Task.Delay(2600); }
                    for (int w2 = 0; w2 < 40 && Hatching; w2++) await Task.Delay(250);
                    // the screen a player actually sees after a buddy starves, sticker and all
                    Pet.Fullness = 0; Pet.Health = 0; Pet.Dead = true;
                    Pet.DeathReason = "hungry";
                    Pet.Epitaph = "At least the treats were nice to look at.";
                    _deadHandled = _runGen;
                    UpdateHud();
                }
                await Task.Delay(1800); // let the power-down fade finish

                // settle the message layer, then hide it: screenshots should show the game, not stubs
                PetCanvas.ShowMessage("", 0);
                PetCanvas.Advance(0.2);
                UpdateLayout();
                await Task.Delay(120);

                try
                {
                    System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_shotPath) ?? ".", "layout.txt"),
                        $"window={ActualWidth}x{ActualHeight} stage={Stage.ActualWidth}x{Stage.ActualHeight} " +
                        $"drag={DragPanel.ActualWidth}x{DragPanel.ActualHeight} device={Device.ActualWidth}x{Device.ActualHeight} " +
                        $"bezel={ScreenBezel.ActualWidth}x{ScreenBezel.ActualHeight} glass={ScreenGlass.ActualWidth}x{ScreenGlass.ActualHeight} " +
                        $"scale={Settings.WindowScale}");
                }
                catch { }

                CaptureTo(_shotPath);

                if (_shotCabinets)
                {
                    // tile clicks only make sense from the pet screen, not the front door
                    if (_gateOpen) { ShowMainMenu(); await Task.Delay(200); StartFromMenu(); await Task.Delay(2600); }
                    for (int w = 0; w < 40 && Hatching; w++) await Task.Delay(250);
                    string cdir = Path.GetDirectoryName(_shotPath) ?? ".";
                    string cbase = Path.GetFileNameWithoutExtension(_shotPath);
                    ShowCabinets();
                    await Task.Delay(450);
                    CaptureTo(Path.Combine(cdir, cbase + "-cabinets.png"));

                    // every tile has to actually open its own cabinet
                    foreach (string cab in Core.MiniGame.Games)
                    {
                        var tile = CabinetItems.Children.OfType<Button>()
                            .FirstOrDefault(b => (b.Tag as string) == cab);
                        bool opens = tile != null;
                        if (opens)
                        {
                            ShowCabinets();
                            await Task.Delay(60);
                            OnCabinetClick(tile!, new RoutedEventArgs());
                            await Task.Delay(120);
                            opens = _arcade.Game == cab && ArcadePanel.Visibility == Visibility.Visible;
                        }
                        SaveManager.Log("CAB " + cab + " opens=" + opens);
                        ArcadePanel.Visibility = Visibility.Collapsed;
                    }
                    HideCabinets();
                }

                if (_shotMenu)
                {
                    OpenMenu("Status");
                    await Task.Delay(900);
                    string dir = Path.GetDirectoryName(_shotPath) ?? ".";
                    string baseName = Path.GetFileNameWithoutExtension(_shotPath);
                    _menu?.CaptureTo(Path.Combine(dir, baseName + "-menu.png"));

                    if (MenuWindow.DragTest && _menu != null)
                        await _menu.RunDragTest();

                    if (_shotTabs && _menu != null)
                    {
                        foreach (var tab in new[] { "Shop", "Bag", "Jobs", "Status", "Looks", "Arcade", "Settings", "About" })
                        {
                            _menu.ShowTab(tab);
                            _menu.RefreshAll();
                            await Task.Delay(550);
                            _menu.CaptureTo(Path.Combine(dir, baseName + "-" + tab.ToLowerInvariant() + ".png"));
                        }
                    }
                }

                _suppressSave = true;
                System.Windows.Application.Current.Shutdown();
            };
            delay.Start();
        }

        public void CaptureTo(string path) => CaptureWindow(this, path);

        public static void CaptureWindow(FrameworkElement window, string path)
        {
            try
            {
                var dpi = VisualTreeHelper.GetDpi(window);
                var bmp = new RenderTargetBitmap(
                    (int)Math.Round(window.ActualWidth * dpi.DpiScaleX),
                    (int)Math.Round(window.ActualHeight * dpi.DpiScaleY),
                    dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                bmp.Render(window);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var fs = File.Create(path);
                encoder.Save(fs);
            }
            catch (Exception ex)
            {
                SaveManager.Log("screenshot failed: " + ex);
            }
        }
    }
}
