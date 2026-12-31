using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RezeDesktopPet
{
    public class SettingsWindow : Window
    {
        private readonly PetSettings _working;
        private readonly Action<PetSettings> _onApply;
        private readonly Action<int> _onLivePreviewSize;
        private readonly Action _onResetStats;

        private CheckBox _chkWater;
        private Slider _sldWaterMin;
        private TextBox _txtWaterMin;
        private Slider _sldWaterGoal;
        private TextBlock _lblWaterGoal;

        private CheckBox _chkBreak;
        private Slider _sldBreakMin;
        private TextBox _txtBreakMin;
        private Slider _sldAfkMin;
        private TextBlock _lblAfkMin;

        private RadioButton _rbFullBody;
        private RadioButton _rbBadgeMode;
        private Slider _sldSize;
        private TextBlock _lblSize;
        private CheckBox _chkRoam;
        private CheckBox _chkGravity;
        private CheckBox _chkSound;
        private TextBlock _lblTodaySummary;

        private bool _syncingControls;

        private static readonly Brush BgMain = BrushFromHex("#141520");
        private static readonly Brush BgCard = BrushFromHex("#1E2030");
        private static readonly Brush BorderCard = BrushFromHex("#2E324B");
        private static readonly Brush AccentPurple = BrushFromHex("#9B6DFF");
        private static readonly Brush AccentHover = BrushFromHex("#B18CFF");
        private static readonly Brush TextPrimary = BrushFromHex("#F1F3FA");
        private static readonly Brush TextMuted = BrushFromHex("#9BA1BC");

        public SettingsWindow(PetSettings current, int continuousSitSec, Action<PetSettings> onApply, Action onResetStats, Action<int> onLivePreviewSize = null)
        {
            _working = current.Clone();
            _onApply = onApply;
            _onResetStats = onResetStats;
            _onLivePreviewSize = onLivePreviewSize;

            Title = "Cài đặt Reze Desktop Pet";
            Width = 500;
            Height = 690;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Background = BgMain;
            Foreground = TextPrimary;
            FontFamily = new FontFamily("Segoe UI");
            Topmost = true;

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "model", "reze_icon.ico");
            if (File.Exists(icoPath))
            {
                try { Icon = new BitmapImage(new Uri(icoPath, UriKind.Absolute)); } catch { }
            }

            BuildLayout(continuousSitSec);
            LoadValuesToControls();
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            SolidColorBrush b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        private void BuildLayout(int continuousSitSec)
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 1. Header Banner
            Border header = new Border
            {
                Background = BrushFromHex("#1A1829"),
                BorderBrush = BorderCard,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 14, 20, 14)
            };
            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string avatarPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "model", "badges_original", "badge_happy.png");
            if (File.Exists(avatarPath))
            {
                Border avBorder = new Border
                {
                    Width = 50,
                    Height = 50,
                    CornerRadius = new CornerRadius(25),
                    Background = BrushFromHex("#2A2440"),
                    BorderBrush = AccentPurple,
                    BorderThickness = new Thickness(1.5),
                    Margin = new Thickness(0, 0, 14, 0),
                    ClipToBounds = true
                };
                avBorder.Child = new Image
                {
                    Source = new BitmapImage(new Uri(avatarPath, UriKind.Absolute)),
                    Stretch = Stretch.UniformToFill
                };
                Grid.SetColumn(avBorder, 0);
                headerGrid.Children.Add(avBorder);
            }

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = "Cài đặt Nghỉ Ngơi & Uống Nước",
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimary
            });
            _lblTodaySummary = new TextBlock
            {
                Text = FormatSummaryText(continuousSitSec),
                FontSize = 12,
                Foreground = BrushFromHex("#C4B5FD"),
                Margin = new Thickness(0, 3, 0, 0)
            };
            titleStack.Children.Add(_lblTodaySummary);
            Grid.SetColumn(titleStack, 1);
            headerGrid.Children.Add(titleStack);

            Button btnResetToday = MakeChipButton("Reset hôm nay", () =>
            {
                if (MessageBox.Show(this, "Bạn muốn đặt lại bộ đếm giờ làm việc & số ly nước hôm nay về 0?",
                    "Reset thống kê", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    _working.TodayWorkSeconds = 0;
                    _working.TodayWaterCups = 0;
                    _working.TodayBreaksCount = 0;
                    _lblTodaySummary.Text = FormatSummaryText(0);
                    if (_onResetStats != null) _onResetStats();
                }
            });
            btnResetToday.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(btnResetToday, 2);
            headerGrid.Children.Add(btnResetToday);

            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // 2. Scrollable Body
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(18, 12, 18, 12)
            };
            StackPanel body = new StackPanel();

            // --- CARD 1: UỐNG NƯỚC ---
            StackPanel waterCard = MakeCard("💧 Nhắc Uống Nước (Hydration)");
            _chkWater = MakeCheckBox("Bật Reze cầm ly nước nhắc uống nước định kỳ");
            waterCard.Children.Add(_chkWater);

            waterCard.Children.Add(MakeLabel("Chu kỳ nhắc uống nước (phút):", "Có thể gõ số bất kỳ (1 - 180 phút) hoặc bấm mốc chọn nhanh bên dưới."));
            Grid waterInputRow = MakeSliderWithInput(1, 120, out _sldWaterMin, out _txtWaterMin, "phút");
            waterCard.Children.Add(waterInputRow);

            WrapPanel waterPresets = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            foreach (int m in new int[] { 1, 15, 20, 30, 45, 60 })
            {
                int val = m;
                string label = m == 1 ? "1p (Test)" : (m + " phút");
                waterPresets.Children.Add(MakeChipButton(label, () => SetWaterMinutes(val)));
            }
            waterCard.Children.Add(waterPresets);

            Grid goalRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            goalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            goalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            goalRow.Children.Add(new TextBlock { Text = "Mục tiêu số ly nước mỗi ngày:", FontSize = 12.5, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            _lblWaterGoal = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#4CC9F0") };
            Grid.SetColumn(_lblWaterGoal, 1);
            goalRow.Children.Add(_lblWaterGoal);
            waterCard.Children.Add(goalRow);

            _sldWaterGoal = new Slider { Minimum = 1, Maximum = 16, TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(0, 4, 0, 2) };
            _sldWaterGoal.ValueChanged += (s, e) =>
            {
                if (_lblWaterGoal != null) _lblWaterGoal.Text = ((int)_sldWaterGoal.Value) + " ly / ngày";
            };
            waterCard.Children.Add(_sldWaterGoal);
            body.Children.Add((FrameworkElement)waterCard.Parent);

            // --- CARD 2: NGHỈ NGƠI / NGỒI LÂU ---
            StackPanel breakCard = MakeCard("🪑 Nhắc Ngồi Lâu & Nghỉ Giải Lao (Bomb Devil)");
            _chkBreak = MakeCheckBox("Bật cảnh báo khi ngồi làm việc liên tục quá lâu");
            breakCard.Children.Add(_chkBreak);

            breakCard.Children.Add(MakeLabel("Thời gian ngồi tối đa trước khi hóa Bomb Devil (phút):",
                "Ở mức 80% thời gian Reze sẽ chạm chốt cổ cảnh báo trước; chạm 100% sẽ nổ hóa Bomb Devil!"));
            Grid breakInputRow = MakeSliderWithInput(1, 180, out _sldBreakMin, out _txtBreakMin, "phút");
            breakCard.Children.Add(breakInputRow);

            WrapPanel breakPresets = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            foreach (int m in new int[] { 1, 25, 45, 60, 90 })
            {
                int val = m;
                string label = m == 1 ? "1p (Test)" : (m == 25 ? "25p (Pomodoro)" : (m + " phút"));
                breakPresets.Children.Add(MakeChipButton(label, () => SetBreakMinutes(val)));
            }
            breakCard.Children.Add(breakPresets);

            Grid afkRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            afkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            afkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            afkRow.Children.Add(new TextBlock
            {
                Text = "Tự tính là Đã nghỉ ngơi khi rời máy (AFK):",
                FontSize = 12.5,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            _lblAfkMin = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#A78BFA") };
            Grid.SetColumn(_lblAfkMin, 1);
            afkRow.Children.Add(_lblAfkMin);
            breakCard.Children.Add(afkRow);

            _sldAfkMin = new Slider { Minimum = 1, Maximum = 15, TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(0, 4, 0, 2) };
            _sldAfkMin.ValueChanged += (s, e) =>
            {
                if (_lblAfkMin != null) _lblAfkMin.Text = ((int)_sldAfkMin.Value) + " phút không đụng chuột/phím";
            };
            breakCard.Children.Add(_sldAfkMin);
            body.Children.Add((FrameworkElement)breakCard.Parent);

            // --- CARD 3: GIAO DIỆN & HÀNH VI ---
            StackPanel uiCard = MakeCard("✨ Hình dáng & Hành vi trên Desktop");

            StackPanel modeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 10) };
            _rbFullBody = new RadioButton
            {
                Content = "Toàn thân (Chibi 2.5D)",
                Foreground = TextPrimary,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 20, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _rbBadgeMode = new RadioButton
            {
                Content = "Bán thân (Ảnh PNGTuber gốc)",
                Foreground = TextPrimary,
                FontSize = 12.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            modeRow.Children.Add(_rbFullBody);
            modeRow.Children.Add(_rbBadgeMode);
            uiCard.Children.Add(modeRow);

            Grid sizeRow = new Grid();
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sizeRow.Children.Add(new TextBlock { Text = "Kích thước nhân vật trên màn hình:", FontSize = 12.5, Foreground = TextPrimary });
            _lblSize = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold, Foreground = AccentHover };
            Grid.SetColumn(_lblSize, 1);
            sizeRow.Children.Add(_lblSize);
            uiCard.Children.Add(sizeRow);

            _sldSize = new Slider { Minimum = 65, Maximum = 340, TickFrequency = 5, IsSnapToTickEnabled = true, Margin = new Thickness(0, 4, 0, 6) };
            _sldSize.ValueChanged += (s, e) =>
            {
                int newSz = (int)Math.Round(_sldSize.Value);
                if (_lblSize != null) _lblSize.Text = newSz + " px";
                if (!_syncingControls && _onLivePreviewSize != null) _onLivePreviewSize(newSz);
            };
            uiCard.Children.Add(_sldSize);

            WrapPanel sizePresets = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (int sz in new int[] { 80, 110, 145, 180, 220 })
            {
                int val = sz;
                sizePresets.Children.Add(MakeChipButton(val + " px", () =>
                {
                    _sldSize.Value = val;
                }));
            }
            uiCard.Children.Add(sizePresets);

            _chkRoam = MakeCheckBox("Cho phép Reze thỉnh thoảng tự đi dạo dọc thanh Taskbar");
            _chkGravity = MakeCheckBox("Trọng lực rơi xuống Taskbar (tắt nếu muốn ghim Reze lơ lửng góc màn hình)");
            _chkSound = MakeCheckBox("Phát âm thanh thông báo nhẹ khi tới giờ uống nước / nghỉ ngơi");
            uiCard.Children.Add(_chkRoam);
            uiCard.Children.Add(_chkGravity);
            uiCard.Children.Add(_chkSound);

            body.Children.Add((FrameworkElement)uiCard.Parent);
            scroll.Content = body;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            // 3. Footer Action Bar
            Border footer = new Border
            {
                Background = BrushFromHex("#1A1829"),
                BorderBrush = BorderCard,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 12, 18, 12)
            };
            StackPanel footerBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button btnCancel = MakeFooterButton("Đóng", false, () => Close());
            Button btnSave = MakeFooterButton("Lưu & Áp dụng ngay", true, SaveAndClose);
            footerBtns.Children.Add(btnCancel);
            footerBtns.Children.Add(btnSave);
            footer.Child = footerBtns;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private string FormatSummaryText(int sitSec)
        {
            TimeSpan workTs = TimeSpan.FromSeconds(_working.TodayWorkSeconds);
            int sitMin = sitSec / 60;
            return string.Format("Hôm nay đã làm: {0:D2}g {1:D2}p  •  Ngồi liên tục: {2}p  •  Nước: {3}/{4} ly",
                (int)workTs.TotalHours, workTs.Minutes, sitMin, _working.TodayWaterCups, _working.DailyWaterGoal);
        }

        private StackPanel MakeCard(string title)
        {
            Border b = new Border
            {
                Background = BgCard,
                BorderBrush = BorderCard,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(15, 13, 15, 13),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#E2D9FF"),
                Margin = new Thickness(0, 0, 0, 8)
            });
            b.Child = sp;
            return sp;
        }

        private CheckBox MakeCheckBox(string text)
        {
            return new CheckBox
            {
                Content = text,
                Foreground = TextPrimary,
                FontSize = 12.5,
                Margin = new Thickness(0, 3, 0, 6),
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private StackPanel MakeLabel(string main, string sub)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            sp.Children.Add(new TextBlock { Text = main, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary });
            if (!string.IsNullOrEmpty(sub))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = sub,
                    FontSize = 11.2,
                    Foreground = TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 1, 0, 0)
                });
            }
            return sp;
        }

        private Grid MakeSliderWithInput(int min, int max, out Slider slider, out TextBox box, string unitText)
        {
            Grid g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Slider sld = new Slider
            {
                Minimum = min,
                Maximum = max,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };

            TextBox tb = new TextBox
            {
                Width = 54,
                Padding = new Thickness(6, 4, 6, 4),
                Background = BrushFromHex("#12131C"),
                Foreground = TextPrimary,
                BorderBrush = BorderCard,
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center
            };

            TextBlock unit = new TextBlock
            {
                Text = unitText,
                FontSize = 12,
                Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };

            sld.ValueChanged += (s, e) =>
            {
                if (_syncingControls) return;
                _syncingControls = true;
                tb.Text = ((int)Math.Round(sld.Value)).ToString();
                _syncingControls = false;
            };

            tb.TextChanged += (s, e) =>
            {
                if (_syncingControls) return;
                int v;
                if (int.TryParse(tb.Text.Trim(), out v))
                {
                    if (v >= min && v <= max)
                    {
                        _syncingControls = true;
                        sld.Value = v;
                        _syncingControls = false;
                    }
                }
            };

            Grid.SetColumn(sld, 0);
            Grid.SetColumn(tb, 1);
            Grid.SetColumn(unit, 2);
            g.Children.Add(sld);
            g.Children.Add(tb);
            g.Children.Add(unit);

            slider = sld;
            box = tb;
            return g;
        }

        private Button MakeChipButton(string text, Action onClick)
        {
            Button btn = new Button
            {
                Content = text,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 6, 4),
                Background = BrushFromHex("#282A3E"),
                Foreground = BrushFromHex("#DDD6FE"),
                BorderBrush = BrushFromHex("#3E4263"),
                BorderThickness = new Thickness(1),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private Button MakeFooterButton(string text, bool primary, Action onClick)
        {
            Button btn = new Button
            {
                Content = text,
                Padding = new Thickness(16, 8, 16, 8),
                Margin = new Thickness(8, 0, 0, 0),
                Background = primary ? AccentPurple : BrushFromHex("#282A3E"),
                Foreground = Brushes.White,
                BorderBrush = primary ? AccentHover : BorderCard,
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private void SetWaterMinutes(int m)
        {
            _syncingControls = true;
            _sldWaterMin.Value = Math.Min(_sldWaterMin.Maximum, Math.Max(_sldWaterMin.Minimum, m));
            _txtWaterMin.Text = m.ToString();
            _chkWater.IsChecked = true;
            _syncingControls = false;
        }

        private void SetBreakMinutes(int m)
        {
            _syncingControls = true;
            _sldBreakMin.Value = Math.Min(_sldBreakMin.Maximum, Math.Max(_sldBreakMin.Minimum, m));
            _txtBreakMin.Text = m.ToString();
            _chkBreak.IsChecked = true;
            _syncingControls = false;
        }

        private void LoadValuesToControls()
        {
            _syncingControls = true;
            _chkWater.IsChecked = _working.EnableWaterReminder;
            _sldWaterMin.Value = Math.Min(120, Math.Max(1, _working.WaterIntervalMinutes));
            _txtWaterMin.Text = _working.WaterIntervalMinutes.ToString();
            _sldWaterGoal.Value = Math.Min(16, Math.Max(1, _working.DailyWaterGoal));
            _lblWaterGoal.Text = _working.DailyWaterGoal + " ly / ngày";

            _chkBreak.IsChecked = _working.EnableBreakReminder;
            _sldBreakMin.Value = Math.Min(180, Math.Max(1, _working.BreakIntervalMinutes));
            _txtBreakMin.Text = _working.BreakIntervalMinutes.ToString();
            _sldAfkMin.Value = Math.Min(15, Math.Max(1, _working.AfkRestThresholdMinutes));
            _lblAfkMin.Text = _working.AfkRestThresholdMinutes + " phút không đụng chuột/phím";

            _rbFullBody.IsChecked = _working.UseFullBodyMode;
            _rbBadgeMode.IsChecked = !_working.UseFullBodyMode;
            _sldSize.Value = _working.PetSizePx;
            _lblSize.Text = _working.PetSizePx + " px";

            _chkRoam.IsChecked = _working.EnableAutoRoam;
            _chkGravity.IsChecked = _working.EnableGravityToTaskbar;
            _chkSound.IsChecked = _working.EnableSound;
            _syncingControls = false;
        }

        private void SaveAndClose()
        {
            int waterMin;
            if (!int.TryParse(_txtWaterMin.Text.Trim(), out waterMin) || waterMin < 1) waterMin = 30;
            if (waterMin > 360) waterMin = 360;

            int breakMin;
            if (!int.TryParse(_txtBreakMin.Text.Trim(), out breakMin) || breakMin < 1) breakMin = 45;
            if (breakMin > 360) breakMin = 360;

            _working.EnableWaterReminder = _chkWater.IsChecked == true;
            _working.WaterIntervalMinutes = waterMin;
            _working.DailyWaterGoal = (int)Math.Round(_sldWaterGoal.Value);

            _working.EnableBreakReminder = _chkBreak.IsChecked == true;
            _working.BreakIntervalMinutes = breakMin;
            _working.AfkRestThresholdMinutes = (int)Math.Round(_sldAfkMin.Value);

            _working.UseFullBodyMode = _rbFullBody.IsChecked == true;
            _working.PetSizePx = (int)Math.Round(_sldSize.Value);
            _working.EnableAutoRoam = _chkRoam.IsChecked == true;
            _working.EnableGravityToTaskbar = _chkGravity.IsChecked == true;
            _working.EnableSound = _chkSound.IsChecked == true;

            _working.Save();
            if (_onApply != null) _onApply(_working);
            Close();
        }
    }
}
