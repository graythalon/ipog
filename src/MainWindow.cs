using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using PodFlow.Models;
using PodFlow.Database;
using PodFlow.Storage;
using PodFlow.Converter;
using PodFlow.UI;
using Path = System.Windows.Shapes.Path;

namespace PodFlow
{
    public class MainWindow : Window
    {
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

        private ThemeManager _tm = ThemeManager.Instance;
        private string _appRootDir;

        // Device & Library state
        private List<IpodDevice> _devices = new List<IpodDevice>();
        private IpodDevice _currentIpod = null;
        private ParsedItunesDb _currentDbMeta = null;
        private List<TrackItem> _library = new List<TrackItem>();
        private List<IpodRawFileEntry> _rawFiles = new List<IpodRawFileEntry>();

        private ObservableCollection<TrackItem> _musicViewItems = new ObservableCollection<TrackItem>();
        private ObservableCollection<TrackItem> _videoViewItems = new ObservableCollection<TrackItem>();
        private ObservableCollection<IpodRawFileEntry> _rawFileViewItems = new ObservableCollection<IpodRawFileEntry>();

        // Navigation
        private string _activeView = "music";
        private Dictionary<string, Border> _navItems = new Dictionary<string, Border>();
        private Dictionary<string, Path> _navIcons = new Dictionary<string, Path>();
        private Dictionary<string, TextBlock> _navLabels = new Dictionary<string, TextBlock>();
        private Dictionary<string, TextBlock> _navBadges = new Dictionary<string, TextBlock>();
        private Dictionary<string, FrameworkElement> _viewPanels = new Dictionary<string, FrameworkElement>();

        // Title bar & Sidebar controls
        private Path _themeToggleIcon;
        private ComboBox _deviceCombo;
        private Ellipse _deviceStatusDot;
        private TextBlock _storageText;
        private ProgressBar _storageBar;
        private TextBlock _musicBadge;
        private TextBlock _videoBadge;
        private TextBlock _artworkBadge;
        private TextBlock _filesBadge;

        // Global async job bar & drag-drop overlay
        private Border _jobBanner;
        private TextBlock _jobTitleText;
        private TextBlock _jobDetailText;
        private ProgressBar _jobProgressBar;
        private Border _dropOverlay;
        private Border _toastBorder;
        private TextBlock _toastText;
        private DispatcherTimer _toastTimer;
        private DispatcherTimer _usbDebounceTimer;
        private bool _isBusy = false;
        private CancellationTokenSource _jobCts;

        // Music / Video / Files Views
        private TextBox _musicSearchBox;
        private ListBox _musicListBox;
        private Border _musicEmptyState;

        private TextBox _videoSearchBox;
        private ListBox _videoListBox;
        private Border _videoEmptyState;
        private string _activeVideoCategoryFilter = "all";
        private Dictionary<string, Button> _videoCategoryFilterBtns = new Dictionary<string, Button>();
        private Dictionary<string, TextBlock> _videoCategoryFilterLabels = new Dictionary<string, TextBlock>();

        private TextBox _filesSearchBox;
        private ListBox _filesListBox;
        private Border _filesEmptyState;

        // Artwork Review View
        private class ArtworkCardRefs
        {
            public Border CardBorder;
            public Border CoverBorder;
            public Path PlaceholderIcon;
            public Border StatusPill;
            public TextBlock StatusPillText;
            public Button ApproveBtn;
            public Path ApproveIcon;
        }
        private List<AlbumArtGroup> _artworkGroups = new List<AlbumArtGroup>();
        private Dictionary<string, ArtworkCardRefs> _artworkCardMap = new Dictionary<string, ArtworkCardRefs>();
        private TextBox _artworkSearchBox;
        private Button _artworkFilterMissingBtn;
        private Button _artworkFilterVideosBtn;
        private Button _artworkFetchAllBtn;
        private Button _artworkApplyBtn;
        private TextBlock _artworkApplyLabel;
        private WrapPanel _artworkWrapPanel;
        private Border _artworkEmptyState;
        private bool _artworkMissingOnly = false;
        private bool _artworkVideosOnly = false;
        private bool _isFetchingArtwork = false;

        // Visual Cover Picker Modal
        private Border _coverPickerOverlay;
        private TextBlock _coverPickerSubtitle;
        private TextBox _coverPickerSearchBox;
        private Button _coverPickerGrabFrameBtn;
        private WrapPanel _coverPickerResultsWrap;
        private TextBlock _coverPickerStatusText;
        private AlbumArtGroup _coverPickerTargetGroup = null;
        private TrackItem _coverPickerTargetTrack = null;
        private int _coverPickerFrameStep = 0;
        private CancellationTokenSource _coverPickerCts = null;

        // Converter View
        private Border _transcodeDropzone;
        private TextBlock _transcodeFileText;
        private ComboBox _transcodePresetCombo;
        private ComboBox _transcodeCategoryCombo;
        private TextBox _transcodeTitleInput;
        private TextBox _transcodeArtistInput;
        private Grid _transcodeTvRow;
        private TextBox _transcodeShowInput;
        private TextBox _transcodeSeasonInput;
        private TextBox _transcodeEpisodeInput;
        private Border _transcodeArtPreviewBorder;
        private Path _transcodeArtPlaceholder;
        private TextBlock _transcodeArtStatusText;
        private byte[] _transcodeCustomArtBytes = null;
        private CheckBox _transcodeAutoTransferCheck;
        private Button _transcodeStartBtn;
        private string _selectedVideoPath = null;
        private VideoConverter _activeConverter = null;

        // Modals
        private Border _editModalOverlay;
        private TrackItem _editingTrack = null;
        private TextBlock _editFileReadonly;
        private TextBox _editTitleBox;
        private TextBox _editArtistBox;
        private TextBox _editAlbumBox;
        private TextBox _editGenreBox;
        private ComboBox _editCategoryCombo;
        private Grid _editTvRow;
        private TextBox _editTvShowBox;
        private TextBox _editSeasonBox;
        private TextBox _editEpisodeBox;
        private Button _editGrabFrameBtn;
        private Border _editArtPreviewBorder;
        private Path _editArtPlaceholderIcon;
        private byte[] _editPendingArtBytes = null;
        private bool _editArtCleared = false;
        private int _editFrameCaptureStep = 0;

        private Border _repairModalOverlay;
        private TextBlock _repairDeviceLabel;
        private Ellipse _repairStatusDot;
        private TextBlock _repairStatusLabel;
        private TextBox _repairGuidInput;
        private Button _repairRestoreBtn;

        // Persistent Media Player (always active across tabs)
        private Border _videoStageDrawer;
        private TextBlock _videoStageTitle;
        private Path _videoStagePlayIcon;
        private Border _videoPausedBadge;
        private MediaElement _mediaPlayer;
        private DispatcherTimer _playerTimer;
        private TrackItem _currentPlayingTrack = null;
        private bool _isPlaying = false;
        private Border _playerArtBorder;
        private Path _playerArtPlaceholder;
        private TextBlock _playerTitle;
        private TextBlock _playerArtist;
        private Path _playerPlayIcon;
        private Slider _playerScrubber;
        private TextBlock _playerTimeCurr;
        private TextBlock _playerTimeTotal;
        private Slider _playerVolume;

        public MainWindow()
        {
            _appRootDir = AppDomain.CurrentDomain.BaseDirectory;

            Title = "PodFlow";
            Width = 1140;
            Height = 740;
            MinWidth = 880;
            MinHeight = 580;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            Background = _tm.BaseBackground;
            FontFamily = new FontFamily("Segoe UI");
            AllowDrop = true;

            BitmapImage appIcon = ModernControls.LoadAppIconImage(_appRootDir);
            if (appIcon != null) Icon = appIcon;

            WindowChrome chrome = new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0)
            };
            WindowChrome.SetWindowChrome(this, chrome);

            ModernControls.ApplyModernScrollBarStyle(this);

            _playerTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _playerTimer.Tick += OnPlayerTimerTick;

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); if (_toastBorder != null) _toastBorder.Visibility = Visibility.Collapsed; };

            _usbDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            _usbDebounceTimer.Tick += (s, e) => { _usbDebounceTimer.Stop(); if (!_isBusy) RefreshDevices(); };

            _tm.ThemeChanged += (s, e) => RefreshThemeVisuals();

            PreviewDragOver += OnWindowDragOver;
            PreviewDragLeave += (s, e) => { if (_dropOverlay != null) _dropOverlay.Visibility = Visibility.Collapsed; };
            Drop += OnWindowDrop;
            PreviewKeyDown += OnWindowPreviewKeyDown;

            BuildUI(appIcon);

            Loaded += (s, e) => RefreshDevices();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            HwndSource src = PresentationSource.FromVisual(this) as HwndSource;
            if (src != null)
            {
                src.AddHook(WndProcHook);
            }
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_DEVICECHANGE)
            {
                int ev = wParam.ToInt32();
                if (ev == DBT_DEVICEARRIVAL || ev == DBT_DEVICEREMOVECOMPLETE)
                {
                    _usbDebounceTimer.Stop();
                    _usbDebounceTimer.Start();
                }
            }
            return IntPtr.Zero;
        }

        private void BuildUI(BitmapImage appIcon)
        {
            Border windowBorder = new Border
            {
                BorderThickness = new Thickness(1),
                SnapsToDevicePixels = true
            };
            windowBorder.SetBinding(Border.BackgroundProperty, new Binding("BaseBackground") { Source = _tm });
            windowBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid masterLayer = new Grid();

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) }); // Title bar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(66) }); // Player bar

            Border titleBar = BuildTitleBar(appIcon);
            Grid.SetRow(titleBar, 0);
            rootGrid.Children.Add(titleBar);

            Grid bodyGrid = new Grid();
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(224) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 0);
            bodyGrid.Children.Add(sidebar);

            Grid contentStack = BuildMainContentArea();
            Grid.SetColumn(contentStack, 1);
            bodyGrid.Children.Add(contentStack);

            Grid.SetRow(bodyGrid, 1);
            rootGrid.Children.Add(bodyGrid);

            Border bottomPlayer = BuildBottomPlayer();
            Grid.SetRow(bottomPlayer, 2);
            rootGrid.Children.Add(bottomPlayer);

            masterLayer.Children.Add(rootGrid);

            // Toast notification pill (bottom-right above player)
            _toastBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 8, 14, 8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 20, 80),
                Visibility = Visibility.Collapsed
            };
            _toastBorder.SetBinding(Border.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
            _toastBorder.SetBinding(Border.BorderBrushProperty, new Binding("AccentBrush") { Source = _tm });
            _toastText = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold };
            _toastText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            _toastBorder.Child = _toastText;
            masterLayer.Children.Add(_toastBorder);

            // Drag & Drop Overlay
            _dropOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(175, 10, 14, 22)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(14),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _dropOverlay.SetBinding(Border.BorderBrushProperty, new Binding("AccentBrush") { Source = _tm });
            StackPanel dropMsg = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            dropMsg.Children.Add(ModernControls.CreateVectorIcon(ModernControls.GeomPlus, 32, Brushes.White));
            dropMsg.Children.Add(new TextBlock
            {
                Text = "Drop files to transfer to iPod",
                Foreground = Brushes.White,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 0)
            });
            _dropOverlay.Child = dropMsg;
            masterLayer.Children.Add(_dropOverlay);

            // Modals
            _editModalOverlay = BuildEditMetadataModal();
            masterLayer.Children.Add(_editModalOverlay);

            _repairModalOverlay = BuildRepairModal();
            masterLayer.Children.Add(_repairModalOverlay);

            _coverPickerOverlay = BuildCoverPickerModal();
            masterLayer.Children.Add(_coverPickerOverlay);

            windowBorder.Child = masterLayer;
            Content = windowBorder;
        }

        private Border BuildTitleBar(BitmapImage appIcon)
        {
            Border bar = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 0, 8, 0)
            };
            bar.SetBinding(Border.BackgroundProperty, new Binding("SidebarBackground") { Source = _tm });
            bar.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            bar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                    WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                else if (e.LeftButton == MouseButtonState.Pressed)
                    try { DragMove(); } catch { }
            };

            DockPanel dp = new DockPanel();

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (appIcon != null)
            {
                Image img = new Image
                {
                    Source = appIcon,
                    Width = 22,
                    Height = 22,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                left.Children.Add(img);
            }
            else
            {
                Border fallback = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(6),
                    Margin = new Thickness(0, 0, 8, 0),
                    Child = ModernControls.CreateVectorIcon(ModernControls.GeomIpod, 13, Brushes.White)
                };
                fallback.SetBinding(Border.BackgroundProperty, new Binding("AccentBrush") { Source = _tm });
                left.Children.Add(fallback);
            }

            TextBlock titleTxt = new TextBlock
            {
                Text = "PodFlow",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleTxt.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            left.Children.Add(titleTxt);
            DockPanel.SetDock(left, Dock.Left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };

            _themeToggleIcon = ModernControls.CreateVectorIcon(_tm.IsLightTheme ? ModernControls.GeomMoon : ModernControls.GeomSun, 14, null, "TextSecondary");
            Button themeBtn = new Button
            {
                Content = _themeToggleIcon,
                Width = 32,
                Height = 26,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Switch Light / Dark",
                Margin = new Thickness(0, 0, 8, 0)
            };
            ControlTemplate tbTpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory tbBd = new FrameworkElementFactory(typeof(Border));
            tbBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            tbBd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory tbCp = new FrameworkElementFactory(typeof(ContentPresenter));
            tbCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            tbCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            tbBd.AppendChild(tbCp);
            tbTpl.VisualTree = tbBd;
            themeBtn.Template = tbTpl;
            themeBtn.MouseEnter += (s, e) => themeBtn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceHover") { Source = _tm });
            themeBtn.MouseLeave += (s, e) => themeBtn.Background = Brushes.Transparent;
            themeBtn.Click += (s, e) => _tm.SetTheme(_tm.IsLightTheme ? "dark" : "light");
            right.Children.Add(themeBtn);

            right.Children.Add(CreateCaptionBtn("-", (s, e) => WindowState = WindowState.Minimized, false));
            right.Children.Add(CreateCaptionBtn("▢", (s, e) => WindowState = (WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized), false));
            right.Children.Add(CreateCaptionBtn("✕", (s, e) => Close(), true));
            DockPanel.SetDock(right, Dock.Right);

            dp.Children.Add(right);
            dp.Children.Add(left);
            bar.Child = dp;
            return bar;
        }

        private Button CreateCaptionBtn(string symbol, RoutedEventHandler onClick, bool isClose)
        {
            Button btn = new Button
            {
                Content = symbol,
                Width = 34,
                Height = 26,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                Margin = new Thickness(2, 0, 0, 0)
            };
            btn.SetBinding(Button.ForegroundProperty, new Binding("TextMuted") { Source = _tm });

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;

            btn.MouseEnter += (s, e) =>
            {
                btn.Background = isClose ? _tm.DangerBrush : _tm.SurfaceHover;
                btn.Foreground = Brushes.White;
            };
            btn.MouseLeave += (s, e) =>
            {
                btn.Background = Brushes.Transparent;
                btn.SetBinding(Button.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            };
            btn.Click += onClick;
            return btn;
        }

        private Border BuildSidebar()
        {
            Border sidebar = new Border
            {
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(12, 14, 12, 14)
            };
            sidebar.SetBinding(Border.BackgroundProperty, new Binding("SidebarBackground") { Source = _tm });
            sidebar.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Device card
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Nav
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Theme strip

            // 1. Compact Device Card
            Border devCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 16)
            };
            devCard.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            devCard.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            StackPanel devStack = new StackPanel();

            Grid comboRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            comboRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            comboRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            comboRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _deviceCombo = ModernControls.CreateModernComboBox(32);
            _deviceCombo.SelectionChanged += (s, e) =>
            {
                IpodDevice dev = _deviceCombo.SelectedItem as IpodDevice;
                if (dev != null) SelectDeviceAsync(dev);
            };
            Grid.SetColumn(_deviceCombo, 0);
            comboRow.Children.Add(_deviceCombo);

            Button refreshBtn = ModernControls.CreateIconButton(ModernControls.GeomRefresh, "Rescan USB Drives", (s, e) => RefreshDevices(), false, false, 30);
            Grid.SetColumn(refreshBtn, 2);
            comboRow.Children.Add(refreshBtn);
            devStack.Children.Add(comboRow);

            // Storage & status dot
            DockPanel stRow = new DockPanel { Margin = new Thickness(2, 0, 2, 5) };
            _deviceStatusDot = new Ellipse { Width = 7, Height = 7, Fill = _tm.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            DockPanel.SetDock(_deviceStatusDot, Dock.Left);
            _storageText = new TextBlock { Text = "No iPod", FontSize = 11, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            _storageText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
            stRow.Children.Add(_deviceStatusDot);
            stRow.Children.Add(_storageText);
            devStack.Children.Add(stRow);

            _storageBar = ModernControls.CreateModernProgressBar(5, 0);
            _storageBar.Margin = new Thickness(0, 0, 0, 10);
            devStack.Children.Add(_storageBar);

            // 3 compact action buttons: Open, Repair, Eject
            Grid actionRow = new Grid();
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button openBtn = ModernControls.CreateSecondaryButton("Open", OnChooseCustomFolder);
            openBtn.Padding = new Thickness(6, 5, 6, 5);
            openBtn.ToolTip = "Select iPod Drive or Folder";
            Grid.SetColumn(openBtn, 0);
            actionRow.Children.Add(openBtn);

            Button repairBtn = ModernControls.CreateSecondaryButton("Repair", (s, e) => OpenRepairModal());
            repairBtn.Padding = new Thickness(6, 5, 6, 5);
            repairBtn.ToolTip = "Rebuild Signed Database / Restore Backup";
            Grid.SetColumn(repairBtn, 2);
            actionRow.Children.Add(repairBtn);

            Button ejectBtn = ModernControls.CreateIconButton(ModernControls.GeomEject, "Safely Eject iPod", OnSafeEjectClicked, false, false, 28);
            Grid.SetColumn(ejectBtn, 4);
            actionRow.Children.Add(ejectBtn);

            devStack.Children.Add(actionRow);
            devCard.Child = devStack;
            Grid.SetRow(devCard, 0);
            grid.Children.Add(devCard);

            // 2. Navigation (5 clean items)
            StackPanel navStack = new StackPanel();
            TextBlock dummy;
            navStack.Children.Add(CreateNavRow("music", "Music", ModernControls.GeomMusic, out _musicBadge, true));
            navStack.Children.Add(CreateNavRow("video", "Videos", ModernControls.GeomVideo, out _videoBadge, true));
            navStack.Children.Add(CreateNavRow("artwork", "Artwork", ModernControls.GeomImage, out _artworkBadge, true));
            navStack.Children.Add(CreateNavRow("files", "Files", ModernControls.GeomFolder, out _filesBadge, true));
            navStack.Children.Add(CreateNavRow("converter", "Convert", ModernControls.GeomBolt, out dummy, false));
            Grid.SetRow(navStack, 1);
            grid.Children.Add(navStack);

            // 3. Compact Theme + Accent Swatches (zero header clutter)
            StackPanel themeStrip = new StackPanel();

            Border sep = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 10) };
            sep.SetBinding(Border.BackgroundProperty, new Binding("BorderBrush") { Source = _tm });
            themeStrip.Children.Add(sep);

            StackPanel themeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
            themeRow.Children.Add(CreateThemeDot("#161B26", "#334155", "dark", "Dark"));
            themeRow.Children.Add(CreateThemeDot("#F8FAFC", "#CBD5E1", "light", "Light"));
            themeRow.Children.Add(CreateThemeDot("#000000", "#3F3F46", "oled", "OLED"));
            themeRow.Children.Add(CreateThemeDot("#D8DFE8", "#94A3B8", "silver", "Classic Silver"));
            themeRow.Children.Add(CreateThemeDot("#141418", "#EF4444", "u2", "U2 Edition"));
            themeRow.Children.Add(CreateThemeDot("#0C221A", "#10B981", "emerald", "Forest"));
            themeStrip.Children.Add(themeRow);

            StackPanel accentRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            accentRow.Children.Add(CreateAccentDot("#0EA5E9", "blue", "Sky Blue"));
            accentRow.Children.Add(CreateAccentDot("#EF4444", "red", "Red"));
            accentRow.Children.Add(CreateAccentDot("#F97316", "orange", "Orange"));
            accentRow.Children.Add(CreateAccentDot("#10B981", "green", "Emerald"));
            accentRow.Children.Add(CreateAccentDot("#8B5CF6", "purple", "Violet"));
            accentRow.Children.Add(CreateAccentDot("#F59E0B", "gold", "Amber"));
            themeStrip.Children.Add(accentRow);

            Grid.SetRow(themeStrip, 2);
            grid.Children.Add(themeStrip);

            sidebar.Child = grid;
            return sidebar;
        }

        private Border CreateNavRow(string viewKey, string label, string iconGeom, out TextBlock badgeOut, bool showBadge)
        {
            Border row = new Border
            {
                Height = 38,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };

            DockPanel dp = new DockPanel { LastChildFill = true };
            Path icon = ModernControls.CreateVectorIcon(iconGeom, 15, null, "TextMuted");
            icon.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(icon, Dock.Left);
            dp.Children.Add(icon);

            badgeOut = new TextBlock
            {
                Text = "0",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            badgeOut.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });

            if (showBadge)
            {
                DockPanel.SetDock(badgeOut, Dock.Right);
                dp.Children.Add(badgeOut);
            }

            TextBlock lbl = new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            lbl.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
            dp.Children.Add(lbl);

            row.Child = dp;
            _navItems[viewKey] = row;
            _navIcons[viewKey] = icon;
            _navLabels[viewKey] = lbl;
            _navBadges[viewKey] = badgeOut;

            row.MouseEnter += (s, e) => { if (_activeView != viewKey) row.Background = _tm.SurfaceHover; };
            row.MouseLeave += (s, e) => { if (_activeView != viewKey) row.Background = Brushes.Transparent; };
            row.MouseLeftButtonDown += (s, e) => SwitchView(viewKey);

            return row;
        }

        private Border CreateThemeDot(string fillHex, string borderHex, string themeKey, string tooltip)
        {
            Border b = new Border
            {
                Width = 22,
                Height = 16,
                CornerRadius = new CornerRadius(5),
                Background = (SolidColorBrush)new BrushConverter().ConvertFromString(fillHex),
                BorderBrush = (SolidColorBrush)new BrushConverter().ConvertFromString(borderHex),
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(3, 0, 3, 0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            b.MouseLeftButtonDown += (s, e) => _tm.SetTheme(themeKey);
            return b;
        }

        private Border CreateAccentDot(string hex, string accentKey, string tooltip)
        {
            Border dot = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                Background = (SolidColorBrush)new BrushConverter().ConvertFromString(hex),
                Margin = new Thickness(5, 0, 5, 0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            dot.MouseLeftButtonDown += (s, e) => _tm.SetAccent(accentKey);
            return dot;
        }

        private Grid BuildMainContentArea()
        {
            Grid wrapper = new Grid { Margin = new Thickness(18, 14, 18, 14) };
            wrapper.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Job banner
            wrapper.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Persistent video player drawer
            wrapper.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Active view

            // 1. Live Async Job Progress Banner (hidden when idle)
            _jobBanner = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            _jobBanner.SetBinding(Border.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
            _jobBanner.SetBinding(Border.BorderBrushProperty, new Binding("AccentBrush") { Source = _tm });

            DockPanel jobDp = new DockPanel();
            Button cancelJobBtn = ModernControls.CreateIconButton(ModernControls.GeomClose, "Cancel", (s, e) => CancelActiveJob(), false, true, 26);
            cancelJobBtn.Margin = new Thickness(12, 0, 0, 0);
            DockPanel.SetDock(cancelJobBtn, Dock.Right);
            jobDp.Children.Add(cancelJobBtn);

            StackPanel jobTextStack = new StackPanel();
            DockPanel topLine = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            _jobTitleText = new TextBlock { Text = "Working...", FontSize = 12, FontWeight = FontWeights.SemiBold };
            _jobTitleText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            _jobDetailText = new TextBlock { Text = "", FontSize = 11 };
            _jobDetailText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            DockPanel.SetDock(_jobTitleText, Dock.Left);
            DockPanel.SetDock(_jobDetailText, Dock.Right);
            topLine.Children.Add(_jobDetailText);
            topLine.Children.Add(_jobTitleText);
            jobTextStack.Children.Add(topLine);

            _jobProgressBar = ModernControls.CreateModernProgressBar(6, 0);
            jobTextStack.Children.Add(_jobProgressBar);
            jobDp.Children.Add(jobTextStack);

            _jobBanner.Child = jobDp;
            Grid.SetRow(_jobBanner, 0);
            wrapper.Children.Add(_jobBanner);

            // 2. Persistent MediaElement Drawer (Height 0 for audio, expands cleanly for video!)
            _videoStageDrawer = new Border
            {
                Height = 0,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(0),
                Background = Brushes.Black,
                Margin = new Thickness(0),
                ClipToBounds = true
            };
            _videoStageDrawer.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid stageGrid = new Grid { Background = Brushes.Black };
            _mediaPlayer = new MediaElement
            {
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Manual,
                Stretch = Stretch.Uniform,
                Cursor = Cursors.Hand
            };
            _mediaPlayer.MediaOpened += (s, e) =>
            {
                if (_mediaPlayer.NaturalDuration.HasTimeSpan)
                {
                    TimeSpan ts = _mediaPlayer.NaturalDuration.TimeSpan;
                    _playerScrubber.Maximum = Math.Max(1, ts.TotalSeconds);
                    _playerTimeTotal.Text = FormatTime(ts);
                }
            };
            _mediaPlayer.MediaFailed += (s, e) =>
            {
                string msg = (e != null && e.ErrorException != null) ? e.ErrorException.Message : "Unsupported media format";
                StopPlayback();
                ShowToast("Playback failed: " + msg);
            };
            _mediaPlayer.MediaEnded += (s, e) => StopPlayback();
            _mediaPlayer.MouseLeftButtonDown += (s, e) => TogglePlay();
            stageGrid.Children.Add(_mediaPlayer);

            // Centered Paused indicator (click anywhere on video to resume)
            _videoPausedBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(180, 12, 16, 24)),
                CornerRadius = new CornerRadius(24),
                Width = 48,
                Height = 48,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                Child = ModernControls.CreateVectorIcon(ModernControls.GeomPlay, 20, Brushes.White)
            };
            _videoPausedBadge.MouseLeftButtonDown += (s, e) => TogglePlay();
            stageGrid.Children.Add(_videoPausedBadge);

            DockPanel stageHeader = new DockPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10) };
            Border titlePill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(185, 12, 16, 24)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            _videoStageTitle = new TextBlock { Text = "", Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.SemiBold };
            titlePill.Child = _videoStageTitle;
            DockPanel.SetDock(titlePill, Dock.Left);

            // Video overlay playback controls: Play/Pause · Stop · Close (Close stops playback & frees file handle!)
            StackPanel stageCtrls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _videoStagePlayIcon = ModernControls.CreateVectorIcon(ModernControls.GeomPause, 12, Brushes.White);
            Button stagePlayBtn = CreateOverlayControlBtn(_videoStagePlayIcon, "Play / Pause (Space)", (s, e) => TogglePlay());
            stagePlayBtn.Margin = new Thickness(0, 0, 6, 0);
            stageCtrls.Children.Add(stagePlayBtn);

            Button stageStopBtn = CreateOverlayControlBtn(ModernControls.CreateVectorIcon(ModernControls.GeomStop, 11, Brushes.White), "Stop Video", (s, e) => StopPlayback());
            stageStopBtn.Margin = new Thickness(0, 0, 6, 0);
            stageCtrls.Children.Add(stageStopBtn);

            Button hideVidBtn = CreateOverlayControlBtn(ModernControls.CreateVectorIcon(ModernControls.GeomClose, 12, Brushes.White), "Stop & Close Video (Esc)", (s, e) => StopPlayback());
            stageCtrls.Children.Add(hideVidBtn);

            DockPanel.SetDock(stageCtrls, Dock.Right);
            stageHeader.Children.Add(stageCtrls);
            stageHeader.Children.Add(titlePill);
            stageGrid.Children.Add(stageHeader);

            _videoStageDrawer.Child = stageGrid;
            Grid.SetRow(_videoStageDrawer, 1);
            wrapper.Children.Add(_videoStageDrawer);

            // 3. View Panels
            Grid viewsContainer = new Grid();
            _viewPanels["music"] = BuildMusicView();
            _viewPanels["video"] = BuildVideoView();
            _viewPanels["artwork"] = BuildArtworkView();
            _viewPanels["files"] = BuildFilesView();
            _viewPanels["converter"] = BuildConverterView();

            foreach (var panel in _viewPanels.Values)
            {
                panel.Visibility = Visibility.Collapsed;
                viewsContainer.Children.Add(panel);
            }

            Grid.SetRow(viewsContainer, 2);
            wrapper.Children.Add(viewsContainer);

            SwitchView("music");
            return wrapper;
        }

        private Button CreateOverlayControlBtn(UIElement icon, string tooltip, RoutedEventHandler onClick)
        {
            SolidColorBrush normalBg = new SolidColorBrush(Color.FromArgb(190, 15, 23, 42));
            SolidColorBrush hoverBg = new SolidColorBrush(Color.FromArgb(235, 30, 41, 59));
            Button btn = new Button
            {
                Content = icon,
                Width = 28,
                Height = 28,
                Background = normalBg,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.MouseEnter += (s, e) => btn.Background = hoverBg;
            btn.MouseLeave += (s, e) => btn.Background = normalBg;
            btn.Click += onClick;
            return btn;
        }

        private void ExpandVideoDrawer(string title)
        {
            _videoStageTitle.Text = title ?? "";
            _videoStageDrawer.Height = 230;
            _videoStageDrawer.BorderThickness = new Thickness(1);
            _videoStageDrawer.Margin = new Thickness(0, 0, 0, 12);
        }

        private void CollapseVideoDrawer()
        {
            _videoStageDrawer.Height = 0;
            _videoStageDrawer.BorderThickness = new Thickness(0);
            _videoStageDrawer.Margin = new Thickness(0);
        }

        // ======================= 1. MUSIC VIEW =======================
        private FrameworkElement BuildMusicView()
        {
            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            Border search = ModernControls.CreateModernSearchBox("Search music...", out _musicSearchBox, 280);
            search.HorizontalAlignment = HorizontalAlignment.Left;
            _musicSearchBox.TextChanged += (s, e) => ApplyFilters();
            DockPanel.SetDock(search, Dock.Left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal };
            Button addBtn = ModernControls.CreatePrimaryButton("Add Music", OnAddMusicClicked, ModernControls.GeomPlus);
            Button exportBtn = ModernControls.CreateSecondaryButton("Export", OnExportLibraryClicked, ModernControls.GeomDownload);
            exportBtn.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(addBtn);
            right.Children.Add(exportBtn);
            DockPanel.SetDock(right, Dock.Right);

            header.Children.Add(right);
            header.Children.Add(search);
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            Border tableCard = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
            tableCard.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            tableCard.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid tableGrid = new Grid();
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border colHeader = BuildMusicColumnHeader();
            Grid.SetRow(colHeader, 0);
            tableGrid.Children.Add(colHeader);

            _musicListBox = ModernControls.CreateVirtualizedTableListBox();
            _musicListBox.ItemsSource = _musicViewItems;
            _musicListBox.ItemTemplate = BuildTrackItemTemplate(false);
            _musicListBox.MouseDoubleClick += (s, e) =>
            {
                TrackItem item = _musicListBox.SelectedItem as TrackItem;
                if (item != null) PlayTrack(item);
            };
            Grid.SetRow(_musicListBox, 1);
            tableGrid.Children.Add(_musicListBox);

            _musicEmptyState = BuildEmptyOverlay("Connect your iPod", "Open Drive / Folder", OnChooseCustomFolder);
            Grid.SetRow(_musicEmptyState, 1);
            tableGrid.Children.Add(_musicEmptyState);

            tableCard.Child = tableGrid;
            Grid.SetRow(tableCard, 1);
            grid.Children.Add(tableCard);

            return grid;
        }

        // ======================= 2. VIDEOS VIEW =======================
        private FrameworkElement BuildVideoView()
        {
            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            Border search = ModernControls.CreateModernSearchBox("Search videos...", out _videoSearchBox, 260);
            search.HorizontalAlignment = HorizontalAlignment.Left;
            _videoSearchBox.TextChanged += (s, e) => ApplyFilters();
            DockPanel.SetDock(search, Dock.Left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal };
            Button addBtn = ModernControls.CreatePrimaryButton("Add Video", OnQuickConvertAndTransferVideoClicked, ModernControls.GeomPlus);
            Button exportBtn = ModernControls.CreateSecondaryButton("Export", OnExportLibraryClicked, ModernControls.GeomDownload);
            exportBtn.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(addBtn);
            right.Children.Add(exportBtn);
            DockPanel.SetDock(right, Dock.Right);

            header.Children.Add(right);
            header.Children.Add(search);
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // Native iPod Video Category Filter Bar (All / Movies / TV Shows / Music Videos / Video Podcasts)
            StackPanel catBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            _videoCategoryFilterBtns.Clear();
            _videoCategoryFilterLabels.Clear();
            AddVideoCategoryPill(catBar, "all", "All");
            AddVideoCategoryPill(catBar, "movie", "Movies");
            AddVideoCategoryPill(catBar, "tvshow", "TV Shows");
            AddVideoCategoryPill(catBar, "musicvideo", "Music Videos");
            AddVideoCategoryPill(catBar, "videopodcast", "Video Podcasts");
            UpdateVideoCategoryPillStyles();
            Grid.SetRow(catBar, 1);
            grid.Children.Add(catBar);

            Border tableCard = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
            tableCard.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            tableCard.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid tableGrid = new Grid();
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border colHeader = BuildVideoColumnHeader();
            Grid.SetRow(colHeader, 0);
            tableGrid.Children.Add(colHeader);

            _videoListBox = ModernControls.CreateVirtualizedTableListBox();
            _videoListBox.ItemsSource = _videoViewItems;
            _videoListBox.ItemTemplate = BuildTrackItemTemplate(true);
            _videoListBox.MouseDoubleClick += (s, e) =>
            {
                TrackItem item = _videoListBox.SelectedItem as TrackItem;
                if (item != null) PlayTrack(item);
            };
            Grid.SetRow(_videoListBox, 1);
            tableGrid.Children.Add(_videoListBox);

            _videoEmptyState = BuildEmptyOverlay("No videos", "Add Video", OnQuickConvertAndTransferVideoClicked);
            Grid.SetRow(_videoEmptyState, 1);
            tableGrid.Children.Add(_videoEmptyState);

            tableCard.Child = tableGrid;
            Grid.SetRow(tableCard, 2);
            grid.Children.Add(tableCard);

            return grid;
        }

        private void AddVideoCategoryPill(StackPanel bar, string key, string label)
        {
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button btn = new Button
            {
                Content = tb,
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(0, 0, 6, 0),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;

            string catKey = key;
            btn.Click += (s, e) =>
            {
                _activeVideoCategoryFilter = catKey;
                UpdateVideoCategoryPillStyles();
                ApplyFilters();
            };

            _videoCategoryFilterBtns[key] = btn;
            _videoCategoryFilterLabels[key] = tb;
            bar.Children.Add(btn);
        }

        private void UpdateVideoCategoryPillStyles()
        {
            foreach (var kvp in _videoCategoryFilterBtns)
            {
                string key = kvp.Key;
                Button btn = kvp.Value;
                TextBlock tb = _videoCategoryFilterLabels[key];
                bool active = string.Equals(key, _activeVideoCategoryFilter, StringComparison.OrdinalIgnoreCase);
                if (active)
                {
                    btn.SetBinding(Button.BackgroundProperty, new Binding("AccentSoftBrush") { Source = _tm });
                    btn.SetBinding(Button.BorderBrushProperty, new Binding("AccentBrush") { Source = _tm });
                    tb.SetBinding(TextBlock.ForegroundProperty, new Binding("AccentLightBrush") { Source = _tm });
                    tb.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    btn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
                    btn.SetBinding(Button.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
                    tb.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
                    tb.FontWeight = FontWeights.Medium;
                }
            }
        }

        private void UpdateVideoCategoryCounts()
        {
            if (_videoCategoryFilterLabels == null || _videoCategoryFilterLabels.Count == 0) return;
            int all = 0, mov = 0, tv = 0, mv = 0, vpod = 0;
            foreach (TrackItem t in _library)
            {
                if (!t.IsVideo) continue;
                all++;
                string k = TrackItem.NormalizeCategoryKey(t.Category, true);
                if (k == "tvshow") tv++;
                else if (k == "musicvideo") mv++;
                else if (k == "videopodcast") vpod++;
                else mov++;
            }

            SetCatPillCount("all", "All", all);
            SetCatPillCount("movie", "Movies", mov);
            SetCatPillCount("tvshow", "TV Shows", tv);
            SetCatPillCount("musicvideo", "Music Videos", mv);
            SetCatPillCount("videopodcast", "Video Podcasts", vpod);
        }

        private void SetCatPillCount(string key, string baseLabel, int count)
        {
            TextBlock tb;
            if (_videoCategoryFilterLabels.TryGetValue(key, out tb) && tb != null)
            {
                tb.Text = count > 0 ? string.Format("{0} ({1})", baseLabel, count) : baseLabel;
            }
        }

        // ======================= 2B. ARTWORK VIEW =======================
        private FrameworkElement BuildArtworkView()
        {
            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };

            StackPanel leftBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border search = ModernControls.CreateModernSearchBox("Search albums & videos...", out _artworkSearchBox, 230);
            _artworkSearchBox.TextChanged += (s, e) => RebuildArtworkGrid();
            leftBar.Children.Add(search);

            _artworkFilterMissingBtn = ModernControls.CreateSecondaryButton("Missing Only", OnToggleMissingOnlyClicked);
            _artworkFilterMissingBtn.Margin = new Thickness(8, 0, 0, 0);
            _artworkFilterMissingBtn.ToolTip = "Show only albums & videos without artwork";
            leftBar.Children.Add(_artworkFilterMissingBtn);

            _artworkFilterVideosBtn = ModernControls.CreateSecondaryButton("Videos", OnToggleVideosOnlyArtworkClicked, ModernControls.GeomVideo);
            _artworkFilterVideosBtn.Margin = new Thickness(6, 0, 0, 0);
            _artworkFilterVideosBtn.ToolTip = "Show only videos";
            leftBar.Children.Add(_artworkFilterVideosBtn);
            DockPanel.SetDock(leftBar, Dock.Left);

            StackPanel rightBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _artworkFetchAllBtn = ModernControls.CreatePrimaryButton("Fetch Missing", OnFetchMissingArtworkClicked, ModernControls.GeomSparkles);
            _artworkFetchAllBtn.ToolTip = "Fetch covers online or capture video frames for items missing art (review before applying)";
            rightBar.Children.Add(_artworkFetchAllBtn);

            _artworkApplyBtn = CreateApplyArtworkButton();
            _artworkApplyBtn.Margin = new Thickness(8, 0, 0, 0);
            rightBar.Children.Add(_artworkApplyBtn);
            DockPanel.SetDock(rightBar, Dock.Right);

            header.Children.Add(rightBar);
            header.Children.Add(leftBar);
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            Border bodyCard = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
            bodyCard.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            bodyCard.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid bodyGrid = new Grid();
            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(14, 14, 6, 14)
            };
            _artworkWrapPanel = new WrapPanel { Orientation = Orientation.Horizontal };
            sv.Content = _artworkWrapPanel;
            bodyGrid.Children.Add(sv);

            _artworkEmptyState = BuildEmptyOverlay("No albums or videos to show", "Open Drive / Folder", OnChooseCustomFolder);
            bodyGrid.Children.Add(_artworkEmptyState);

            bodyCard.Child = bodyGrid;
            Grid.SetRow(bodyCard, 1);
            grid.Children.Add(bodyCard);

            return grid;
        }

        private Button CreateApplyArtworkButton()
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Path icon = ModernControls.CreateVectorIcon(ModernControls.GeomCheck, 13, Brushes.White);
            icon.Margin = new Thickness(0, 0, 6, 0);
            _artworkApplyLabel = new TextBlock
            {
                Text = "Apply",
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(icon);
            sp.Children.Add(_artworkApplyLabel);

            Button btn = new Button
            {
                Content = sp,
                Padding = new Thickness(14, 7, 14, 7),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                IsEnabled = false,
                Opacity = 0.45,
                ToolTip = "Save all approved covers to iPod ArtworkDB & iTunesDB"
            };
            btn.SetBinding(Button.BackgroundProperty, new Binding("SuccessBrush") { Source = _tm });

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.Click += OnApplyArtworkClicked;
            return btn;
        }

        // ======================= 3. FILES VIEW =======================
        private FrameworkElement BuildFilesView()
        {
            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            Border search = ModernControls.CreateModernSearchBox("Search files...", out _filesSearchBox, 280);
            search.HorizontalAlignment = HorizontalAlignment.Left;
            _filesSearchBox.TextChanged += (s, e) => ApplyFilters();
            DockPanel.SetDock(search, Dock.Left);

            Button openWinBtn = ModernControls.CreateSecondaryButton("Explorer", (s, e) =>
            {
                if (_currentIpod != null && Directory.Exists(_currentIpod.RootPath))
                    try { Process.Start("explorer.exe", _currentIpod.RootPath); } catch { }
            }, ModernControls.GeomFolder);
            DockPanel.SetDock(openWinBtn, Dock.Right);

            header.Children.Add(openWinBtn);
            header.Children.Add(search);
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            Border tableCard = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
            tableCard.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            tableCard.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid tableGrid = new Grid();
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border colHeader = BuildFilesColumnHeader();
            Grid.SetRow(colHeader, 0);
            tableGrid.Children.Add(colHeader);

            _filesListBox = ModernControls.CreateVirtualizedTableListBox();
            _filesListBox.ItemsSource = _rawFileViewItems;
            _filesListBox.ItemTemplate = BuildRawFileItemTemplate();
            Grid.SetRow(_filesListBox, 1);
            tableGrid.Children.Add(_filesListBox);

            _filesEmptyState = BuildEmptyOverlay("No files", "Open Drive / Folder", OnChooseCustomFolder);
            Grid.SetRow(_filesEmptyState, 1);
            tableGrid.Children.Add(_filesEmptyState);

            tableCard.Child = tableGrid;
            Grid.SetRow(tableCard, 1);
            grid.Children.Add(tableCard);

            return grid;
        }

        // ======================= 4. CONVERTER VIEW =======================
        private FrameworkElement BuildConverterView()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel sp = new StackPanel { MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };

            _transcodeDropzone = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.5),
                Padding = new Thickness(28),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 0, 14)
            };
            _transcodeDropzone.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            _transcodeDropzone.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            _transcodeDropzone.MouseLeftButtonDown += OnTranscodeBrowseClicked;

            StackPanel dropStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            Border iconBg = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(22),
                Margin = new Thickness(0, 0, 0, 10),
                Child = ModernControls.CreateVectorIcon(ModernControls.GeomVideo, 20, null, "AccentLightBrush")
            };
            iconBg.SetBinding(Border.BackgroundProperty, new Binding("AccentSoftBrush") { Source = _tm });
            dropStack.Children.Add(iconBg);

            _transcodeFileText = new TextBlock { Text = "Drop or select a video", FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
            _transcodeFileText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            dropStack.Children.Add(_transcodeFileText);

            _transcodeDropzone.Child = dropStack;
            sp.Children.Add(_transcodeDropzone);

            Border formCard = ModernControls.CreateCard(null, 18, 12);
            StackPanel form = new StackPanel();

            Grid row1 = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel colPreset = new StackPanel();
            colPreset.Children.Add(CreateFieldLabel("PRESET"));
            _transcodePresetCombo = ModernControls.CreateModernComboBox(34);
            foreach (var p in TranscodePreset.GetPresets()) _transcodePresetCombo.Items.Add(p);
            _transcodePresetCombo.SelectedIndex = 0;
            colPreset.Children.Add(_transcodePresetCombo);
            Grid.SetColumn(colPreset, 0);
            row1.Children.Add(colPreset);

            StackPanel colCat = new StackPanel();
            colCat.Children.Add(CreateFieldLabel("CATEGORY"));
            _transcodeCategoryCombo = ModernControls.CreateModernComboBox(34);
            _transcodeCategoryCombo.Items.Add("Movie");
            _transcodeCategoryCombo.Items.Add("TV Show");
            _transcodeCategoryCombo.Items.Add("Music Video");
            _transcodeCategoryCombo.Items.Add("Video Podcast");
            _transcodeCategoryCombo.SelectedIndex = 0;
            _transcodeCategoryCombo.SelectionChanged += (s, e) => UpdateTranscodeTvFieldsVisibility();
            colCat.Children.Add(_transcodeCategoryCombo);
            Grid.SetColumn(colCat, 2);
            row1.Children.Add(colCat);
            form.Children.Add(row1);

            Grid row2 = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel colTitle = new StackPanel();
            colTitle.Children.Add(CreateFieldLabel("TITLE"));
            colTitle.Children.Add(ModernControls.CreateModernTextBox("Video title", out _transcodeTitleInput));
            Grid.SetColumn(colTitle, 0);
            row2.Children.Add(colTitle);

            StackPanel colArtist = new StackPanel();
            colArtist.Children.Add(CreateFieldLabel("ARTIST / STUDIO"));
            colArtist.Children.Add(ModernControls.CreateModernTextBox("Artist or studio", out _transcodeArtistInput));
            Grid.SetColumn(colArtist, 2);
            row2.Children.Add(colArtist);
            form.Children.Add(row2);

            // Dynamic TV Show fields (only visible when Category = TV Show)
            _transcodeTvRow = new Grid { Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };
            _transcodeTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
            _transcodeTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            _transcodeTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            _transcodeTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            _transcodeTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });

            StackPanel colShow = new StackPanel();
            colShow.Children.Add(CreateFieldLabel("SHOW NAME"));
            colShow.Children.Add(ModernControls.CreateModernTextBox("e.g. Breaking Bad", out _transcodeShowInput));
            Grid.SetColumn(colShow, 0);
            _transcodeTvRow.Children.Add(colShow);

            StackPanel colSeason = new StackPanel();
            colSeason.Children.Add(CreateFieldLabel("SEASON"));
            colSeason.Children.Add(ModernControls.CreateModernTextBox("1", out _transcodeSeasonInput));
            Grid.SetColumn(colSeason, 2);
            _transcodeTvRow.Children.Add(colSeason);

            StackPanel colEp = new StackPanel();
            colEp.Children.Add(CreateFieldLabel("EPISODE"));
            colEp.Children.Add(ModernControls.CreateModernTextBox("1", out _transcodeEpisodeInput));
            Grid.SetColumn(colEp, 4);
            _transcodeTvRow.Children.Add(colEp);
            form.Children.Add(_transcodeTvRow);

            // Optional custom video art (otherwise auto-captures a crisp video frame!)
            DockPanel artRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            _transcodeArtPreviewBorder = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Pick custom cover image"
            };
            _transcodeArtPreviewBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            _transcodeArtPreviewBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            _transcodeArtPlaceholder = ModernControls.CreateVectorIcon(ModernControls.GeomImage, 16, null, "TextMuted");
            _transcodeArtPreviewBorder.Child = _transcodeArtPlaceholder;
            _transcodeArtPreviewBorder.MouseLeftButtonDown += (s, e) => OnPickTranscodeArtClicked();
            DockPanel.SetDock(_transcodeArtPreviewBorder, Dock.Left);
            artRow.Children.Add(_transcodeArtPreviewBorder);

            StackPanel artRightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button pickArtBtn = ModernControls.CreateSecondaryButton("Pick Cover", (s, e) => OnPickTranscodeArtClicked(), ModernControls.GeomFolder);
            pickArtBtn.Padding = new Thickness(10, 5, 10, 5);
            artRightBtns.Children.Add(pickArtBtn);

            Button resetArtBtn = ModernControls.CreateIconButton(ModernControls.GeomRefresh, "Use automatic video frame", (s, e) =>
            {
                _transcodeCustomArtBytes = null;
                UpdateTranscodeArtPreview(null);
            }, false, false, 28);
            resetArtBtn.Margin = new Thickness(6, 0, 0, 0);
            artRightBtns.Children.Add(resetArtBtn);
            DockPanel.SetDock(artRightBtns, Dock.Right);
            artRow.Children.Add(artRightBtns);

            StackPanel artInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock artLbl = new TextBlock { Text = "VIDEO ARTWORK", FontSize = 10, FontWeight = FontWeights.Bold };
            artLbl.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            _transcodeArtStatusText = new TextBlock { Text = "Auto-captures poster frame on convert", FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) };
            _transcodeArtStatusText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
            artInfo.Children.Add(artLbl);
            artInfo.Children.Add(_transcodeArtStatusText);
            artRow.Children.Add(artInfo);
            form.Children.Add(artRow);

            _transcodeAutoTransferCheck = ModernControls.CreateModernCheckBox("Transfer to iPod automatically", true);
            _transcodeAutoTransferCheck.Margin = new Thickness(0, 0, 0, 16);
            form.Children.Add(_transcodeAutoTransferCheck);

            _transcodeStartBtn = ModernControls.CreatePrimaryButton("Convert", OnStartTranscodingClicked, ModernControls.GeomBolt);
            _transcodeStartBtn.HorizontalAlignment = HorizontalAlignment.Left;
            form.Children.Add(_transcodeStartBtn);

            formCard.Child = form;
            sp.Children.Add(formCard);

            sv.Content = sp;
            return sv;
        }

        // ======================= VIRTUALIZED ROW TEMPLATES & HEADERS =======================
        private Border BuildMusicColumnHeader()
        {
            Border b = CreateHeaderBar();
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(125) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });

            AddHeaderText(g, 0, "#");
            AddHeaderText(g, 1, "TITLE");
            AddHeaderText(g, 2, "ARTIST");
            AddHeaderText(g, 3, "ALBUM");
            AddHeaderText(g, 4, "FILE");
            AddHeaderText(g, 5, "TIME");
            b.Child = g;
            return b;
        }

        private Border BuildVideoColumnHeader()
        {
            Border b = CreateHeaderBar();
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });

            AddHeaderText(g, 0, "#");
            AddHeaderText(g, 1, "TITLE");
            AddHeaderText(g, 2, "CATEGORY");
            AddHeaderText(g, 3, "FILE");
            AddHeaderText(g, 4, "SIZE");
            AddHeaderText(g, 5, "TIME");
            b.Child = g;
            return b;
        }

        private Border BuildFilesColumnHeader()
        {
            Border b = CreateHeaderBar();
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });

            AddHeaderText(g, 0, "FILE");
            AddHeaderText(g, 1, "PATH");
            AddHeaderText(g, 2, "TITLE");
            AddHeaderText(g, 3, "SIZE");
            b.Child = g;
            return b;
        }

        private Border CreateHeaderBar()
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(9, 9, 0, 0),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 9, 14, 9)
            };
            b.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            b.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            return b;
        }

        private void AddHeaderText(Grid g, int col, string text)
        {
            TextBlock tb = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            tb.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            Grid.SetColumn(tb, col);
            g.Children.Add(tb);
        }

        private DataTemplate BuildTrackItemTemplate(bool isVideo)
        {
            DataTemplate dt = new DataTemplate(typeof(TrackItem));

            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            grid.SetValue(Grid.MarginProperty, new Thickness(14, 7, 14, 7));

            if (!isVideo)
            {
                AddColDef(grid, new GridLength(36));
                AddColDef(grid, new GridLength(2.2, GridUnitType.Star));
                AddColDef(grid, new GridLength(1.3, GridUnitType.Star));
                AddColDef(grid, new GridLength(1.3, GridUnitType.Star));
                AddColDef(grid, new GridLength(125));
                AddColDef(grid, new GridLength(52));
                AddColDef(grid, new GridLength(94));

                grid.AppendChild(MakeCellText("RowIndex", 0, "TextMuted", 11.5, FontWeights.Normal, false));
                grid.AppendChild(MakeTitleWithThumbCell(1, false));
                grid.AppendChild(MakeCellText("Artist", 2, "TextSecondary", 12, FontWeights.Normal, false));
                grid.AppendChild(MakeCellText("Album", 3, "TextMuted", 12, FontWeights.Normal, false));
                grid.AppendChild(MakeCellText("ShortFileLabel", 4, "AccentLightBrush", 11, FontWeights.Medium, true));
                grid.AppendChild(MakeCellText("DurationFormatted", 5, "TextMuted", 11.5, FontWeights.Normal, false));
                grid.AppendChild(MakeTrackActionPanel(6));
            }
            else
            {
                AddColDef(grid, new GridLength(34));
                AddColDef(grid, new GridLength(2.2, GridUnitType.Star));
                AddColDef(grid, new GridLength(136));
                AddColDef(grid, new GridLength(124));
                AddColDef(grid, new GridLength(72));
                AddColDef(grid, new GridLength(54));
                AddColDef(grid, new GridLength(94));

                grid.AppendChild(MakeCellText("RowIndex", 0, "TextMuted", 11.5, FontWeights.Normal, false));
                grid.AppendChild(MakeTitleWithThumbCell(1, true));
                grid.AppendChild(MakeVideoCategoryBadgeCell(2));
                grid.AppendChild(MakeCellText("ShortFileLabel", 3, "AccentLightBrush", 11, FontWeights.Medium, true));
                grid.AppendChild(MakeCellText("SizeFormatted", 4, "TextMuted", 11.5, FontWeights.Normal, false));
                grid.AppendChild(MakeCellText("DurationFormatted", 5, "TextSecondary", 11.5, FontWeights.Normal, false));
                grid.AppendChild(MakeTrackActionPanel(6));
            }

            dt.VisualTree = grid;
            return dt;
        }

        private DataTemplate BuildRawFileItemTemplate()
        {
            DataTemplate dt = new DataTemplate(typeof(IpodRawFileEntry));

            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            grid.SetValue(Grid.MarginProperty, new Thickness(14, 7, 14, 7));

            AddColDef(grid, new GridLength(145));
            AddColDef(grid, new GridLength(230));
            AddColDef(grid, new GridLength(1, GridUnitType.Star));
            AddColDef(grid, new GridLength(80));
            AddColDef(grid, new GridLength(68));

            grid.AppendChild(MakeCellText("FileName", 0, "TextMain", 12, FontWeights.SemiBold, true));
            grid.AppendChild(MakeCellText("RelativePath", 1, "AccentLightBrush", 11, FontWeights.Normal, true));
            grid.AppendChild(MakeCellText("MappedTitle", 2, "TextSecondary", 12, FontWeights.Normal, false));
            grid.AppendChild(MakeCellText("SizeFormatted", 3, "TextMuted", 11.5, FontWeights.Normal, false));

            FrameworkElementFactory actions = new FrameworkElementFactory(typeof(StackPanel));
            actions.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            actions.SetValue(StackPanel.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            actions.SetValue(Grid.ColumnProperty, 4);

            FrameworkElementFactory playBtn = MakeTemplateIconButton(ModernControls.GeomPlay, "Play", true, OnTemplatePlayRawClicked);
            playBtn.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
            actions.AppendChild(playBtn);

            FrameworkElementFactory expBtn = MakeTemplateIconButton(ModernControls.GeomFolder, "Show in Explorer", false, OnTemplateRevealRawClicked);
            actions.AppendChild(expBtn);

            grid.AppendChild(actions);
            dt.VisualTree = grid;
            return dt;
        }

        private void AddColDef(FrameworkElementFactory grid, GridLength width)
        {
            FrameworkElementFactory cd = new FrameworkElementFactory(typeof(ColumnDefinition));
            cd.SetValue(ColumnDefinition.WidthProperty, width);
            grid.AppendChild(cd);
        }

        private FrameworkElementFactory MakeTitleWithThumbCell(int col, bool isVideo)
        {
            FrameworkElementFactory cell = new FrameworkElementFactory(typeof(Grid));
            cell.SetValue(Grid.ColumnProperty, col);
            cell.SetValue(Grid.MarginProperty, new Thickness(0, 0, 10, 0));

            AddColDef(cell, new GridLength(36));
            AddColDef(cell, new GridLength(1, GridUnitType.Star));

            FrameworkElementFactory thumbFrame = new FrameworkElementFactory(typeof(Border));
            thumbFrame.SetValue(Border.WidthProperty, 28.0);
            thumbFrame.SetValue(Border.HeightProperty, 28.0);
            thumbFrame.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            thumbFrame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            thumbFrame.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumbFrame.SetValue(Border.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumbFrame.SetValue(Border.ClipToBoundsProperty, true);
            thumbFrame.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            thumbFrame.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            thumbFrame.SetValue(Grid.ColumnProperty, 0);

            FrameworkElementFactory thumbGrid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory fallbackIcon = new FrameworkElementFactory(typeof(Path));
            fallbackIcon.SetValue(Path.DataProperty, Geometry.Parse(isVideo ? ModernControls.GeomVideo : ModernControls.GeomMusic));
            fallbackIcon.SetValue(Path.WidthProperty, 11.0);
            fallbackIcon.SetValue(Path.HeightProperty, 11.0);
            fallbackIcon.SetValue(Path.StretchProperty, Stretch.Uniform);
            fallbackIcon.SetValue(Path.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            fallbackIcon.SetValue(Path.VerticalAlignmentProperty, VerticalAlignment.Center);
            fallbackIcon.SetBinding(Shape.FillProperty, new Binding("TextMuted") { Source = _tm });
            thumbGrid.AppendChild(fallbackIcon);

            FrameworkElementFactory img = new FrameworkElementFactory(typeof(Image));
            img.SetBinding(Image.SourceProperty, new Binding("ThumbImage"));
            img.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            img.SetValue(RenderOptions.BitmapScalingModeProperty, BitmapScalingMode.HighQuality);
            thumbGrid.AppendChild(img);

            thumbFrame.AppendChild(thumbGrid);
            cell.AppendChild(thumbFrame);

            FrameworkElementFactory tb = new FrameworkElementFactory(typeof(TextBlock));
            tb.SetBinding(TextBlock.TextProperty, new Binding("DisplayTitle"));
            tb.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            tb.SetValue(TextBlock.FontSizeProperty, 12.5);
            tb.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            tb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            tb.SetValue(Grid.ColumnProperty, 1);
            cell.AppendChild(tb);

            return cell;
        }

        private FrameworkElementFactory MakeVideoCategoryBadgeCell(int col)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.PaddingProperty, new Thickness(8, 3, 8, 3));
            bd.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            bd.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            FrameworkElementFactory tb = new FrameworkElementFactory(typeof(TextBlock));
            tb.SetBinding(TextBlock.TextProperty, new Binding("VideoCategoryBadge"));
            tb.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
            tb.SetValue(TextBlock.FontSizeProperty, 10.5);
            tb.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            tb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(tb);
            tpl.VisualTree = bd;

            FrameworkElementFactory btn = new FrameworkElementFactory(typeof(Button));
            btn.SetValue(Grid.ColumnProperty, col);
            btn.SetValue(Button.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            btn.SetValue(Button.VerticalAlignmentProperty, VerticalAlignment.Center);
            btn.SetValue(Button.MaxWidthProperty, 126.0);
            btn.SetValue(Button.MarginProperty, new Thickness(0, 0, 8, 0));
            btn.SetValue(Button.CursorProperty, Cursors.Hand);
            btn.SetValue(Button.ToolTipProperty, "Click to change iPod video category");
            btn.SetValue(Button.BorderThicknessProperty, new Thickness(0));
            btn.SetValue(Button.TemplateProperty, tpl);
            btn.SetBinding(Button.TagProperty, new Binding("."));
            btn.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnTemplateVideoCategoryClicked));
            return btn;
        }

        private FrameworkElementFactory MakeCellText(string bindProp, int col, string themeBrush, double size, FontWeight weight, bool mono)
        {
            FrameworkElementFactory tb = new FrameworkElementFactory(typeof(TextBlock));
            tb.SetBinding(TextBlock.TextProperty, new Binding(bindProp));
            tb.SetBinding(TextBlock.ForegroundProperty, new Binding(themeBrush) { Source = _tm });
            tb.SetValue(TextBlock.FontSizeProperty, size);
            tb.SetValue(TextBlock.FontWeightProperty, weight);
            tb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            tb.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 10, 0));
            if (mono) tb.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
            tb.SetValue(Grid.ColumnProperty, col);
            return tb;
        }

        private FrameworkElementFactory MakeTrackActionPanel(int col)
        {
            FrameworkElementFactory sp = new FrameworkElementFactory(typeof(StackPanel));
            sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            sp.SetValue(StackPanel.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            sp.SetValue(StackPanel.VerticalAlignmentProperty, VerticalAlignment.Center);
            sp.SetValue(Grid.ColumnProperty, col);

            FrameworkElementFactory play = MakeTemplateIconButton(ModernControls.GeomPlay, "Play", true, OnTemplatePlayTrackClicked);
            play.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
            sp.AppendChild(play);

            FrameworkElementFactory edit = MakeTemplateIconButton(ModernControls.GeomEdit, "Edit Tags", false, OnTemplateEditTrackClicked);
            edit.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
            sp.AppendChild(edit);

            FrameworkElementFactory del = MakeTemplateIconButton(ModernControls.GeomTrash, "Delete", false, OnTemplateDeleteTrackClicked);
            sp.AppendChild(del);

            return sp;
        }

        private FrameworkElementFactory MakeTemplateIconButton(string geom, string tooltip, bool accent, RoutedEventHandler handler)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });

            FrameworkElementFactory icon = new FrameworkElementFactory(typeof(Path));
            icon.SetValue(Path.DataProperty, Geometry.Parse(geom));
            icon.SetValue(Path.WidthProperty, 12.0);
            icon.SetValue(Path.HeightProperty, 12.0);
            icon.SetValue(Path.StretchProperty, Stretch.Uniform);
            icon.SetValue(Path.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            icon.SetValue(Path.VerticalAlignmentProperty, VerticalAlignment.Center);
            if (accent) icon.SetValue(Shape.FillProperty, Brushes.White);
            else icon.SetBinding(Shape.FillProperty, new Binding("TextMuted") { Source = _tm });

            bd.AppendChild(icon);
            tpl.VisualTree = bd;

            FrameworkElementFactory btn = new FrameworkElementFactory(typeof(Button));
            btn.SetValue(Button.WidthProperty, 26.0);
            btn.SetValue(Button.HeightProperty, 26.0);
            btn.SetValue(Button.CursorProperty, Cursors.Hand);
            btn.SetValue(Button.ToolTipProperty, tooltip);
            btn.SetValue(Button.BorderThicknessProperty, new Thickness(0));
            btn.SetValue(Button.TemplateProperty, tpl);
            btn.SetBinding(Button.TagProperty, new Binding("."));
            if (accent) btn.SetBinding(Button.BackgroundProperty, new Binding("AccentBrush") { Source = _tm });
            else btn.SetValue(Button.BackgroundProperty, Brushes.Transparent);
            btn.AddHandler(Button.ClickEvent, handler);
            return btn;
        }

        private Border BuildEmptyOverlay(string title, string buttonLabel, RoutedEventHandler onClick)
        {
            Border b = new Border { Visibility = Visibility.Collapsed };
            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Border iconWrap = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(24),
                Margin = new Thickness(0, 0, 0, 12),
                Child = ModernControls.CreateVectorIcon(ModernControls.GeomIpod, 22, null, "TextMuted")
            };
            iconWrap.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            sp.Children.Add(iconWrap);

            TextBlock txt = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            txt.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
            sp.Children.Add(txt);

            Button btn = ModernControls.CreatePrimaryButton(buttonLabel, onClick);
            btn.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(btn);

            b.Child = sp;
            return b;
        }

        private TextBlock CreateFieldLabel(string text)
        {
            TextBlock tb = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5) };
            tb.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            return tb;
        }

        // ======================= MODALS (EDIT & REPAIR / HASH58) =======================
        private Border BuildEditMetadataModal()
        {
            Border overlay = new Border { Background = new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), Visibility = Visibility.Collapsed };

            Border dialog = new Border
            {
                Width = 410,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            dialog.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            dialog.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            StackPanel sp = new StackPanel();

            // Header + Cover Art Editor Row
            DockPanel editTop = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            _editArtPreviewBorder = new Border
            {
                Width = 74,
                Height = 74,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 14, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Click to search or pick album art"
            };
            _editArtPreviewBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            _editArtPreviewBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            _editArtPlaceholderIcon = ModernControls.CreateVectorIcon(ModernControls.GeomImage, 22, null, "TextMuted");
            _editArtPreviewBorder.Child = _editArtPlaceholderIcon;
            _editArtPreviewBorder.MouseLeftButtonDown += (s, e) => OpenCoverPickerForEditingTrack();
            DockPanel.SetDock(_editArtPreviewBorder, Dock.Left);
            editTop.Children.Add(_editArtPreviewBorder);

            StackPanel headInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock heading = new TextBlock { Text = "Edit Track", FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 2) };
            heading.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            headInfo.Children.Add(heading);

            _editFileReadonly = new TextBlock { Text = "", FontSize = 10.5, FontFamily = new FontFamily("Consolas"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 8) };
            _editFileReadonly.SetBinding(TextBlock.ForegroundProperty, new Binding("AccentLightBrush") { Source = _tm });
            headInfo.Children.Add(_editFileReadonly);

            StackPanel artBtnRow = new StackPanel { Orientation = Orientation.Horizontal };
            Button searchArtBtn = ModernControls.CreateSecondaryButton("Search Art", (s, e) => OpenCoverPickerForEditingTrack(), ModernControls.GeomSearch);
            searchArtBtn.Padding = new Thickness(8, 4, 8, 4);
            artBtnRow.Children.Add(searchArtBtn);

            _editGrabFrameBtn = ModernControls.CreateSecondaryButton("Frame", OnGrabFrameForEditingTrack, ModernControls.GeomVideo);
            _editGrabFrameBtn.Padding = new Thickness(8, 4, 8, 4);
            _editGrabFrameBtn.Margin = new Thickness(6, 0, 0, 0);
            _editGrabFrameBtn.ToolTip = "Capture a poster frame from this video (click again for next scene)";
            _editGrabFrameBtn.Visibility = Visibility.Collapsed;
            artBtnRow.Children.Add(_editGrabFrameBtn);

            Button fileArtBtn = ModernControls.CreateSecondaryButton("File", OnPickLocalArtForEditingTrack, ModernControls.GeomFolder);
            fileArtBtn.Padding = new Thickness(8, 4, 8, 4);
            fileArtBtn.Margin = new Thickness(6, 0, 0, 0);
            artBtnRow.Children.Add(fileArtBtn);

            Button clearArtBtn = ModernControls.CreateIconButton(ModernControls.GeomTrash, "Remove Cover", (s, e) =>
            {
                _editPendingArtBytes = null;
                _editArtCleared = true;
                UpdateEditArtPreview(null);
            }, false, true, 26);
            clearArtBtn.Margin = new Thickness(4, 0, 0, 0);
            artBtnRow.Children.Add(clearArtBtn);

            headInfo.Children.Add(artBtnRow);
            editTop.Children.Add(headInfo);
            sp.Children.Add(editTop);

            sp.Children.Add(CreateFieldLabel("TITLE"));
            Border b1 = ModernControls.CreateModernTextBox("Title", out _editTitleBox);
            b1.Margin = new Thickness(0, 0, 0, 10);
            sp.Children.Add(b1);

            sp.Children.Add(CreateFieldLabel("ARTIST"));
            Border b2 = ModernControls.CreateModernTextBox("Artist", out _editArtistBox);
            b2.Margin = new Thickness(0, 0, 0, 10);
            sp.Children.Add(b2);

            sp.Children.Add(CreateFieldLabel("ALBUM"));
            Border b3 = ModernControls.CreateModernTextBox("Album", out _editAlbumBox);
            b3.Margin = new Thickness(0, 0, 0, 10);
            sp.Children.Add(b3);

            Grid gRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            gRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            gRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel cGenre = new StackPanel();
            cGenre.Children.Add(CreateFieldLabel("GENRE"));
            cGenre.Children.Add(ModernControls.CreateModernTextBox("Genre", out _editGenreBox));
            Grid.SetColumn(cGenre, 0);
            gRow.Children.Add(cGenre);

            StackPanel cCat = new StackPanel();
            cCat.Children.Add(CreateFieldLabel("CATEGORY"));
            _editCategoryCombo = ModernControls.CreateModernComboBox(34);
            _editCategoryCombo.Items.Add("Music");
            _editCategoryCombo.Items.Add("Movie");
            _editCategoryCombo.Items.Add("TV Show");
            _editCategoryCombo.Items.Add("Music Video");
            _editCategoryCombo.Items.Add("Video Podcast");
            _editCategoryCombo.Items.Add("Podcast");
            _editCategoryCombo.SelectionChanged += (s, e) => UpdateEditTvFieldsVisibility();
            cCat.Children.Add(_editCategoryCombo);
            Grid.SetColumn(cCat, 2);
            gRow.Children.Add(cCat);
            sp.Children.Add(gRow);

            // Dynamic TV Show fields (only visible when Category = TV Show)
            _editTvRow = new Grid { Margin = new Thickness(0, 0, 0, 14), Visibility = Visibility.Collapsed };
            _editTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.0, GridUnitType.Star) });
            _editTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            _editTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            _editTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            _editTvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });

            StackPanel eShow = new StackPanel();
            eShow.Children.Add(CreateFieldLabel("TV SHOW"));
            eShow.Children.Add(ModernControls.CreateModernTextBox("Show name", out _editTvShowBox));
            Grid.SetColumn(eShow, 0);
            _editTvRow.Children.Add(eShow);

            StackPanel eSeason = new StackPanel();
            eSeason.Children.Add(CreateFieldLabel("SEASON"));
            eSeason.Children.Add(ModernControls.CreateModernTextBox("1", out _editSeasonBox));
            Grid.SetColumn(eSeason, 2);
            _editTvRow.Children.Add(eSeason);

            StackPanel eEp = new StackPanel();
            eEp.Children.Add(CreateFieldLabel("EPISODE"));
            eEp.Children.Add(ModernControls.CreateModernTextBox("1", out _editEpisodeBox));
            Grid.SetColumn(eEp, 4);
            _editTvRow.Children.Add(eEp);
            sp.Children.Add(_editTvRow);

            StackPanel btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            Button cancelBtn = ModernControls.CreateSecondaryButton("Cancel", (s, e) => _editModalOverlay.Visibility = Visibility.Collapsed);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            Button saveBtn = ModernControls.CreatePrimaryButton("Save", OnSaveEditModalClicked);
            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(saveBtn);
            sp.Children.Add(btnRow);

            dialog.Child = sp;
            overlay.Child = dialog;
            return overlay;
        }

        private Border BuildRepairModal()
        {
            Border overlay = new Border { Background = new SolidColorBrush(Color.FromArgb(165, 0, 0, 0)), Visibility = Visibility.Collapsed };

            Border dialog = new Border
            {
                Width = 430,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            dialog.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            dialog.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            StackPanel sp = new StackPanel();

            DockPanel topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            TextBlock heading = new TextBlock { Text = "Database & Signing", FontSize = 15, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            heading.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            Button closeBtn = ModernControls.CreateIconButton(ModernControls.GeomClose, "Close", (s, e) => _repairModalOverlay.Visibility = Visibility.Collapsed, false, false, 26);
            DockPanel.SetDock(closeBtn, Dock.Right);
            topBar.Children.Add(closeBtn);
            topBar.Children.Add(heading);
            sp.Children.Add(topBar);

            // Status pill
            Border statusBox = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 14)
            };
            statusBox.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            statusBox.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            StackPanel stStack = new StackPanel();
            _repairDeviceLabel = new TextBlock { Text = "No iPod selected", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
            _repairDeviceLabel.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            stStack.Children.Add(_repairDeviceLabel);

            StackPanel dotRow = new StackPanel { Orientation = Orientation.Horizontal };
            _repairStatusDot = new Ellipse { Width = 8, Height = 8, Fill = _tm.SuccessBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            _repairStatusLabel = new TextBlock { Text = "", FontSize = 11.5 };
            _repairStatusLabel.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
            dotRow.Children.Add(_repairStatusDot);
            dotRow.Children.Add(_repairStatusLabel);
            stStack.Children.Add(dotRow);

            statusBox.Child = stStack;
            sp.Children.Add(statusBox);

            // FireWire GUID input (auto-populated from USB/SysInfo)
            sp.Children.Add(CreateFieldLabel("FIREWIRE GUID (16 HEX CHARS · REQUIRED FOR CLASSIC 6G/7G)"));
            Border guidBox = ModernControls.CreateModernTextBox("e.g. 000A2700213A4B5C", out _repairGuidInput);
            guidBox.Margin = new Thickness(0, 0, 0, 18);
            sp.Children.Add(guidBox);

            // Action Buttons
            Grid actions = new Grid();
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button rebuildBtn = ModernControls.CreatePrimaryButton("Rebuild Database", OnRebuildSignedDbClicked, ModernControls.GeomShield);
            Grid.SetColumn(rebuildBtn, 0);
            actions.Children.Add(rebuildBtn);

            _repairRestoreBtn = ModernControls.CreateSecondaryButton("Restore Backup", OnRestoreBackupClicked, ModernControls.GeomRefresh);
            Grid.SetColumn(_repairRestoreBtn, 2);
            actions.Children.Add(_repairRestoreBtn);

            sp.Children.Add(actions);

            dialog.Child = sp;
            overlay.Child = dialog;
            return overlay;
        }

        private void OpenRepairModal()
        {
            if (_currentIpod == null)
            {
                ShowToast("Connect an iPod first");
                return;
            }

            _repairDeviceLabel.Text = string.Format("{0}  ·  {1}", _currentIpod.ModelName, _currentIpod.RootPath);
            _repairGuidInput.Text = _currentIpod.FirewireGuid ?? "";

            bool hasGuid = !string.IsNullOrEmpty(ItunesDbHash58.NormalizeFirewireGuid(_currentIpod.FirewireGuid));
            if (hasGuid)
            {
                _repairStatusDot.Fill = _tm.SuccessBrush;
                _repairStatusLabel.Text = string.Format("Hash58 ready ({0})", string.IsNullOrEmpty(_currentIpod.GuidSource) ? "Detected" : _currentIpod.GuidSource);
            }
            else if (_currentIpod.RequiresHash58)
            {
                _repairStatusDot.Fill = _tm.WarningBrush;
                _repairStatusLabel.Text = "FireWire GUID not detected - enter 16-char USB serial below";
            }
            else
            {
                _repairStatusDot.Fill = _tm.SuccessBrush;
                _repairStatusLabel.Text = "Standard iTunesDB (Hash58 optional)";
            }

            string bak = IpodFileManager.FindAvailableBackupPath(_currentIpod.RootPath);
            _repairRestoreBtn.IsEnabled = !string.IsNullOrEmpty(bak);
            _repairRestoreBtn.Opacity = _repairRestoreBtn.IsEnabled ? 1.0 : 0.45;
            _repairModalOverlay.Visibility = Visibility.Visible;
        }

        // ======================= VISUAL COVER PICKER MODAL =======================
        private Border BuildCoverPickerModal()
        {
            Border overlay = new Border { Background = new SolidColorBrush(Color.FromArgb(175, 0, 0, 0)), Visibility = Visibility.Collapsed };

            Border dialog = new Border
            {
                Width = 548,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            dialog.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
            dialog.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            StackPanel sp = new StackPanel();

            DockPanel topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            Button closeBtn = ModernControls.CreateIconButton(ModernControls.GeomClose, "Close", (s, e) => CloseCoverPickerModal(), false, false, 26);
            DockPanel.SetDock(closeBtn, Dock.Right);
            topBar.Children.Add(closeBtn);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock heading = new TextBlock { Text = "Choose Cover", FontSize = 15, FontWeight = FontWeights.Bold };
            heading.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            _coverPickerSubtitle = new TextBlock { Text = "", FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 10, 0) };
            _coverPickerSubtitle.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            titleStack.Children.Add(heading);
            titleStack.Children.Add(_coverPickerSubtitle);
            topBar.Children.Add(titleStack);
            sp.Children.Add(topBar);

            // Search bar + Search + Grab Frame (for videos) + From PC
            Grid searchRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border searchBoxWrap = ModernControls.CreateModernSearchBox("Search album, movie, or show...", out _coverPickerSearchBox, double.NaN);
            _coverPickerSearchBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    RunCoverPickerSearchAsync(_coverPickerSearchBox.Text);
                }
            };
            Grid.SetColumn(searchBoxWrap, 0);
            searchRow.Children.Add(searchBoxWrap);

            Button goBtn = ModernControls.CreatePrimaryButton("Search", (s, e) => RunCoverPickerSearchAsync(_coverPickerSearchBox.Text));
            Grid.SetColumn(goBtn, 2);
            searchRow.Children.Add(goBtn);

            _coverPickerGrabFrameBtn = ModernControls.CreateSecondaryButton("Grab Frame", OnCoverPickerGrabFrameClicked, ModernControls.GeomVideo);
            _coverPickerGrabFrameBtn.Margin = new Thickness(0, 0, 6, 0);
            _coverPickerGrabFrameBtn.ToolTip = "Capture a poster frame from this video";
            _coverPickerGrabFrameBtn.Visibility = Visibility.Collapsed;
            Grid.SetColumn(_coverPickerGrabFrameBtn, 4);
            searchRow.Children.Add(_coverPickerGrabFrameBtn);

            Button pcBtn = ModernControls.CreateSecondaryButton("From PC", OnCoverPickerPickLocalFile, ModernControls.GeomFolder);
            Grid.SetColumn(pcBtn, 5);
            searchRow.Children.Add(pcBtn);
            sp.Children.Add(searchRow);

            _coverPickerStatusText = new TextBlock { Text = "", FontSize = 11, Margin = new Thickness(2, 0, 0, 8) };
            _coverPickerStatusText.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            sp.Children.Add(_coverPickerStatusText);

            Border resultsBox = new Border
            {
                Height = 322,
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 10, 2, 10)
            };
            resultsBox.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            resultsBox.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _coverPickerResultsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            sv.Content = _coverPickerResultsWrap;
            resultsBox.Child = sv;
            sp.Children.Add(resultsBox);

            dialog.Child = sp;
            overlay.Child = dialog;
            return overlay;
        }

        // ======================= BOTTOM PLAYER BAR =======================
        private Border BuildBottomPlayer()
        {
            Border p = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(16, 0, 16, 0)
            };
            p.SetBinding(Border.BackgroundProperty, new Binding("SidebarBackground") { Source = _tm });
            p.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(268) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });

            DockPanel trackBox = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            _playerArtBorder = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _playerArtBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
            _playerArtBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
            _playerArtPlaceholder = ModernControls.CreateVectorIcon(ModernControls.GeomMusic, 16, null, "TextMuted");
            _playerArtBorder.Child = _playerArtPlaceholder;
            DockPanel.SetDock(_playerArtBorder, Dock.Left);
            trackBox.Children.Add(_playerArtBorder);

            StackPanel trackInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _playerTitle = new TextBlock { Text = "Not Playing", FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            _playerTitle.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            _playerArtist = new TextBlock { Text = "", FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
            _playerArtist.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            trackInfo.Children.Add(_playerTitle);
            trackInfo.Children.Add(_playerArtist);
            trackBox.Children.Add(trackInfo);
            Grid.SetColumn(trackBox, 0);
            grid.Children.Add(trackBox);

            StackPanel center = new StackPanel { MaxWidth = 480, VerticalAlignment = VerticalAlignment.Center };
            StackPanel btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };

            Button prevBtn = ModernControls.CreateIconButton(ModernControls.GeomPrev, "Previous", (s, e) => PlayPrev(), false, false, 28);

            _playerPlayIcon = ModernControls.CreateVectorIcon(ModernControls.GeomPlay, 13, Brushes.White);
            Button playBtn = new Button
            {
                Content = _playerPlayIcon,
                Width = 32,
                Height = 32,
                Margin = new Thickness(8, 0, 8, 0),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            playBtn.SetBinding(Button.BackgroundProperty, new Binding("AccentBrush") { Source = _tm });
            ControlTemplate playTpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory pBd = new FrameworkElementFactory(typeof(Border));
            pBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            pBd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory pCp = new FrameworkElementFactory(typeof(ContentPresenter));
            pCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            pCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            pBd.AppendChild(pCp);
            playTpl.VisualTree = pBd;
            playBtn.Template = playTpl;
            playBtn.Click += (s, e) => TogglePlay();

            Button stopBtn = ModernControls.CreateIconButton(ModernControls.GeomStop, "Stop", (s, e) => StopPlayback(), false, false, 28);
            stopBtn.Margin = new Thickness(0, 0, 4, 0);

            Button nextBtn = ModernControls.CreateIconButton(ModernControls.GeomNext, "Next", (s, e) => PlayNext(), false, false, 28);

            btnRow.Children.Add(prevBtn);
            btnRow.Children.Add(playBtn);
            btnRow.Children.Add(stopBtn);
            btnRow.Children.Add(nextBtn);
            center.Children.Add(btnRow);

            DockPanel scrubRow = new DockPanel();
            _playerTimeCurr = new TextBlock { Text = "0:00", FontSize = 10, Width = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _playerTimeCurr.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });

            _playerTimeTotal = new TextBlock { Text = "0:00", FontSize = 10, Width = 34, TextAlignment = TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            _playerTimeTotal.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });

            _playerScrubber = ModernControls.CreateModernSlider(0, 100, 0);
            _playerScrubber.Margin = new Thickness(8, 0, 8, 0);
            _playerScrubber.ValueChanged += (s, e) =>
            {
                if (_playerScrubber.IsMouseCaptureWithin && _mediaPlayer != null && _mediaPlayer.NaturalDuration.HasTimeSpan)
                    _mediaPlayer.Position = TimeSpan.FromSeconds(_playerScrubber.Value);
            };

            DockPanel.SetDock(_playerTimeCurr, Dock.Left);
            DockPanel.SetDock(_playerTimeTotal, Dock.Right);
            scrubRow.Children.Add(_playerTimeCurr);
            scrubRow.Children.Add(_playerTimeTotal);
            scrubRow.Children.Add(_playerScrubber);
            center.Children.Add(scrubRow);

            Grid.SetColumn(center, 1);
            grid.Children.Add(center);

            StackPanel rightVol = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Path volIcon = ModernControls.CreateVectorIcon(ModernControls.GeomVolume, 14, null, "TextSecondary");
            volIcon.Margin = new Thickness(0, 0, 8, 0);
            _playerVolume = ModernControls.CreateModernSlider(0, 1, 0.85);
            _playerVolume.Width = 86;
            _playerVolume.ValueChanged += (s, e) => { if (_mediaPlayer != null) _mediaPlayer.Volume = _playerVolume.Value; };

            rightVol.Children.Add(volIcon);
            rightVol.Children.Add(_playerVolume);
            Grid.SetColumn(rightVol, 2);
            grid.Children.Add(rightVol);

            p.Child = grid;
            return p;
        }

        // ======================= VIEW & DATA LOGIC =======================
        private void SwitchView(string viewKey)
        {
            _activeView = viewKey;
            foreach (var kvp in _viewPanels)
                kvp.Value.Visibility = (kvp.Key == viewKey) ? Visibility.Visible : Visibility.Collapsed;
            UpdateNavSelectionVisuals();
        }

        private void UpdateNavSelectionVisuals()
        {
            foreach (var kvp in _navItems)
            {
                string key = kvp.Key;
                Border row = kvp.Value;
                Path icon = _navIcons[key];
                TextBlock lbl = _navLabels[key];

                if (key == _activeView)
                {
                    row.Background = _tm.AccentBrush;
                    icon.Fill = Brushes.White;
                    lbl.Foreground = Brushes.White;
                    if (_navBadges.ContainsKey(key) && _navBadges[key] != null)
                        _navBadges[key].Foreground = Brushes.White;
                }
                else
                {
                    row.Background = Brushes.Transparent;
                    icon.SetBinding(Shape.FillProperty, new Binding("TextMuted") { Source = _tm });
                    lbl.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
                    if (_navBadges.ContainsKey(key) && _navBadges[key] != null)
                        _navBadges[key].SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
                }
            }
        }

        private void RefreshThemeVisuals()
        {
            Background = _tm.BaseBackground;
            if (_themeToggleIcon != null)
                _themeToggleIcon.Data = Geometry.Parse(_tm.IsLightTheme ? ModernControls.GeomMoon : ModernControls.GeomSun);
            UpdateNavSelectionVisuals();
            UpdateVideoCategoryPillStyles();
            UpdateArtworkFilterButtonStyle();
            if (_artworkGroups != null && _artworkGroups.Count > 0) RebuildArtworkGrid();
        }

        private void ShowToast(string text)
        {
            Dispatcher.Invoke(() =>
            {
                _toastText.Text = text;
                _toastBorder.Visibility = Visibility.Visible;
                _toastTimer.Stop();
                _toastTimer.Start();
            });
        }

        private void SetJobState(bool active, string title = "", string detail = "", double percent = 0)
        {
            Dispatcher.Invoke(() =>
            {
                _isBusy = active;
                _jobBanner.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                if (active)
                {
                    _jobTitleText.Text = title;
                    _jobDetailText.Text = detail;
                    _jobProgressBar.Value = Math.Max(0, Math.Min(100, percent));
                }
            });
        }

        private void CancelActiveJob()
        {
            if (_activeConverter != null) _activeConverter.Cancel();
            if (_jobCts != null) { try { _jobCts.Cancel(); } catch { } }
            SetJobState(false);
            ShowToast("Cancelled");
        }

        private void RefreshDevices()
        {
            string prevRoot = _currentIpod != null ? _currentIpod.RootPath : null;
            _devices = IpodDevice.DetectConnectedDevices();
            _deviceCombo.Items.Clear();

            if (_devices.Count == 0)
            {
                _currentIpod = null;
                _currentDbMeta = null;
                _library.Clear();
                _rawFiles.Clear();
                _deviceCombo.Items.Add("No iPod connected");
                _deviceCombo.SelectedIndex = 0;
                _deviceStatusDot.Fill = _tm.TextMuted;
                _storageText.Text = "Not connected";
                _storageBar.Value = 0;
                UpdateCountsAndLists();
                return;
            }

            int selectIdx = 0;
            for (int i = 0; i < _devices.Count; i++)
            {
                _deviceCombo.Items.Add(_devices[i]);
                if (!string.IsNullOrEmpty(prevRoot) && string.Equals(_devices[i].RootPath, prevRoot, StringComparison.OrdinalIgnoreCase))
                    selectIdx = i;
            }
            _deviceCombo.SelectedIndex = selectIdx;
        }

        private async void SelectDeviceAsync(IpodDevice dev)
        {
            if (_isBusy) return;
            _currentIpod = dev;
            UpdateDeviceSidebarInfo();
            await LoadLibraryAsync();
        }

        private void UpdateDeviceSidebarInfo()
        {
            if (_currentIpod == null) return;
            _currentIpod.RefreshSpace();
            _storageText.Text = _currentIpod.StorageSummary;
            _storageBar.Value = _currentIpod.UsedPercentage;
            bool signedReady = !_currentIpod.RequiresHash58 || !string.IsNullOrEmpty(ItunesDbHash58.NormalizeFirewireGuid(_currentIpod.FirewireGuid));
            _deviceStatusDot.Fill = signedReady ? _tm.SuccessBrush : _tm.WarningBrush;
            _deviceStatusDot.ToolTip = signedReady
                ? string.Format("{0} · Ready", _currentIpod.ModelName)
                : "Click Repair to enter FireWire GUID for Hash58 signing";
        }

        private async Task LoadLibraryAsync()
        {
            if (_currentIpod == null) return;
            string root = _currentIpod.RootPath;

            SetJobState(true, "Reading iPod...", _currentIpod.ModelName, 35);
            try
            {
                ParsedItunesDb meta = null;
                List<TrackItem> tracks = null;
                List<IpodRawFileEntry> files = null;

                await Task.Run(() =>
                {
                    tracks = IpodFileManager.LoadLibrary(root, out meta);
                    files = IpodFileManager.GetRawIpodFiles(root, tracks);
                });

                if (_currentIpod == null || !string.Equals(_currentIpod.RootPath, root, StringComparison.OrdinalIgnoreCase)) return;

                _currentDbMeta = meta;
                _library = tracks ?? new List<TrackItem>();
                _rawFiles = files ?? new List<IpodRawFileEntry>();

                UpdateDeviceSidebarInfo();
                UpdateCountsAndLists();
            }
            catch (Exception ex)
            {
                ShowToast("Read error: " + ex.Message);
            }
            finally
            {
                SetJobState(false);
            }
        }

        private void UpdateCountsAndLists()
        {
            int mCount = 0, vCount = 0;
            foreach (var t in _library)
            {
                if (t.IsVideo) vCount++; else mCount++;
            }

            if (_musicBadge != null) _musicBadge.Text = mCount.ToString();
            if (_videoBadge != null) _videoBadge.Text = vCount.ToString();
            if (_filesBadge != null) _filesBadge.Text = _rawFiles.Count.ToString();

            UpdateVideoCategoryCounts();
            _artworkGroups = AlbumArtGroup.BuildGroupsFromLibrary(_library);
            UpdateArtworkBadgeAndApplyButton();
            RebuildArtworkGrid();

            ApplyFilters();
        }

        private void ApplyFilters()
        {
            string mq = (_musicSearchBox != null && _musicSearchBox.Text != null) ? _musicSearchBox.Text.Trim().ToLowerInvariant() : "";
            string vq = (_videoSearchBox != null && _videoSearchBox.Text != null) ? _videoSearchBox.Text.Trim().ToLowerInvariant() : "";
            string fq = (_filesSearchBox != null && _filesSearchBox.Text != null) ? _filesSearchBox.Text.Trim().ToLowerInvariant() : "";

            _musicViewItems.Clear();
            _videoViewItems.Clear();
            _rawFileViewItems.Clear();

            int mIdx = 1, vIdx = 1;
            foreach (var t in _library)
            {
                if (!t.IsVideo)
                {
                    if (MatchesTrack(t, mq))
                    {
                        t.RowIndex = mIdx++;
                        _musicViewItems.Add(t);
                    }
                }
                else
                {
                    string vCat = TrackItem.NormalizeCategoryKey(t.Category, true);
                    bool catMatches = string.Equals(_activeVideoCategoryFilter, "all", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(vCat, _activeVideoCategoryFilter, StringComparison.OrdinalIgnoreCase);
                    if (catMatches && MatchesTrack(t, vq))
                    {
                        t.RowIndex = vIdx++;
                        _videoViewItems.Add(t);
                    }
                }
            }

            foreach (var f in _rawFiles)
            {
                if (string.IsNullOrEmpty(fq) ||
                    f.FileName.ToLowerInvariant().Contains(fq) ||
                    f.RelativePath.ToLowerInvariant().Contains(fq) ||
                    (f.MappedTitle != null && f.MappedTitle.ToLowerInvariant().Contains(fq)))
                {
                    _rawFileViewItems.Add(f);
                }
            }

            if (_musicEmptyState != null) _musicEmptyState.Visibility = (_musicViewItems.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
            if (_videoEmptyState != null) _videoEmptyState.Visibility = (_videoViewItems.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
            if (_filesEmptyState != null) _filesEmptyState.Visibility = (_rawFileViewItems.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool MatchesTrack(TrackItem t, string q)
        {
            if (string.IsNullOrEmpty(q)) return true;
            return (t.DisplayTitle != null && t.DisplayTitle.ToLowerInvariant().Contains(q)) ||
                   (t.Artist != null && t.Artist.ToLowerInvariant().Contains(q)) ||
                   (t.Album != null && t.Album.ToLowerInvariant().Contains(q)) ||
                   (t.TvShow != null && t.TvShow.ToLowerInvariant().Contains(q)) ||
                   (t.CategoryDisplayLabel != null && t.CategoryDisplayLabel.ToLowerInvariant().Contains(q)) ||
                   (t.FileName != null && t.FileName.ToLowerInvariant().Contains(q)) ||
                   (t.IpodPath != null && t.IpodPath.ToLowerInvariant().Contains(q));
        }

        // ======================= TEMPLATE ROW HANDLERS =======================
        private void OnTemplateVideoCategoryClicked(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            TrackItem t = btn != null ? btn.Tag as TrackItem : null;
            if (t == null || _isBusy) return;

            ContextMenu menu = new ContextMenu();
            string currentCat = TrackItem.NormalizeCategoryKey(t.Category, true);

            string[][] choices = new string[][]
            {
                new string[] { "movie", "Movie" },
                new string[] { "tvshow", "TV Show" },
                new string[] { "musicvideo", "Music Video" },
                new string[] { "videopodcast", "Video Podcast" }
            };

            foreach (string[] c in choices)
            {
                string catKey = c[0];
                string label = c[1];
                MenuItem mi = new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = string.Equals(currentCat, catKey, StringComparison.OrdinalIgnoreCase)
                };
                mi.Click += (ms, me) => QuickSetVideoCategoryAsync(t, catKey);
                menu.Items.Add(mi);
            }

            menu.Items.Add(new Separator());
            MenuItem editMi = new MenuItem { Header = "Edit Show / Season / Artwork..." };
            editMi.Click += (ms, me) => OpenEditModal(t);
            menu.Items.Add(editMi);

            menu.PlacementTarget = btn;
            menu.IsOpen = true;
        }

        private async void QuickSetVideoCategoryAsync(TrackItem track, string newCatKey)
        {
            if (track == null || _currentIpod == null || _isBusy) return;

            string norm = TrackItem.NormalizeCategoryKey(newCatKey, true);
            if (string.Equals(TrackItem.NormalizeCategoryKey(track.Category, true), norm, StringComparison.OrdinalIgnoreCase))
                return;

            track.Category = norm;
            track.IsVideo = true;
            track.MediaType = TrackItem.CategoryKeyToMediaType(norm, true);
            if (norm == "tvshow" && string.IsNullOrWhiteSpace(track.TvShow))
            {
                if (!string.IsNullOrWhiteSpace(track.Artist) && !track.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                    track.TvShow = track.Artist.Trim();
                else
                    track.TvShow = track.DisplayTitle;
                if (track.SeasonNumber <= 0) track.SeasonNumber = 1;
                if (track.EpisodeNumber <= 0) track.EpisodeNumber = 1;
            }

            StopPlayback();
            SetJobState(true, "Updating category...", TrackItem.CategoryKeyToDisplayLabel(norm, true), 55);
            SaveResult res = await Task.Run(() => IpodFileManager.UpdateTrackMetadata(_currentIpod, track));
            SetJobState(false);

            if (!HandleSaveResult(res)) return;
            ShowToast(string.Format("Moved to {0}", TrackItem.CategoryKeyToDisplayLabel(norm, true)));
            await LoadLibraryAsync();
        }
        private void OnTemplatePlayTrackClicked(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            TrackItem t = btn != null ? btn.Tag as TrackItem : null;
            if (t != null) PlayTrack(t);
        }

        private void OnTemplateEditTrackClicked(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            TrackItem t = btn != null ? btn.Tag as TrackItem : null;
            if (t != null) OpenEditModal(t);
        }

        private async void OnTemplateDeleteTrackClicked(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            TrackItem t = btn != null ? btn.Tag as TrackItem : null;
            if (t == null || _currentIpod == null || _isBusy) return;

            if (MessageBox.Show(string.Format("Delete \"{0}\" from iPod?", t.DisplayTitle), "PodFlow", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            StopPlayback();
            SetJobState(true, "Deleting...", t.DisplayTitle, 50);
            SaveResult res = await Task.Run(() => IpodFileManager.DeleteTrack(_currentIpod, t));
            SetJobState(false);

            if (!HandleSaveResult(res)) return;
            ShowToast("Deleted " + t.DisplayTitle);
            await LoadLibraryAsync();
        }

        private void OnTemplatePlayRawClicked(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            IpodRawFileEntry entry = btn != null ? btn.Tag as IpodRawFileEntry : null;
            if (entry == null || !entry.IsMediaFile) return;

            TrackItem found = _library.Find(t => string.Equals(t.AbsolutePath, entry.AbsolutePath, StringComparison.OrdinalIgnoreCase));
            if (found != null) PlayTrack(found);
        }

        private void OnTemplateRevealRawClicked(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            IpodRawFileEntry entry = btn != null ? btn.Tag as IpodRawFileEntry : null;
            if (entry != null && File.Exists(entry.AbsolutePath))
            {
                try { Process.Start("explorer.exe", "/select,\"" + entry.AbsolutePath + "\""); } catch { }
            }
        }

        private void OpenEditModal(TrackItem track)
        {
            _editingTrack = track;
            _editPendingArtBytes = null;
            _editArtCleared = false;
            _editFrameCaptureStep = 0;
            _editFileReadonly.Text = track.IpodPath;
            _editTitleBox.Text = track.DisplayTitle;
            _editArtistBox.Text = track.Artist;
            _editAlbumBox.Text = track.Album;
            _editGenreBox.Text = track.Genre;

            string catLabel = TrackItem.CategoryKeyToDisplayLabel(track.Category, track.IsVideo);
            _editCategoryCombo.SelectedItem = catLabel;
            if (_editCategoryCombo.SelectedIndex < 0) _editCategoryCombo.SelectedIndex = 0;

            if (_editTvShowBox != null)
            {
                string showVal = !string.IsNullOrWhiteSpace(track.TvShow) ? track.TvShow : "";
                if (string.IsNullOrEmpty(showVal) && track.Category == "tvshow" && !string.IsNullOrWhiteSpace(track.Artist) && !track.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                    showVal = track.Artist;
                _editTvShowBox.Text = showVal;
            }
            if (_editSeasonBox != null) _editSeasonBox.Text = track.SeasonNumber > 0 ? track.SeasonNumber.ToString() : "";
            if (_editEpisodeBox != null) _editEpisodeBox.Text = track.EpisodeNumber > 0 ? track.EpisodeNumber.ToString() : "";

            UpdateEditTvFieldsVisibility();
            UpdateEditArtPreview(track.ArtworkData);
            _editModalOverlay.Visibility = Visibility.Visible;
        }

        private void UpdateEditTvFieldsVisibility()
        {
            string selCat = TrackItem.NormalizeCategoryKey((_editCategoryCombo != null && _editCategoryCombo.SelectedItem != null) ? _editCategoryCombo.SelectedItem.ToString() : "music", false);
            bool isTv = (selCat == "tvshow");
            bool isVid = (_editingTrack != null && _editingTrack.IsVideo) || TrackItem.IsVideoCategoryKey(selCat);

            if (_editTvRow != null)
                _editTvRow.Visibility = isTv ? Visibility.Visible : Visibility.Collapsed;
            if (_editGrabFrameBtn != null)
                _editGrabFrameBtn.Visibility = (isVid && _editingTrack != null && !string.IsNullOrEmpty(_editingTrack.AbsolutePath) && File.Exists(_editingTrack.AbsolutePath))
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private async void OnGrabFrameForEditingTrack(object sender, RoutedEventArgs e)
        {
            if (_editingTrack == null || string.IsNullOrEmpty(_editingTrack.AbsolutePath) || !File.Exists(_editingTrack.AbsolutePath))
            {
                ShowToast("Video file not found on iPod");
                return;
            }
            string ffmpegPath = VideoConverter.FindFfmpeg(_appRootDir);
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                ShowToast("FFmpeg not found - cannot capture video frame");
                return;
            }

            double[] fracs = new double[] { 0.15, 0.35, 0.55, 0.75 };
            double frac = fracs[_editFrameCaptureStep % fracs.Length];
            _editFrameCaptureStep++;

            if (_editGrabFrameBtn != null) _editGrabFrameBtn.IsEnabled = false;
            string vidPath = _editingTrack.AbsolutePath;
            int durMs = _editingTrack.LengthMs;
            byte[] frame = await Task.Run(() => VideoConverter.ExtractVideoThumbnailBytes(ffmpegPath, vidPath, durMs, frac));
            if (_editGrabFrameBtn != null) _editGrabFrameBtn.IsEnabled = true;

            if (frame != null && frame.Length >= 64)
            {
                _editPendingArtBytes = frame;
                _editArtCleared = false;
                UpdateEditArtPreview(frame);
                ShowToast(string.Format("Captured frame ({0}%) - click Save", (int)(frac * 100)));
            }
            else
            {
                ShowToast("Could not capture video frame");
            }
        }

        private void UpdateEditArtPreview(byte[] imgBytes)
        {
            if (_editArtPreviewBorder == null) return;
            BitmapImage bmp = BytesToBitmap(imgBytes, 140);
            if (bmp != null)
            {
                _editArtPreviewBorder.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
                _editArtPlaceholderIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                _editArtPreviewBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
                _editArtPlaceholderIcon.Visibility = Visibility.Visible;
            }
        }

        private void OpenCoverPickerForEditingTrack()
        {
            if (_editingTrack == null) return;
            string artist = _editArtistBox != null ? _editArtistBox.Text.Trim() : _editingTrack.Artist;
            string album = _editAlbumBox != null ? _editAlbumBox.Text.Trim() : _editingTrack.Album;
            string title = _editTitleBox != null ? _editTitleBox.Text.Trim() : _editingTrack.DisplayTitle;
            string selCat = TrackItem.NormalizeCategoryKey((_editCategoryCombo != null && _editCategoryCombo.SelectedItem != null) ? _editCategoryCombo.SelectedItem.ToString() : _editingTrack.Category, _editingTrack.IsVideo);
            bool isVid = _editingTrack.IsVideo || TrackItem.IsVideoCategoryKey(selCat);
            string q;
            if (isVid && selCat == "tvshow" && _editTvShowBox != null && !string.IsNullOrWhiteSpace(_editTvShowBox.Text))
                q = OnlineArtworkFetcher.CleanQueryPart(_editTvShowBox.Text.Trim());
            else if (isVid && selCat == "movie")
                q = OnlineArtworkFetcher.CleanQueryPart(title);
            else
                q = OnlineArtworkFetcher.BuildSearchQuery(artist, album, title);
            OpenCoverPicker(null, _editingTrack, title, q);
        }

        private void OnPickLocalArtForEditingTrack(object sender, RoutedEventArgs e)
        {
            byte[] img = PickLocalCoverImageFile();
            if (img != null)
            {
                _editPendingArtBytes = img;
                _editArtCleared = false;
                UpdateEditArtPreview(img);
            }
        }

        private async void OnSaveEditModalClicked(object sender, RoutedEventArgs e)
        {
            if (_editingTrack == null || _currentIpod == null) return;

            _editingTrack.Title = _editTitleBox.Text.Trim();
            _editingTrack.Artist = _editArtistBox.Text.Trim();
            _editingTrack.Album = _editAlbumBox.Text.Trim();
            _editingTrack.Genre = _editGenreBox.Text.Trim();
            string cat = TrackItem.NormalizeCategoryKey((_editCategoryCombo.SelectedItem ?? "Music").ToString(), _editingTrack.IsVideo);
            _editingTrack.Category = cat;
            _editingTrack.IsVideo = TrackItem.IsVideoCategoryKey(cat);
            _editingTrack.MediaType = TrackItem.CategoryKeyToMediaType(cat, _editingTrack.IsVideo);

            if (cat == "tvshow")
            {
                string showText = _editTvShowBox != null ? _editTvShowBox.Text.Trim() : "";
                if (string.IsNullOrWhiteSpace(showText))
                    showText = (!string.IsNullOrWhiteSpace(_editingTrack.Artist) && !_editingTrack.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                        ? _editingTrack.Artist
                        : _editingTrack.Title;
                _editingTrack.TvShow = showText;

                int seasonNum = 0, epNum = 0;
                if (_editSeasonBox != null) int.TryParse(_editSeasonBox.Text.Trim(), out seasonNum);
                if (_editEpisodeBox != null) int.TryParse(_editEpisodeBox.Text.Trim(), out epNum);
                _editingTrack.SeasonNumber = Math.Max(0, seasonNum);
                _editingTrack.EpisodeNumber = Math.Max(0, epNum);
                if (seasonNum > 0 && epNum > 0)
                    _editingTrack.TvEpisode = string.Format("S{0:D2}E{1:D2}", seasonNum, epNum);
                else if (epNum > 0)
                    _editingTrack.TvEpisode = string.Format("E{0:D2}", epNum);
                else
                    _editingTrack.TvEpisode = "";
            }
            else
            {
                _editingTrack.TvShow = "";
                _editingTrack.TvEpisode = "";
                _editingTrack.SeasonNumber = 0;
                _editingTrack.EpisodeNumber = 0;
            }

            if (_editArtCleared)
            {
                _editingTrack.SetArtworkBytes(null);
                _editingTrack.ArtworkCleared = true;
            }
            else if (_editPendingArtBytes != null && _editPendingArtBytes.Length >= 64)
            {
                _editingTrack.SetArtworkBytes(_editPendingArtBytes);
                _editingTrack.ArtworkNeedsSync = true;
            }

            _editModalOverlay.Visibility = Visibility.Collapsed;
            StopPlayback();

            SetJobState(true, "Saving...", _editingTrack.Title, 60);
            SaveResult res = await Task.Run(() => IpodFileManager.UpdateTrackMetadata(_currentIpod, _editingTrack));
            SetJobState(false);

            if (!HandleSaveResult(res)) return;
            ShowToast(res.SignedWithHash58 ? "Saved (Hash58 signed)" : "Saved");
            await LoadLibraryAsync();
        }

        private bool HandleSaveResult(SaveResult res)
        {
            if (res == null) return false;
            if (res.NeedsFirewireGuid)
            {
                OpenRepairModal();
                return false;
            }
            if (!res.Success)
            {
                MessageBox.Show(res.Message ?? "Failed to save database.", "PodFlow", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            return true;
        }

        // ======================= DRAG & DROP + BATCH SYNC =======================
        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                if (_dropOverlay != null) _dropOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private async void OnWindowDrop(object sender, DragEventArgs e)
        {
            if (_dropOverlay != null) _dropOverlay.Visibility = Visibility.Collapsed;
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;

            if (_activeView == "converter" && dropped.Length == 1 && VideoConverter.IsVideoFile(dropped[0]))
            {
                SetSelectedTranscodeVideo(dropped[0]);
                return;
            }

            await BatchImportFilesAsync(dropped);
        }

        private async void OnAddMusicClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null) { ShowToast("Connect an iPod first"); return; }

            OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Add Music or Media to iPod",
                Multiselect = true,
                Filter = "Media Files (*.mp3;*.m4a;*.wav;*.aac;*.flac;*.ogg;*.mp4;*.m4v;*.mkv;*.avi;*.mov)|*.mp3;*.m4a;*.wav;*.aac;*.flac;*.ogg;*.mp4;*.m4v;*.mkv;*.avi;*.mov|All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog() == true)
            {
                await BatchImportFilesAsync(ofd.FileNames);
            }
        }

        private async void OnQuickConvertAndTransferVideoClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null) { ShowToast("Connect an iPod first"); return; }

            OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Add Video to iPod (Auto-Converts to Native Format)",
                Multiselect = true,
                Filter = "Video Files (*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv;*.flv;*.m4v)|*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv;*.flv;*.m4v|All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog() == true)
            {
                await BatchImportFilesAsync(ofd.FileNames);
            }
        }

        private async Task BatchImportFilesAsync(string[] filePaths)
        {
            if (_currentIpod == null) { ShowToast("Connect an iPod first"); return; }
            if (_isBusy || filePaths == null || filePaths.Length == 0) return;

            // Pre-check Hash58 GUID BEFORE copying gigabytes of files!
            if (_currentIpod.RequiresHash58 && string.IsNullOrEmpty(ItunesDbHash58.NormalizeFirewireGuid(_currentIpod.FirewireGuid)))
            {
                OpenRepairModal();
                return;
            }

            // Release any open media file handle on the iPod drive before syncing
            StopPlayback();

            _jobCts = new CancellationTokenSource();
            CancellationToken ct = _jobCts.Token;
            string ffmpegPath = VideoConverter.FindFfmpeg(_appRootDir);
            string tempDir = System.IO.Path.Combine(_appRootDir, "converted_videos");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

            TranscodePreset preset = (_transcodePresetCombo != null && _transcodePresetCombo.SelectedItem is TranscodePreset)
                ? (TranscodePreset)_transcodePresetCombo.SelectedItem
                : TranscodePreset.GetPresets()[0];

            List<TrackItem> addedTracks = new List<TrackItem>();
            List<string> failedErrors = new List<string>();
            bool addedAnyVideo = false;
            int total = filePaths.Length;

            try
            {
                for (int i = 0; i < total; i++)
                {
                    if (ct.IsCancellationRequested) break;
                    string f = filePaths[i];
                    if (!File.Exists(f)) continue;

                    string name = System.IO.Path.GetFileName(f);
                    string sourceToCopy = f;
                    string customTitle = null;
                    string customCategory = null;
                    byte[] preservedArtBytes = null;
                    bool deleteTempAfter = false;

                    if (VideoConverter.IsVideoFile(f))
                    {
                        if (string.IsNullOrEmpty(ffmpegPath))
                        {
                            failedErrors.Add(name + ": FFmpeg not found (place ffmpeg.exe in tools\\ or use Portable release ZIP).");
                            continue;
                        }

                        // Preserve embedded cover art from source video before FFmpeg transcoding drops attached pics
                        preservedArtBytes = ArtworkDbManager.ExtractEmbeddedCoverArt(f);

                        SetJobState(true, string.Format("Converting {0}/{1}: {2}", i + 1, total, name), "iPod H.264 Baseline L3.0", 2);
                        string outVid = System.IO.Path.Combine(tempDir, string.Format("ipod_{0}.m4v", Guid.NewGuid().ToString("N").Substring(0, 8)));

                        _activeConverter = new VideoConverter();
                        int fileIdx = i;
                        _activeConverter.ProgressChanged += (s, args) =>
                        {
                            SetJobState(true, string.Format("Converting {0}/{1}: {2}", fileIdx + 1, total, name), args.StatusText, args.Percent);
                        };

                        bool ok = await _activeConverter.ConvertAsync(ffmpegPath, f, outVid, preset);
                        string convErr = _activeConverter.LastError;
                        _activeConverter = null;
                        if (ct.IsCancellationRequested) break;
                        if (!ok)
                        {
                            failedErrors.Add(string.Format("{0}: {1}", name, convErr ?? "Conversion failed"));
                            continue;
                        }

                        sourceToCopy = outVid;
                        customTitle = System.IO.Path.GetFileNameWithoutExtension(f);
                        customCategory = (_activeView == "video" && !string.Equals(_activeVideoCategoryFilter, "all", StringComparison.OrdinalIgnoreCase))
                            ? _activeVideoCategoryFilter
                            : "movie";
                        deleteTempAfter = true;
                        addedAnyVideo = true;
                    }
                    else if (VideoConverter.NeedsAudioConversionForIpod(f))
                    {
                        if (string.IsNullOrEmpty(ffmpegPath))
                        {
                            failedErrors.Add(name + ": FFmpeg not found (needed to convert FLAC/OGG/WMA).");
                            continue;
                        }

                        SetJobState(true, string.Format("Converting audio {0}/{1}: {2}", i + 1, total, name), "AAC 256kbps", 15);
                        string outAud = System.IO.Path.Combine(tempDir, string.Format("ipod_{0}.m4a", Guid.NewGuid().ToString("N").Substring(0, 8)));

                        _activeConverter = new VideoConverter();
                        bool ok = await _activeConverter.ConvertAudioToM4aAsync(ffmpegPath, f, outAud);
                        string convErr = _activeConverter.LastError;
                        _activeConverter = null;
                        if (ct.IsCancellationRequested) break;
                        if (!ok)
                        {
                            failedErrors.Add(string.Format("{0}: {1}", name, convErr ?? "Audio conversion failed"));
                            continue;
                        }

                        sourceToCopy = outAud;
                        customTitle = System.IO.Path.GetFileNameWithoutExtension(f);
                        deleteTempAfter = true;
                    }

                    int copyIdx = i;
                    SetJobState(true, string.Format("Copying {0}/{1}: {2}", i + 1, total, name), "Writing to iPod...", 5);
                    try
                    {
                        TrackItem copied = await Task.Run(() =>
                        {
                            TrackItem trk = IpodFileManager.CopyFileToIpodOnly(
                                _currentIpod,
                                sourceToCopy,
                                ffmpegPath,
                                customTitle,
                                null,
                                null,
                                customCategory,
                                (doneBytes, totalBytes) =>
                                {
                                    double pct = totalBytes > 0 ? Math.Min(95.0, (doneBytes * 100.0) / totalBytes) : 50.0;
                                    string detail = string.Format("{0:0.1} / {1:0.1} MB", doneBytes / (1024.0 * 1024.0), totalBytes / (1024.0 * 1024.0));
                                    SetJobState(true, string.Format("Copying {0}/{1}: {2}", copyIdx + 1, total, name), detail, pct);
                                },
                                ct,
                                null,
                                0,
                                0,
                                preservedArtBytes);
                            if (deleteTempAfter) try { File.Delete(sourceToCopy); } catch { }
                            return trk;
                        });
                        if (copied != null) addedTracks.Add(copied);
                    }
                    catch (OperationCanceledException)
                    {
                        if (deleteTempAfter) try { File.Delete(sourceToCopy); } catch { }
                        break;
                    }
                    catch (Exception copyEx)
                    {
                        if (deleteTempAfter) try { File.Delete(sourceToCopy); } catch { }
                        failedErrors.Add(string.Format("{0}: {1}", name, copyEx.Message));
                    }
                }

                if (addedTracks.Count > 0)
                {
                    bool anyNewArt = false;
                    foreach (TrackItem at in addedTracks)
                    {
                        if (at.HasArtwork) { anyNewArt = true; break; }
                    }

                    SetJobState(true, "Signing iTunesDB...", "Hash58", 96);
                    SaveResult res = await Task.Run(() =>
                    {
                        ParsedItunesDb meta;
                        List<TrackItem> lib = IpodFileManager.LoadLibrary(_currentIpod.RootPath, out meta, anyNewArt);
                        IpodFileManager.MergeTracksWithoutDuplicates(lib, addedTracks);
                        return IpodFileManager.SaveLibrary(_currentIpod, lib, meta, false, anyNewArt);
                    });

                    SetJobState(false);
                    if (!HandleSaveResult(res)) return;

                    ShowToast(string.Format("Added {0} file(s) · {1}", addedTracks.Count, res.SignedWithHash58 ? "Hash58 Signed" : "Synced"));
                    await LoadLibraryAsync();
                    if (addedAnyVideo) SwitchView("video");
                }

                if (failedErrors.Count > 0)
                {
                    MessageBox.Show(string.Join("\n", failedErrors.ToArray()), "PodFlow Sync", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Sync error: " + ex.Message, "PodFlow", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetJobState(false);
                _jobCts = null;
            }
        }

        // ======================= CONVERTER STUDIO ACTIONS =======================
        private void UpdateTranscodeTvFieldsVisibility()
        {
            if (_transcodeTvRow == null || _transcodeCategoryCombo == null) return;
            string cat = TrackItem.NormalizeCategoryKey((_transcodeCategoryCombo.SelectedItem ?? "Movie").ToString(), true);
            _transcodeTvRow.Visibility = (cat == "tvshow") ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnPickTranscodeArtClicked()
        {
            byte[] img = PickLocalCoverImageFile();
            if (img != null && img.Length >= 64)
            {
                _transcodeCustomArtBytes = img;
                UpdateTranscodeArtPreview(img);
            }
        }

        private void UpdateTranscodeArtPreview(byte[] imgBytes)
        {
            if (_transcodeArtPreviewBorder == null) return;
            BitmapImage bmp = BytesToBitmap(imgBytes, 88);
            if (bmp != null)
            {
                _transcodeArtPreviewBorder.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
                if (_transcodeArtPlaceholder != null) _transcodeArtPlaceholder.Visibility = Visibility.Collapsed;
                if (_transcodeArtStatusText != null) _transcodeArtStatusText.Text = "Custom cover selected";
            }
            else
            {
                _transcodeArtPreviewBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
                if (_transcodeArtPlaceholder != null) _transcodeArtPlaceholder.Visibility = Visibility.Visible;
                if (_transcodeArtStatusText != null) _transcodeArtStatusText.Text = "Auto-captures poster frame on convert";
            }
        }

        private void SetSelectedTranscodeVideo(string filePath)
        {
            _selectedVideoPath = filePath;
            _transcodeFileText.Text = System.IO.Path.GetFileName(filePath);
            _transcodeFileText.SetBinding(TextBlock.ForegroundProperty, new Binding("AccentLightBrush") { Source = _tm });
            _transcodeTitleInput.Text = System.IO.Path.GetFileNameWithoutExtension(filePath);

            // Auto-detect embedded cover art if the source video already has one
            byte[] emb = ArtworkDbManager.ExtractEmbeddedCoverArt(filePath);
            if (emb != null && emb.Length >= 64)
            {
                _transcodeCustomArtBytes = emb;
                UpdateTranscodeArtPreview(emb);
                if (_transcodeArtStatusText != null) _transcodeArtStatusText.Text = "Embedded cover found";
            }
            else
            {
                _transcodeCustomArtBytes = null;
                UpdateTranscodeArtPreview(null);
            }
        }

        private void OnTranscodeBrowseClicked(object sender, MouseButtonEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Select Video File",
                Filter = "Video Files (*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm;*.flv;*.m4v)|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm;*.flv;*.m4v|All Files (*.*)|*.*"
            };
            if (ofd.ShowDialog() == true) SetSelectedTranscodeVideo(ofd.FileName);
        }

        private async void OnStartTranscodingClicked(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (string.IsNullOrEmpty(_selectedVideoPath) || !File.Exists(_selectedVideoPath))
            {
                ShowToast("Select a video file first");
                return;
            }

            bool transfer = (_transcodeAutoTransferCheck.IsChecked == true);
            if (transfer && _currentIpod != null && _currentIpod.RequiresHash58 &&
                string.IsNullOrEmpty(ItunesDbHash58.NormalizeFirewireGuid(_currentIpod.FirewireGuid)))
            {
                OpenRepairModal();
                return;
            }

            TranscodePreset preset = (_transcodePresetCombo.SelectedItem as TranscodePreset) ?? TranscodePreset.GetPresets()[0];
            string outDir = System.IO.Path.Combine(_appRootDir, "converted_videos");
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            string safeBase = System.IO.Path.GetFileNameWithoutExtension(_selectedVideoPath).Replace(" ", "_");
            string outputFile = System.IO.Path.Combine(outDir, string.Format("{0}_ipod.{1}", safeBase, preset.FileExtension ?? "m4v"));
            string ffmpegPath = VideoConverter.FindFfmpeg(_appRootDir);

            _transcodeStartBtn.IsEnabled = false;
            SetJobState(true, "Converting " + System.IO.Path.GetFileName(_selectedVideoPath), preset.Name, 2);

            _activeConverter = new VideoConverter();
            _activeConverter.ProgressChanged += (s, args) =>
            {
                SetJobState(true, "Converting " + System.IO.Path.GetFileName(_selectedVideoPath), args.StatusText, args.Percent);
            };

            bool ok = await _activeConverter.ConvertAsync(ffmpegPath, _selectedVideoPath, outputFile, preset);
            string err = _activeConverter.LastError;
            _activeConverter = null;
            _transcodeStartBtn.IsEnabled = true;

            if (!ok)
            {
                SetJobState(false);
                if (err != "Cancelled")
                    MessageBox.Show("Conversion failed: " + (err ?? "Unknown error"), "PodFlow", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (transfer && _currentIpod != null)
            {
                StopPlayback();
                _jobCts = new CancellationTokenSource();
                CancellationToken ct = _jobCts.Token;
                SetJobState(true, "Copying video to iPod...", System.IO.Path.GetFileName(outputFile), 5);
                string title = !string.IsNullOrWhiteSpace(_transcodeTitleInput.Text) ? _transcodeTitleInput.Text.Trim() : System.IO.Path.GetFileNameWithoutExtension(_selectedVideoPath);
                string artist = !string.IsNullOrWhiteSpace(_transcodeArtistInput.Text) ? _transcodeArtistInput.Text.Trim() : "Unknown Artist";
                string cat = TrackItem.NormalizeCategoryKey((_transcodeCategoryCombo.SelectedItem ?? "Movie").ToString(), true);
                string tvShow = (cat == "tvshow" && _transcodeShowInput != null) ? _transcodeShowInput.Text.Trim() : "";
                int seasonNum = 0, epNum = 0;
                if (cat == "tvshow")
                {
                    if (_transcodeSeasonInput != null) int.TryParse(_transcodeSeasonInput.Text.Trim(), out seasonNum);
                    if (_transcodeEpisodeInput != null) int.TryParse(_transcodeEpisodeInput.Text.Trim(), out epNum);
                    if (string.IsNullOrWhiteSpace(tvShow)) tvShow = !artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase) ? artist : title;
                }
                string albumVal = !string.IsNullOrWhiteSpace(tvShow) ? tvShow : "Videos";
                byte[] customArt = _transcodeCustomArtBytes;

                try
                {
                    SaveResult res = await Task.Run(() =>
                    {
                        TrackItem trk = IpodFileManager.CopyFileToIpodOnly(
                            _currentIpod,
                            outputFile,
                            ffmpegPath,
                            title,
                            artist,
                            albumVal,
                            cat,
                            (doneBytes, totalBytes) =>
                            {
                                double pct = totalBytes > 0 ? Math.Min(92.0, (doneBytes * 100.0) / totalBytes) : 50.0;
                                string detail = string.Format("{0:0.1} / {1:0.1} MB", doneBytes / (1024.0 * 1024.0), totalBytes / (1024.0 * 1024.0));
                                SetJobState(true, "Copying video to iPod...", detail, pct);
                            },
                            ct,
                            tvShow,
                            seasonNum,
                            epNum,
                            customArt);

                        SetJobState(true, "Signing iTunesDB...", "Hash58", 96);
                        ParsedItunesDb meta;
                        bool hasNewArt = trk.HasArtwork;
                        List<TrackItem> lib = IpodFileManager.LoadLibrary(_currentIpod.RootPath, out meta, hasNewArt);
                        IpodFileManager.MergeTracksWithoutDuplicates(lib, new TrackItem[] { trk });
                        return IpodFileManager.SaveLibrary(_currentIpod, lib, meta, false, hasNewArt);
                    });

                    SetJobState(false);
                    if (!HandleSaveResult(res)) return;
                    ShowToast(res.SignedWithHash58 ? "Video synced (Hash58 signed)" : "Video synced");
                    await LoadLibraryAsync();
                    SwitchView("video");
                }
                catch (OperationCanceledException)
                {
                    SetJobState(false);
                    ShowToast("Video transfer cancelled");
                }
                catch (Exception ex)
                {
                    SetJobState(false);
                    MessageBox.Show("Video transfer failed: " + ex.Message, "PodFlow", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    _jobCts = null;
                }
            }
            else
            {
                SetJobState(false);
                ShowToast("Saved to converted_videos");
            }
        }

        // ======================= REPAIR, BACKUP, EXPORT, EJECT =======================
        private async void OnRebuildSignedDbClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null || _isBusy) return;

            string enteredGuid = ItunesDbHash58.NormalizeFirewireGuid(_repairGuidInput.Text);
            if (!string.IsNullOrEmpty(enteredGuid))
            {
                _currentIpod.FirewireGuid = enteredGuid;
            }

            if (_currentIpod.RequiresHash58 && string.IsNullOrEmpty(_currentIpod.FirewireGuid))
            {
                MessageBox.Show("Enter the 16-character FireWire GUID (USB serial) so the iPod Classic 6G/7G accepts the rebuilt database.", "GUID Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _repairModalOverlay.Visibility = Visibility.Collapsed;
            StopPlayback();
            SetJobState(true, "Scanning iPod folders & rebuilding signed iTunesDB...", _currentIpod.RootPath, 35);

            SaveResult res = await Task.Run(() =>
            {
                List<TrackItem> scanned = IpodFileManager.ScanMusicDirectory(_currentIpod.RootPath);
                // Preserve metadata from existing DB if any matches by path
                if (_library != null && _library.Count > 0)
                {
                    Dictionary<string, TrackItem> prevByPath = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
                    foreach (var old in _library)
                    {
                        if (!string.IsNullOrEmpty(old.AbsolutePath)) prevByPath[old.AbsolutePath] = old;
                    }
                    foreach (var s in scanned)
                    {
                        TrackItem old;
                        if (!string.IsNullOrEmpty(s.AbsolutePath) && prevByPath.TryGetValue(s.AbsolutePath, out old))
                        {
                            if (!string.IsNullOrWhiteSpace(old.Title) && old.Title != "Unknown Title") s.Title = old.Title;
                            if (!string.IsNullOrWhiteSpace(old.Artist) && old.Artist != "Unknown Artist") s.Artist = old.Artist;
                            if (!string.IsNullOrWhiteSpace(old.Album) && old.Album != "Unknown Album") s.Album = old.Album;
                            if (!string.IsNullOrWhiteSpace(old.Genre)) s.Genre = old.Genre;
                            if (old.LengthMs > 0) s.LengthMs = old.LengthMs;
                            if (old.Bitrate > 0) s.Bitrate = old.Bitrate;
                            if (old.DbId != 0) s.DbId = old.DbId;
                            if (old.MhiiLink > 0) s.MhiiLink = old.MhiiLink;
                            if (old.HasArtwork) s.SetArtworkBytes(old.ArtworkData);
                        }
                    }
                }
                return IpodFileManager.SaveLibrary(_currentIpod, scanned, _currentDbMeta, false, true);
            });

            SetJobState(false);
            if (!HandleSaveResult(res)) return;

            ShowToast(res.SignedWithHash58 ? "Rebuilt & signed (Hash58)" : "Database rebuilt");
            await LoadLibraryAsync();
        }

        private async void OnRestoreBackupClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null) return;
            string src;
            if (IpodFileManager.RestoreBackup(_currentIpod.RootPath, out src))
            {
                _repairModalOverlay.Visibility = Visibility.Collapsed;
                ShowToast("Restored backup: " + System.IO.Path.GetFileName(src));
                await LoadLibraryAsync();
            }
            else
            {
                ShowToast("No backup found");
            }
        }

        private async void OnExportLibraryClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null || _library.Count == 0 || _isBusy) return;

            var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Select Export Folder" };
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            string dest = dialog.SelectedPath;
            int total = _library.Count;
            int done = 0;

            SetJobState(true, "Exporting...", string.Format("0 / {0}", total), 0);
            await Task.Run(() =>
            {
                foreach (var t in _library)
                {
                    try { IpodFileManager.ExportTrack(t, dest); } catch { }
                    done++;
                    if (done % 5 == 0 || done == total)
                        SetJobState(true, "Exporting...", string.Format("{0} / {1}", done, total), ((double)done / total) * 100.0);
                }
            });
            SetJobState(false);
            ShowToast(string.Format("Exported {0} files", done));
        }

        private void OnSafeEjectClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null) return;
            StopPlayback();
            string msg;
            if (IpodHardwareProbe.SafeEjectDrive(_currentIpod.RootPath, out msg))
            {
                ShowToast(msg);
                RefreshDevices();
            }
            else
            {
                MessageBox.Show(msg, "Eject", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnChooseCustomFolder(object sender, RoutedEventArgs e)
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Select iPod Drive or Folder" };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                string path = dialog.SelectedPath;
                string ipodControl = System.IO.Path.Combine(path, "iPod_Control");
                if (!Directory.Exists(ipodControl))
                {
                    if (MessageBox.Show("Initialize iPod folder structure here?", "PodFlow", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                        IpodDevice.EnsureInitialized(path);
                }

                IpodDevice dev = IpodDevice.InspectDirectory(path, null, true);
                if (dev != null)
                {
                    if (_devices.Count == 0) _deviceCombo.Items.Clear();
                    _devices.Insert(0, dev);
                    _deviceCombo.Items.Insert(0, dev);
                    _deviceCombo.SelectedIndex = 0;
                }
            }
        }

        // ======================= ARTWORK REVIEW, ONLINE FETCH & COVER PICKER =======================
        private static BitmapImage BytesToBitmap(byte[] bytes, int decodeWidth = 180)
        {
            if (bytes == null || bytes.Length < 64) return null;
            try
            {
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.DecodePixelWidth = decodeWidth;
                    img.StreamSource = ms;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch { return null; }
        }

        private byte[] PickLocalCoverImageFile()
        {
            OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Select Album Cover Image",
                Filter = "Image Files (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif|All Files (*.*)|*.*"
            };
            if (ofd.ShowDialog() != true) return null;

            try
            {
                byte[] raw = File.ReadAllBytes(ofd.FileName);
                byte[] normalized = OnlineArtworkFetcher.NormalizeCoverImage(raw);
                if (normalized == null)
                {
                    ShowToast("Unsupported image file");
                    return null;
                }
                return normalized;
            }
            catch (Exception ex)
            {
                ShowToast("Image error: " + ex.Message);
                return null;
            }
        }

        private void OnToggleMissingOnlyClicked(object sender, RoutedEventArgs e)
        {
            _artworkMissingOnly = !_artworkMissingOnly;
            UpdateArtworkFilterButtonStyle();
            RebuildArtworkGrid();
        }

        private void OnToggleVideosOnlyArtworkClicked(object sender, RoutedEventArgs e)
        {
            _artworkVideosOnly = !_artworkVideosOnly;
            UpdateArtworkFilterButtonStyle();
            RebuildArtworkGrid();
        }

        private void UpdateArtworkFilterButtonStyle()
        {
            if (_artworkFilterMissingBtn != null)
            {
                if (_artworkMissingOnly)
                {
                    _artworkFilterMissingBtn.SetBinding(Button.BackgroundProperty, new Binding("AccentSoftBrush") { Source = _tm });
                    _artworkFilterMissingBtn.SetBinding(Button.BorderBrushProperty, new Binding("AccentBrush") { Source = _tm });
                }
                else
                {
                    _artworkFilterMissingBtn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
                    _artworkFilterMissingBtn.SetBinding(Button.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
                }
            }
            if (_artworkFilterVideosBtn != null)
            {
                if (_artworkVideosOnly)
                {
                    _artworkFilterVideosBtn.SetBinding(Button.BackgroundProperty, new Binding("AccentSoftBrush") { Source = _tm });
                    _artworkFilterVideosBtn.SetBinding(Button.BorderBrushProperty, new Binding("AccentBrush") { Source = _tm });
                }
                else
                {
                    _artworkFilterVideosBtn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
                    _artworkFilterVideosBtn.SetBinding(Button.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
                }
            }
        }

        private void UpdateArtworkBadgeAndApplyButton()
        {
            int missing = 0;
            int pendingApproved = 0;
            int needsSyncAlbums = 0;
            if (_artworkGroups != null)
            {
                foreach (AlbumArtGroup g in _artworkGroups)
                {
                    if (!g.HasAnyArt) missing++;
                    if (g.HasPendingArt && g.IsApproved) pendingApproved++;
                    else if (g.HasExistingArt && g.Tracks.Exists(t => t.ArtworkNeedsSync)) needsSyncAlbums++;
                }
            }

            if (_artworkBadge != null)
            {
                _artworkBadge.Text = (missing > 0 ? missing : (_artworkGroups != null ? _artworkGroups.Count : 0)).ToString();
            }

            int totalToApply = pendingApproved + needsSyncAlbums;
            if (_artworkApplyBtn != null && _artworkApplyLabel != null)
            {
                if (pendingApproved > 0)
                    _artworkApplyLabel.Text = string.Format("Apply ({0})", totalToApply);
                else if (needsSyncAlbums > 0)
                    _artworkApplyLabel.Text = string.Format("Sync Art ({0})", needsSyncAlbums);
                else
                    _artworkApplyLabel.Text = "Apply";

                _artworkApplyBtn.IsEnabled = totalToApply > 0 && !_isBusy;
                _artworkApplyBtn.Opacity = (totalToApply > 0 && !_isBusy) ? 1.0 : 0.45;
            }
        }

        private void RebuildArtworkGrid()
        {
            if (_artworkWrapPanel == null) return;
            _artworkWrapPanel.Children.Clear();
            _artworkCardMap.Clear();

            string q = (_artworkSearchBox != null && _artworkSearchBox.Text != null)
                ? _artworkSearchBox.Text.Trim().ToLowerInvariant()
                : "";

            int shown = 0;
            if (_artworkGroups != null)
            {
                foreach (AlbumArtGroup grp in _artworkGroups)
                {
                    if (_artworkMissingOnly && grp.HasExistingArt && !grp.HasPendingArt) continue;
                    if (_artworkVideosOnly && !grp.IsVideoGroup) continue;
                    if (!string.IsNullOrEmpty(q))
                    {
                        bool match = (grp.AlbumTitle != null && grp.AlbumTitle.ToLowerInvariant().Contains(q)) ||
                                     (grp.ArtistName != null && grp.ArtistName.ToLowerInvariant().Contains(q)) ||
                                     (grp.CategoryTagLabel != null && grp.CategoryTagLabel.ToLowerInvariant().Contains(q)) ||
                                     (grp.SampleSongTitle != null && grp.SampleSongTitle.ToLowerInvariant().Contains(q));
                        if (!match) continue;
                    }

                    Border card = CreateArtworkCard(grp);
                    _artworkWrapPanel.Children.Add(card);
                    shown++;
                }
            }

            if (_artworkEmptyState != null)
            {
                _artworkEmptyState.Visibility = (shown == 0) ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdateArtworkBadgeAndApplyButton();
        }

        private Border CreateArtworkCard(AlbumArtGroup grp)
        {
            Border card = new Border
            {
                Width = 176,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9),
                Margin = new Thickness(0, 0, 12, 12)
            };
            card.SetBinding(Border.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
            card.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

            StackPanel stack = new StackPanel();

            // 156x156 rounded cover preview (click to open visual cover picker!)
            Border coverBox = new Border
            {
                Width = 156,
                Height = 156,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(2),
                Cursor = Cursors.Hand,
                ToolTip = "Click to pick or search album art",
                Margin = new Thickness(0, 0, 0, 8)
            };
            coverBox.MouseLeftButtonDown += (s, e) => OpenCoverPickerForGroup(grp);

            Grid coverInner = new Grid();
            Path placeholder = ModernControls.CreateVectorIcon(grp.IsVideoGroup ? ModernControls.GeomVideo : ModernControls.GeomMusic, 30, null, "TextMuted");
            coverInner.Children.Add(placeholder);

            // Top-left pending status pill
            Border statusPill = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            TextBlock statusPillText = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            statusPill.Child = statusPillText;
            coverInner.Children.Add(statusPill);

            // Bottom-left subtle video category pill on video cards
            if (grp.IsVideoGroup && !string.IsNullOrEmpty(grp.CategoryTagLabel))
            {
                Border catPill = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(190, 10, 14, 22)),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(6, 0, 0, 6)
                };
                catPill.Child = new TextBlock
                {
                    Text = grp.CategoryTagLabel,
                    FontSize = 9.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                };
                coverInner.Children.Add(catPill);
            }

            // Top-right track count pill (only when >1 song shares the album)
            if (grp.Tracks.Count > 1)
            {
                Border countPill = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(185, 10, 14, 22)),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 6, 6, 0)
                };
                countPill.Child = new TextBlock
                {
                    Text = grp.Tracks.Count.ToString(),
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                };
                coverInner.Children.Add(countPill);
            }

            coverBox.Child = coverInner;
            stack.Children.Add(coverBox);

            // Album title + Artist (1 crisp line each)
            TextBlock titleTxt = new TextBlock
            {
                Text = grp.AlbumTitle,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = grp.AlbumTitle
            };
            titleTxt.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = _tm });
            stack.Children.Add(titleTxt);

            TextBlock artistTxt = new TextBlock
            {
                Text = grp.ArtistName,
                FontSize = 10.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 8),
                ToolTip = grp.ArtistName
            };
            artistTxt.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = _tm });
            stack.Children.Add(artistTxt);

            // 4-icon bottom action bar: Approve/Skip · Next Match · Search Picker · Local File
            Grid actionBar = new Grid();
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Path approveIcon = ModernControls.CreateVectorIcon(ModernControls.GeomCheck, 12, null, "TextMuted");
            Button approveBtn = CreateMiniCardButton(approveIcon, "Approve / Skip fetched cover", (s, e) =>
            {
                if (!grp.HasPendingArt) return;
                grp.IsApproved = !grp.IsApproved;
                RefreshSingleArtworkCard(grp);
                UpdateArtworkBadgeAndApplyButton();
            });
            Grid.SetColumn(approveBtn, 0);
            actionBar.Children.Add(approveBtn);

            Button nextBtn = CreateMiniCardButton(ModernControls.CreateVectorIcon(ModernControls.GeomRefresh, 12, null, "TextSecondary"), "Fetch / Next online cover", (s, e) => OnCycleGroupCandidateAsync(grp));
            Grid.SetColumn(nextBtn, 1);
            actionBar.Children.Add(nextBtn);

            Button searchBtn = CreateMiniCardButton(ModernControls.CreateVectorIcon(ModernControls.GeomSearch, 12, null, "TextSecondary"), "Search & pick cover", (s, e) => OpenCoverPickerForGroup(grp));
            Grid.SetColumn(searchBtn, 2);
            actionBar.Children.Add(searchBtn);

            Button fileBtn = CreateMiniCardButton(ModernControls.CreateVectorIcon(ModernControls.GeomFolder, 12, null, "TextSecondary"), "Pick image from PC", (s, e) =>
            {
                byte[] localBytes = PickLocalCoverImageFile();
                if (localBytes != null)
                {
                    grp.PendingArtBytes = localBytes;
                    grp.IsApproved = true;
                    RefreshSingleArtworkCard(grp);
                    UpdateArtworkBadgeAndApplyButton();
                }
            });
            Grid.SetColumn(fileBtn, 3);
            actionBar.Children.Add(fileBtn);

            stack.Children.Add(actionBar);
            card.Child = stack;

            ArtworkCardRefs refs = new ArtworkCardRefs
            {
                CardBorder = card,
                CoverBorder = coverBox,
                PlaceholderIcon = placeholder,
                StatusPill = statusPill,
                StatusPillText = statusPillText,
                ApproveBtn = approveBtn,
                ApproveIcon = approveIcon
            };
            _artworkCardMap[grp.GroupKey] = refs;
            RefreshSingleArtworkCard(grp);
            return card;
        }

        private Button CreateMiniCardButton(UIElement content, string tooltip, RoutedEventHandler onClick)
        {
            Button btn = new Button
            {
                Content = content,
                Height = 26,
                Margin = new Thickness(2, 0, 2, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.MouseEnter += (s, e) => { if (btn.Background == Brushes.Transparent) btn.Background = _tm.SurfaceHover; };
            btn.MouseLeave += (s, e) => { if (btn.Background == _tm.SurfaceHover) btn.Background = Brushes.Transparent; };
            btn.Click += onClick;
            return btn;
        }

        private void RefreshSingleArtworkCard(AlbumArtGroup grp)
        {
            ArtworkCardRefs refs;
            if (grp == null || !_artworkCardMap.TryGetValue(grp.GroupKey, out refs)) return;

            BitmapImage bmp = grp.CreateDisplayBitmap();
            if (bmp != null)
            {
                refs.CoverBorder.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
                refs.PlaceholderIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                refs.CoverBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
                refs.PlaceholderIcon.Visibility = Visibility.Visible;
            }

            if (grp.HasPendingArt)
            {
                refs.StatusPill.Visibility = Visibility.Visible;
                refs.ApproveBtn.IsEnabled = true;
                refs.ApproveBtn.Opacity = 1.0;

                if (grp.IsApproved)
                {
                    refs.CoverBorder.BorderBrush = _tm.SuccessBrush;
                    refs.StatusPill.Background = _tm.SuccessBrush;
                    refs.StatusPillText.Text = "Ready";
                    refs.ApproveBtn.Background = _tm.SuccessBrush;
                    refs.ApproveIcon.Fill = Brushes.White;
                }
                else
                {
                    refs.CoverBorder.BorderBrush = _tm.WarningBrush;
                    refs.StatusPill.Background = new SolidColorBrush(Color.FromArgb(200, 30, 41, 59));
                    refs.StatusPillText.Text = "Skipped";
                    refs.ApproveBtn.Background = Brushes.Transparent;
                    refs.ApproveIcon.SetBinding(Shape.FillProperty, new Binding("TextMuted") { Source = _tm });
                }
            }
            else
            {
                refs.CoverBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
                refs.StatusPill.Visibility = grp.IsFetching ? Visibility.Visible : Visibility.Collapsed;
                if (grp.IsFetching)
                {
                    refs.StatusPill.Background = _tm.AccentBrush;
                    refs.StatusPillText.Text = "...";
                }
                refs.ApproveBtn.Background = Brushes.Transparent;
                refs.ApproveBtn.IsEnabled = false;
                refs.ApproveBtn.Opacity = 0.25;
                refs.ApproveIcon.SetBinding(Shape.FillProperty, new Binding("TextMuted") { Source = _tm });
            }
        }

        private async void OnCycleGroupCandidateAsync(AlbumArtGroup grp)
        {
            if (grp == null || grp.IsFetching) return;
            grp.IsFetching = true;
            RefreshSingleArtworkCard(grp);

            try
            {
                if (grp.Candidates == null || grp.Candidates.Count == 0)
                {
                    List<ArtworkSearchCandidate> found = grp.IsVideoGroup
                        ? await OnlineArtworkFetcher.SearchVideoAsync(grp.AlbumTitle, grp.ArtistName, grp.VideoCategory)
                        : await OnlineArtworkFetcher.SearchAsync(grp.ArtistName, grp.AlbumTitle, grp.SampleSongTitle);
                    grp.Candidates = found ?? new List<ArtworkSearchCandidate>();
                    grp.CandidateIndex = -1;
                }

                if (grp.Candidates.Count == 0)
                {
                    // For videos with no online poster match, automatically grab & cycle crisp video frames!
                    if (grp.IsVideoGroup && !string.IsNullOrEmpty(grp.VideoFilePath) && File.Exists(grp.VideoFilePath))
                    {
                        string ffmpegPath = VideoConverter.FindFfmpeg(_appRootDir);
                        if (!string.IsNullOrEmpty(ffmpegPath))
                        {
                            double[] fracs = new double[] { 0.15, 0.35, 0.55, 0.75 };
                            double frac = fracs[grp.FrameCaptureStep % fracs.Length];
                            grp.FrameCaptureStep++;
                            byte[] frame = await Task.Run(() => VideoConverter.ExtractVideoThumbnailBytes(ffmpegPath, grp.VideoFilePath, grp.VideoDurationMs, frac));
                            if (frame != null && frame.Length >= 64)
                            {
                                grp.PendingArtBytes = frame;
                                grp.IsApproved = true;
                                grp.MatchCaption = string.Format("Video Frame ({0}%)", (int)(frac * 100));
                                ShowToast(string.Format("Captured video frame ({0}%)", (int)(frac * 100)));
                                return;
                            }
                        }
                    }
                    ShowToast("No online match - try Search or PC file");
                    return;
                }

                grp.CandidateIndex = (grp.CandidateIndex + 1) % grp.Candidates.Count;
                ArtworkSearchCandidate cand = grp.Candidates[grp.CandidateIndex];
                byte[] img = cand.CachedBytes ?? await OnlineArtworkFetcher.DownloadImageBytesAsync(cand.ImageUrl);
                if (img != null && img.Length >= 64)
                {
                    cand.CachedBytes = img;
                    grp.PendingArtBytes = img;
                    grp.IsApproved = true;
                    grp.MatchCaption = cand.DisplayLabel;
                    ShowToast(string.Format("Match {0}/{1}: {2}", grp.CandidateIndex + 1, grp.Candidates.Count, cand.DisplayLabel));
                }
                else
                {
                    ShowToast("Could not download cover");
                }
            }
            finally
            {
                grp.IsFetching = false;
                RefreshSingleArtworkCard(grp);
                UpdateArtworkBadgeAndApplyButton();
            }
        }

        private async void OnFetchMissingArtworkClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null) { ShowToast("Connect an iPod first"); return; }
            if (_isBusy || _isFetchingArtwork) return;

            List<AlbumArtGroup> targets = new List<AlbumArtGroup>();
            foreach (AlbumArtGroup g in _artworkGroups)
            {
                if (!g.HasAnyArt) targets.Add(g);
            }

            if (targets.Count == 0)
            {
                ShowToast("All albums & videos have art - click any cover to replace");
                return;
            }

            _isFetchingArtwork = true;
            _jobCts = new CancellationTokenSource();
            CancellationToken ct = _jobCts.Token;
            string ffmpegPath = VideoConverter.FindFfmpeg(_appRootDir);

            int total = targets.Count;
            int done = 0;
            int matched = 0;
            SetJobState(true, "Fetching covers & video frames...", string.Format("0 / {0}", total), 2);

            try
            {
                using (SemaphoreSlim sem = new SemaphoreSlim(4))
                {
                    List<Task> tasks = new List<Task>();
                    foreach (AlbumArtGroup g in targets)
                    {
                        AlbumArtGroup group = g;
                        tasks.Add(Task.Run(async () =>
                        {
                            await sem.WaitAsync(ct);
                            try
                            {
                                if (ct.IsCancellationRequested) return;
                                Dispatcher.Invoke(() => { group.IsFetching = true; RefreshSingleArtworkCard(group); });

                                List<ArtworkSearchCandidate> cands = group.IsVideoGroup
                                    ? await OnlineArtworkFetcher.SearchVideoAsync(group.AlbumTitle, group.ArtistName, group.VideoCategory, ct)
                                    : await OnlineArtworkFetcher.SearchAsync(group.ArtistName, group.AlbumTitle, group.SampleSongTitle, ct);

                                bool gotArt = false;
                                if (cands != null && cands.Count > 0 && !ct.IsCancellationRequested)
                                {
                                    group.Candidates = cands;
                                    byte[] img = await OnlineArtworkFetcher.DownloadImageBytesAsync(cands[0].ImageUrl, ct);
                                    if (img != null && img.Length >= 64)
                                    {
                                        cands[0].CachedBytes = img;
                                        group.CandidateIndex = 0;
                                        group.PendingArtBytes = img;
                                        group.IsApproved = true;
                                        group.MatchCaption = cands[0].DisplayLabel;
                                        gotArt = true;
                                        Interlocked.Increment(ref matched);
                                    }
                                }

                                // Fallback for videos without online posters: capture a crisp video poster frame automatically!
                                if (!gotArt && group.IsVideoGroup && !ct.IsCancellationRequested &&
                                    !string.IsNullOrEmpty(ffmpegPath) && !string.IsNullOrEmpty(group.VideoFilePath) && File.Exists(group.VideoFilePath))
                                {
                                    byte[] frame = VideoConverter.ExtractVideoThumbnailBytes(ffmpegPath, group.VideoFilePath, group.VideoDurationMs, 0.15);
                                    if (frame != null && frame.Length >= 64)
                                    {
                                        group.PendingArtBytes = frame;
                                        group.IsApproved = true;
                                        group.MatchCaption = "Video Frame";
                                        Interlocked.Increment(ref matched);
                                    }
                                }
                            }
                            catch { }
                            finally
                            {
                                int cur = Interlocked.Increment(ref done);
                                Dispatcher.Invoke(() =>
                                {
                                    group.IsFetching = false;
                                    RefreshSingleArtworkCard(group);
                                    UpdateArtworkBadgeAndApplyButton();
                                });
                                SetJobState(true, "Fetching covers & video frames...", string.Format("{0} / {1}  ·  {2} found", cur, total, matched), ((double)cur / total) * 100.0);
                                sem.Release();
                            }
                        }));
                    }
                    await Task.WhenAll(tasks);
                }
            }
            catch { }
            finally
            {
                _isFetchingArtwork = false;
                _jobCts = null;
                SetJobState(false);
                UpdateArtworkBadgeAndApplyButton();
                if (matched > 0)
                    ShowToast(string.Format("Found {0} cover(s) - review & click Apply", matched));
                else
                    ShowToast("No online matches found - click any item to search manually");
            }
        }

        private async void OnApplyArtworkClicked(object sender, RoutedEventArgs e)
        {
            if (_currentIpod == null || _isBusy || _isFetchingArtwork) return;

            List<AlbumArtGroup> approved = new List<AlbumArtGroup>();
            int needsSyncCount = 0;
            foreach (AlbumArtGroup g in _artworkGroups)
            {
                if (g.HasPendingArt && g.IsApproved) approved.Add(g);
                else if (g.HasExistingArt && g.Tracks.Exists(t => t.ArtworkNeedsSync)) needsSyncCount++;
            }
            if (approved.Count == 0 && needsSyncCount == 0) return;

            if (_currentIpod.RequiresHash58 && string.IsNullOrEmpty(ItunesDbHash58.NormalizeFirewireGuid(_currentIpod.FirewireGuid)))
            {
                OpenRepairModal();
                return;
            }

            int totalCount = approved.Count + needsSyncCount;
            StopPlayback();
            SetJobState(true, "Writing ArtworkDB & signing iTunesDB...", string.Format("{0} cover(s)", totalCount), 45);
            SaveResult res = await Task.Run(() =>
            {
                foreach (AlbumArtGroup g in approved)
                {
                    foreach (TrackItem t in g.Tracks)
                    {
                        t.SetArtworkBytes(g.PendingArtBytes);
                        t.ArtworkNeedsSync = false;
                    }
                }
                foreach (TrackItem t in _library) t.ArtworkNeedsSync = false;
                return IpodFileManager.SaveLibrary(_currentIpod, _library, _currentDbMeta, false, true);
            });
            SetJobState(false);

            if (!HandleSaveResult(res)) return;
            ShowToast(string.Format("Saved {0} cover(s) · {1}", totalCount, res.SignedWithHash58 ? "Hash58 Signed" : "Synced"));
            await LoadLibraryAsync();
        }

        private void OpenCoverPickerForGroup(AlbumArtGroup grp)
        {
            if (grp == null) return;
            string q = grp.IsVideoGroup
                ? OnlineArtworkFetcher.CleanQueryPart(grp.AlbumTitle)
                : OnlineArtworkFetcher.BuildSearchQuery(grp.ArtistName, grp.AlbumTitle, grp.SampleSongTitle);
            OpenCoverPicker(grp, null, string.Format("{0} - {1}", grp.AlbumTitle, grp.ArtistName), q);
        }

        private void OpenCoverPicker(AlbumArtGroup grp, TrackItem track, string subtitle, string initialQuery)
        {
            _coverPickerTargetGroup = grp;
            _coverPickerTargetTrack = track;
            _coverPickerFrameStep = 0;
            _coverPickerSubtitle.Text = subtitle ?? "";
            _coverPickerSearchBox.Text = initialQuery ?? "";
            _coverPickerResultsWrap.Children.Clear();

            string vidFile = GetCoverPickerVideoPath();
            if (_coverPickerGrabFrameBtn != null)
            {
                _coverPickerGrabFrameBtn.Visibility = (!string.IsNullOrEmpty(vidFile) && File.Exists(vidFile))
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            _coverPickerOverlay.Visibility = Visibility.Visible;

            if (grp != null && grp.Candidates != null && grp.Candidates.Count > 0)
            {
                DisplayCoverPickerCandidates(grp.Candidates);
            }
            else if (!string.IsNullOrWhiteSpace(initialQuery))
            {
                RunCoverPickerSearchAsync(initialQuery);
            }
            else
            {
                _coverPickerStatusText.Text = !string.IsNullOrEmpty(vidFile)
                    ? "Search movie/TV posters online, click Grab Frame, or pick from PC."
                    : "Type an artist, album, or song name to search - or pick a file from PC.";
            }
        }

        private string GetCoverPickerVideoPath()
        {
            if (_coverPickerTargetGroup != null && _coverPickerTargetGroup.IsVideoGroup)
                return _coverPickerTargetGroup.VideoFilePath;
            if (_coverPickerTargetTrack != null && _coverPickerTargetTrack.IsVideo)
                return _coverPickerTargetTrack.AbsolutePath;
            return null;
        }

        private int GetCoverPickerVideoDurationMs()
        {
            if (_coverPickerTargetGroup != null && _coverPickerTargetGroup.IsVideoGroup)
                return _coverPickerTargetGroup.VideoDurationMs;
            if (_coverPickerTargetTrack != null && _coverPickerTargetTrack.IsVideo)
                return _coverPickerTargetTrack.LengthMs;
            return 0;
        }

        private async void OnCoverPickerGrabFrameClicked(object sender, RoutedEventArgs e)
        {
            string vidPath = GetCoverPickerVideoPath();
            if (string.IsNullOrEmpty(vidPath) || !File.Exists(vidPath))
            {
                _coverPickerStatusText.Text = "Video file not found on iPod.";
                return;
            }

            string ffmpegPath = VideoConverter.FindFfmpeg(_appRootDir);
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                _coverPickerStatusText.Text = "FFmpeg not found - cannot capture frame.";
                return;
            }

            double[] fracs = new double[] { 0.15, 0.35, 0.55, 0.75 };
            double frac = fracs[_coverPickerFrameStep % fracs.Length];
            _coverPickerFrameStep++;

            _coverPickerStatusText.Text = "Capturing video frame...";
            if (_coverPickerGrabFrameBtn != null) _coverPickerGrabFrameBtn.IsEnabled = false;
            int durMs = GetCoverPickerVideoDurationMs();
            byte[] frame = await Task.Run(() => VideoConverter.ExtractVideoThumbnailBytes(ffmpegPath, vidPath, durMs, frac));
            if (_coverPickerGrabFrameBtn != null) _coverPickerGrabFrameBtn.IsEnabled = true;

            if (frame != null && frame.Length >= 64)
            {
                AssignPickedCoverBytes(frame);
            }
            else
            {
                _coverPickerStatusText.Text = "Could not capture video frame - try Search or From PC.";
            }
        }

        private void CloseCoverPickerModal()
        {
            if (_coverPickerCts != null) { try { _coverPickerCts.Cancel(); } catch { } _coverPickerCts = null; }
            _coverPickerOverlay.Visibility = Visibility.Collapsed;
        }

        private void OnCoverPickerPickLocalFile(object sender, RoutedEventArgs e)
        {
            byte[] img = PickLocalCoverImageFile();
            if (img != null) AssignPickedCoverBytes(img);
        }

        private async void RunCoverPickerSearchAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return;
            if (_coverPickerCts != null) { try { _coverPickerCts.Cancel(); } catch { } }
            _coverPickerCts = new CancellationTokenSource();
            CancellationToken ct = _coverPickerCts.Token;

            _coverPickerResultsWrap.Children.Clear();
            _coverPickerStatusText.Text = "Searching online...";

            bool isVideoTarget = (_coverPickerTargetGroup != null && _coverPickerTargetGroup.IsVideoGroup) ||
                                 (_coverPickerTargetTrack != null && _coverPickerTargetTrack.IsVideo);
            string vCat = _coverPickerTargetGroup != null
                ? _coverPickerTargetGroup.VideoCategory
                : (_coverPickerTargetTrack != null ? _coverPickerTargetTrack.Category : null);

            List<ArtworkSearchCandidate> results = await OnlineArtworkFetcher.SearchCustomQueryAsync(query, ct, isVideoTarget, vCat);
            if (ct.IsCancellationRequested) return;

            if (results == null || results.Count == 0)
            {
                _coverPickerStatusText.Text = isVideoTarget
                    ? "No results - try shorter keywords, Grab Frame, or From PC."
                    : "No results - try shorter keywords or click From PC.";
                return;
            }

            if (_coverPickerTargetGroup != null)
            {
                _coverPickerTargetGroup.Candidates = results;
            }
            DisplayCoverPickerCandidates(results);
        }

        private void DisplayCoverPickerCandidates(List<ArtworkSearchCandidate> results)
        {
            _coverPickerResultsWrap.Children.Clear();
            _coverPickerStatusText.Text = string.Format("{0} result(s) - click any cover to select", results.Count);

            CancellationToken ct = _coverPickerCts != null ? _coverPickerCts.Token : CancellationToken.None;
            foreach (ArtworkSearchCandidate c in results)
            {
                ArtworkSearchCandidate cand = c;
                Border tile = new Border
                {
                    Width = 114,
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(6),
                    Margin = new Thickness(0, 0, 8, 8),
                    Cursor = Cursors.Hand,
                    ToolTip = cand.DisplayLabel
                };
                tile.SetBinding(Border.BackgroundProperty, new Binding("SurfaceElevated") { Source = _tm });
                tile.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });
                tile.MouseEnter += (s, e) => tile.BorderBrush = _tm.AccentBrush;
                tile.MouseLeave += (s, e) => tile.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = _tm });

                StackPanel tsp = new StackPanel();
                Border imgBox = new Border
                {
                    Width = 100,
                    Height = 100,
                    CornerRadius = new CornerRadius(6),
                    Margin = new Thickness(0, 0, 0, 5)
                };
                imgBox.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = _tm });
                imgBox.Child = ModernControls.CreateVectorIcon(ModernControls.GeomImage, 20, null, "TextMuted");
                tsp.Children.Add(imgBox);

                TextBlock cap = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(cand.AlbumName) ? (cand.TrackName ?? cand.Source) : cand.AlbumName,
                    FontSize = 10.5,
                    FontWeight = FontWeights.Medium,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                cap.SetBinding(TextBlock.ForegroundProperty, new Binding("TextSecondary") { Source = _tm });
                tsp.Children.Add(cap);

                tile.Child = tsp;
                tile.MouseLeftButtonDown += async (s, e) =>
                {
                    _coverPickerStatusText.Text = "Loading full-res cover...";
                    byte[] full = cand.CachedBytes ?? await OnlineArtworkFetcher.DownloadImageBytesAsync(cand.ImageUrl);
                    if (full != null && full.Length >= 64)
                    {
                        cand.CachedBytes = full;
                        AssignPickedCoverBytes(full);
                    }
                    else
                    {
                        _coverPickerStatusText.Text = "Download failed - pick another cover or From PC.";
                    }
                };
                _coverPickerResultsWrap.Children.Add(tile);

                // Load preview asynchronously
                Task.Run(async () =>
                {
                    byte[] bytes = cand.CachedBytes ?? await OnlineArtworkFetcher.DownloadImageBytesAsync(cand.PreviewUrl ?? cand.ImageUrl, ct);
                    if (bytes == null || ct.IsCancellationRequested) return;
                    if (cand.CachedBytes == null && cand.PreviewUrl == cand.ImageUrl) cand.CachedBytes = bytes;
                    BitmapImage bmp = BytesToBitmap(bytes, 140);
                    if (bmp != null)
                    {
                        await Dispatcher.InvokeAsync(() =>
                        {
                            imgBox.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
                            imgBox.Child = null;
                        });
                    }
                });
            }
        }

        private void AssignPickedCoverBytes(byte[] coverBytes)
        {
            if (coverBytes == null || coverBytes.Length < 64) return;
            if (_coverPickerTargetGroup != null)
            {
                _coverPickerTargetGroup.PendingArtBytes = coverBytes;
                _coverPickerTargetGroup.IsApproved = true;
                RefreshSingleArtworkCard(_coverPickerTargetGroup);
                UpdateArtworkBadgeAndApplyButton();
                ShowToast("Cover ready - click Apply to save to iPod");
            }
            else if (_coverPickerTargetTrack != null)
            {
                _editPendingArtBytes = coverBytes;
                _editArtCleared = false;
                UpdateEditArtPreview(coverBytes);
                ShowToast("Cover selected - click Save");
            }
            CloseCoverPickerModal();
        }

        // ======================= PLAYBACK =======================
        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (_coverPickerOverlay != null && _coverPickerOverlay.Visibility == Visibility.Visible)
                {
                    CloseCoverPickerModal();
                    e.Handled = true;
                }
                else if (_editModalOverlay != null && _editModalOverlay.Visibility == Visibility.Visible)
                {
                    _editModalOverlay.Visibility = Visibility.Collapsed;
                    e.Handled = true;
                }
                else if (_repairModalOverlay != null && _repairModalOverlay.Visibility == Visibility.Visible)
                {
                    _repairModalOverlay.Visibility = Visibility.Collapsed;
                    e.Handled = true;
                }
                else if (_currentPlayingTrack != null && _currentPlayingTrack.IsVideo)
                {
                    StopPlayback();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Space && !(Keyboard.FocusedElement is TextBox) && _currentPlayingTrack != null)
            {
                TogglePlay();
                e.Handled = true;
            }
        }

        private void PlayTrack(TrackItem track)
        {
            if (track == null || string.IsNullOrEmpty(track.AbsolutePath) || !File.Exists(track.AbsolutePath))
            {
                ShowToast("File not found on disk");
                return;
            }

            try
            {
                _mediaPlayer.Stop();
                _mediaPlayer.Close();

                _currentPlayingTrack = track;
                _playerTitle.Text = track.DisplayTitle;
                _playerArtist.Text = string.Format("{0}  ·  {1}", track.Artist, track.ShortFileLabel);
                _playerScrubber.Value = 0;
                _playerTimeCurr.Text = "0:00";
                _playerTimeTotal.Text = track.DurationFormatted;
                UpdateNowPlayingArt(track.ArtworkData);

                if (track.IsVideo) ExpandVideoDrawer(track.DisplayTitle);
                else CollapseVideoDrawer();

                _mediaPlayer.Source = new Uri(track.AbsolutePath, UriKind.Absolute);
                _mediaPlayer.Volume = _playerVolume.Value;
                _mediaPlayer.Play();
                _isPlaying = true;
                SyncPlayPauseVisuals();
                _playerTimer.Start();
            }
            catch (Exception ex)
            {
                ShowToast("Playback error: " + ex.Message);
            }
        }

        private void StopPlayback()
        {
            try
            {
                _playerTimer.Stop();
                if (_mediaPlayer != null)
                {
                    _mediaPlayer.Stop();
                    _mediaPlayer.Close();
                    _mediaPlayer.Source = null;
                }
                _isPlaying = false;
                _currentPlayingTrack = null;
                if (_playerTitle != null) _playerTitle.Text = "Not Playing";
                if (_playerArtist != null) _playerArtist.Text = "";
                if (_playerScrubber != null) _playerScrubber.Value = 0;
                if (_playerTimeCurr != null) _playerTimeCurr.Text = "0:00";
                if (_playerTimeTotal != null) _playerTimeTotal.Text = "0:00";
                UpdateNowPlayingArt(null);
                SyncPlayPauseVisuals();
                CollapseVideoDrawer();
            }
            catch { }
        }

        private void SyncPlayPauseVisuals()
        {
            Geometry iconGeom = Geometry.Parse(_isPlaying ? ModernControls.GeomPause : ModernControls.GeomPlay);
            if (_playerPlayIcon != null) _playerPlayIcon.Data = iconGeom;
            if (_videoStagePlayIcon != null) _videoStagePlayIcon.Data = iconGeom;
            if (_videoPausedBadge != null)
            {
                bool showPaused = !_isPlaying && _currentPlayingTrack != null && _currentPlayingTrack.IsVideo;
                _videoPausedBadge.Visibility = showPaused ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void UpdateNowPlayingArt(byte[] artBytes)
        {
            if (_playerArtBorder == null) return;
            BitmapImage bmp = BytesToBitmap(artBytes, 84);
            if (bmp != null)
            {
                _playerArtBorder.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
                _playerArtPlaceholder.Visibility = Visibility.Collapsed;
            }
            else
            {
                _playerArtBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = _tm });
                _playerArtPlaceholder.Visibility = Visibility.Visible;
            }
        }

        private void TogglePlay()
        {
            if (_currentPlayingTrack == null)
            {
                if (_activeView == "video" && _videoViewItems.Count > 0) PlayTrack(_videoViewItems[0]);
                else if (_musicViewItems.Count > 0) PlayTrack(_musicViewItems[0]);
                else if (_videoViewItems.Count > 0) PlayTrack(_videoViewItems[0]);
                return;
            }

            if (_isPlaying)
            {
                _mediaPlayer.Pause();
                _isPlaying = false;
            }
            else
            {
                _mediaPlayer.Play();
                _isPlaying = true;
            }
            SyncPlayPauseVisuals();
        }

        private void PlayNext()
        {
            ObservableCollection<TrackItem> list = (_currentPlayingTrack != null && _currentPlayingTrack.IsVideo) ? _videoViewItems : _musicViewItems;
            if (list.Count == 0) return;
            int idx = _currentPlayingTrack != null ? list.IndexOf(_currentPlayingTrack) : -1;
            PlayTrack(list[(idx + 1) % list.Count]);
        }

        private void PlayPrev()
        {
            ObservableCollection<TrackItem> list = (_currentPlayingTrack != null && _currentPlayingTrack.IsVideo) ? _videoViewItems : _musicViewItems;
            if (list.Count == 0) return;
            int idx = _currentPlayingTrack != null ? list.IndexOf(_currentPlayingTrack) : 0;
            PlayTrack(list[(idx - 1 + list.Count) % list.Count]);
        }

        private void OnPlayerTimerTick(object sender, EventArgs e)
        {
            if (_mediaPlayer != null && _mediaPlayer.NaturalDuration.HasTimeSpan && !_playerScrubber.IsMouseCaptureWithin)
            {
                TimeSpan pos = _mediaPlayer.Position;
                _playerScrubber.Value = pos.TotalSeconds;
                _playerTimeCurr.Text = FormatTime(pos);
            }
        }

        private static string FormatTime(TimeSpan ts)
        {
            if (ts.TotalHours >= 1)
                return string.Format("{0}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            return string.Format("{0}:{1:D2}", (int)ts.TotalMinutes, ts.Seconds);
        }
    }
}
