using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Installer.Forge;
using CmlLib.Core.Installer.NeoForge;
using CmlLib.Core.ModLoaders.FabricMC;
using CmlLib.Core.ProcessBuilder;
using Microsoft.Win32;

namespace VortexLauncher;

public class GameBuild
{
    public string Name { get; set; }
    public string Version { get; set; }
    public string Loader { get; set; }
    public string Folder { get; set; }
    public string Installed { get; set; }
    public override string ToString() => $"{Name}  ({Loader} {Version})";
}

public class Settings
{
    public int Ram { get; set; } = 4096;
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public string Java { get; set; } = "";
    public string Root { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VortexLauncher");
    public string Lang { get; set; } = "Русский";
    public List<GameBuild> Builds { get; set; } = new();
}

public partial class MainWindow : Window
{
    const string Api = "https://api.minecraftservices.com/minecraft/profile";
    static readonly HttpClient Http = new();
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VortexLauncher", "settings.json");
    readonly Settings cfg;
    readonly JELoginHandler auth = JELoginHandlerBuilder.BuildDefault();
    MSession session;

    public MainWindow()
    {
        InitializeComponent();
        try { cfg = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)); } catch { }
        cfg ??= new Settings();
        if (cfg.Builds.Count == 0) Add("Моя сборка", "1.21.1", "Vanilla");

        string[] pages = { "Home", "BuildsPage", "ModsPage", "SkinsPage", "SettingsPage" };
        foreach (var p in pages)
        {
            var b = new Button { Tag = p, Margin = new Thickness(0, 4, 0, 4) };
            b.Click += (_, _) => Show(p);
            Nav.Children.Add(b);
        }
        LoaderBox.ItemsSource = new[] { "Vanilla", "Fabric", "Forge", "NeoForge" };
        LoaderBox.SelectedIndex = 0;
        Lang.ItemsSource = new[] { "Русский", "English" };
        Lang.SelectedItem = cfg.Lang;
        Ram.Value = cfg.Ram; W.Text = cfg.Width.ToString(); H.Text = cfg.Height.ToString();
        Java.Text = cfg.Java; Root.Text = cfg.Root;
        Translate();
        InitShell();
        Refresh(cfg.Builds[0]);
        Loaded += async (_, _) => await LoadVersions();
    }

    GameBuild Current => BuildBox.SelectedItem as GameBuild;
    string ModsDir => Path.Combine(Current.Folder, "mods");

    void Translate()
    {
        var names = cfg.Lang == "English"
            ? new[] { "Home", "Builds", "Mods", "Skins", "Settings" }
            : new[] { "⌂  Главная", "▣  Сборки", "✚  Моды", "♟  Скины", "⚙  Настройки" };
        for (int i = 0; i < names.Length; i++) ((Button)Nav.Children[i]).Content = names[i];
        PlayButton.Content = cfg.Lang == "English" ? "PLAY" : "ИГРАТЬ";
    }

    void Show(string name)
    {
        foreach (FrameworkElement page in Pages.Children)
            page.Visibility = page.Name == name ? Visibility.Visible : Visibility.Collapsed;
        ((FrameworkElement)FindName(name)).BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        if (name == "ModsPage") RefreshMods();
    }

    void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, JsonSerializer.Serialize(cfg));
    }

    GameBuild Add(string name, string version, string loader)
    {
        var b = new GameBuild { Name = name, Version = version, Loader = loader,
            Folder = Path.Combine(cfg.Root, "instances", Guid.NewGuid().ToString("N")) };
        Directory.CreateDirectory(Path.Combine(b.Folder, "mods"));
        cfg.Builds.Add(b);
        Save();
        return b;
    }

    void Refresh(GameBuild select)
    {
        BuildBox.ItemsSource = null; BuildBox.ItemsSource = cfg.Builds;
        Builds.ItemsSource = null; Builds.ItemsSource = cfg.Builds;
        BuildBox.SelectedItem = select;
    }

    MinecraftPath PathFor(string folder)
    {
        var p = new MinecraftPath(folder);
        p.Assets = Path.Combine(cfg.Root, "assets");
        p.Library = Path.Combine(cfg.Root, "libraries");
        p.Versions = Path.Combine(cfg.Root, "versions");
        p.Runtime = Path.Combine(cfg.Root, "runtime");
        return p;
    }

    async Task LoadVersions()
    {
        try
        {
            var all = await new MinecraftLauncher(PathFor(cfg.Root)).GetAllVersionsAsync();
            var list = all.Where(v => v.Type == "release" || (Snapshots.IsChecked == true && v.Type == "snapshot"))
                          .Select(v => v.Name).ToList();
            NewVersion.ItemsSource = list; NewVersion.SelectedIndex = 0;
            ModVersion.ItemsSource = list; ModVersion.SelectedItem = Current?.Version;
            HomeVersion.ItemsSource = list; HomeVersion.SelectedItem = Current?.Version;
        }
        catch (Exception ex) { Status.Text = "Не удалось получить список версий: " + ex.Message; }
    }

    async void Snapshots_Click(object s, RoutedEventArgs e) => await LoadVersions();

    void Build_Changed(object s, SelectionChangedEventArgs e)
    {
        if (Current == null) return;
        BuildTitle.Text = Current.ToString();
        HomeVersion.SelectedItem = Current.Version;
        UpdateCard();
    }

    void Create_Click(object s, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NewName.Text) || NewVersion.SelectedItem is not string v)
        { MessageBox.Show("Укажите название и версию."); return; }
        Refresh(Add(NewName.Text.Trim(), v, (string)LoaderBox.SelectedItem));
        NewName.Clear();
        Show("Home");
    }

    void Select_Click(object s, RoutedEventArgs e)
    {
        if (Builds.SelectedItem is GameBuild b) { BuildBox.SelectedItem = b; Show("Home"); }
    }

    void Open_Click(object s, RoutedEventArgs e)
    {
        if (Builds.SelectedItem is GameBuild b) Process.Start(new ProcessStartInfo(b.Folder) { UseShellExecute = true });
    }

    void Delete_Click(object s, RoutedEventArgs e)
    {
        if (!PlayButton.IsEnabled || Builds.SelectedItem is not GameBuild b || cfg.Builds.Count == 1) return;
        if (MessageBox.Show($"Удалить «{b.Name}» вместе с мирами и модами?", "Удаление", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        if (Directory.Exists(b.Folder)) Directory.Delete(b.Folder, true);
        cfg.Builds.Remove(b);
        Save();
        Refresh(cfg.Builds[0]);
    }

    void RefreshMods()
    {
        Directory.CreateDirectory(ModsDir);
        ModsTitle.Text = "Моды: " + Current.Name;
        Mods.ItemsSource = Directory.GetFiles(ModsDir, "*.jar").Select(Path.GetFileName).ToList();
    }

    void AddMod_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Моды (*.jar)|*.jar", Multiselect = true };
        if (d.ShowDialog() != true) return;
        foreach (var f in d.FileNames) File.Copy(f, Path.Combine(ModsDir, Path.GetFileName(f)), true);
        RefreshMods();
    }

    void RemoveMod_Click(object s, RoutedEventArgs e)
    {
        if (Mods.SelectedItem is not string m) return;
        File.Delete(Path.Combine(ModsDir, m));
        RefreshMods();
    }

    async Task<bool> Login()
    {
        try
        {
            session = await auth.Authenticate();
            Account.Text = session.Username;
            LoginButton.Content = "Выйти";
            return true;
        }
        catch (Exception ex) { MessageBox.Show("Вход не выполнен: " + ex.Message); return false; }
    }

    async void Login_Click(object s, RoutedEventArgs e)
    {
        if (session == null) { await Login(); return; }
        await auth.Signout();
        session = null; Account.Text = "Гость"; LoginButton.Content = "Войти (Microsoft)";
    }

    async void Play_Click(object s, RoutedEventArgs e)
    {
        var b = Current;
        if (b == null) return;
        PlayButton.IsEnabled = false;
        try
        {
            if (session == null && !await Login()) return;
            if (HomeVersion.SelectedItem is string chosen) { b.Version = chosen; Save(); BuildTitle.Text = b.ToString(); }
            var path = PathFor(b.Folder);
            var launcher = new MinecraftLauncher(path);
            launcher.FileProgressChanged += (_, p) => Dispatcher.BeginInvoke(() =>
            {
                Progress.Value = p.TotalTasks > 0 ? 100.0 * p.ProgressedTasks / p.TotalTasks : 0;
                Status.Text = $"Загрузка: {p.Name}";
            });
            Status.Text = "Подготовка…";
            string id = b.Version;
            if (b.Loader == "Fabric") id = await new FabricInstaller(Http).Install(b.Version, path);
            if (b.Loader == "Forge") id = await new ForgeInstaller(launcher).Install(b.Version);
            if (b.Loader == "NeoForge") id = await new NeoForgeInstaller(launcher).Install(b.Version);
            await launcher.InstallAsync(id);
            var option = new MLaunchOption { Session = session, MaximumRamMb = cfg.Ram, ScreenWidth = cfg.Width, ScreenHeight = cfg.Height };
            if (!string.IsNullOrWhiteSpace(cfg.Java)) option.JavaPath = cfg.Java;
            var game = await launcher.BuildProcessAsync(id, option);
            game.StartInfo.WorkingDirectory = b.Folder;
            game.Start();
            Progress.Value = 100;
            Status.Text = "Minecraft запущен";
            b.Installed = b.Loader + b.Version; Save(); UpdateCard();
        }
        catch (Exception ex) { Status.Text = "Ошибка запуска: " + ex.Message; }
        finally { PlayButton.IsEnabled = true; }
    }

    async Task<HttpResponseMessage> Send(HttpRequestMessage request)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return response;
    }

    void Preview(byte[] png)
    {
        var img = new BitmapImage();
        img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.StreamSource = new MemoryStream(png); img.EndInit();
        Skin.Source = img;
    }

    async void ShowSkin_Click(object s, RoutedEventArgs e)
    {
        if (session == null && !await Login()) return;
        using var r = await Send(new HttpRequestMessage(HttpMethod.Get, Api));
        using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var skin = json.RootElement.GetProperty("skins").EnumerateArray()
            .FirstOrDefault(x => x.GetProperty("state").GetString() == "ACTIVE");
        if (skin.ValueKind == JsonValueKind.Undefined) { MessageBox.Show("У вас стандартный скин."); return; }
        var url = skin.GetProperty("url").GetString().Replace("http://", "https://");
        Preview(await Http.GetByteArrayAsync(url));
    }

    async void UploadSkin_Click(object s, RoutedEventArgs e)
    {
        if (session == null && !await Login()) return;
        var d = new OpenFileDialog { Filter = "Скин (*.png)|*.png" };
        if (d.ShowDialog() != true) return;
        var bytes = await File.ReadAllBytesAsync(d.FileName);
        var frame = BitmapFrame.Create(new MemoryStream(bytes));
        if (frame.PixelWidth != 64 || (frame.PixelHeight != 64 && frame.PixelHeight != 32))
        { MessageBox.Show("Нужен PNG 64×64 или 64×32."); return; }
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var body = new MultipartFormDataContent { { new StringContent(Slim.IsChecked == true ? "slim" : "classic"), "variant" }, { part, "file", "skin.png" } };
        using var r = await Send(new HttpRequestMessage(HttpMethod.Post, Api + "/skins") { Content = body });
        Preview(bytes);
        MessageBox.Show("Скин установлен.");
    }

    void Java_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Java|javaw.exe;java.exe" };
        if (d.ShowDialog() == true) Java.Text = d.FileName;
    }

    void Folder_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog();
        if (d.ShowDialog() == true) Root.Text = d.FolderName;
    }

    async void Save_Click(object s, RoutedEventArgs e)
    {
        if (!int.TryParse(W.Text, out var w) || !int.TryParse(H.Text, out var h) || w < 640 || h < 480 || !Path.IsPathFullyQualified(Root.Text))
        { MessageBox.Show("Проверьте разрешение (от 640×480) и путь к папке."); return; }
        cfg.Ram = (int)Ram.Value; cfg.Width = w; cfg.Height = h;
        cfg.Java = Java.Text.Trim(); cfg.Root = Root.Text; cfg.Lang = (string)Lang.SelectedItem;
        Save(); Translate();
        await LoadVersions();
    }
}
