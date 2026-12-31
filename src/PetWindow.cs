using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace RezeDesktopPet
{
    public enum PetState
    {
        Idle,
        Happy,
        DrinkWater,
        Sleepy,
        WarningPin,
        BombDevil
    }

    internal class FloatingParticle
    {
        public TextBlock Element;
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Life;
        public double MaxLife;
    }

    public class PetWindow : Window
    {
        private PetSettings _settings;
        private readonly Random _rng = new Random();

        // Sprites dictionary: [fullBody ? 1 : 0, PetState]
        private readonly Dictionary<string, BitmapImage> _sprites = new Dictionary<string, BitmapImage>();

        // WPF Visual Elements
        private Grid _rootGrid;
        private Canvas _fxCanvas;
        private Border _bubbleBorder;
        private TextBlock _bubbleText;
        private StackPanel _bubbleBtnRow;
        private Button _btnActionPrimary;
        private Button _btnActionSnooze;
        private Border _hoverPill;
        private TextBlock _hoverPillText;

        private Grid _petRigHost;
        private Image _petImage;
        private ScaleTransform _rigScale;
        private RotateTransform _rigRotate;
        private TranslateTransform _rigTranslate;
        private Ellipse _boomFlashRing;
        private ScaleTransform _boomFlashScale;

        // System Tray & Settings dialog
        private WinForms.NotifyIcon _trayIcon;
        private WinForms.ToolStripMenuItem _trayClickThroughItem;
        private SettingsWindow _openSettingsWindow;

        // Timers & Counters
        private DispatcherTimer _logicTimer;
        private DateTime _lastFrameTime;
        private int _continuousSitSeconds = 0;
        private int _waterElapsedSeconds = 0;
        private bool _isUserAfk = false;
        private double _afkDurationSeconds = 0;
        private bool _clickThroughMode = false;

        // Alert flags
        private bool _waterAlertActive = false;
        private bool _warningPinAlertShown = false;
        private bool _bombAlertActive = false;
        private DateTime _bubbleHideAt = DateTime.MinValue;
        private DateTime _temporaryHappyUntil = DateTime.MinValue;

        // 2.5D Physics & Roaming
        private PetState _state = PetState.Idle;
        private bool _isDragging = false;
        private bool _dragMoved = false;
        private Point _dragGrabScreenDip;
        private double _dragStartWinLeft, _dragStartWinTop;
        private double _lastDragScreenX;

        private double _velY = 0;
        private double _tiltAngle = 0;
        private double _tiltVel = 0;
        private double _squashX = 1.0;
        private double _squashY = 1.0;
        private int _facingSign = 1; // 1 = normal, -1 = flipped horizontally

        // Autonomous Taskbar strolling
        private bool _isWalking = false;
        private double _walkTargetLeft = 0;
        private double _nextRoamCheckIn = 14.0;
        private double _flashTimer = 0;

        private readonly List<FloatingParticle> _particles = new List<FloatingParticle>();

        private const double HeadroomHeight = 195.0;
        private const double BottomFootMargin = 6.0;

        public PetWindow()
        {
            _settings = PetSettings.Load();
            PreloadSprites();

            Title = "Reze Desktop Pet";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            BuildVisualTree();
            ApplyWindowDimensions();
            SetupSystemTray();

            Loaded += OnWindowLoaded;
            Closing += OnWindowClosing;
        }

        private void PreloadSprites()
        {
            string modelDir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "model");
            LoadSpriteKey("full_Idle", System.IO.Path.Combine(modelDir, "sprites", "reze_idle.png"));
            LoadSpriteKey("full_Happy", System.IO.Path.Combine(modelDir, "sprites", "reze_happy.png"));
            LoadSpriteKey("full_DrinkWater", System.IO.Path.Combine(modelDir, "sprites", "reze_drink_water.png"));
            LoadSpriteKey("full_Sleepy", System.IO.Path.Combine(modelDir, "sprites", "reze_sleepy.png"));
            LoadSpriteKey("full_WarningPin", System.IO.Path.Combine(modelDir, "sprites", "reze_warning_pin.png"));
            LoadSpriteKey("full_BombDevil", System.IO.Path.Combine(modelDir, "sprites", "reze_bomb_devil.png"));

            LoadSpriteKey("badge_Idle", System.IO.Path.Combine(modelDir, "badges_original", "badge_idle.png"));
            LoadSpriteKey("badge_Happy", System.IO.Path.Combine(modelDir, "badges_original", "badge_happy.png"));
            LoadSpriteKey("badge_DrinkWater", System.IO.Path.Combine(modelDir, "badges_original", "badge_happy.png"));
            LoadSpriteKey("badge_Sleepy", System.IO.Path.Combine(modelDir, "badges_original", "badge_idle.png"));
            LoadSpriteKey("badge_WarningPin", System.IO.Path.Combine(modelDir, "badges_original", "badge_idle.png"));
            LoadSpriteKey("badge_BombDevil", System.IO.Path.Combine(modelDir, "badges_original", "badge_bomb.png"));
        }

        private void LoadSpriteKey(string key, string path)
        {
            if (!File.Exists(path)) return;
            BitmapImage bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            _sprites[key] = bmp;
        }

        private void BuildVisualTree()
        {
            _rootGrid = new Grid { Background = Brushes.Transparent };

            // Character Rig Host anchored at bottom center
            _petRigHost = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, BottomFootMargin),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.96)
            };

            TransformGroup tg = new TransformGroup();
            _rigScale = new ScaleTransform(1.0, 1.0);
            _rigRotate = new RotateTransform(0.0);
            _rigTranslate = new TranslateTransform(0.0, 0.0);
            tg.Children.Add(_rigScale);
            tg.Children.Add(_rigRotate);
            tg.Children.Add(_rigTranslate);
            _petRigHost.RenderTransform = tg;

            _petImage = new Image
            {
                Stretch = Stretch.Uniform,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 4,
                    Opacity = 0.42
                }
            };
            RenderOptions.SetBitmapScalingMode(_petImage, BitmapScalingMode.HighQuality);
            _petRigHost.Children.Add(_petImage);

            _petRigHost.MouseLeftButtonDown += OnPetMouseLeftDown;
            _petRigHost.MouseMove += OnPetMouseMove;
            _petRigHost.MouseLeftButtonUp += OnPetMouseLeftUp;
            _petRigHost.MouseRightButtonUp += OnPetMouseRightUp;
            _petRigHost.MouseWheel += OnPetMouseWheel;
            _petRigHost.MouseEnter += (s, e) => { UpdateHoverPillText(); _hoverPill.Visibility = Visibility.Visible; };
            _petRigHost.MouseLeave += (s, e) => { if (!_isDragging) _hoverPill.Visibility = Visibility.Collapsed; };

            _rootGrid.Children.Add(_petRigHost);

            // Explosion shockwave flash ring for Bomb Devil transformation
            _boomFlashRing = new Ellipse
            {
                Width = 170,
                Height = 170,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 75),
                IsHitTestVisible = false,
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
                Fill = new RadialGradientBrush(
                    Color.FromArgb(245, 255, 225, 130),
                    Color.FromArgb(0, 255, 65, 65))
            };
            _boomFlashScale = new ScaleTransform(0.3, 0.3);
            _boomFlashRing.RenderTransform = _boomFlashScale;
            _rootGrid.Children.Add(_boomFlashRing);

            // Speech Bubble anchored cleanly right above Reze's head (grows upward!)
            _bubbleBorder = new Border
            {
                MaxWidth = 285,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(8, 0, 8, _settings.PetSizePx + 4),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(13, 10, 13, 10),
                Background = new SolidColorBrush(Color.FromArgb(246, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(155, 109, 255)),
                BorderThickness = new Thickness(1.5),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 16, ShadowDepth = 4, Opacity = 0.35 }
            };

            StackPanel bubbleStack = new StackPanel();
            _bubbleText = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(26, 28, 40)),
                LineHeight = 18
            };
            bubbleStack.Children.Add(_bubbleText);

            _bubbleBtnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _btnActionPrimary = MakeBubbleButton("💧 Đã uống (+1)", Color.FromRgb(124, 58, 237), Colors.White);
            _btnActionSnooze = MakeBubbleButton("⏰ +5 phút", Color.FromRgb(230, 232, 242), Color.FromRgb(45, 48, 68));
            _bubbleBtnRow.Children.Add(_btnActionPrimary);
            _bubbleBtnRow.Children.Add(_btnActionSnooze);
            bubbleStack.Children.Add(_bubbleBtnRow);

            _bubbleBorder.Child = bubbleStack;
            _rootGrid.Children.Add(_bubbleBorder);

            // Compact Hover Status Pill at bottom
            _hoverPill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(4, 0, 4, 4),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 4, 10, 4),
                Background = new SolidColorBrush(Color.FromArgb(228, 20, 21, 34)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 155, 109, 255)),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _hoverPillText = new TextBlock
            {
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(236, 238, 252))
            };
            _hoverPill.Child = _hoverPillText;
            _rootGrid.Children.Add(_hoverPill);

            // Floating Particle Overlay
            _fxCanvas = new Canvas { IsHitTestVisible = false };
            _rootGrid.Children.Add(_fxCanvas);

            Content = _rootGrid;
            UpdateSpriteImage();
        }

        private Button MakeBubbleButton(string label, Color bg, Color fg)
        {
            return new Button
            {
                Content = label,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(3, 0, 3, 0),
                Background = new SolidColorBrush(bg),
                Foreground = new SolidColorBrush(fg),
                BorderThickness = new Thickness(0),
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
        }

        private void ApplyWindowDimensions()
        {
            double petH = _settings.PetSizePx;
            _petRigHost.Width = petH;
            _petRigHost.Height = petH;
            if (_bubbleBorder != null)
            {
                _bubbleBorder.Margin = new Thickness(8, 0, 8, petH + 4);
            }

            double oldBottom = Top + Height;
            Width = Math.Max(310, petH + 95);
            Height = petH + HeadroomHeight;

            if (IsLoaded)
            {
                if (_settings.EnableGravityToTaskbar)
                    Top = GetGroundTop();
                else
                    Top = oldBottom - Height;
                ClampHorizontalInsideScreen();
            }
        }

        private double GetGroundTop()
        {
            Rect work = SystemParameters.WorkArea;
            return work.Bottom - Height + 2;
        }

        private void ClampHorizontalInsideScreen()
        {
            Rect work = SystemParameters.WorkArea;
            double minLeft = work.Left - 30;
            double maxLeft = work.Right - Width + 30;
            if (Left < minLeft) Left = minLeft;
            if (Left > maxLeft) Left = maxLeft;
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.ApplyToolWindowStyle(hwnd, false);

            Rect work = SystemParameters.WorkArea;
            if (_settings.SavedLeft > -9000 && _settings.SavedTop > -9000)
            {
                Left = _settings.SavedLeft;
                Top = _settings.EnableGravityToTaskbar ? GetGroundTop() : _settings.SavedTop;
                ClampHorizontalInsideScreen();
            }
            else
            {
                Left = work.Right - Width - 36;
                Top = GetGroundTop();
            }

            ShowSpeech(string.Format("Chào bạn nha~ Hôm nay đã làm {0}, mình canh giờ nghỉ & uống nước giúp bạn nhé!",
                FormatDurationShort(_settings.TodayWorkSeconds)), 6.0, false, false);

            _lastFrameTime = DateTime.UtcNow;
            CompositionTarget.Rendering += OnFrameRender;

            _logicTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0) };
            _logicTimer.Tick += OnOneSecondTick;
            _logicTimer.Start();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            CompositionTarget.Rendering -= OnFrameRender;
            if (_logicTimer != null) _logicTimer.Stop();
            _settings.SavedLeft = Left;
            _settings.SavedTop = Top;
            _settings.Save();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }

        // ====================================================================
        // 1-SECOND HEALTH, WORK & AFK ENGINE
        // ====================================================================
        private void OnOneSecondTick(object sender, EventArgs e)
        {
            _settings.EnsureTodayDate();
            double idleSec = NativeMethods.GetSystemIdleSeconds();
            int afkThresholdSec = Math.Max(60, _settings.AfkRestThresholdMinutes * 60);

            if (idleSec >= afkThresholdSec)
            {
                // User is AFK / resting away from keyboard!
                if (!_isUserAfk)
                {
                    _isUserAfk = true;
                    _isWalking = false;
                    SetPetState(PetState.Sleepy);
                    ShowSpeech("Ngáp... Bạn rời máy nghỉ ngơi rồi hả, mình chợp mắt tí nha~ 💤", 7.0, false, false);
                }
                _afkDurationSeconds = idleSec;
            }
            else
            {
                if (_isUserAfk)
                {
                    // User just came back from an AFK break!
                    int restedMin = Math.Max(1, (int)Math.Round(_afkDurationSeconds / 60.0));
                    _isUserAfk = false;
                    _afkDurationSeconds = 0;

                    // Automatically reset continuous sitting timer!
                    _continuousSitSeconds = 0;
                    _warningPinAlertShown = false;
                    _bombAlertActive = false;
                    _settings.TodayBreaksCount++;
                    _settings.Save();

                    TriggerTemporaryHappy(6.0);
                    SpawnBurstParticles("💜", 4);
                    ShowSpeech(string.Format("Mừng bạn quay lại! Bạn đã rời máy nghỉ {0} phút nên mình reset giờ ngồi lâu về 0 rồi nha~", restedMin),
                        7.0, false, false);
                }

                // Active working second
                _settings.TodayWorkSeconds++;
                _continuousSitSeconds++;
                if (_settings.EnableWaterReminder) _waterElapsedSeconds++;

                if (_settings.TodayWorkSeconds % 30 == 0)
                {
                    _settings.SavedLeft = Left;
                    _settings.SavedTop = Top;
                    _settings.Save();
                }

                EvaluateReminders();
            }

            // Auto-hide transient speech bubbles (keep persistent alert bubbles until user responds!)
            if (_bubbleBorder.Visibility == Visibility.Visible && !_waterAlertActive && !_bombAlertActive)
            {
                if (DateTime.UtcNow >= _bubbleHideAt)
                {
                    _bubbleBorder.Visibility = Visibility.Collapsed;
                }
            }

            // Recover from temporary Happy state back to normal active state
            if (_state == PetState.Happy && !_waterAlertActive && !_bombAlertActive && DateTime.UtcNow >= _temporaryHappyUntil)
            {
                SetPetState(_warningPinAlertShown ? PetState.WarningPin : PetState.Idle);
            }

            if (_hoverPill.Visibility == Visibility.Visible)
            {
                UpdateHoverPillText();
            }

            UpdateTrayTooltip();
        }

        private void EvaluateReminders()
        {
            // 1. Break / Long-Sitting Check (Highest priority — transforms Reze into Bomb Devil!)
            if (_settings.EnableBreakReminder && _settings.BreakIntervalMinutes > 0)
            {
                int breakLimitSec = _settings.BreakIntervalMinutes * 60;
                int warnLimitSec = Math.Max(10, (int)(breakLimitSec * 0.80));

                if (_continuousSitSeconds >= breakLimitSec && !_bombAlertActive)
                {
                    TriggerBombDevilAlert();
                    return;
                }
                else if (_continuousSitSeconds >= warnLimitSec && !_warningPinAlertShown && !_bombAlertActive && !_waterAlertActive)
                {
                    _warningPinAlertShown = true;
                    _isWalking = false;
                    SetPetState(PetState.WarningPin);
                    SpawnBurstParticles("⚡", 3);
                    PlaySoftAlertSound(false);
                    int leftMin = Math.Max(1, (int)Math.Ceiling((breakLimitSec - _continuousSitSeconds) / 60.0));
                    ShowSpeech(string.Format("Này... bạn ngồi liên tục {0} phút rồi đấy! Còn {1} phút nữa không đứng dậy là mình rút chốt cổ đó nha!",
                        _continuousSitSeconds / 60, leftMin), 10.0, false, false);
                }
            }

            // 2. Hydration / Drink Water Check
            if (_settings.EnableWaterReminder && _settings.WaterIntervalMinutes > 0 && !_bombAlertActive && !_waterAlertActive)
            {
                int waterLimitSec = _settings.WaterIntervalMinutes * 60;
                if (_waterElapsedSeconds >= waterLimitSec)
                {
                    TriggerWaterAlert();
                }
            }
        }

        public void TriggerWaterAlert()
        {
            _waterAlertActive = true;
            _isWalking = false;
            SetPetState(PetState.DrinkWater);
            SpawnBurstParticles("💧", 5);
            PlaySoftAlertSound(false);

            ConfigureAlertButtons(
                string.Format("💧 Đã uống (+1) [{0}/{1}]", _settings.TodayWaterCups + 1, _settings.DailyWaterGoal),
                OnConfirmDrankWater,
                "⏰ +5 phút",
                () =>
                {
                    _waterAlertActive = false;
                    _waterElapsedSeconds = Math.Max(0, _settings.WaterIntervalMinutes * 60 - 5 * 60);
                    _bubbleBorder.Visibility = Visibility.Collapsed;
                    SetPetState(_warningPinAlertShown ? PetState.WarningPin : PetState.Idle);
                });

            ShowSpeech(string.Format("Tới giờ tiếp nước rồi~ Bạn đã làm {0} hôm nay, uống 1 ly nước mát cùng mình đi! (Hiện tại: {1}/{2} ly)",
                FormatDurationShort(_settings.TodayWorkSeconds), _settings.TodayWaterCups, _settings.DailyWaterGoal),
                9999, true, false);
        }

        public void TriggerBombDevilAlert()
        {
            _bombAlertActive = true;
            _waterAlertActive = false;
            _isWalking = false;

            // Trigger explosion ring + electric sparks!
            _flashTimer = 0.52;
            _squashX = 1.25;
            _squashY = 0.76;
            SpawnBurstParticles("⚡", 8);
            SpawnBurstParticles("💥", 3);
            PlaySoftAlertSound(true);

            SetPetState(PetState.BombDevil);

            ConfigureAlertButtons(
                "🧘 Đã đứng dậy nghỉ!",
                OnConfirmTookBreak,
                "⏰ Nhắc lại 5p",
                () =>
                {
                    _bombAlertActive = false;
                    _warningPinAlertShown = true;
                    _continuousSitSeconds = Math.Max(0, _settings.BreakIntervalMinutes * 60 - 5 * 60);
                    _bubbleBorder.Visibility = Visibility.Collapsed;
                    SetPetState(PetState.WarningPin);
                });

            ShowSpeech(string.Format("BÙM!! Bạn ngồi lì {0} phút liên tục rồi kìa! Đứng dậy vươn vai + lấy nước NGAY trước khi mình nổ tung màn hình!!",
                Math.Max(1, _continuousSitSeconds / 60)),
                9999, true, true);
        }

        private void ConfigureAlertButtons(string primaryLabel, Action onPrimary, string snoozeLabel, Action onSnooze)
        {
            _btnActionPrimary.Content = primaryLabel;
            _btnActionPrimary.Click -= HandlePrimaryClick;
            _primaryActionCallback = onPrimary;
            _btnActionPrimary.Click += HandlePrimaryClick;

            _btnActionSnooze.Content = snoozeLabel;
            _btnActionSnooze.Click -= HandleSnoozeClick;
            _snoozeActionCallback = onSnooze;
            _btnActionSnooze.Click += HandleSnoozeClick;
        }

        private Action _primaryActionCallback;
        private Action _snoozeActionCallback;
        private void HandlePrimaryClick(object sender, RoutedEventArgs e) { if (_primaryActionCallback != null) _primaryActionCallback(); }
        private void HandleSnoozeClick(object sender, RoutedEventArgs e) { if (_snoozeActionCallback != null) _snoozeActionCallback(); }

        public void OnConfirmDrankWater()
        {
            _waterAlertActive = false;
            _waterElapsedSeconds = 0;
            _settings.TodayWaterCups++;
            _settings.Save();

            SpawnBurstParticles("💧", 4);
            SpawnBurstParticles("💜", 4);
            TriggerTemporaryHappy(5.5);
            ShowSpeech(string.Format("Ngoan lắm~ Hôm nay bạn đã uống {0}/{1} ly nước rồi đó! Tiếp tục phát huy nha!",
                _settings.TodayWaterCups, _settings.DailyWaterGoal), 5.5, false, false);
        }

        public void OnConfirmTookBreak()
        {
            _bombAlertActive = false;
            _warningPinAlertShown = false;
            _continuousSitSeconds = 0;
            _settings.TodayBreaksCount++;
            _settings.Save();

            SpawnBurstParticles("💜", 6);
            TriggerTemporaryHappy(6.0);
            ShowSpeech("Hehe, đứng dậy vươn vai thấy đỡ mỏi hẳn đúng không? Chiến tiếp phiên mới thôi~", 6.0, false, false);
        }

        private void TriggerTemporaryHappy(double durationSec)
        {
            _squashX = 1.16;
            _squashY = 0.84;
            _temporaryHappyUntil = DateTime.UtcNow.AddSeconds(durationSec);
            SetPetState(PetState.Happy);
        }

        private void PlaySoftAlertSound(bool urgent)
        {
            if (!_settings.EnableSound) return;
            try
            {
                if (urgent) SystemSounds.Exclamation.Play();
                else SystemSounds.Asterisk.Play();
            }
            catch { }
        }

        // ====================================================================
        // 60 FPS 2.5D PUPPET PHYSICS & ANIMATION LOOP
        // ====================================================================
        private void OnFrameRender(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - _lastFrameTime).TotalSeconds;
            _lastFrameTime = now;
            if (dt <= 0 || dt > 0.08) dt = 0.016;

            double t = Environment.TickCount / 1000.0;

            // 1. Gravity drop onto Taskbar
            if (!_isDragging && _settings.EnableGravityToTaskbar)
            {
                double groundTop = GetGroundTop();
                if (Top < groundTop - 0.5)
                {
                    _velY += 2500.0 * dt;
                    Top += _velY * dt;
                    if (Top >= groundTop)
                    {
                        Top = groundTop;
                        if (_velY > 180)
                        {
                            _squashX = 1.19;
                            _squashY = 0.81;
                        }
                        _velY = 0;
                    }
                }
                else if (Math.Abs(Top - groundTop) > 2.0)
                {
                    Top = groundTop;
                }
            }

            // 2. Autonomous Taskbar Strolling (when Idle on ground and not hovered)
            UpdateAutonomousRoaming(dt, t);

            // 3. Damped Spring Pendulum for Collar Drag Tilt
            double springForce = -135.0 * _tiltAngle - 13.0 * _tiltVel;
            _tiltVel += springForce * dt;
            _tiltAngle += _tiltVel * dt;
            if (_tiltAngle > 28) _tiltAngle = 28;
            if (_tiltAngle < -28) _tiltAngle = -28;

            // 4. Elastic Squash & Stretch Recovery
            double lerp = Math.Min(1.0, dt * 11.5);
            _squashX += (1.0 - _squashX) * lerp;
            _squashY += (1.0 - _squashY) * lerp;

            // 5. State-specific 2.5D breathing, hopping & tremor
            double breatheSpeed = 2.4, ampX = 0.013, ampY = 0.019;
            double bobY = 0, shakeX = 0;

            if (_isWalking)
            {
                breatheSpeed = 9.0;
                bobY = -Math.Abs(Math.Sin(t * 9.0)) * 7.0;
            }
            else if (_state == PetState.Happy)
            {
                breatheSpeed = 5.4; ampX = 0.021; ampY = 0.030;
                bobY = -Math.Abs(Math.Sin(t * 5.4)) * 7.5;
            }
            else if (_state == PetState.DrinkWater)
            {
                breatheSpeed = 3.2; ampX = 0.016; ampY = 0.023;
                bobY = -Math.Abs(Math.Sin(t * 3.2)) * 4.0;
            }
            else if (_state == PetState.Sleepy)
            {
                breatheSpeed = 1.25; ampX = 0.015; ampY = 0.024;
            }
            else if (_state == PetState.WarningPin)
            {
                shakeX = Math.Sin(t * 36.0) * 1.6;
            }
            else if (_state == PetState.BombDevil)
            {
                breatheSpeed = 6.6; ampX = 0.024; ampY = 0.032;
                shakeX = Math.Sin(t * 50.0) * 2.5;
                bobY = -Math.Abs(Math.Sin(t * 6.6)) * 6.0;
            }

            double finalScaleX = (1.0 - Math.Sin(t * breatheSpeed) * ampX) * _squashX * _facingSign;
            double finalScaleY = (1.0 + Math.Sin(t * breatheSpeed) * ampY) * _squashY;

            _petRigHost.RenderTransformOrigin = _isDragging ? new Point(0.5, 0.28) : new Point(0.5, 0.96);
            _rigScale.ScaleX = finalScaleX;
            _rigScale.ScaleY = finalScaleY;
            _rigRotate.Angle = _tiltAngle;
            _rigTranslate.X = shakeX;
            _rigTranslate.Y = bobY;

            // 6. Boom Flash Ring Animation
            if (_flashTimer > 0)
            {
                _flashTimer -= dt;
                double p = 1.0 - Math.Max(0, _flashTimer / 0.52);
                _boomFlashRing.Opacity = Math.Max(0, 1.0 - p);
                _boomFlashScale.ScaleX = 0.3 + p * 1.9;
                _boomFlashScale.ScaleY = 0.3 + p * 1.9;
            }
            else if (_boomFlashRing.Opacity > 0)
            {
                _boomFlashRing.Opacity = 0;
            }

            // 7. Update Floating Particles
            UpdateParticles(dt);
        }

        private void UpdateAutonomousRoaming(double dt, double t)
        {
            if (!_settings.EnableAutoRoam || _isDragging || _state != PetState.Idle || _petRigHost.IsMouseOver)
            {
                _isWalking = false;
                return;
            }

            if (_isWalking)
            {
                double diff = _walkTargetLeft - Left;
                if (Math.Abs(diff) <= 3.0)
                {
                    _isWalking = false;
                    _facingSign = 1;
                    _nextRoamCheckIn = _rng.Next(18, 38);
                }
                else
                {
                    int dir = diff > 0 ? 1 : -1;
                    _facingSign = dir;
                    Left += dir * 68.0 * dt;
                }
            }
            else
            {
                _nextRoamCheckIn -= dt;
                if (_nextRoamCheckIn <= 0)
                {
                    Rect work = SystemParameters.WorkArea;
                    double delta = (_rng.NextDouble() * 200.0 + 70.0) * (_rng.Next(2) == 0 ? -1 : 1);
                    double candidate = Left + delta;
                    double minL = work.Left + 20;
                    double maxL = work.Right - Width - 20;
                    if (candidate < minL) candidate = Math.Min(maxL, Left + Math.Abs(delta));
                    if (candidate > maxL) candidate = Math.Max(minL, Left - Math.Abs(delta));
                    _walkTargetLeft = candidate;
                    _isWalking = true;
                }
            }
        }

        private void SpawnBurstParticles(string symbol, int count)
        {
            double cx = Width * 0.5;
            double cy = Height - _settings.PetSizePx * 0.72;
            for (int i = 0; i < count; i++)
            {
                TextBlock tb = new TextBlock
                {
                    Text = symbol,
                    FontSize = 18 + _rng.Next(6),
                    IsHitTestVisible = false
                };
                FloatingParticle fp = new FloatingParticle
                {
                    Element = tb,
                    X = cx + (_rng.NextDouble() - 0.5) * 56,
                    Y = cy + (_rng.NextDouble() - 0.5) * 32,
                    Vx = (_rng.NextDouble() - 0.5) * 75,
                    Vy = -55 - _rng.NextDouble() * 55,
                    Life = 0,
                    MaxLife = 0.85 + _rng.NextDouble() * 0.35
                };
                Canvas.SetLeft(tb, fp.X);
                Canvas.SetTop(tb, fp.Y);
                _fxCanvas.Children.Add(tb);
                _particles.Add(fp);
            }
        }

        private void UpdateParticles(double dt)
        {
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                FloatingParticle p = _particles[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife)
                {
                    _fxCanvas.Children.Remove(p.Element);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Element.Opacity = 1.0 - (p.Life / p.MaxLife);
                Canvas.SetLeft(p.Element, p.X);
                Canvas.SetTop(p.Element, p.Y);
            }
        }

        // ====================================================================
        // MOUSE DRAG, HEADPAT & CONTEXT MENU INTERACTIONS
        // ====================================================================
        private Point GetScreenMouseDip()
        {
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                return src.CompositionTarget.TransformFromDevice.Transform(new Point(pt.X, pt.Y));
            }
            return new Point(pt.X, pt.Y);
        }

        private void OnPetMouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            _isDragging = true;
            _dragMoved = false;
            _isWalking = false;
            _facingSign = 1;
            _velY = 0;

            _dragGrabScreenDip = GetScreenMouseDip();
            _dragStartWinLeft = Left;
            _dragStartWinTop = Top;
            _lastDragScreenX = _dragGrabScreenDip.X;

            _squashX = 0.91;
            _squashY = 1.10;
            _petRigHost.CaptureMouse();
            e.Handled = true;
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;
            Point cur = GetScreenMouseDip();
            double dxTotal = cur.X - _dragGrabScreenDip.X;
            double dyTotal = cur.Y - _dragGrabScreenDip.Y;
            if (Math.Abs(dxTotal) > 3 || Math.Abs(dyTotal) > 3) _dragMoved = true;

            double frameDx = cur.X - _lastDragScreenX;
            _lastDragScreenX = cur.X;
            _tiltVel += frameDx * 0.85;

            Left = _dragStartWinLeft + dxTotal;
            Top = _dragStartWinTop + dyTotal;
        }

        private void OnPetMouseLeftUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            _petRigHost.ReleaseMouseCapture();

            if (!_dragMoved)
            {
                OnPetHeadPatted();
            }
            else
            {
                _settings.SavedLeft = Left;
                _settings.SavedTop = Top;
                _settings.Save();
            }
            e.Handled = true;
        }

        private void OnPetHeadPatted()
        {
            _squashX = 1.16;
            _squashY = 0.84;

            if (_bombAlertActive)
            {
                SpawnBurstParticles("💥", 4);
                ShowSpeech("Đừng có xoa đầu đánh trống lảng!! Bấm 'Đã đứng dậy nghỉ' sau khi vươn vai uống nước đi!", 9999, true, true);
                return;
            }
            if (_waterAlertActive)
            {
                SpawnBurstParticles("💧", 4);
                return;
            }

            SpawnBurstParticles("💜", 4);
            TriggerTemporaryHappy(4.5);

            string[] headpatLines = new string[]
            {
                string.Format("Hehe nhột nha~ Hôm nay bạn đã làm việc {0} rồi đó!", FormatDurationShort(_settings.TodayWorkSeconds)),
                string.Format("Bạn đang ngồi liên tục {0} phút, đã uống {1}/{2} ly nước hôm nay~",
                    _continuousSitSeconds / 60, _settings.TodayWaterCups, _settings.DailyWaterGoal),
                "Cố lên nha! Cứ tập trung làm việc đi, tới giờ nghỉ & uống nước để mình nhắc cho~",
                "Click chuột phải vào mình nếu muốn chỉnh lại thời gian nhắc nghỉ ngơi & uống nước nhé!"
            };
            ShowSpeech(headpatLines[_rng.Next(headpatLines.Length)], 5.0, false, false);
        }

        private void OnPetMouseRightUp(object sender, MouseButtonEventArgs e)
        {
            OpenWpfContextMenu();
            e.Handled = true;
        }

        private void OnPetMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                int delta = e.Delta > 0 ? 12 : -12;
                SetPetSizeImmediate(_settings.PetSizePx + delta, true);
                e.Handled = true;
            }
        }

        public void SetPetSizeImmediate(int newSizePx, bool saveAndAnnounce)
        {
            if (newSizePx < 65) newSizePx = 65;
            if (newSizePx > 360) newSizePx = 360;
            if (_settings.PetSizePx == newSizePx) return;

            double centerX = Left + Width * 0.5;
            _settings.PetSizePx = newSizePx;
            ApplyWindowDimensions();
            Left = centerX - Width * 0.5;
            ClampHorizontalInsideScreen();

            if (saveAndAnnounce)
            {
                _settings.SavedLeft = Left;
                _settings.SavedTop = Top;
                _settings.Save();
                _hoverPillText.Text = string.Format("📏 Kích thước nhân vật: {0} px (Ctrl + Lăn chuột để chỉnh)", newSizePx);
                _hoverPill.Visibility = Visibility.Visible;
            }
        }

        // ====================================================================
        // VISUAL STATE, SPEECH BUBBLE & MENUS
        // ====================================================================
        private void SetPetState(PetState st)
        {
            _state = st;
            UpdateSpriteImage();
        }

        private void UpdateSpriteImage()
        {
            string prefix = _settings.UseFullBodyMode ? "full_" : "badge_";
            string key = prefix + _state.ToString();
            BitmapImage img;
            if (_sprites.TryGetValue(key, out img))
            {
                _petImage.Source = img;
            }
        }

        private void ShowSpeech(string message, double durationSeconds, bool showActionButtons, bool dangerTheme)
        {
            _bubbleText.Text = message;
            _bubbleBtnRow.Visibility = showActionButtons ? Visibility.Visible : Visibility.Collapsed;

            if (dangerTheme)
            {
                _bubbleBorder.Background = new SolidColorBrush(Color.FromArgb(245, 34, 18, 38));
                _bubbleBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 82, 82));
                _bubbleText.Foreground = new SolidColorBrush(Color.FromRgb(255, 224, 224));
            }
            else
            {
                _bubbleBorder.Background = new SolidColorBrush(Color.FromArgb(246, 255, 255, 255));
                _bubbleBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(155, 109, 255));
                _bubbleText.Foreground = new SolidColorBrush(Color.FromRgb(24, 26, 38));
            }

            _bubbleBorder.Visibility = Visibility.Visible;
            _bubbleHideAt = DateTime.UtcNow.AddSeconds(durationSeconds);
        }

        private void UpdateHoverPillText()
        {
            int waterRemMin = Math.Max(0, (int)Math.Ceiling((_settings.WaterIntervalMinutes * 60 - _waterElapsedSeconds) / 60.0));
            _hoverPillText.Text = string.Format("💻 {0}  •  🪑 Ngồi {1}p/{2}p  •  💧 {3}/{4} ({5}p)",
                FormatDurationClock(_settings.TodayWorkSeconds),
                _continuousSitSeconds / 60,
                _settings.BreakIntervalMinutes,
                _settings.TodayWaterCups,
                _settings.DailyWaterGoal,
                waterRemMin);
        }

        private static string FormatDurationClock(int totalSec)
        {
            TimeSpan ts = TimeSpan.FromSeconds(totalSec);
            return string.Format("{0:D2}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
        }

        private static string FormatDurationShort(int totalSec)
        {
            int h = totalSec / 3600;
            int m = (totalSec % 3600) / 60;
            if (h > 0) return string.Format("{0} giờ {1} phút", h, m);
            return string.Format("{0} phút", m);
        }

        private void OpenWpfContextMenu()
        {
            ContextMenu menu = new ContextMenu();

            MenuItem headerStats = new MenuItem
            {
                Header = string.Format("📊 Hôm nay: Làm {0} | Ngồi {1}p/{2}p | Nước {3}/{4} ly",
                    FormatDurationShort(_settings.TodayWorkSeconds),
                    _continuousSitSeconds / 60, _settings.BreakIntervalMinutes,
                    _settings.TodayWaterCups, _settings.DailyWaterGoal),
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(109, 40, 217))
            };
            headerStats.Click += (s, e) => OpenSettingsDialog();
            menu.Items.Add(headerStats);
            menu.Items.Add(new Separator());

            MenuItem miDrinkNow = new MenuItem { Header = "💧 Đánh dấu vừa uống 1 ly nước (+1)" };
            miDrinkNow.Click += (s, e) => OnConfirmDrankWater();
            menu.Items.Add(miDrinkNow);

            MenuItem miRestNow = new MenuItem { Header = "🧘 Đánh dấu vừa đứng dậy nghỉ ngơi (Reset giờ ngồi)" };
            miRestNow.Click += (s, e) => OnConfirmTookBreak();
            menu.Items.Add(miRestNow);

            menu.Items.Add(new Separator());

            MenuItem miOpenSettings = new MenuItem
            {
                Header = "⚙️ Cài đặt thời gian & Kích thước chi tiết...",
                FontWeight = FontWeights.Bold
            };
            miOpenSettings.Click += (s, e) => OpenSettingsDialog();
            menu.Items.Add(miOpenSettings);

            // Quick Size Submenu right at top level!
            MenuItem subSize = new MenuItem
            {
                Header = string.Format("📏 Kích thước nhân vật (Hiện tại: {0}px • Ctrl + Lăn chuột)", _settings.PetSizePx)
            };
            int[] presetSizes = new int[] { 80, 110, 145, 180, 220, 280 };
            string[] presetNames = new string[]
            {
                "Siêu nhỏ — Mini Taskbar (80 px)",
                "Nhỏ gọn (110 px)",
                "Vừa phải — Khuyên dùng (145 px)",
                "Tiêu chuẩn (180 px)",
                "Lớn (220 px)",
                "Rất lớn (280 px)"
            };
            for (int i = 0; i < presetSizes.Length; i++)
            {
                int sz = presetSizes[i];
                MenuItem item = new MenuItem
                {
                    Header = presetNames[i],
                    IsChecked = Math.Abs(_settings.PetSizePx - sz) <= 6
                };
                item.Click += (s, e) => SetPetSizeImmediate(sz, true);
                subSize.Items.Add(item);
            }
            menu.Items.Add(subSize);

            // Quick Water Submenu
            MenuItem subWater = new MenuItem
            {
                Header = string.Format("⏱️ Chọn nhanh chu kỳ Uống nước (Hiện tại: {0})",
                    _settings.EnableWaterReminder ? (_settings.WaterIntervalMinutes + " phút") : "Đang tắt")
            };
            foreach (int m in new int[] { 1, 15, 20, 30, 45, 60 })
            {
                int val = m;
                MenuItem item = new MenuItem
                {
                    Header = m == 1 ? "1 phút (Test nhanh)" : (m + " phút"),
                    IsChecked = _settings.EnableWaterReminder && _settings.WaterIntervalMinutes == val
                };
                item.Click += (s, e) =>
                {
                    _settings.EnableWaterReminder = true;
                    _settings.WaterIntervalMinutes = val;
                    _waterElapsedSeconds = 0;
                    _settings.Save();
                    ShowSpeech(string.Format("Đã đặt nhắc uống nước mỗi {0} phút nha! 💧", val), 4.5, false, false);
                };
                subWater.Items.Add(item);
            }
            MenuItem waterOff = new MenuItem { Header = "Tắt nhắc uống nước", IsChecked = !_settings.EnableWaterReminder };
            waterOff.Click += (s, e) => { _settings.EnableWaterReminder = false; _waterAlertActive = false; _settings.Save(); };
            subWater.Items.Add(new Separator());
            subWater.Items.Add(waterOff);
            menu.Items.Add(subWater);

            // Quick Break Submenu
            MenuItem subBreak = new MenuItem
            {
                Header = string.Format("🪑 Chọn nhanh chu kỳ Nghỉ ngơi (Hiện tại: {0})",
                    _settings.EnableBreakReminder ? (_settings.BreakIntervalMinutes + " phút") : "Đang tắt")
            };
            foreach (int m in new int[] { 1, 25, 45, 60, 90 })
            {
                int val = m;
                MenuItem item = new MenuItem
                {
                    Header = m == 1 ? "1 phút (Test nhanh)" : (m == 25 ? "25 phút (Pomodoro)" : (m + " phút")),
                    IsChecked = _settings.EnableBreakReminder && _settings.BreakIntervalMinutes == val
                };
                item.Click += (s, e) =>
                {
                    _settings.EnableBreakReminder = true;
                    _settings.BreakIntervalMinutes = val;
                    _warningPinAlertShown = false;
                    _bombAlertActive = false;
                    _settings.Save();
                    ShowSpeech(string.Format("Đã đặt nhắc đứng dậy nghỉ ngơi mỗi {0} phút! Quá giờ là mình hóa Bomb Devil đó~", val), 4.5, false, false);
                };
                subBreak.Items.Add(item);
            }
            MenuItem breakOff = new MenuItem { Header = "Tắt nhắc ngồi lâu", IsChecked = !_settings.EnableBreakReminder };
            breakOff.Click += (s, e) => { _settings.EnableBreakReminder = false; _bombAlertActive = false; _settings.Save(); };
            subBreak.Items.Add(new Separator());
            subBreak.Items.Add(breakOff);
            menu.Items.Add(subBreak);

            // Appearance & Test Submenu
            MenuItem subView = new MenuItem { Header = "🎭 Hình dáng, Đi dạo & Test hiệu ứng" };

            MenuItem miToggleBody = new MenuItem
            {
                Header = _settings.UseFullBodyMode ? "Đổi sang Bán thân (PNGTuber gốc)" : "Đổi sang Toàn thân (Chibi 2.5D)"
            };
            miToggleBody.Click += (s, e) =>
            {
                _settings.UseFullBodyMode = !_settings.UseFullBodyMode;
                _settings.Save();
                UpdateSpriteImage();
            };
            subView.Items.Add(miToggleBody);

            MenuItem miToggleRoam = new MenuItem
            {
                Header = "Tự động đi dạo trên Taskbar",
                IsChecked = _settings.EnableAutoRoam
            };
            miToggleRoam.Click += (s, e) =>
            {
                _settings.EnableAutoRoam = !_settings.EnableAutoRoam;
                _settings.Save();
            };
            subView.Items.Add(miToggleRoam);

            MenuItem miClickThrough = new MenuItem
            {
                Header = "Chế độ xuyên chuột (Mở lại từ icon góc phải Taskbar)"
            };
            miClickThrough.Click += (s, e) => SetClickThrough(true);
            subView.Items.Add(miClickThrough);

            subView.Items.Add(new Separator());

            MenuItem miTestWater = new MenuItem { Header = "🧪 Test ngay: Nhắc uống nước" };
            miTestWater.Click += (s, e) => TriggerWaterAlert();
            subView.Items.Add(miTestWater);

            MenuItem miTestBomb = new MenuItem { Header = "💥 Test ngay: Nổ hóa Bomb Devil!" };
            miTestBomb.Click += (s, e) => TriggerBombDevilAlert();
            subView.Items.Add(miTestBomb);

            menu.Items.Add(subView);
            menu.Items.Add(new Separator());

            MenuItem miExit = new MenuItem { Header = "❌ Thoát Reze Desktop Pet" };
            miExit.Click += (s, e) => Application.Current.Shutdown();
            menu.Items.Add(miExit);

            menu.IsOpen = true;
        }

        public void OpenSettingsDialog()
        {
            if (_openSettingsWindow != null && _openSettingsWindow.IsLoaded)
            {
                _openSettingsWindow.Activate();
                return;
            }

            int originalSizeBeforeDialog = _settings.PetSizePx;
            bool applied = false;

            _openSettingsWindow = new SettingsWindow(
                _settings,
                _continuousSitSeconds,
                (updated) =>
                {
                    applied = true;
                    bool sizeChanged = updated.PetSizePx != _settings.PetSizePx || updated.EnableGravityToTaskbar != _settings.EnableGravityToTaskbar;
                    _settings = updated;
                    if (_waterElapsedSeconds > _settings.WaterIntervalMinutes * 60) _waterElapsedSeconds = 0;
                    if (sizeChanged) ApplyWindowDimensions();
                    UpdateSpriteImage();
                    ShowSpeech(string.Format("Đã lưu cài đặt! Kích thước {0}px • Nước {1}p • Nghỉ {2}p~ 💜",
                        _settings.PetSizePx,
                        _settings.EnableWaterReminder ? _settings.WaterIntervalMinutes.ToString() : "Tắt",
                        _settings.EnableBreakReminder ? _settings.BreakIntervalMinutes.ToString() : "Tắt"), 5.0, false, false);
                },
                () =>
                {
                    _settings.TodayWorkSeconds = 0;
                    _settings.TodayWaterCups = 0;
                    _settings.TodayBreaksCount = 0;
                    _continuousSitSeconds = 0;
                    _waterElapsedSeconds = 0;
                    _settings.Save();
                },
                (previewSize) =>
                {
                    SetPetSizeImmediate(previewSize, false);
                });

            _openSettingsWindow.Closed += (s, e) =>
            {
                if (!applied && _settings.PetSizePx != originalSizeBeforeDialog)
                {
                    SetPetSizeImmediate(originalSizeBeforeDialog, false);
                }
                _openSettingsWindow = null;
            };
            _openSettingsWindow.Show();
        }

        private void SetClickThrough(bool enable)
        {
            _clickThroughMode = enable;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.ApplyToolWindowStyle(hwnd, enable);
            Opacity = enable ? 0.65 : 1.0;
            if (_trayClickThroughItem != null) _trayClickThroughItem.Checked = enable;
            if (enable && _trayIcon != null)
            {
                _trayIcon.ShowBalloonTip(2500, "Reze Desktop Pet",
                    "Đã bật xuyên chuột! Click vào icon Reze ở khay hệ thống khi muốn tương tác lại nhé.",
                    WinForms.ToolTipIcon.Info);
            }
        }

        // ====================================================================
        // SYSTEM TRAY ICON (NOTIFYICON)
        // ====================================================================
        private void SetupSystemTray()
        {
            _trayIcon = new WinForms.NotifyIcon();
            string icoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "model", "reze_icon.ico");
            if (File.Exists(icoPath))
            {
                try { _trayIcon.Icon = new System.Drawing.Icon(icoPath); }
                catch { _trayIcon.Icon = System.Drawing.SystemIcons.Application; }
            }
            else
            {
                _trayIcon.Icon = System.Drawing.SystemIcons.Application;
            }

            _trayIcon.Visible = true;
            UpdateTrayTooltip();

            WinForms.ContextMenuStrip trayMenu = new WinForms.ContextMenuStrip();
            trayMenu.Items.Add("⚙️ Cài đặt thời gian Nghỉ ngơi & Uống nước...", null, (s, e) => Dispatcher.Invoke(new Action(OpenSettingsDialog)));
            trayMenu.Items.Add("💧 Đã uống 1 ly nước (+1)", null, (s, e) => Dispatcher.Invoke(new Action(OnConfirmDrankWater)));
            trayMenu.Items.Add("🧘 Đã đứng dậy nghỉ ngơi (Reset giờ ngồi)", null, (s, e) => Dispatcher.Invoke(new Action(OnConfirmTookBreak)));
            trayMenu.Items.Add(new WinForms.ToolStripSeparator());

            _trayClickThroughItem = new WinForms.ToolStripMenuItem("Chế độ xuyên chuột (Click-through)");
            _trayClickThroughItem.Click += (s, e) => Dispatcher.Invoke(new Action(() => SetClickThrough(!_clickThroughMode)));
            trayMenu.Items.Add(_trayClickThroughItem);

            trayMenu.Items.Add("Đưa Reze về góc phải màn hình", null, (s, e) => Dispatcher.Invoke(new Action(() =>
            {
                SetClickThrough(false);
                Rect work = SystemParameters.WorkArea;
                Left = work.Right - Width - 36;
                Top = GetGroundTop();
            })));

            trayMenu.Items.Add("💥 Test hóa Bomb Devil", null, (s, e) => Dispatcher.Invoke(new Action(TriggerBombDevilAlert)));
            trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            trayMenu.Items.Add("❌ Thoát Reze Desktop Pet", null, (s, e) => Dispatcher.Invoke(new Action(() => Application.Current.Shutdown())));

            _trayIcon.ContextMenuStrip = trayMenu;
            _trayIcon.DoubleClick += (s, e) => Dispatcher.Invoke(new Action(() =>
            {
                if (_clickThroughMode) SetClickThrough(false);
                OpenSettingsDialog();
            }));
        }

        private void UpdateTrayTooltip()
        {
            if (_trayIcon == null) return;
            string tip = string.Format("Reze Pet | Làm: {0} | Ngồi: {1}p/{2}p | Nước: {3}/{4}",
                FormatDurationShort(_settings.TodayWorkSeconds),
                _continuousSitSeconds / 60,
                _settings.BreakIntervalMinutes,
                _settings.TodayWaterCups,
                _settings.DailyWaterGoal);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;
        }

        public int LoadedSpriteCount { get { return _sprites.Count; } }

        public void CleanupForSelfTest()
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }
    }

    public static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                PetSettings st = PetSettings.Load();
                double idle = NativeMethods.GetSystemIdleSeconds();
                PetWindow testWin = new PetWindow();
                SettingsWindow sw = new SettingsWindow(st, 120, null, null);
                int count = testWin.LoadedSpriteCount;
                testWin.CleanupForSelfTest();
                Console.WriteLine("SELF_TEST_OK sprites=" + count + " idleSec=" + idle.ToString("F1") + " waterMin=" + st.WaterIntervalMinutes + " breakMin=" + st.BreakIntervalMinutes);
                if (count < 12) Environment.Exit(2);
                return;
            }

            if (args != null && args.Length > 0 && args[0] == "--smoke-render")
            {
                Application smokeApp = new Application();
                PetWindow smokeWin = new PetWindow();
                DispatcherTimer t1 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                int step = 0;
                t1.Tick += (s, e) =>
                {
                    step++;
                    if (step == 1) smokeWin.TriggerWaterAlert();
                    else if (step == 2) smokeWin.TriggerBombDevilAlert();
                    else if (step == 3)
                    {
                        t1.Stop();
                        Console.WriteLine("SMOKE_RENDER_OK");
                        smokeWin.Close();
                    }
                };
                t1.Start();
                smokeApp.Run(smokeWin);
                return;
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Local\\RezeDesktopPet_25D_SingleInstance", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("Reze Desktop Pet đang chạy trên màn hình hoặc dưới khay hệ thống (góc phải Taskbar) rồi nhé!",
                    "Reze Desktop Pet", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            PetWindow win = new PetWindow();
            app.MainWindow = win;
            app.Run(win);
        }
    }
}
