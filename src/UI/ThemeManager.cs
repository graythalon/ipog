using System;
using System.IO;
using System.ComponentModel;
using System.Windows.Media;

namespace Weepogs.UI
{
    public class ThemeManager : INotifyPropertyChanged
    {
        public static ThemeManager Instance { get; private set; }

        static ThemeManager()
        {
            Instance = new ThemeManager();
        }

        public string CurrentTheme { get; private set; }
        public string CurrentAccent { get; private set; }
        public bool IsLightTheme { get; private set; }

        public SolidColorBrush SidebarBackground { get; private set; }
        public SolidColorBrush BaseBackground { get; private set; }
        public SolidColorBrush SurfaceBackground { get; private set; }
        public SolidColorBrush SurfaceElevated { get; private set; }
        public SolidColorBrush SurfaceHover { get; private set; }
        public SolidColorBrush RowAlternateBackground { get; private set; }
        public SolidColorBrush InputBackground { get; private set; }
        public SolidColorBrush BorderBrush { get; private set; }
        public SolidColorBrush ScrollThumbBrush { get; private set; }
        public SolidColorBrush TextMain { get; private set; }
        public SolidColorBrush TextSecondary { get; private set; }
        public SolidColorBrush TextMuted { get; private set; }

        public SolidColorBrush AccentBrush { get; private set; }
        public SolidColorBrush AccentLightBrush { get; private set; }
        public SolidColorBrush AccentDarkBrush { get; private set; }
        public SolidColorBrush AccentSoftBrush { get; private set; }

        public SolidColorBrush SuccessBrush { get; private set; }
        public SolidColorBrush WarningBrush { get; private set; }
        public SolidColorBrush DangerBrush { get; private set; }

        public event EventHandler ThemeChanged;
        public event PropertyChangedEventHandler PropertyChanged;

        public ThemeManager()
        {
            SuccessBrush = CreateBrush("#10B981");
            WarningBrush = CreateBrush("#F59E0B");
            DangerBrush = CreateBrush("#EF4444");

            CurrentTheme = "dark";
            CurrentAccent = "blue";
            LoadPrefs();
            ApplyTheme(CurrentTheme, CurrentAccent);
        }

        public void SetTheme(string themeName)
        {
            CurrentTheme = themeName ?? "dark";
            ApplyTheme(CurrentTheme, CurrentAccent);
            SavePrefs();
            NotifyAllProperties();
            if (ThemeChanged != null) ThemeChanged(this, EventArgs.Empty);
        }

        public void SetAccent(string accentName)
        {
            CurrentAccent = accentName ?? "blue";
            ApplyTheme(CurrentTheme, CurrentAccent);
            SavePrefs();
            NotifyAllProperties();
            if (ThemeChanged != null) ThemeChanged(this, EventArgs.Empty);
        }

        private static string GetPrefsPath()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "weepogs");
                return Path.Combine(dir, "prefs.txt");
            }
            catch { return null; }
        }

        private void LoadPrefs()
        {
            try
            {
                string p = GetPrefsPath();
                if (string.IsNullOrEmpty(p) || !File.Exists(p))
                {
                    string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PodFlow", "prefs.txt");
                    if (File.Exists(legacy)) p = legacy;
                }
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    string[] lines = File.ReadAllLines(p);
                    if (lines.Length >= 1 && !string.IsNullOrWhiteSpace(lines[0])) CurrentTheme = lines[0].Trim();
                    if (lines.Length >= 2 && !string.IsNullOrWhiteSpace(lines[1])) CurrentAccent = lines[1].Trim();
                }
            }
            catch { }
        }

        private void SavePrefs()
        {
            try
            {
                string p = GetPrefsPath();
                if (!string.IsNullOrEmpty(p))
                {
                    string dir = Path.GetDirectoryName(p);
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllLines(p, new string[] { CurrentTheme, CurrentAccent });
                }
            }
            catch { }
        }

        private void NotifyAllProperties()
        {
            OnPropertyChanged("SidebarBackground");
            OnPropertyChanged("BaseBackground");
            OnPropertyChanged("SurfaceBackground");
            OnPropertyChanged("SurfaceElevated");
            OnPropertyChanged("SurfaceHover");
            OnPropertyChanged("RowAlternateBackground");
            OnPropertyChanged("InputBackground");
            OnPropertyChanged("BorderBrush");
            OnPropertyChanged("ScrollThumbBrush");
            OnPropertyChanged("TextMain");
            OnPropertyChanged("TextSecondary");
            OnPropertyChanged("TextMuted");
            OnPropertyChanged("AccentBrush");
            OnPropertyChanged("AccentLightBrush");
            OnPropertyChanged("AccentDarkBrush");
            OnPropertyChanged("AccentSoftBrush");
        }

        private void OnPropertyChanged(string propName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propName));
        }

        private void ApplyTheme(string theme, string accent)
        {
            Color accentColor;
            switch ((accent ?? "blue").ToLowerInvariant())
            {
                case "red":
                    accentColor = (Color)ColorConverter.ConvertFromString("#EF4444");
                    AccentBrush = CreateBrush("#EF4444");
                    AccentLightBrush = CreateBrush("#F87171");
                    AccentDarkBrush = CreateBrush("#DC2626");
                    break;
                case "orange":
                    accentColor = (Color)ColorConverter.ConvertFromString("#F97316");
                    AccentBrush = CreateBrush("#F97316");
                    AccentLightBrush = CreateBrush("#FB923C");
                    AccentDarkBrush = CreateBrush("#EA580C");
                    break;
                case "green":
                    accentColor = (Color)ColorConverter.ConvertFromString("#10B981");
                    AccentBrush = CreateBrush("#10B981");
                    AccentLightBrush = CreateBrush("#34D399");
                    AccentDarkBrush = CreateBrush("#059669");
                    break;
                case "purple":
                    accentColor = (Color)ColorConverter.ConvertFromString("#8B5CF6");
                    AccentBrush = CreateBrush("#8B5CF6");
                    AccentLightBrush = CreateBrush("#A78BFA");
                    AccentDarkBrush = CreateBrush("#7C3AED");
                    break;
                case "gold":
                    accentColor = (Color)ColorConverter.ConvertFromString("#F59E0B");
                    AccentBrush = CreateBrush("#F59E0B");
                    AccentLightBrush = CreateBrush("#FBBF24");
                    AccentDarkBrush = CreateBrush("#D97706");
                    break;
                default: // Sky Cyan-Blue matching weepogs icon
                    accentColor = (Color)ColorConverter.ConvertFromString("#0EA5E9");
                    AccentBrush = CreateBrush("#0EA5E9");
                    AccentLightBrush = CreateBrush("#38BDF8");
                    AccentDarkBrush = CreateBrush("#0284C7");
                    break;
            }

            IsLightTheme = false;
            switch ((theme ?? "dark").ToLowerInvariant())
            {
                case "light":
                    IsLightTheme = true;
                    SidebarBackground = CreateBrush("#F1F4F8");
                    BaseBackground = CreateBrush("#F8FAFC");
                    SurfaceBackground = CreateBrush("#FFFFFF");
                    SurfaceElevated = CreateBrush("#FFFFFF");
                    SurfaceHover = CreateBrush("#EBF0F6");
                    RowAlternateBackground = CreateBrush("#FAFBFD");
                    InputBackground = CreateBrush("#EEF2F6");
                    BorderBrush = CreateBrush("#DCE2EA");
                    ScrollThumbBrush = CreateBrush("#CBD5E1");
                    TextMain = CreateBrush("#0F172A");
                    TextSecondary = CreateBrush("#334155");
                    TextMuted = CreateBrush("#64748B");
                    break;

                case "silver":
                    IsLightTheme = true;
                    SidebarBackground = CreateBrush("#E4E8EE");
                    BaseBackground = CreateBrush("#EEF1F5");
                    SurfaceBackground = CreateBrush("#FFFFFF");
                    SurfaceElevated = CreateBrush("#F8FAFC");
                    SurfaceHover = CreateBrush("#DCE3EC");
                    RowAlternateBackground = CreateBrush("#F5F7FA");
                    InputBackground = CreateBrush("#E6EBF1");
                    BorderBrush = CreateBrush("#C4CDD8");
                    ScrollThumbBrush = CreateBrush("#94A3B8");
                    TextMain = CreateBrush("#111827");
                    TextSecondary = CreateBrush("#374151");
                    TextMuted = CreateBrush("#6B7280");
                    break;

                case "oled":
                    SidebarBackground = CreateBrush("#050507");
                    BaseBackground = CreateBrush("#000000");
                    SurfaceBackground = CreateBrush("#0B0B0F");
                    SurfaceElevated = CreateBrush("#13131A");
                    SurfaceHover = CreateBrush("#1B1B25");
                    RowAlternateBackground = CreateBrush("#07070A");
                    InputBackground = CreateBrush("#111118");
                    BorderBrush = CreateBrush("#22222C");
                    ScrollThumbBrush = CreateBrush("#2D2D3A");
                    TextMain = CreateBrush("#FFFFFF");
                    TextSecondary = CreateBrush("#D4D4DC");
                    TextMuted = CreateBrush("#71717A");
                    break;

                case "u2":
                    SidebarBackground = CreateBrush("#09090B");
                    BaseBackground = CreateBrush("#0D0D10");
                    SurfaceBackground = CreateBrush("#141418");
                    SurfaceElevated = CreateBrush("#1C1C22");
                    SurfaceHover = CreateBrush("#25252E");
                    RowAlternateBackground = CreateBrush("#101014");
                    InputBackground = CreateBrush("#111115");
                    BorderBrush = CreateBrush("#282832");
                    ScrollThumbBrush = CreateBrush("#3F3F4E");
                    TextMain = CreateBrush("#FAFAFA");
                    TextSecondary = CreateBrush("#D4D4D8");
                    TextMuted = CreateBrush("#8E8E9A");
                    accentColor = (Color)ColorConverter.ConvertFromString("#EF4444");
                    AccentBrush = CreateBrush("#EF4444");
                    AccentLightBrush = CreateBrush("#F87171");
                    AccentDarkBrush = CreateBrush("#DC2626");
                    break;

                case "emerald":
                    SidebarBackground = CreateBrush("#05110C");
                    BaseBackground = CreateBrush("#071711");
                    SurfaceBackground = CreateBrush("#0C221A");
                    SurfaceElevated = CreateBrush("#112E24");
                    SurfaceHover = CreateBrush("#173B2E");
                    RowAlternateBackground = CreateBrush("#091B14");
                    InputBackground = CreateBrush("#081B14");
                    BorderBrush = CreateBrush("#1A4334");
                    ScrollThumbBrush = CreateBrush("#245946");
                    TextMain = CreateBrush("#ECFDF5");
                    TextSecondary = CreateBrush("#A7F3D0");
                    TextMuted = CreateBrush("#6EE7B7");
                    break;

                default: // Obsidian Studio Dark
                    SidebarBackground = CreateBrush("#0B0E14");
                    BaseBackground = CreateBrush("#10141C");
                    SurfaceBackground = CreateBrush("#161B26");
                    SurfaceElevated = CreateBrush("#1E2534");
                    SurfaceHover = CreateBrush("#232B3C");
                    RowAlternateBackground = CreateBrush("#131822");
                    InputBackground = CreateBrush("#0D1119");
                    BorderBrush = CreateBrush("#252D3D");
                    ScrollThumbBrush = CreateBrush("#334155");
                    TextMain = CreateBrush("#F3F5F9");
                    TextSecondary = CreateBrush("#C0C8D6");
                    TextMuted = CreateBrush("#7D889C");
                    break;
            }

            // On light themes, make AccentLightBrush slightly deeper so text/filenames stay high-contrast!
            if (IsLightTheme)
            {
                AccentLightBrush = AccentDarkBrush;
            }

            SolidColorBrush soft = new SolidColorBrush(Color.FromArgb(IsLightTheme ? (byte)28 : (byte)36, accentColor.R, accentColor.G, accentColor.B));
            soft.Freeze();
            AccentSoftBrush = soft;
        }

        private static SolidColorBrush CreateBrush(string hex)
        {
            Color color = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
