using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TeluzaPets.Core;
using TeluzaPets.UI;

namespace TeluzaPets
{
    /// <summary>
    /// The welcome screen. It greets you, plays the little lullaby, and asks for a name before
    /// cracking open a random egg. The egg is a surprise: the buddy inside is one of the specials
    /// or a brand-new colour nobody has seen yet.
    /// </summary>
    public partial class StartWindow : Window
    {
        private readonly MainWindow _owner;
        private int _roll;
        private bool _music;
        private bool _loaded;

        /// <summary>Ninja mode: build and paint the screen without making a sound (screenshots, tests).</summary>
        public bool Silent { get; set; }



        public bool Started { get; private set; }

        public StartWindow(MainWindow owner)
        {
            InitializeComponent();
            _owner = owner;
            Owner = owner;

            var mark = AppIcon.ToImageSource(AppIcon.Create());
            BrandMark.Source = mark;
            BigEgg.Child = new PetView();

            Loaded += (_, __) => OnFirstShow();
        }

        public PetView EggView => (PetView)BigEgg.Child;

        private void OnFirstShow()
        {
            if (_loaded) return;
            _loaded = true;
            Build();
            if (Silent)
            {
                NameBox.Text = "Friend";
                RollEgg();
                CenterOnOwner();
            }
        }

        private void Build()
        {
            var settings = _owner.Settings;
            _owner.ApplyAudio();          // the welcome screen honours the saved levels
            Sound.StartMusic();
            _music = Sound.MusicPlaying;
            MusicToggle.Content = _music ? "music: on" : "music: off";
            NameBox.Text = string.IsNullOrWhiteSpace(settings.PlayerName) ? "Friend" : settings.PlayerName;
            RollEgg();
            CenterOnOwner();
        }

        /// <summary>Picks the buddy hiding inside the egg and shows its shell.</summary>
        public (string Species, string Variant) RollEgg()
        {
            var (species, variant) = _owner.RollStartingBuddy();
            var pet = new PetState { Species = species, Variant = variant, AgeSeconds = 0 };
            EggView.Bind(pet, _owner.Settings);
            _shown = (species, variant);   // the egg on screen is the one that hatches
            _roll++;
            HintText.Text = _roll == 52 ? "the egg is humming to itself..." : "the egg is warm, and something inside is awake";
            return (species, variant);
        }

        /// <summary>The buddy waiting in the egg on screen.</summary>
        private (string Species, string Variant)? _shown;

        private void CenterOnOwner()
        {
            var dpi = VisualTreeHelper.GetDpi(_owner);
            var center = _owner.PointToScreen(new Point(_owner.ActualWidth / 2, _owner.ActualHeight / 2));
            double cx = center.X / dpi.DpiScaleX;
            double cy = center.Y / dpi.DpiScaleY;
            double w = SystemParameters.WorkArea.Width;
            double h = SystemParameters.WorkArea.Height;
            Left = Math.Clamp(cx - Width / 2, 14, Math.Max(14, w - Width - 14));
            Top = Math.Clamp(cy - Height / 2, 14, Math.Max(14, h - Height - 14));
        }

        private void OnStartClick(object sender, RoutedEventArgs e) => StartGame();

        public void StartGame()
        {
            if (Started) return;
            Started = true;
            string name = (NameBox.Text ?? "").Trim();
            _owner.Settings.PlayerName = name.Length > 14 ? name[..14] : name;
            _owner.Settings.Started = true;

            var (species, variant) = _shown ?? _owner.RollStartingBuddy();
            string petName = _owner.SuggestName(species);
            StopMusic();

            _owner.NewPet(petName, species);
            _owner.Pet.Variant = variant;
            _owner.Pet.MarkVariantTried();
            _owner.PetCanvas.RefreshTheme();
            _owner.PetCanvas.ShowMessage("Your egg... whatever is inside it is happy to meet you!", 6);
            _owner.ApplyAudio();
            Sound.Play("hatch", true);
            _owner.SaveNow();
            _owner.RefreshEverything();
            Close();
        }

        /// <summary>Closed without starting: the buddy you already have stays exactly as it was.</summary>
        public void KeepCurrentPet()
        {
            _owner.Settings.Started = true;
            _owner.Settings.PlayerName = string.IsNullOrWhiteSpace(_owner.Settings.PlayerName)
                ? (NameBox.Text ?? "").Trim() : _owner.Settings.PlayerName;
            StopMusic();
            _owner.ApplyAudio();
        }

        private void OnRerollClick(object sender, RoutedEventArgs e)
        {
            Sound.Play("flip", true);
            EggView.Sparkle("#FFD166", 10);
            RollEgg();
        }

        private void OnMusicClick(object sender, RoutedEventArgs e)
        {
            if (_music)
            {
                Sound.StopMusic();
                _music = false;
                MusicToggle.Content = "music: off";
            }
            else
            {
                Sound.StartMusic(true);
                _music = true;
                MusicToggle.Content = "music: on";
            }
        }

        private void OnHeaderDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            try { DragMove(); } catch (InvalidOperationException) { }
        }

        private void OnNameEnter(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) StartGame();
        }

        /// <summary>The buddy hiding in the egg, without starting anything (tests and screenshots).</summary>
        public (string Species, string Variant) Peek() => _owner.RollStartingBuddy();

        private void StopMusic()
        {
            if (!_music) return;
            Sound.StopMusic();
            _music = false;
        }

        protected override void OnClosed(EventArgs e)
        {
            StopMusic();
            base.OnClosed(e);
        }
    }
}
