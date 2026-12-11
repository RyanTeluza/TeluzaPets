using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TeluzaPets.Core;
using TeluzaPets.UI;

namespace TeluzaPets
{
    /// <summary>
    /// The front door of the little machine: a quiet menu with one big PLAY button.
    /// Pressing it rolls the egg for a buddy who has not been started yet, then the
    /// pet screen takes over. Powering on with no buddy in progress lands here too.
    /// </summary>
    public partial class PlayWindow : Window
    {
        private readonly MainWindow _owner;
        private bool _hidden;

        /// <summary>The menu currently on screen, if any.</summary>
        public static PlayWindow? Current { get; set; }

        /// <summary>True once play has been pressed.</summary>
        public bool Playing { get; private set; }

        public PlayWindow(MainWindow owner)
        {
            InitializeComponent();
            _owner = owner;
            Owner = owner;
            BrandMark.Source = AppIcon.ToImageSource(AppIcon.Create());
            UpdateMusicLabel();
            Loaded += (_, __) => CenterOnOwner();
        }

        /// <summary>Something changed under us (power off, reset): get out of the way.</summary>
        public void QuietClose()
        {
            if (_hidden) return;
            _hidden = true;
            Close();
        }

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

        private void OnDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            try { DragMove(); } catch (InvalidOperationException) { }
        }

        private void UpdateMusicLabel()
        {
            var s = _owner.Settings;
            MuteToggle.Content = (s.Sound && !s.Muted && s.MusicVolume > 0.001) ? "music: on" : "music: off";
        }

        private void OnMuteClick(object sender, RoutedEventArgs e)
        {
            var s = _owner.Settings;
            bool on = s.Sound && !s.Muted && s.MusicVolume > 0.001;
            if (on)
            {
                s.Muted = true;
            }
            else
            {
                s.Muted = false;
                s.Sound = true;
                if (s.MusicVolume < 0.05) s.MusicVolume = 0.5;
            }
            _owner.ApplyAudio(persist: true);
            Sound.Play("click", !s.Muted);
            UpdateMusicLabel();
            _owner.RefreshTray();
        }

        private void OnPlayClick(object sender, RoutedEventArgs e) => Play();

        public void Play()
        {
            if (Playing) return;
            Playing = true;
            Sound.Play("hatch", _owner.Settings.Sound && !_owner.Settings.Muted);
            _owner.Settings.Started = true;
            _owner.RollEggAtGate();
            _owner.PetCanvas.ShowMessage("A new egg! Tap it to say hi.", 6);
            _owner.SaveNow();          // the save belongs to the rolled egg from the start
            Close();
        }
    }
}