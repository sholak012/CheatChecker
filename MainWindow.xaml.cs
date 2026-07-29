using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Point = System.Windows.Point;
using FontFamily = System.Windows.Media.FontFamily;
using Brushes = System.Windows.Media.Brushes;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using CheckBox = System.Windows.Controls.CheckBox;
using MessageBox = System.Windows.MessageBox;
using Clipboard = System.Windows.Clipboard;
using Image = System.Windows.Controls.Image;
using Button = System.Windows.Controls.Button;
using Panel = System.Windows.Controls.Panel;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Interop;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace CheatChecker
{
    public partial class MainWindow : Window
    {
        // === ЦВЕТА (BLACK & GOLD) ===
        private static readonly SolidColorBrush AccentColor = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A67C1D"));
        private static readonly SolidColorBrush ErrorColor = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C"));
        private static readonly SolidColorBrush SuccessColor = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2ED573"));
        private static readonly SolidColorBrush TextPrimary = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EAEAEA"));
        private static readonly SolidColorBrush TextSecondary = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));
        private static readonly SolidColorBrush TextMuted = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#444444"));

        // ШРИФТ ДЛЯ ИКОНОК (Встроенный в Windows 10/11)
        private static readonly FontFamily IconFont = new FontFamily("Segoe MDL2 Assets");

        private List<ActivityItemData> _cachedActivity = new List<ActivityItemData>();

        private bool _stopFlag = false;
        private int _currentTab = 0;
        private static readonly HttpClient _httpClient = new HttpClient();
        private const string DefaultAvatar = "https://avatars.akamai.steamstatic.com/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg";

        private readonly HashSet<string> _strongSigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "wallhack", "ezfrags", "neverlose", "skeet", "gamesense", "legendware", "interium", "phobos", "osiris", "rawetrip", "nixware", "exloader", "extrimhack", "pphud", "onetap", "aimware", "fatality", "primordial" };
        private readonly string[] _weakSigs = { "aim", "esp", "wh", "glow", "radar", "hack", "cheat", "inject", "loader" };
        private readonly Dictionary<string, string[]> _exceptions = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { { "weave", new[] { "weaver", "dreamweaver" } }, { "aurora", new[] { "orbital", "borealis", "shader", "texture", "material" } }, { "aim", new[] { "aimp", "claim", "anim", "thumb", "reclaim" } } };
        private readonly HashSet<string> _skipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "$Recycle.Bin", "System Volume Information", "Windows", "ProgramData", "node_modules", ".git", ".vscode", "venv" };
        private readonly string[] _skipPathFragments = { "steamapps\\shadercache", "steamapps\\temp", "steamapps\\downloading" };
        private readonly HashSet<string> _ignoreExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".tga", ".svg", ".tif", ".dds", ".wav", ".mp3", ".ogg", ".aac", ".mp4", ".avi", ".mkv", ".webm", ".flv", ".vpk", ".zip", ".rar", ".7z", ".cab", ".pak", ".vfont", ".vcs", ".vphys", ".vtx", ".vvd", ".mdl", ".phy", ".tex", ".frag", ".vert", ".shd", ".mat", ".res", ".pdb", ".obj", ".fbx", ".html", ".css", ".xml", ".vue", ".ts", ".json", ".log" };

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
            SetActiveNavButton(NavSearch);
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (IntroVideo != null)
            {
                string videoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "intro.mp4");
                if (File.Exists(videoPath)) { IntroVideo.Source = new Uri(videoPath, UriKind.Absolute); IntroVideo.Play(); }
                else IntroLayer.Visibility = Visibility.Collapsed;
            }
            try { LoadSystemInfo(); } catch { }
            try { LoadSteamAccounts(); } catch { }
        }

        private void IntroVideo_MediaEnded(object sender, RoutedEventArgs e)
        {
            IntroVideo.Stop();
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(500));
            fadeOut.Completed += (s, _) => IntroLayer.Visibility = Visibility.Collapsed;
            IntroLayer.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }

        // --- NAV ---
        private void NavButton_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            int tabIndex = int.Parse(btn.Tag?.ToString() ?? "0");
            SwitchTab(tabIndex);
            ResetNavButtons();
            SetActiveNavButton(btn);
        }

        private void SwitchTab(int index)
        {
            _currentTab = index;
            UIElement[] tabs = { SearchTab, ActivityTab, SystemTab, SteamTab, InfoTab };
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                if (i == index) { tabs[i].Visibility = Visibility.Visible; AnimateEntry(tabs[i]); }
                else tabs[i].Visibility = Visibility.Collapsed;
            }
        }

        private void ResetNavButtons()
        {
            foreach (Button btn in new[] { NavSearch, NavActivity, NavSystem, NavSteam, NavInfo })
            {
                if (btn != null)
                {
                    btn.Background = Brushes.Transparent;
                    btn.Foreground = TextSecondary;
                    var border = btn.Template.FindName("indicator", btn) as Border;
                    if (border != null) border.Visibility = Visibility.Hidden;
                }
            }
        }

        private void SetActiveNavButton(Button btn)
        {
            if (btn != null)
            {
                btn.Foreground = TextPrimary;
                var border = btn.Template.FindName("indicator", btn) as Border;
                if (border != null) border.Visibility = Visibility.Visible;
            }
        }

        private void OpenLink_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url)
            {
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch { MessageBox.Show("Could not open link."); }
            }
        }

        private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e) { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) this.DragMove(); }
        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => this.WindowState = WindowState.Minimized;
        private void BtnClose_Click(object sender, RoutedEventArgs e) => System.Windows.Application.Current.Shutdown();

        // --- SEARCH ---
        private void BtnNewSearch_Click(object sender, RoutedEventArgs e) => ShowSearchModeSelection();

        private void ShowSearchModeSelection()
        {
            DashboardView.Visibility = Visibility.Collapsed;
            ResultsView.Visibility = Visibility.Visible;
            ThreatAlertBox.Visibility = Visibility.Collapsed;
            ResultsList.Children.Clear();

            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 40, 0, 0) };
            panel.Children.Add(new TextBlock { Text = "SELECT SCAN MODE", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 30) });

            var cardsPanel = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            // Используем системные иконки (Lightning, HardDrive, User)
            cardsPanel.Children.Add(CreateModeCard("\uE945", "Quick", "Desktop, Downloads", () => {
                var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                StartSearch(new[] { System.IO.Path.Combine(user, "Desktop"), System.IO.Path.Combine(user, "Downloads"), System.IO.Path.Combine(user, "AppData", "Local", "Temp") });
            }));
            cardsPanel.Children.Add(CreateModeCard("\uEDA2", "Drives", "Full Scan", ShowDrivesSelection));
            cardsPanel.Children.Add(CreateModeCard("\uE77B", "User", "User Profile", () => StartSearch(new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })));

            panel.Children.Add(cardsPanel);
            ResultsList.Children.Add(panel);
            AnimateEntry(panel);
        }

        private Border CreateModeCard(string iconCode, string title, string subtitle, Action onClick)
        {
            var card = new Border { Style = (Style)FindResource("AnimatedCard"), Width = 180, Height = 130, Margin = new Thickness(10) };
            card.MouseLeftButtonDown += (s, e) => onClick();
            var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            // Применяем шрифт иконок
            content.Children.Add(new TextBlock { Text = iconCode, FontFamily = IconFont, Foreground = AccentColor, FontSize = 32, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
            content.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Center });
            content.Children.Add(new TextBlock { Text = subtitle, FontSize = 11, Foreground = TextSecondary, HorizontalAlignment = HorizontalAlignment.Center });
            card.Child = content;
            return card;
        }

        private void ShowDrivesSelection()
        {
            ResultsList.Children.Clear();
            var panel = new StackPanel { Margin = new Thickness(0, 20, 0, 0) };
            panel.Children.Add(new TextBlock { Text = "SELECT DRIVES", FontSize = 16, Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 20) });
            var drivesPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 20), HorizontalAlignment = HorizontalAlignment.Center };
            var checkboxes = new List<CheckBox>();
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
            {
                var cb = new CheckBox { Content = drive.Name, Foreground = TextPrimary, FontSize = 14, Margin = new Thickness(5), IsChecked = drive.Name.StartsWith("C:") };
                checkboxes.Add(cb);
                drivesPanel.Children.Add(cb);
            }
            panel.Children.Add(drivesPanel);
            var startBtn = new Button { Content = "START SCAN", Style = (Style)FindResource("HeroButton"), Width = 160, Height = 38 };
            startBtn.Click += (s, e) => StartSearch(checkboxes.Where(c => c.IsChecked == true).Select(c => c.Content?.ToString() ?? "").Where(str => !string.IsNullOrEmpty(str)).ToArray());
            panel.Children.Add(startBtn);
            ResultsList.Children.Add(panel);
            AnimateEntry(panel);
        }

        private void StartSearch(string[] paths)
        {
            ResultsList.Children.Clear();
            ProgressBar.Visibility = Visibility.Visible;
            ProgressBar.IsIndeterminate = true;
            StatusText.Text = "Scanning...";
            ThreatAlertBox.Visibility = Visibility.Collapsed;
            _stopFlag = false;

            Task.Run(() =>
            {
                var results = RunSearchLogic(paths, UpdateStatusText);
                Dispatcher.Invoke(() =>
                {
                    ProgressBar.Visibility = Visibility.Collapsed;
                    ResultsList.Children.Clear();
                    if (results.Count == 0)
                    {
                        ResultsList.Children.Add(CreateEmptyResult());
                        StatusText.Text = "Clean.";
                    }
                    else
                    {
                        ThreatAlertBox.Visibility = Visibility.Visible;
                        ThreatCountText.Text = $"{results.Count} THREATS FOUND";
                        int delay = 0;
                        foreach (var result in results) { var card = CreateResultCard(result); ResultsList.Children.Add(card); AnimateItemEntry(card, delay); delay += 20; }
                        StatusText.Text = "Scan finished.";
                    }
                });
            });
        }

        private void UpdateStatusText(string text) => Dispatcher.Invoke(() => { StatusText.Text = text; });

        private Border CreateResultCard(SearchResult result)
        {
            var isCrit = result.Priority >= 3;
            var accent = isCrit ? ErrorColor : AccentColor;
            var card = new Border { Style = (Style)FindResource("ResultCard") };
            
            var grid = new Grid { Height = 42 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });

            var iconBlock = new TextBlock { Text = isCrit ? "\uE7BA" : "\uE783", FontFamily = IconFont, Foreground = accent, FontSize = 16, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetColumn(iconBlock, 0); grid.Children.Add(iconBlock);

            var infoPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            infoPanel.Children.Add(new TextBlock { Text = result.Name, FontWeight = FontWeights.Bold, FontSize = 13, Foreground = TextPrimary });
            infoPanel.Children.Add(new TextBlock { Text = result.Path, FontSize = 10, Foreground = TextMuted, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(infoPanel, 1); grid.Children.Add(infoPanel);

            var reasonBlock = new TextBlock { Text = result.Reason, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = accent, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,0,10,0) };
            Grid.SetColumn(reasonBlock, 2); grid.Children.Add(reasonBlock);

            var folderBtn = new Button { Content = "\uE8B7", FontFamily = IconFont, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand, Foreground = TextSecondary, FontSize = 14 };
            folderBtn.Click += (s, e) => { try { Process.Start("explorer.exe", $"/select,\"{result.Path}\""); } catch { } };
            Grid.SetColumn(folderBtn, 3); grid.Children.Add(folderBtn);

            card.Child = grid;
            return card;
        }

        private Border CreateEmptyResult()
        {
            var p = new StackPanel { Margin = new Thickness(0, 40, 0, 0) };
            p.Children.Add(new TextBlock { Text = "\uE9A1", FontFamily = IconFont, FontSize = 48, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10), Opacity = 0.3, Foreground = TextSecondary });
            p.Children.Add(new TextBlock { Text = "System Secure", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = SuccessColor, HorizontalAlignment = HorizontalAlignment.Center });
            return new Border { Child = p };
        }

        private List<SearchResult> RunSearchLogic(string[] paths, Action<string>? onStatus)
        {
            var results = new List<SearchResult>();
            int statusCounter = 0;
            foreach (var path in paths) { if (_stopFlag || !Directory.Exists(path)) continue; try { SearchDirectory(path, results, onStatus, ref statusCounter); } catch { } }
            return results.OrderByDescending(r => r.Priority).ToList();
        }

        private void SearchDirectory(string path, List<SearchResult> results, Action<string>? onStatus, ref int statusCounter)
        {
            try
            {
                foreach (var file in Directory.GetFiles(path))
                {
                    if (_stopFlag) break;
                    var fileName = System.IO.Path.GetFileName(file).ToLower();
                    var ext = System.IO.Path.GetExtension(fileName);
                    if (++statusCounter % 300 == 0) onStatus?.Invoke($"Checking: {statusCounter} files...");
                    if (_ignoreExt.Contains(ext)) continue;
                    bool suspicious = false; int priority = 0; string reason = "";
                    if (new[] { ".ahk", ".amc", ".sis", ".cfgh" }.Contains(ext)) { if (!fileName.Contains("installer")) { suspicious = true; priority = 3; reason = "SCRIPT"; } }
                    else { foreach (var sig in _strongSigs) if (fileName.Contains(sig) && !IsExceptionMatch(fileName, sig)) { suspicious = true; priority = 3; reason = sig.ToUpper(); break; } if (!suspicious) foreach (var sig in _weakSigs) if (fileName.Contains(sig) && !IsExceptionMatch(fileName, sig)) { suspicious = true; priority = 1; reason = sig.ToUpper(); break; } }
                    if (suspicious) { var info = new FileInfo(file); results.Add(new SearchResult { Name = System.IO.Path.GetFileName(file), Path = file, Size = FormatSize(info.Length), Date = info.LastWriteTime.ToString("dd.MM"), Priority = priority, Reason = reason }); }
                }
                foreach (var dir in Directory.GetDirectories(path)) { if (_stopFlag) break; if (ShouldSkipDirectory(dir)) continue; SearchDirectory(dir, results, onStatus, ref statusCounter); }
            }
            catch { }
        }

        // --- ACTIVITY (FINAL WORKING VERSION) ---
        private void BtnScanActivity_Click(object sender, RoutedEventArgs e)
        {
            ShowSkeletonLoader(ActivityList);
            _cachedActivity.Clear();
            ActivitySearchBox.Text = "";
            
            Task.Run(() =>
            {
                string targetPath = @"C:\checkcheats\Tools\LastActivityView.exe";
                if (!File.Exists(targetPath)) targetPath = FindTool("LastActivityView.exe");

                if (targetPath == null || !File.Exists(targetPath)) 
                { 
                    Dispatcher.Invoke(() => { 
                        ActivityList.Children.Clear();
                        MessageBox.Show("LastActivityView.exe not found.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }); 
                    return; 
                }
                
                try
                {
                    string outFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "activity_log.txt");
                    if(File.Exists(outFile)) File.Delete(outFile);

                    var startInfo = new ProcessStartInfo 
                    { 
                        FileName = targetPath, 
                        Arguments = $"/stext \"{outFile}\"", 
                        UseShellExecute = false, 
                        CreateNoWindow = true, 
                        WindowStyle = ProcessWindowStyle.Hidden 
                    };
                    
                    var proc = Process.Start(startInfo);
                    proc?.WaitForExit(10000); 
                    
                    if (File.Exists(outFile))
                    {
                        string content = "";
                        try { content = File.ReadAllText(outFile, System.Text.Encoding.Unicode); } 
                        catch { content = File.ReadAllText(outFile, System.Text.Encoding.Default); }

                        string[] lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                        string currentName = ""; string currentPath = ""; string currentTime = "";

                        foreach (var line in lines)
                        {
                            if (string.IsNullOrWhiteSpace(line))
                            {
                                if (!string.IsNullOrEmpty(currentName) || !string.IsNullOrEmpty(currentPath))
                                {
                                    if (string.IsNullOrEmpty(currentName)) currentName = System.IO.Path.GetFileName(currentPath);
                                    if (!string.IsNullOrEmpty(currentName)) { string n = currentName; string p = currentPath; string t = currentTime; _cachedActivity.Add(new ActivityItemData { Name = n, Path = p, Time = t }); }
                                }
                                currentName = ""; currentPath = ""; currentTime = "";
                                continue;
                            }
                            string lower = line.ToLower();
                            if (lower.StartsWith("filename") || lower.StartsWith("имя файла")) currentName = line.Substring(line.IndexOf(':') + 1).Trim();
                            else if (lower.StartsWith("full path") || lower.StartsWith("полный путь") || lower.StartsWith("executable path")) currentPath = line.Substring(line.IndexOf(':') + 1).Trim();
                            else if (lower.StartsWith("action time") || lower.StartsWith("время действия") || lower.StartsWith("run time")) currentTime = line.Substring(line.IndexOf(':') + 1).Trim();
                        }
                        
                        Dispatcher.Invoke(() => UpdateActivityList(""));
                    }
                }
                catch (Exception ex) { Dispatcher.Invoke(() => MessageBox.Show("Error: " + ex.Message)); }
            });
        }

        private void UpdateActivityList(string filter)
        {
            ActivityList.Children.Clear();
            var filtered = _cachedActivity.Where(x => (x.Name?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) || (x.Path?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            if (filtered.Count == 0) return;
            int delay = 0;
            foreach (var item in filtered.Take(100))
            {
                var card = CreateActivityCard(item.Name, item.Path, item.Time);
                ActivityList.Children.Add(card);
                if (filtered.Count < 50) { AnimateItemEntry(card, delay); delay += 10; }
            }
        }

        private void ActivitySearchBox_TextChanged(object sender, TextChangedEventArgs e) { var box = sender as System.Windows.Controls.TextBox; UpdateActivityList(box?.Text ?? ""); }

        // Метод для извлечения иконки из файла
        private ImageSource GetIconFromPath(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                
                using (var sysicon = System.Drawing.Icon.ExtractAssociatedIcon(path))
                {
                    return Imaging.CreateBitmapSourceFromHIcon(
                        sysicon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch { return null; }
        }
        
        private Border CreateActivityCard(string name, string path, string time)
        {
            var card = new Border { Style = (Style)FindResource("ResultCard") };
            
            var grid = new Grid { Height = 40 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });

            // --- ЛОГИКА ИКОНОК ---
            UIElement iconElement;
            
            // 1. Пытаемся достать реальную иконку
            var realIcon = GetIconFromPath(path);

            if (realIcon != null)
            {
                // Если иконка есть - ставим картинку
                iconElement = new Image 
                { 
                    Source = realIcon, 
                    Width = 20, 
                    Height = 20, 
                    VerticalAlignment = VerticalAlignment.Center, 
                    HorizontalAlignment = HorizontalAlignment.Center 
                };
            }
            else
            {
                // Если иконки нет - ставим золотой значок-заглушку
                iconElement = new TextBlock 
                { 
                    Text = "\uE7C3", // Иконка файла
                    FontFamily = IconFont, 
                    FontSize = 16, 
                    HorizontalAlignment = HorizontalAlignment.Center, 
                    VerticalAlignment = VerticalAlignment.Center, 
                    Foreground = AccentColor 
                };
            }
            
            Grid.SetColumn(iconElement, 0); 
            grid.Children.Add(iconElement);
            // ---------------------

            var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary });
            p.Children.Add(new TextBlock { Text = path, FontSize = 10, Foreground = TextMuted, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(p, 1); grid.Children.Add(p);

            var t = new TextBlock { Text = time, FontSize = 11, Foreground = TextSecondary, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,10,0) };
            Grid.SetColumn(t, 2); grid.Children.Add(t);
            card.Child = grid;
            return card;
        }

        // --- SYSTEM (UPDATED ICONS TO GOLD) ---
        private void LoadSystemInfo()
        {
            SystemInfoGrid.Children.Clear();
            SystemInfoGrid.RowDefinitions.Clear(); SystemInfoGrid.ColumnDefinitions.Clear();
            for (int i = 0; i < 3; i++) SystemInfoGrid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 2; i++) SystemInfoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Task.Run(() =>
            {
                var info = GetSystemInfo();
                Dispatcher.Invoke(() =>
                {
                    // \uE950 = CPU, \uE7FC = GPU, \uE962 = RAM
                    // \uE7F4 = OS, \uE916 = Watch, \uF211 = Chip
                    AddSystemCardToGrid(0, 0, "CPU", info.Cpu, "\uE950");
                    AddSystemCardToGrid(0, 1, "GPU", info.Gpu, "\uE7FC");
                    AddSystemCardToGrid(0, 2, "RAM", info.Ram, "\uE962");
                    AddSystemCardToGrid(1, 0, "OS", info.Os, "\uE7F4");
                    AddSystemCardToGrid(1, 1, "UPTIME", info.Uptime, "\uE916");
                    AddSystemCardToGrid(1, 2, "MOBO", info.Motherboard, "\uF211");
                    LoadTools();
                });
            });
        }

        private void AddSystemCardToGrid(int row, int col, string label, string val, string icon)
        {
            var card = CreateSystemCard(icon, label, val);
            Grid.SetRow(card, row); Grid.SetColumn(card, col);
            SystemInfoGrid.Children.Add(card);
        }

        private Border CreateSystemCard(string icon, string label, string value)
        {
            var card = new Border { Style = (Style)FindResource("DashboardCard"), Margin = new Thickness(4), Height = 65, Padding = new Thickness(12, 6, 12, 6) };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ICON IS NOW GOLD AND USES SEGOE FONT
            var iconBlock = new TextBlock { Text = icon, FontFamily = IconFont, FontSize = 22, Foreground = AccentColor, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            Grid.SetColumn(iconBlock, 0); grid.Children.Add(iconBlock);

            var textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textPanel.Children.Add(new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSecondary });
            textPanel.Children.Add(new TextBlock { Text = value, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(textPanel, 1); grid.Children.Add(textPanel);

            card.Child = grid;
            return card;
        }

        private SystemInfo GetSystemInfo()
        {
            var info = new SystemInfo();
            try { using (var s = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem")) foreach (ManagementObject o in s.Get()) { info.Ram = $"{Convert.ToUInt64(o["TotalPhysicalMemory"]) / (1024.0 * 1024.0 * 1024.0):F0} GB"; break; } } catch { info.Ram = "N/A"; }
            try { using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor")) foreach (ManagementObject o in s.Get()) { info.Cpu = o["Name"]?.ToString() ?? "Unknown"; break; } } catch { info.Cpu = "Unknown"; }
            try { using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController")) foreach (ManagementObject o in s.Get()) { info.Gpu = o["Name"]?.ToString() ?? "Unknown"; break; } } catch { info.Gpu = "Unknown"; }
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) { info.Os = k?.GetValue("ProductName")?.ToString() ?? "Windows"; info.InstallDate = ParseInstallDate(k?.GetValue("InstallDate")); } } catch { info.Os = "Windows"; }
            try { using (var s = new ManagementObjectSearcher("SELECT Product FROM Win32_BaseBoard")) foreach (ManagementObject o in s.Get()) { info.Motherboard = o["Product"]?.ToString() ?? "Unknown"; break; } } catch { info.Motherboard = "Unknown"; }
            try { info.Uptime = $"{TimeSpan.FromMilliseconds(Environment.TickCount).Days} d"; } catch { }
            info.Screens = WinForms.Screen.AllScreens.Length.ToString();
            return info;
        }

        // --- TOOLS (UPDATED WITH GOLD ICONS) ---
        private void LoadTools()
        {
            ToolsPanel.Children.Clear();
            // Using Segoe MDL2 Icons instead of Emojis
            var nirTools = new List<(string icon, string name, string exe, string url)> {
                // \uED25 = Folder, \uF0E3 = Clipboard, \uE9D2 = Graph
                // \uE774 = Globe, \uE896 = Download, \uE721 = Search
                ("\uED25", "ShellBag", "shellbag_analyzer.exe", "https://www.nirsoft.net/utils/shell_bags_view.html"),
                ("\uF0E3", "ExecProgs", "ExecutedProgramsList.exe", "https://www.nirsoft.net/utils/executed_programs_list.html"),
                ("\uE9D2", "SysInformer", "SystemInformer.exe", "https://systeminformer.sourceforge.io/"),
                ("\uE774", "Browsing", "BrowsingHistoryView.exe", "https://www.nirsoft.net/utils/browsing_history_view.html"),
                ("\uE896", "Downloads", "BrowserDownloadsView.exe", "https://www.nirsoft.net/utils/web_browser_downloads_view.html"),
                ("\uE721", "Everything", "Everything.exe", "https://www.voidtools.com/")
            };
            foreach (var t in nirTools) ToolsPanel.Children.Add(CreateToolCard(t.icon, t.name, () => LaunchExternalTool(t.exe, t.url)));
            
            var sysTools = new List<(string icon, string name, string exe, bool isUri)> {
                // \uE9D9 = TaskMgr, \uE9F9 = Usage, \uEA18 = Shield, \uE8F4 = FolderOpen
                ("\uE9D9", "Task Mgr", "taskmgr", false), 
                ("\uE9F9", "Usage", "ms-settings:datausage", true), 
                ("\uEA18", "Services", "services.msc", false), 
                ("\uE8F4", "Folder", "Downloads", false)
            };
            foreach (var t in sysTools)
            {
                if (t.exe == "Downloads") ToolsPanel.Children.Add(CreateToolCard(t.icon, t.name, () => OpenPath(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))));
                else if (t.isUri) ToolsPanel.Children.Add(CreateToolCard(t.icon, t.name, () => LaunchUri(t.exe)));
                else ToolsPanel.Children.Add(CreateToolCard(t.icon, t.name, () => LaunchSys(t.exe)));
            }
        }

        private Border CreateToolCard(string iconCode, string name, Action onClick)
        {
            var card = new Border { Style = (Style)FindResource("AnimatedCard"), Width = 100, Height = 80, Margin = new Thickness(6) };
            card.MouseLeftButtonDown += (s, e) => onClick();
            var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            // Icon code with Gold Color
            p.Children.Add(new TextBlock { Text = iconCode, FontFamily = IconFont, FontSize = 24, Foreground = AccentColor, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
            p.Children.Add(new TextBlock { Text = name, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextPrimary, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
            card.Child = p;
            return card;
        }

        private void LoadSteamAccounts()
        {
            ShowSkeletonLoader(SteamList);
            Task.Run(() =>
            {
                var accs = GetSteamAccounts();
                Dispatcher.Invoke(() =>
                {
                    SteamList.Children.Clear();
                    if (accs.Count == 0) SteamList.Children.Add(new TextBlock { Text = "NO STEAM ACCOUNTS FOUND", Foreground = TextSecondary, HorizontalAlignment = HorizontalAlignment.Center });
                    else
                    {
                        int delay = 0;
                        foreach (var a in accs)
                        {
                            var card = CreateSteamCard(a);
                            SteamList.Children.Add(card);
                            AnimateItemEntry(card, delay);
                            delay += 50;
                        }
                    }
                });
            });
        }

        private List<SteamAccount> GetSteamAccounts()
        {
            var list = new List<SteamAccount>();
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                var path = key?.GetValue("SteamPath")?.ToString() ?? @"C:\Program Files (x86)\Steam";
                var config = System.IO.Path.Combine(path, "config", "loginusers.vdf");
                if (File.Exists(config))
                {
                    var txt = File.ReadAllText(config);
                    foreach (Match m in Regex.Matches(txt, @"""(\d{17})""\s*\{"))
                    {
                        var sid = m.Groups[1].Value;
                        var blk = Regex.Match(txt, $@"\""{sid}\""\s*\{{(.*?)\}}", RegexOptions.Singleline).Groups[1].Value;
                        var name = Regex.Match(blk, @"""PersonaName""\s*""(.*?)""").Groups[1].Value;
                        var login = Regex.Match(blk, @"""AccountName""\s*""(.*?)""").Groups[1].Value;
                        list.Add(new SteamAccount { Id = sid, Name = name, Login = login, Avatar = GetSteamAvatar(sid) });
                    }
                }
            }
            catch { }
            return list;
        }

        private string GetSteamAvatar(string id)
        {
            try
            {
                var xml = _httpClient.GetStringAsync($"https://steamcommunity.com/profiles/{id}/?xml=1").Result;
                var m = Regex.Match(xml, @"<avatarMedium><!\[CDATA\[(.*?)\]\]></avatarMedium>");
                if (m.Success) return m.Groups[1].Value;
            }
            catch { }
            return DefaultAvatar;
        }

        private Border CreateSteamCard(SteamAccount acc)
        {
            // Карточка
            var card = new Border 
            { 
                Style = (Style)FindResource("AnimatedCard"), 
                Margin = new Thickness(0, 0, 0, 8), 
                Height = 70, 
                Padding = new Thickness(15, 10, 15, 10) 
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) }); // Аватар
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Инфо
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) }); // Кнопка

            // 1. Аватар
            var avaContainer = new Border
            {
                Width = 42, Height = 42, CornerRadius = new CornerRadius(21),
                Background = new ImageBrush(new BitmapImage(new Uri(acc.Avatar))) { Stretch = Stretch.UniformToFill },
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = AccentColor, BorderThickness = new Thickness(1)
            };
            Grid.SetColumn(avaContainer, 0); grid.Children.Add(avaContainer);

            // 2. Информация (Ник, Логин, ID)
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            
            // Никнейм
            info.Children.Add(new TextBlock { Text = acc.Name, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis });
            
            // Логин (золотой цвет)
            info.Children.Add(new TextBlock { Text = $"@{acc.Login}", FontSize = 12, Foreground = AccentColor, Opacity = 0.9, Margin = new Thickness(0,1,0,0) });
            
            // Steam ID + Кнопка копирования
            var idRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,2,0,0) };
            idRow.Children.Add(new TextBlock { Text = acc.Id, FontSize = 11, Foreground = TextSecondary, VerticalAlignment = VerticalAlignment.Center });
            
            var copyBtn = new Button { Content = "\uE8C8", FontFamily = IconFont, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = TextMuted, FontSize = 11, Margin = new Thickness(6, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            copyBtn.Click += (s, e) => { try { Clipboard.SetText(acc.Id); } catch { } };
            idRow.Children.Add(copyBtn);
            
            info.Children.Add(idRow);
            Grid.SetColumn(info, 1); grid.Children.Add(info);

            // 3. Кнопка CHECK VAC (Стильная)
            var btn = new Button 
            { 
                Style = (Style)FindResource("HeroButton"), // Применяем золотой стиль
                Width = 110, 
                Height = 34,
                Cursor = System.Windows.Input.Cursors.Hand
            };

            // Внутри кнопки делаем StackPanel для иконки и текста
            var btnContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            btnContent.Children.Add(new TextBlock { Text = "\uEA18", FontFamily = IconFont, FontSize = 14, Margin = new Thickness(0,1,6,0) }); // Щит
            btnContent.Children.Add(new TextBlock { Text = "CHECK VAC", FontSize = 11, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            
            btn.Content = btnContent;
            
            btn.Click += (s, e) => { try { Process.Start(new ProcessStartInfo($"https://steamid.uk/profile/{acc.Id}") { UseShellExecute = true }); } catch { } };
            
            Grid.SetColumn(btn, 2); grid.Children.Add(btn);

            card.Child = grid;
            return card;
        }

        // --- HELPERS ---
        private void ShowSkeletonLoader(Panel list)
        {
            list.Children.Clear();
            for (int i = 0; i < 4; i++)
            {
                var skeleton = new Border
                {
                    Height = 50, Margin = new Thickness(0, 0, 0, 10), CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(Color.FromArgb(10, 255, 255, 255))
                };
                var anim = new DoubleAnimation(0.05, 0.15, TimeSpan.FromSeconds(1.0)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                skeleton.BeginAnimation(UIElement.OpacityProperty, anim);
                list.Children.Add(skeleton);
            }
        }

        private void AnimateEntry(UIElement element)
        {
            element.Opacity = 0;
            element.RenderTransform = new TranslateTransform(0, 15);
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500));
            var slide = new DoubleAnimation(15, 0, TimeSpan.FromMilliseconds(500)) { EasingFunction = new CircleEase { EasingMode = EasingMode.EaseOut } };
            element.BeginAnimation(UIElement.OpacityProperty, fade);
            ((TranslateTransform)element.RenderTransform).BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private void AnimateItemEntry(UIElement element, int delay)
        {
            element.Opacity = 0;
            element.RenderTransform = new TranslateTransform(15, 0);
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delay) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(400));
                var slide = new DoubleAnimation(15, 0, TimeSpan.FromMilliseconds(400)) { EasingFunction = new CircleEase { EasingMode = EasingMode.EaseOut } };
                element.BeginAnimation(UIElement.OpacityProperty, fade);
                ((TranslateTransform)element.RenderTransform).BeginAnimation(TranslateTransform.XProperty, slide);
            };
            timer.Start();
        }

        private string ShortenPath(string path, int maxLen = 50) => string.IsNullOrEmpty(path) || path.Length <= maxLen ? path : "..." + path[^maxLen..];
        private bool IsExceptionMatch(string fileName, string signature) => _exceptions.TryGetValue(signature, out var list) && list.Any(exception => fileName.Contains(exception));
        private bool ShouldSkipDirectory(string fullPath) { var dirName = System.IO.Path.GetFileName(fullPath); return _skipDirs.Contains(dirName) || dirName.StartsWith(".") || _skipPathFragments.Any(fragment => fullPath.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0); }
        private string FormatSize(long bytes) => bytes < 1024 ? $"{bytes} B" : bytes < 1024 * 1024 ? $"{bytes / 1024.0:F1} KB" : $"{bytes / (1024.0 * 1024.0):F1} MB";
        private string ParseInstallDate(object? obj) { if (obj == null) return "-"; try { return DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(obj)).LocalDateTime.ToString("dd.MM.yyyy"); } catch { return "-"; } }
        
        // === FIXED TOOL FINDER ===
        private string? FindTool(string name)
        {
            try
            {
                string[] searchDirs = { 
                    @"C:\checkcheats\Tools", 
                    System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools"),
                    AppDomain.CurrentDomain.BaseDirectory
                };

                foreach (var dir in searchDirs)
                {
                    if (Directory.Exists(dir))
                    {
                        var files = Directory.GetFiles(dir, name, SearchOption.AllDirectories);
                        if (files.Length > 0) return files[0];
                    }
                }
            }
            catch { }
            return null;
        }

        private void LaunchExternalTool(string exeName, string downloadUrl = "")
        {
            var path = FindTool(exeName);
            if (path == null)
            {
                var res = MessageBox.Show($"Tool '{exeName}' not found.\nDownload it now?", "Missing Tool", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (res == MessageBoxResult.Yes && !string.IsNullOrEmpty(downloadUrl)) Process.Start(new ProcessStartInfo(downloadUrl) { UseShellExecute = true });
                return;
            }
            try { Process.Start(new ProcessStartInfo { FileName = path, Verb = "runas", UseShellExecute = true }); } catch { }
        }

        private void OpenPath(string p) { try { Process.Start("explorer.exe", $"\"{p}\""); } catch { } }
        private void LaunchUri(string u) { try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch { } }
        private void LaunchSys(string c) { try { Process.Start(new ProcessStartInfo(c) { UseShellExecute = true }); } catch { } }
    }

    public class ActivityItemData { public string Name; public string Path; public string Time; }
    public class SearchResult { public string Name { get; set; } = ""; public string Path { get; set; } = ""; public string Size { get; set; } = ""; public string Date { get; set; } = ""; public int Priority { get; set; } public string Reason { get; set; } = ""; }
    public class SystemInfo { public string Cpu { get; set; } = ""; public string Gpu { get; set; } = ""; public string Ram { get; set; } = ""; public string Os { get; set; } = ""; public string InstallDate { get; set; } = ""; public string Motherboard { get; set; } = ""; public string Uptime { get; set; } = ""; public string Screens { get; set; } = ""; }
    public class SteamAccount { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Login { get; set; } = ""; public string Avatar { get; set; } = "https://avatars.akamai.steamstatic.com/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"; }
}