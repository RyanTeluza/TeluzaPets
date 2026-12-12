using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TeluzaPets.Core;
using TeluzaPets.UI;
using Forms = System.Windows.Forms;
using Draw = System.Drawing;

namespace TeluzaPets
{
    public partial class MenuWindow : Window
    {
        private readonly MainWindow _owner;
        private readonly DispatcherTimer _timer;
        private readonly Random _rnd = new();

        /// <summary>True while the settings are being rewritten from the save, not by the player.</summary>
        private int _refreshDepth;
        private bool _built;

        /// <summary>--drag-test: plays a real mouse drag on every slider and reports what moved.</summary>
        internal static bool DragTest;
        private bool _ready;

        private TextBox? _nameBox;
        private readonly List<(CheckBox Box, Func<bool> Get)> _toggles = new();
        private readonly List<(Slider Slider, TextBlock Label, Func<double, string> Fmt, Func<double> Get)> _sliders = new();

        public MenuWindow(MainWindow owner)
        {
            InitializeComponent();
            _owner = owner;

            // the app mark, straight from the icon renderer so header, taskbar and About always match
            var mark = TeluzaPets.UI.AppIcon.ToImageSource(TeluzaPets.UI.AppIcon.Create());
            BrandMark.Source = mark;
            AboutMark.Source = mark;

            BuildSettings();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _timer.Tick += (_, __) =>
            {
                if (!IsVisible) return;
                UpdateHeader();
                if (Tabs.SelectedIndex == 1) BuildJobs();
                if (Tabs.SelectedIndex == 3) BuildStatus();
                if (Tabs.SelectedIndex == 4) BuildLooks();
            };

            Loaded += (_, __) =>
            {
                _ready = true;
                _timer.Start();
                RefreshAll();
            };
            Closed += (_, __) => _timer.Stop();
        }

        private PetState Pet => _owner.Pet;
        private AppSettings Settings => _owner.Settings;

        private static Brush B(string key) => (Brush)System.Windows.Application.Current.Resources[key];
        private static Style S(string key) => (Style)System.Windows.Application.Current.Resources[key];

        public void ShowTab(string tab)
        {
            foreach (var item in Tabs.Items)
            {
                if (item is TabItem ti && string.Equals(ti.Header as string, tab, StringComparison.OrdinalIgnoreCase))
                {
                    Tabs.SelectedItem = ti;
                    break;
                }
            }
        }

        public void RefreshAll()
        {
            if (!_built) return;
            UpdateHeader();
            BuildShop();
            BuildBag();
            BuildJobs();
            BuildStatus();
            BuildLooks();
            BuildArcade();
            RefreshSettingsValues();

            var summary = string.Join(Environment.NewLine, ModLoader.Summary.Take(6));
            ModsText.Text = "loaded " + ModLoader.LoadedFiles + " file(s), +" + ModLoader.AddedItems +
                            " items, +" + ModLoader.AddedSpecies + " species" + Environment.NewLine + summary;
            AboutVersionText.Text = AboutVersion;
        }

        private void UpdateHeader()
        {
            CoinsText.Text = "\u25CE " + (_owner.Bank + Pet.Coins);
            SubtitleText.Text = Pet.Dead
                ? "care center \u00B7 " + Pet.Name + " rests in the garden \u00B7 " + _owner.Graves.Count + " grave" + (_owner.Graves.Count == 1 ? "" : "s")
                : "care center \u00B7 " + Pet.Name + " the " + Pet.StageName.ToLowerInvariant();
        }

        public void PlaceNear(MainWindow owner)
        {
            var dpi = VisualTreeHelper.GetDpi(owner);
            var center = owner.PointToScreen(new Point(owner.Width / 2, owner.Height / 2));
            var screen = Forms.Screen.FromPoint(new Draw.Point((int)center.X, (int)center.Y));
            var area = screen.WorkingArea;

            double waLeft = area.Left / dpi.DpiScaleX;
            double waTop = area.Top / dpi.DpiScaleY;
            double waRight = area.Right / dpi.DpiScaleX;
            double waBottom = area.Bottom / dpi.DpiScaleY;

            double left = owner.Left - Width - 10;
            if (left < waLeft + 8) left = owner.Left + owner.Width + 10;
            if (left + Width > waRight - 8) left = waRight - Width - 8;
            if (left < waLeft + 8) left = waLeft + 8;

            Left = left;
            Top = Math.Clamp(owner.Top - 40, waTop + 8, Math.Max(waTop + 8, waBottom - Height - 8));
        }

        public void CaptureTo(string path)
        {
            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                var bmp = new RenderTargetBitmap(
                    (int)(ActualWidth * dpi.DpiScaleX),
                    (int)(ActualHeight * dpi.DpiScaleY),
                    dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                bmp.Render(this);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var fs = File.Create(path);
                encoder.Save(fs);
            }
            catch (Exception ex)
            {
                SaveManager.Log("menu screenshot failed: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------ chrome
        private void OnHeaderDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            try { DragMove(); } catch (InvalidOperationException) { }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }

        private void OnOpenDataClick(object sender, RoutedEventArgs e) => _owner.OpenSaveFolder();

        private void OnOpenModsClick(object sender, RoutedEventArgs e) => _owner.OpenModsFolder();

        // ------------------------------------------------------------------ updates
        private Core.ReleaseInfo? _pendingUpdate;
        private bool _busy;

        internal string AboutVersion => "Teluza Pets " + Core.Updater.CurrentText;

        private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            _busy = true;
            CheckUpdatesButton.IsEnabled = false;
            InstallUpdateButton.Visibility = Visibility.Collapsed;
            UpdateStatusText.Text = "Checking the release…";
            try
            {
                var (available, message) = await _owner.CheckForUpdatesAsync();
                UpdateStatusText.Text = message;
                if (available)
                {
                    _pendingUpdate = await Core.Updater.FetchLatestAsync();
                    InstallUpdateButton.Content = "Update to " + (_pendingUpdate?.Version ?? "the newest build");
                    InstallUpdateButton.Visibility = Visibility.Visible;
                    // say it before the download, not after their antivirus already spoke
                    UpdateStatusText.Text = message + "\n\nIf your antivirus warns while this downloads, it is a false positive: " +
                        "it judges the new file, which no scanner has seen before, not what actually changed. " +
                        "See the note below for how to let it through.";
                }
            }
            catch (Exception ex)
            {
                UpdateStatusText.Text = "Update check failed: " + ex.Message;
            }
            finally
            {
                _busy = false;
                CheckUpdatesButton.IsEnabled = true;
            }
        }

        private async void OnInstallUpdateClick(object sender, RoutedEventArgs e)
        {
            if (_busy || _pendingUpdate == null) return;
            _busy = true;
            InstallUpdateButton.IsEnabled = false;
            CheckUpdatesButton.IsEnabled = false;
            UpdateStatusText.Text = "Downloading " + _pendingUpdate.Version + "… this can take a moment.";

            var (ok, message) = await _owner.InstallUpdateAsync(_pendingUpdate);
            UpdateStatusText.Text = message;

            if (ok)
            {
                await System.Threading.Tasks.Task.Delay(1200);
                _owner.QuitApp();
                return;
            }

            _busy = false;
            InstallUpdateButton.IsEnabled = true;
            CheckUpdatesButton.IsEnabled = true;
        }

        private void OnTabChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            RefreshAll();
        }

        // ------------------------------------------------------------------ shop
        private void BuildShop()
        {
            ShopPanel.Children.Clear();
            AddSection(ShopPanel, "FOOD", "Fill the tummy. Treats are joy in snack form.");

            foreach (var item in GameData.Items.Where(i => i.Kind == ItemKind.Food))
                ShopPanel.Children.Add(ShopCard(item));

            AddSection(ShopPanel, "TOYS", "Buy once, play forever. Better toys mean better playtime.");
            foreach (var item in GameData.Items.Where(i => i.Kind == ItemKind.Toy))
                ShopPanel.Children.Add(ShopCard(item));

            AddSection(ShopPanel, "CARE", "Bubbles, pick-me-ups and medicine.");
            foreach (var item in GameData.Items.Where(i => i.Kind == ItemKind.Care))
                ShopPanel.Children.Add(ShopCard(item));

            AddSection(ShopPanel, "ROOMS", "Change the little screen behind your buddy. Bought rooms are yours forever.");
            foreach (var item in GameData.DecorItems())
                ShopPanel.Children.Add(ShopCard(item));
        }

        private Border ShopCard(ItemDef item)
        {
            bool owned = (item.Kind == ItemKind.Toy && Pet.Inventory.ContainsKey(item.Id)) ||
                         (item.Kind == ItemKind.Decor && Pet.OwnedRooms.Contains(item.Id));
            bool affordable = Pet.Coins >= item.Price;
            bool inUse = item.Kind == ItemKind.Decor && Settings.Room == item.Id;
            string button = inUse ? "IN USE" : owned ? (item.Kind == ItemKind.Decor ? "USE" : "OWNED") : item.Price == 0 ? "FREE" : "BUY";

            return ItemCard(item,
                item.Price == 0 ? "free" : "\u25CE " + item.Price,
                owned ? (item.Kind == ItemKind.Decor ? "your room" : "in your bag") : null,
                button,
                !inUse && (owned || (affordable && item.Price > 0)),
                affordable ? B("WarnBrush") : B("BadBrush"),
                () =>
                {
                    string msg = item.Kind == ItemKind.Decor && owned
                        ? _owner.SetRoom(item.Id)
                        : _owner.BuyItem(item);
                    _owner.ShowToast(msg);
                    RefreshAll();
                });
        }


        // ------------------------------------------------------------------ jobs
        private void BuildJobs()
        {
            JobsPanel.Children.Clear();
            var pet = _owner.Pet;
            var current = _owner.CurrentJob;

            // the current shift, or what is missing before one can start
            var card = new Border
            {
                Background = B("PanelBrush"),
                BorderBrush = current != null ? ColorUtil.WithAlpha(ColorUtil.Parse(current.Color), 90) : B("StrokeBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = current != null ? current.Icon + "  " + current.Name : "\u2691  NOT WORKING",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = current != null ? new SolidColorBrush(ColorUtil.Parse(current.Color)) : B("MutedBrush")
            });

            string line;
            if (current != null)
            {
                line = current.PayPerHour + " \u25CE an hour \u00B7 earned " + pet.JobCoinsEarned + " \u25CE so far";
                double hours = Math.Max(0, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - pet.JobStartedUnix) / 3600.0);
                line += " \u00B7 " + GameData.FormatAge(hours * 3600) + " on shift";
            }
            else if (!_owner.CanTakeJob)
            {
                line = pet.IsEgg
                    ? "The egg cannot work. Hatch first!"
                    : "Little buddies do not work. Jobs open up once they are a teen (45 min old) or an adult.";
            }
            else
            {
                line = "Pick a job below. Every hour of work pays out even while you are away.";
            }

            stack.Children.Add(new TextBlock
            {
                Text = line,
                FontSize = 10.5,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            });

            if (current != null)
            {
                var quit = MakeButton("Quit job", () =>
                {
                    _owner.ShowToast(_owner.QuitJob());
                    RefreshAll();
                }, danger: true);
                quit.Margin = new Thickness(0, 9, 0, 0);
                stack.Children.Add(quit);
            }

            card.Child = stack;
            JobsPanel.Children.Add(card);

            string stage = pet.StageId;
            string stageNote = (stage == "adult" || stage == "teen") ? "" : "Jobs unlock at the teen stage, 45 minutes old.";

            AddSection(JobsPanel, _owner.CanTakeJob ? "AVAILABLE JOBS" : "JOBS (LOCKED)",
                stageNote.Length > 0 ? stageNote : "Each shift pays while it runs, up to 8 hours. Growing up unlocks more.");

            foreach (var job in GameData.Jobs)
            {
                bool allowed = GameData.CanWork(stage) && (job.Stage != "adult" || stage == "adult");
                bool isCurrent = current != null && current.Id == job.Id;
                JobsPanel.Children.Add(JobCard(job, allowed, isCurrent));
            }

            AddSection(JobsPanel, "HOW IT WORKS",
                "Wages trickle in while a job is held, even while the app is closed. A happy, well-fed buddy earns the full rate; a grumpy or sick one earns a bit less.");
        }

        private Border JobCard(JobDef job, bool allowed, bool isCurrent)
        {
            var color = ColorUtil.Parse(job.Color);
            var card = new Border
            {
                Background = B("PanelBrush"),
                BorderBrush = isCurrent ? ColorUtil.WithAlpha(color, 110) : B("StrokeBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8),
                Opacity = allowed ? 1 : 0.55
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBorder = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(11),
                Background = ColorUtil.WithAlpha(color, 34),
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBorder.Child = new TextBlock
            {
                Text = job.Icon,
                FontSize = 18,
                Foreground = new SolidColorBrush(color),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconBorder, 0);
            grid.Children.Add(iconBorder);

            var texts = new StackPanel
            {
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            texts.Children.Add(new TextBlock
            {
                Text = job.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = B("TextBrush")
            });
            texts.Children.Add(new TextBlock
            {
                Text = job.Desc,
                FontSize = 10,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 1, 0, 0)
            });
            texts.Children.Add(new TextBlock
            {
                Text = (job.Stage == "adult" ? "ADULTS" : "TEENS+") + " \u00B7 " + job.PayPerHour + " \u25CE/h" +
                       (job.ShiftBonus > 0 ? " \u00B7 +" + job.ShiftBonus + " first hour" : ""),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 8.5,
                Foreground = allowed ? new SolidColorBrush(color) : B("MutedBrush"),
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            var take = MakeButton(isCurrent ? "WORKING" : "TAKE JOB", () =>
            {
                if (!allowed || isCurrent) return;
                _owner.ShowToast(_owner.TakeJob(job.Id));
                RefreshAll();
            }, accent: allowed && !isCurrent);
            take.IsEnabled = allowed && !isCurrent;
            take.VerticalAlignment = VerticalAlignment.Center;
            take.Margin = new Thickness(0);
            Grid.SetColumn(take, 2);
            grid.Children.Add(take);

            card.Child = grid;
            return card;
        }

        // ------------------------------------------------------------------ bag
        private void BuildBag()
        {
            BagPanel.Children.Clear();
            AddSection(BagPanel, "YOUR BAG", "Everything you are carrying right now.");

            var entries = Pet.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (Item: GameData.FindItem(kv.Key), Count: kv.Value))
                .Where(x => x.Item != null)
                .OrderBy(x => x.Item!.Kind)
                .ThenBy(x => x.Item!.Price)
                .ToList();

            if (entries.Count == 0)
            {
                BagPanel.Children.Add(new TextBlock
                {
                    Text = "The bag is empty. Visit the shop for snacks, toys and soap.",
                    FontSize = 11.5,
                    Foreground = B("MutedBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(2, 0, 0, 10)
                });
                var shopButton = MakeButton("Open shop", () => ShowTab("Shop"), accent: true);
                shopButton.HorizontalAlignment = HorizontalAlignment.Left;
                BagPanel.Children.Add(shopButton);
                return;
            }

            foreach (var (item, count) in entries)
            {
                var def = item!;
                BagPanel.Children.Add(ItemCard(def,
                    "\u00D7" + count,
                    def.Kind == ItemKind.Toy ? "reusable" : null,
                    def.Kind == ItemKind.Toy ? "PLAY" : "USE",
                    true,
                    B("MutedBrush"),
                    () =>
                    {
                        string msg = _owner.UseItem(def.Id);
                        _owner.ShowToast(msg);
                        RefreshAll();
                    }));
            }
        }

        // ------------------------------------------------------------------ status
        private void BuildStatus()
        {
            StatusPanel.Children.Clear();
            var pet = _owner.Pet;
            var species = GameData.SpeciesOf(pet.Species);

            var overview = new Border
            {
                Background = B("PanelBrush"),
                BorderBrush = B("StrokeBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel();
            left.Children.Add(new TextBlock
            {
                Text = pet.Name,
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                Foreground = B("TextBrush")
            });
            left.Children.Add(new TextBlock
            {
                Text = species.Name + " \u00B7 " + species.Desc,
                FontSize = 10.5,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 10, 0)
            });
            var chips = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            chips.Children.Add(Chip(pet.StageName, ColorUtil.Parse("#7FE7B7")));
            chips.Children.Add(Chip(GameData.FormatAge(pet.AgeSeconds), ColorUtil.Parse("#7FD7FF")));
            chips.Children.Add(Chip(pet.MoodLabel, ColorUtil.Parse(pet.Sick ? "#FF8A8A" : "#FFAFC6")));
            left.Children.Add(chips);
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            right.Children.Add(new TextBlock
            {
                Text = ((int)pet.CareScore).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                Foreground = B("AccentBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            right.Children.Add(new TextBlock
            {
                Text = "CARE",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 8.5,
                Foreground = B("MutedBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            overview.Child = grid;
            StatusPanel.Children.Add(overview);

            AddSection(StatusPanel, "VITALS", "Keep every bar out of the red.");
            AddStatRow("FULLNESS", pet.Fullness, "#FFB86B");
            AddStatRow("JOY", pet.Joy, "#FF8FB1");
            AddStatRow("ENERGY", pet.Energy, "#7FD7FF");
            AddStatRow("HYGIENE", pet.Hygiene, "#B3A6FF");
            AddStatRow("HEALTH", pet.Health, "#7FE7B7");

            AddSection(StatusPanel, "LIFETIME", "A little record of your time together.");
            var counters = new WrapPanel();
            counters.Children.Add(Chip("Meals " + pet.Meals, ColorUtil.Parse("#FFB86B")));
            counters.Children.Add(Chip("Plays " + pet.Plays, ColorUtil.Parse("#7FD7FF")));
            counters.Children.Add(Chip("Baths " + pet.Cleans, ColorUtil.Parse("#B3A6FF")));
            counters.Children.Add(Chip("Pets " + pet.Pettings, ColorUtil.Parse("#FFAFC6")));
            counters.Children.Add(Chip("Mistakes " + pet.CareMistakes, ColorUtil.Parse("#FF8A8A")));
            StatusPanel.Children.Add(counters);

            int unlocked = pet.Achieved.Count;
            AddSection(StatusPanel, "ACHIEVEMENTS " + unlocked + "/" + GameData.Achievements.Count,
                "Little milestones along the way.");

            foreach (var achievement in GameData.Achievements)
            {
                bool got = pet.Achieved.Contains(achievement.Id);
                var row = new Border
                {
                    Background = got ? ColorUtil.WithAlpha(ColorUtil.Parse("#7FE7B7"), 20) : B("PanelBrush"),
                    BorderBrush = got ? ColorUtil.WithAlpha(ColorUtil.Parse("#7FE7B7"), 70) : B("StrokeBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var icon = new TextBlock
                {
                    Text = got ? "\u2713" : achievement.Icon,
                    FontSize = 13,
                    Width = 22,
                    Foreground = got ? B("AccentBrush") : B("MutedBrush"),
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 1, 0, 0)
                };
                Grid.SetColumn(icon, 0);
                g.Children.Add(icon);

                var text = new StackPanel();
                text.Children.Add(new TextBlock
                {
                    Text = achievement.Name,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = got ? B("TextBrush") : B("MutedBrush")
                });
                text.Children.Add(new TextBlock
                {
                    Text = achievement.Desc,
                    FontSize = 10,
                    Foreground = B("MutedBrush"),
                    TextWrapping = TextWrapping.Wrap
                });
                Grid.SetColumn(text, 1);
                g.Children.Add(text);

                row.Child = g;
                StatusPanel.Children.Add(row);
            }
        }

        private void AddStatRow(string label, double value, string colorHex)
        {
            var color = ColorUtil.Parse(colorHex);
            if (value < 20) color = ColorUtil.Parse("#FF6B6B");
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });

            var name = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 9,
                Foreground = B("MutedBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(name, 0);
            grid.Children.Add(name);

            var bar = StatBar(value, color);
            bar.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(bar, 1);
            grid.Children.Add(bar);

            var val = new TextBlock
            {
                Text = ((int)value).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(color),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(val, 2);
            grid.Children.Add(val);

            StatusPanel.Children.Add(grid);
        }

        private static FrameworkElement StatBar(double value, Color color)
        {
            value = Math.Clamp(value, 0, 100);
            var grid = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Center };
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(Math.Max(0.0001, value), GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(Math.Max(0.0001, 100 - value), GridUnitType.Star)
            });

            var track = new Border
            {
                Background = B("Panel2Brush"),
                CornerRadius = new CornerRadius(4)
            };
            Grid.SetColumnSpan(track, 2);
            grid.Children.Add(track);

            var fill = new Border
            {
                Background = new SolidColorBrush(color),
                CornerRadius = new CornerRadius(4)
            };
            Grid.SetColumn(fill, 0);
            grid.Children.Add(fill);
            return grid;
        }

        private static Border Chip(string text, Color color)
        {
            return new Border
            {
                Background = ColorUtil.WithAlpha(color, 28),
                BorderBrush = ColorUtil.WithAlpha(color, 80),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 6, 6),
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 10,
                    Foreground = new SolidColorBrush(color)
                }
            };
        }

        // ------------------------------------------------------------------ settings
        private void BuildSettings()
        {
            _toggles.Clear();
            _sliders.Clear();
            SettingsPanel.Children.Clear();

            AddSection(SettingsPanel, "IDENTITY", "Give your buddy a name.");

            _nameBox = new TextBox
            {
                Text = Pet.Name,
                MaxLength = 14,
                Margin = new Thickness(0, 0, 0, 8)
            };
            SettingsPanel.Children.Add(_nameBox);

            var rename = MakeButton("Rename", () => _owner.RenamePet(_nameBox.Text), accent: true);
            rename.HorizontalAlignment = HorizontalAlignment.Left;
            SettingsPanel.Children.Add(rename);

            SettingsPanel.Children.Add(new TextBlock
            {
                Text = "Your buddy comes from a random egg at the start of a run. Raise it to adulthood and a new egg can hatch beside it.",
                FontSize = 10,
                TextWrapping = TextWrapping.Wrap,
                Foreground = B("MutedBrush"),
                Margin = new Thickness(2, 10, 0, 2)
            });

            AddSection(SettingsPanel, "CASE", "Pick the finish of the little machine itself.");

            AddShellPicker();

            AddCaseColor();

            AddSection(SettingsPanel, "WINDOW", "How the device sits on your desktop.");

            AddToggle("Always on top", "Keep the pet above other windows.",
                () => Settings.AlwaysOnTop,
                v => { Settings.AlwaysOnTop = v; _owner.ApplyWindowSettings(); _owner.RefreshTray(); _owner.SaveNow(); });

            AddToggle("Click-through", "Let clicks pass through the pet. Ctrl+Alt+T to undo.",
                () => Settings.ClickThrough,
                v => _owner.SetClickThrough(v));

            AddToggle("Tray icon", "Keep a shortcut in the system tray.",
                () => Settings.TrayIcon,
                v => { Settings.TrayIcon = v; _owner.ApplyWindowSettings(); _owner.RefreshTray(); _owner.SaveNow(); });

            AddSlider("Opacity", 0.55, 1.0, () => Settings.Opacity, v => $"{(int)(v * 100)}%",
                v => { Settings.Opacity = v; _owner.ApplyWindowSettings(); _owner.SaveNow(); });

            AddSlider("Pet size", 0.7, 1.3, () => Settings.PetScale, v => $"{(int)(v * 100)}%",
                v => { Settings.PetScale = v; _owner.ApplyWindowSettings(); _owner.SaveNow(); });

            AddSlider("Device size", AppSettings.MinScale, AppSettings.MaxScale,
                () => Settings.WindowScale, v => $"{(int)Math.Round(v * 100)}%",
                v => { _owner.SetWindowScale(Math.Round(v * 20) / 20); });

            var windowButtons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            windowButtons.Children.Add(MakeButton("Reset position", () => _owner.ResetPosition()));
            windowButtons.Children.Add(MakeButton("Hide to tray", () => { _owner.HideToTray(); Close(); }));
            SettingsPanel.Children.Add(windowButtons);

            AddSection(SettingsPanel, "SOUND", "Everything is synthesized on the fly, so every level is instant.");

            AddToggle("Sound effects", "Taps, chirps, coins and the little hatch jingle.",
                () => Settings.Sound,
                v => { Settings.Sound = v; _owner.ApplyAudio(); _owner.SaveNow(); });

            // the level takes effect on the loop that is already playing, so dragging stays instant
            // and only the end of the drag is written down
            AddSlider("Effects", 0.0, 1.0, () => Settings.EffectsVolume, v => $"{(int)Math.Round(v * 100)}%",
                v => { Settings.EffectsVolume = v; _owner.ApplyAudioLive(); },
                () => _owner.SaveNow());

            AddSlider("Music", 0.0, 1.0, () => Settings.MusicVolume, v => $"{(int)Math.Round(v * 100)}%",
                v => { Settings.MusicVolume = v; _owner.ApplyAudioLive(); },
                () => _owner.SaveNow());

            var audioButtons = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            audioButtons.Children.Add(MakeButton("Preview effects", () => _owner.AuditionEffects()));
            audioButtons.Children.Add(MakeButton("Preview music", () => _owner.AuditionMusic()));
            audioButtons.Children.Add(MakeButton("Mute everything", () =>
            {
                Settings.Muted = !Settings.Muted;
                _owner.ApplyAudio();
                _owner.SaveNow();
            }));
            audioButtons.Children.Add(MakeButton("Reset audio", () =>
            {
                Settings.Sound = true;
                Settings.EffectsVolume = 0.75;
                Settings.MusicVolume = 0.5;
                Settings.Muted = false;
                _owner.ApplyAudio();
                _owner.SaveNow();
                RefreshSettingsValues();
            }));
            SettingsPanel.Children.Add(audioButtons);

            AddSection(SettingsPanel, "LIFE", "Tune the little details.");

            AddToggle("Notifications", "Balloon tips when something needs attention.",
                () => Settings.Notifications,
                v => { Settings.Notifications = v; _owner.SaveNow(); });

            AddToggle("Day / night cycle", "The screen dims and shows stars at night.",
                () => Settings.DayNight,
                v => { Settings.DayNight = v; _owner.ApplyWindowSettings(); _owner.SaveNow(); });

            AddToggle("Sparkles and hearts", "Little particles when your buddy is happy.",
                () => Settings.Particles,
                v => { Settings.Particles = v; _owner.ApplyWindowSettings(); _owner.SaveNow(); });

            AddToggle("Show stat bars", "The five mini bars along the top of the screen.",
                () => Settings.ShowBars,
                v => { Settings.ShowBars = v; _owner.ApplyWindowSettings(); _owner.SaveNow(); });
            AddSection(SettingsPanel, "SYSTEM", "Starts, saves and the nuclear option.");


            AddToggle("Check for updates", "Look for a newer version when the game starts.",
                () => Settings.CheckUpdates,
                v => { Settings.CheckUpdates = v; _owner.SaveNow(); });

            AddToggle("Start with Windows", "Launch Teluza Pets when you sign in.",
                () => Settings.AutoStart,
                v =>
                {
                    Settings.AutoStart = v;
                    try { SetAutoStart(v); }
                    catch (Exception ex) { SaveManager.Log("autostart failed: " + ex.Message); }
                    _owner.SaveNow();
                });

            var systemButtons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            systemButtons.Children.Add(MakeButton("Save now", () => _owner.SaveNow()));
            systemButtons.Children.Add(MakeButton("Open data folder", () => _owner.OpenSaveFolder()));
            SettingsPanel.Children.Add(systemButtons);

            var reset = MakeButton("Reset everything", () =>
            {
                var answer = MessageBox.Show(this,
                    "Start completely over?\n\n" +
                    _owner.Pet.Name + ", all coins, items, rooms, jobs, achievements, the graveyard and streaks will be erased, " +
                    "and the little machine goes back to its title screen to hand you a brand new egg.\n\nThis cannot be undone.",
                    "Reset progress", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No);
                if (answer == MessageBoxResult.Yes)
                {
                    Close();               // the play menu opens over the machine, not behind this window
                    _owner.ResetProgress();
                }
            }, danger: true);
            reset.Margin = new Thickness(0, 8, 0, 0);
            SettingsPanel.Children.Add(reset);

            _built = true;
        }

        /// <summary>
        /// The case picker: each finish shown as a tiny picture of the device it turns into, so the
        /// choice is something you look at rather than a word in a dropdown.
        /// </summary>
        private void AddShellPicker()
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 14)
            };

            var tiles = new List<(Border Tile, string Id)>();
            foreach (string id in AppSettings.Shells)
            {
                var tile = new Border
                {
                    Width = 116,
                    Height = 132,
                    Margin = new Thickness(0, 0, 10, 0),
                    CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1.6),
                    Background = B("Panel2Brush"),
                    Child = new UI.ShellSwatch { Skin = id, IsHitTestVisible = false },
                    Tag = id,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                ToolTipService.SetToolTip(tile, id == "starlight"
                    ? "Starlight: the lit headliner finish"
                    : "Clear: the see-through plastic case");
                tile.MouseLeftButtonUp += (_, __) =>
                {
                    Settings.Shell = id;
                    _owner.ApplyWindowSettings();
                    _owner.SaveNow();
                    Core.Sound.Play("tap", Settings.Sound);
                    PaintShellTiles(tiles);
                    if (_caseColorHost != null)
                    {
                        _caseColorHost.Visibility = id == "clear" ? Visibility.Visible : Visibility.Collapsed;
                    }
                };
                tiles.Add((tile, id));
                row.Children.Add(tile);
            }

            SettingsPanel.Children.Add(row);
            SettingsPanel.Children.Add(new TextBlock
            {
                Text = "Clear is the see-through plastic. Starlight is a lit fibre-optic roof, like the inside of a car at night.",
                FontSize = 10.5,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            AddCaseColor();

            PaintShellTiles(tiles);
            _shellTiles = tiles;
        }

        /// <summary>
        /// The dye for the clear case: pick any colour, then slide how solid it is. At zero it stays
        /// see-through, at full the case becomes a solid colour.
        /// </summary>
        private void AddCaseColor()
        {
            var host = new StackPanel { Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
            _caseColorHost = host;
            if (Settings.Shell == "clear") host.Visibility = Visibility.Visible;

            var head = new TextBlock
            {
                Text = "CASE COLOUR",
                FontFamily = new FontFamily("Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Foreground = B("TextBrush"),
                Margin = new Thickness(0, 0, 0, 6)
            };
            host.Children.Add(head);

            string[] palette =
            {
                "#FFFFFF", "#C9D6E4", "#F2C6D2", "#F6D08A", "#CDE8A8", "#A8DCE0",
                "#9CB8FF", "#C3A6F2", "#8A8F98", "#3A3F47", "#1A1C21", "#E8B66B"
            };

            var swatches = new List<(Border Tile, string Hex)>();
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 9) };
            foreach (string hex in palette)
            {
                var dot = new Border
                {
                    Width = 34,
                    Height = 34,
                    Margin = new Thickness(0, 0, 8, 8),
                    CornerRadius = new CornerRadius(17),
                    BorderThickness = new Thickness(2),
                    Background = new SolidColorBrush(ColorUtil.Parse(hex, Colors.White)),
                    Tag = hex,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                ToolTipService.SetToolTip(dot, hex == "#FFFFFF" ? "No dye: leave the case as it is" : hex);
                dot.MouseLeftButtonUp += (_, __) =>
                {
                    Settings.CaseColor = hex;
                    if (Settings.CaseSolid < 0.05) Settings.CaseSolid = 0.55;
                    _owner.ApplyWindowSettings();
                    _owner.SaveNow();
                    Core.Sound.Play("tap", Settings.Sound);
                    PaintCaseSwatches(swatches);
                    SyncCaseSolid();
                };
                swatches.Add((dot, hex));
                row.Children.Add(dot);
            }
            host.Children.Add(row);

            // any colour at all, not just the ones above
            var custom = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 168) };
            custom.Children.Add(new TextBlock
            {
                Text = "Any colour",
                FontSize = 11,
                Foreground = B("MutedBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            var hexBox = new TextBox
            {
                Text = Settings.CaseColor,
                Width = 92,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                Background = B("Panel2Brush"),
                Foreground = B("TextBrush"),
                BorderBrush = B("StrokeBrush"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 3, 6, 3)
            };
            hexBox.TextChanged += (_, __) =>
            {
                string hex = hexBox.Text.Trim();
                if (!hex.StartsWith("#")) hex = "#" + hex;
                if (!AppSettings.IsHexColor(hex)) return;
                Settings.CaseColor = hex.ToUpperInvariant();
                if (Settings.CaseSolid < 0.05) Settings.CaseSolid = 0.55;
                _owner.ApplyWindowSettings();
                PaintCaseSwatches(swatches);
                SyncCaseSolid();
            };
            hexBox.LostKeyboardFocus += (_, __) => _owner.SaveNow();
            custom.Children.Add(hexBox);
            host.Children.Add(custom);

            // how solid: 0 keeps the plastic see-through, 1 makes it a painted finish
            var solid = new Slider
            {
                Minimum = 0,
                Maximum = 1,
                Value = Settings.CaseSolid,
                Width = 300,
                Margin = new Thickness(0, 0, 0, 4)
            };
            solid.ValueChanged += (_, e) =>
            {
                Settings.CaseSolid = e.NewValue;
                _owner.ApplyWindowSettings();
                _owner.SaveNow();
            };
            _caseSolid = solid;
            host.Children.Add(new TextBlock
            {
                Text = "Solidity",
                FontSize = 11,
                Foreground = B("MutedBrush"),
                Margin = new Thickness(0, 0, 0, 2)
            });
            host.Children.Add(solid);

            SettingsPanel.Children.Add(host);
        }

        private StackPanel? _caseColorHost;
        private Slider? _caseSolid;

        private void SyncCaseSolid()
        {
            if (_caseSolid == null) return;
            if (Math.Abs(_caseSolid.Value - Settings.CaseSolid) > 0.001) _caseSolid.Value = Settings.CaseSolid;
        }

        private void PaintCaseSwatches(List<(Border Tile, string Hex)> swatches)
        {
            foreach (var (dot, hex) in swatches)
            {
                bool on = string.Equals(Settings.CaseColor, hex, StringComparison.OrdinalIgnoreCase);
                dot.BorderBrush = on ? B("AccentBrush") : B("StrokeBrush");
                dot.Opacity = on ? 1.0 : 0.85;
            }
        }

        private List<(Border Tile, string Id)> _shellTiles = new();

        private void PaintShellTiles(List<(Border Tile, string Id)> tiles)
        {
            var accent = B("AccentBrush");
            foreach (var (tile, id) in tiles)
            {
                bool on = Settings.Shell == id;
                tile.BorderBrush = on ? accent : B("StrokeBrush");
                tile.Opacity = on ? 1.0 : 0.72;
            }
        }

        private void AddToggle(string label, string desc, Func<bool> get, Action<bool> onChange)
        {
            var box = new CheckBox
            {
                Margin = new Thickness(0, 0, 0, 10),
                IsChecked = get(),
                Content = LabelStack(label, desc)
            };
            box.Checked += (_, __) => { if (_refreshDepth == 0) onChange(true); };
            box.Unchecked += (_, __) => { if (_refreshDepth == 0) onChange(false); };
            _toggles.Add((box, get));
            SettingsPanel.Children.Add(box);
        }

        /// <summary>
        /// Drags one slider's thumb the way a hand would: mouse down on it, moves across the track,
        /// mouse up. Returns the change the drag actually produced.
        /// </summary>
        private double DragSlider(Slider s)
        {
            s.ApplyTemplate();
            double before = s.Value;
            var track = s.Template.FindName("PART_Track", s) as System.Windows.Controls.Primitives.Track;
            var thumb = track?.Thumb;

            // a hand grabs the thumb and drags it along the track: the grab captures the mouse, so
            // every move arrives as a mouse event, the way a real pointer drives it
            if (thumb != null) thumb.CaptureMouse();
            thumb?.RaiseEvent(new System.Windows.Controls.Primitives.DragStartedEventArgs(0, 0)
            { RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragStartedEvent, Source = thumb });
            if (thumb != null)
                for (int i = 0; i < 6; i++)
                    thumb.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
                    { RoutedEvent = System.Windows.UIElement.MouseMoveEvent, Source = thumb });
            if (thumb != null)
            {
                thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragCompletedEventArgs(0, 0, false)
                { RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragCompletedEvent, Source = thumb });
                thumb.ReleaseMouseCapture();
            }
            return s.Value - before;
        }

        private void AddSlider(string label, double min, double max, Func<double> get,
            Func<double, string> fmt, Action<double> onChange, Action? onSettle = null)
        {
            var header = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            header.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = B("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center
            });

            var valueText = new TextBlock
            {
                Text = fmt(get()),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                Foreground = B("AccentBrush"),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetColumn(valueText, 1);
            header.Children.Add(valueText);
            SettingsPanel.Children.Add(header);

            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Clamp(get(), min, max),
                Margin = new Thickness(0, 0, 0, 12)
            };
            slider.ValueChanged += (_, e) =>
            {
                // while the settings are being rewritten from the save, a value change is not the
                // player's: running onChange then undoes whatever was just loaded
                if (_refreshDepth > 0) { valueText.Text = fmt(e.NewValue); return; }
                if (_refreshDepth > 0) { valueText.Text = fmt(e.NewValue); return; }
                valueText.Text = fmt(e.NewValue);
                onChange(e.NewValue);
            };
            if (onSettle != null)
                slider.PreviewMouseLeftButtonUp += (_, __) => { if (_refreshDepth == 0) onSettle(); };

            _sliders.Add((slider, valueText, fmt, get));
            SettingsPanel.Children.Add(slider);
        }

        /// <summary>
        /// --drag-test: a real drag on every slider, so "they barely move" can be measured.
        /// A drag is delivered as the thumb's own routed events, the same ones a mouse produces.
        /// </summary>
        internal async System.Threading.Tasks.Task RunDragTest()
        {
            ShowTab("Settings");
            await System.Threading.Tasks.Task.Delay(800);
            foreach (var (slider, label, _, _) in _sliders.ToList())
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                double moved = DragSlider(slider);
                Core.SaveManager.Log("drag " + label.Text.PadRight(11) + " moved=" + moved.ToString("0.###").PadLeft(5) +
                                      " value=" + slider.Value.ToString("0.000") +
                                      " frozen=" + clock.Elapsed.TotalMilliseconds.ToString("0") + "ms");
            }

            // the sound switch: click it like a hand would and prove it takes effect and sticks
            var soundToggle = _toggles.FirstOrDefault(t => t.Get() == Settings.Sound).Box;
            foreach (var (box, get) in _toggles)
            {
                bool before = get();
                box.IsChecked = !before;
                await System.Threading.Tasks.Task.Delay(120);
                bool after = get();
                Core.SaveManager.Log("toggle " + (box.Content as StackPanel)?.Children.OfType<TextBlock>().FirstOrDefault()?.Text +
                                      " " + before + "->" + after);
                box.IsChecked = before;
                await System.Threading.Tasks.Task.Delay(80);
            }

            // and the audio engine has to agree: on = audible, off = silent
            Settings.Sound = true; _owner.ApplyAudio();
            double onGain = Core.Sound.EffectsGain;
            Settings.Sound = false; _owner.ApplyAudio();
            double offGain = Core.Sound.EffectsGain;
            Settings.Sound = true; _owner.ApplyAudio();
            Core.SaveManager.Log("audio gain on=" + onGain.ToString("0.000") + " off=" + offGain.ToString("0.000"));
            await System.Threading.Tasks.Task.Delay(500);
            Core.SaveManager.Log("final window = " + _owner.Width.ToString("0") + "x" + _owner.Height.ToString("0") +
                                  " scale=" + _owner.Settings.WindowScale.ToString("0.00"));
        }

        private void RefreshSettingsValues()
        {
            ++_refreshDepth;
            if (_nameBox != null && !_nameBox.IsKeyboardFocusWithin) _nameBox.Text = Pet.Name;
            foreach (var (box, get) in _toggles) box.IsChecked = get();
            foreach (var (slider, label, fmt, get) in _sliders)
            {
                slider.Value = Math.Clamp(get(), slider.Minimum, slider.Maximum);
                label.Text = fmt(slider.Value);
            }
            --_refreshDepth;
        }

        private static StackPanel LabelStack(string label, string desc)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = B("TextBrush")
            });
            stack.Children.Add(new TextBlock
            {
                Text = desc,
                FontSize = 10,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 1, 0, 0)
            });
            return stack;
        }

        private Button MakeButton(string text, Action onClick, bool accent = false, bool danger = false)
        {
            var button = new Button
            {
                Style = S(accent ? "MenuButton" : danger ? "DangerButton" : "GhostButton"),
                Content = text,
                Margin = new Thickness(0, 0, 8, 8)
            };
            button.Click += (_, __) => onClick();
            return button;
        }

        private static void SetAutoStart(bool on)
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;
            if (on)
            {
                key.SetValue("TeluzaPets", "\"" + Environment.ProcessPath + "\"");
            }
            else
            {
                key.DeleteValue("TeluzaPets", false);
            }
        }


        // ------------------------------------------------------------------ looks
        private PetView? _preview;

        private void BuildLooks()
        {
            LooksPanel.Children.Clear();
            var pet = _owner.Pet;

            var only = Looks.VariantsFor(pet.Species);
            AddSection(LooksPanel, "COLOURWAYS",
                only.Count == 1
                    ? "Every " + GameData.SpeciesOf(pet.Species).Name + " comes out in one colourway, and that is the one you have. No choosing here."
                    : "Peck the egg and a " + GameData.SpeciesOf(pet.Species).Name + " can come out in any of these. Change the look any time you like \u2014 it never costs a coin.");

            var ids = GameData.Species.Keys.OrderBy(k => k).ToList();
            var choices = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            int index = 0;
            foreach (var id in ids)
            {
                var sp = GameData.SpeciesOf(id);
                var button = new Button
                {
                    Style = S("GhostButton"),
                    Content = sp.Name,
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(0, 0, 6, 6),
                    Opacity = id == pet.Species ? 1 : 0.65
                };
                button.Cursor = Cursors.Arrow;
                button.Click += (_, __) => _owner.ShowToast("The species comes from the egg. You can't swap it.");
                choices.Children.Add(button);
                index++;
            }
            AddSection(LooksPanel, "SPECIES",
                "The egg decides who lives in the case. No swapping: it can only hatch as one of these.");
            LooksPanel.Children.Add(choices);

            AddSection(LooksPanel, "THIS BUDDY", "Tried so far: " + pet.TriedVariants.Count + " of " + Looks.All.Length + ".");
            var grid = new WrapPanel();
            foreach (var variant in Looks.VariantsFor(pet.Species))
            {
                bool current = variant.Id == pet.Variant;
                bool tried = pet.TriedVariants.Contains(variant.Id);
                var (body, _, _, _, _) = Looks.Resolve(pet.Species, variant.Id);

                var card = new Border
                {
                    Background = current ? ColorUtil.WithAlpha(body, 40) : B("PanelBrush"),
                    BorderBrush = current ? new SolidColorBrush(body) : B("StrokeBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(8, 8, 8, 8),
                    Margin = new Thickness(0, 0, 8, 8),
                    Width = 118
                };
                var stack = new StackPanel();
                stack.Children.Add(new TextBlock
                {
                    Text = variant.Name,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = B("TextBrush")
                });
                stack.Children.Add(new TextBlock
                {
                    Text = current ? "wearing now" : tried ? "worn before" : "not tried yet",
                    FontSize = 9,
                    Foreground = B("MutedBrush"),
                    Margin = new Thickness(0, 1, 0, 0)
                });
                stack.Children.Add(new Border
                {
                    Height = 10,
                    Width = 44,
                    Margin = new Thickness(0, 7, 0, 0),
                    CornerRadius = new CornerRadius(5),
                    Background = new SolidColorBrush(body)
                });
                card.Child = stack;
                card.MouseLeftButtonDown += (_, __) => _owner.ChangeVariant(variant.Id);
                grid.Children.Add(card);
            }
            LooksPanel.Children.Add(grid);

            AddSection(LooksPanel, "ON THE LCD", "A live look, whatever the buddy is doing right now.");
            var frame = new Border
            {
                Height = 168,
                Background = ColorUtil.Parse("#07130D") is Color c ? new SolidColorBrush(c) : B("PanelBrush"),
                BorderBrush = B("StrokeBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(4)
            };
            _preview = new PetView();
            _preview.Bind(pet, Settings);
            frame.Child = _preview;
            LooksPanel.Children.Add(frame);
            _owner.RegisterPreview(_preview);
        }

        // ------------------------------------------------------------------ arcade
        private void BuildArcade()
        {
            ArcadePanel.Children.Clear();
            var pet = _owner.Pet;

            AddSection(ArcadePanel, "SNACK ARCADE",
                "A short round of catching falling treats. Move the basket with your mouse. Cake is 1 coin, star candy is 3, coffee costs a heart.");
            var stats = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            stats.Children.Add(Chip("Rounds " + pet.MiniGames, ColorUtil.Parse("#7FD7FF")));
            stats.Children.Add(Chip("Cleared " + pet.MiniWins, ColorUtil.Parse("#7FE7B7")));
            stats.Children.Add(Chip("Best score " + pet.BestScore, ColorUtil.Parse("#FFD166")));
            ArcadePanel.Children.Add(stats);

            var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            actions.Children.Add(MakeButton("Play Snack Catch", () => _owner.PlayArcadeNow(), accent: true));
            actions.Children.Add(MakeButton("Spin the raffle", () => _owner.SpinRaffle()));
            ArcadePanel.Children.Add(actions);

            AddSection(ArcadePanel, "STREAK",
                "Every buddy you raise adds to the streak. The bonus grows by 15 coins each time you finish one.");
            var streakChips = new WrapPanel();
            streakChips.Children.Add(Chip("Streak " + pet.Streak, ColorUtil.Parse("#FFAFC6")));
            streakChips.Children.Add(Chip("Best " + Math.Max(pet.BestStreak, pet.Streak), ColorUtil.Parse("#FFD166")));
            streakChips.Children.Add(Chip("Raised " + pet.Hatches, ColorUtil.Parse("#7FE7B7")));
            streakChips.Children.Add(Chip("Next bonus " + Math.Min(400, 35 + 15 * (pet.Streak + 1)) + " \u25CE", ColorUtil.Parse("#FFB86B")));
            ArcadePanel.Children.Add(streakChips);
            ArcadePanel.Children.Add(new TextBlock
            {
                Text = "Finishing a buddy with zero care mistakes also counts towards a spotless record. A two-day break from the game resets the streak instead of punishing you.",
                FontSize = 10.5,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 8)
            });

            AddSection(ArcadePanel, "RAFFLE",
                "One spin costs 25 coins. You always win something; sometimes it is something wonderful.");
            ArcadePanel.Children.Add(MakeButton("Spin the raffle (25 \u25CE)", () => _owner.SpinRaffle()));
        }

        // ------------------------------------------------------------------ shared
        private void AddSection(StackPanel panel, string title, string subtitle)
        {
            panel.Children.Add(new TextBlock
            {
                Text = title,
                Style = S("SectionLabel")
            });
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                panel.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    FontSize = 10.5,
                    Foreground = B("MutedBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(2, 0, 0, 8)
                });
            }
        }

        private Border ItemCard(ItemDef item, string rightTop, string? rightBottom, string buttonText,
            bool buttonEnabled, Brush rightBrush, Action onButton)
        {
            var iconColor = ColorUtil.Parse(item.Color);
            var card = new Border
            {
                Background = B("PanelBrush"),
                BorderBrush = B("StrokeBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBorder = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(11),
                Background = ColorUtil.WithAlpha(iconColor, 34),
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBorder.Child = new TextBlock
            {
                Text = item.Icon,
                FontSize = 18,
                Foreground = new SolidColorBrush(iconColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconBorder, 0);
            grid.Children.Add(iconBorder);

            var texts = new StackPanel
            {
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            texts.Children.Add(new TextBlock
            {
                Text = item.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = B("TextBrush")
            });
            texts.Children.Add(new TextBlock
            {
                Text = item.Desc,
                FontSize = 10,
                Foreground = B("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 1, 0, 0)
            });
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            var right = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                MinWidth = 56
            };
            right.Children.Add(new TextBlock
            {
                Text = rightTop,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = rightBrush,
                HorizontalAlignment = HorizontalAlignment.Right
            });
            if (!string.IsNullOrWhiteSpace(rightBottom))
            {
                right.Children.Add(new TextBlock
                {
                    Text = rightBottom,
                    FontSize = 8.5,
                    Foreground = B("MutedBrush"),
                    HorizontalAlignment = HorizontalAlignment.Right
                });
            }

            var button = new Button
            {
                Style = S("MenuButton"),
                Content = buttonText,
                IsEnabled = buttonEnabled,
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                Padding = new Thickness(12, 6, 12, 6)
            };
            button.Click += (_, __) => onButton();
            right.Children.Add(button);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            card.Child = grid;
            return card;
        }
    }
}