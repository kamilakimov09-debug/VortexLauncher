using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VortexLauncher;

public record ModItem(string Id, string Title, string Text, string Icon, string Meta);

public partial class MainWindow
{
    void InitShell()
    {
        ModLoader.ItemsSource = new[] { "Fabric", "Forge", "NeoForge" };
        ModLoader.SelectedIndex = 0;
        Category.ItemsSource = new[] { "все", "optimization", "adventure", "decoration", "equipment", "food", "library", "magic", "mobs", "storage", "technology", "utility", "worldgen" };
        Category.SelectedIndex = 0;
        Sort.ItemsSource = new[] { "relevance", "downloads", "newest", "updated" };
        Sort.SelectedIndex = 1;
        if (!Http.DefaultRequestHeaders.UserAgent.Any()) Http.DefaultRequestHeaders.UserAgent.ParseAdd("VortexLauncher/1.0");
        Online.Text = NetworkInterface.GetIsNetworkAvailable() ? "● Online" : "○ Offline";
        StateChanged += (_, _) => Shell.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
    }

    void UpdateCard()
    {
        var b = Current;
        CardInfo.Text = $"Minecraft Java {b.Version}  |  {b.Loader}  |  {(b.Installed == b.Loader + b.Version ? "✔ Установлен" : "Ещё не запускался")}";
        if (b.Loader != "Vanilla") ModLoader.SelectedItem = b.Loader;
        ModVersion.SelectedItem = b.Version;
    }

    void Min_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Max_Click(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Close_Click(object s, RoutedEventArgs e) => Close();
    void Premium_Click(object s, RoutedEventArgs e) => MessageBox.Show("Премиум-функций пока нет.");

    void Social_Click(object s, RoutedEventArgs e)
    {
        if (((Button)s).Tag is string url && url.StartsWith("https://")) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        else MessageBox.Show("Ссылка ещё не указана.");
    }

    void User_Click(object s, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = UserButton, IsOpen = false };
        var account = new MenuItem { Header = session == null ? "Войти" : "Выйти" };
        account.Click += Login_Click;
        var settings = new MenuItem { Header = "Настройки" };
        settings.Click += (_, _) => Show("SettingsPage");
        menu.Items.Add(account); menu.Items.Add(settings);
        menu.IsOpen = true;
    }

    async void Quick_Click(object s, RoutedEventArgs e)
    {
        var tag = (string)((Button)s).Tag;
        if (tag != "optimization") { Show(tag); return; }
        Show("ModsPage");
        Category.SelectedItem = tag;
        await Search();
    }

    async void Search_Click(object s, RoutedEventArgs e) => await Search();
    async void Query_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await Search(); }
    void Installed_Click(object s, RoutedEventArgs e)
    {
        InstalledPanel.Visibility = InstalledPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        RefreshMods();
    }

    async Task<JsonDocument> Modrinth(string path) => JsonDocument.Parse(await Http.GetStringAsync("https://api.modrinth.com/v2/" + path));
    static string Enc(object o) => Uri.EscapeDataString(JsonSerializer.Serialize(o));

    async Task Search()
    {
        InstalledPanel.Visibility = Visibility.Collapsed;
        var facets = new List<string[]> { new[] { "project_type:mod" }, new[] { "categories:" + ((string)ModLoader.SelectedItem).ToLower() } };
        if (ModVersion.SelectedItem is string v) facets.Add(new[] { "versions:" + v });
        if ((string)Category.SelectedItem != "все") facets.Add(new[] { "categories:" + Category.SelectedItem });
        ModStatus.Text = "Поиск…";
        try
        {
            using var json = await Modrinth($"search?limit=30&query={Uri.EscapeDataString(Query.Text)}&index={Sort.SelectedItem}&facets={Enc(facets)}");
            string S(JsonElement x, string n) => x.GetProperty(n).GetString();
            string Join(JsonElement x, string n) => string.Join(", ", x.GetProperty(n).EnumerateArray().Select(i => i.GetString()));
            var list = json.RootElement.GetProperty("hits").EnumerateArray().Select(x => new ModItem(
                S(x, "project_id"), S(x, "title"), S(x, "description"),
                string.IsNullOrEmpty(S(x, "icon_url")) ? null : S(x, "icon_url"),
                $"{S(x, "author")} • загрузок: {x.GetProperty("downloads").GetInt64():N0}\nЗагрузчики и категории: {Join(x, "categories")}\nВерсии: {string.Join(", ", x.GetProperty("versions").EnumerateArray().Select(i => i.GetString()).TakeLast(6))}")).ToList();
            Catalog.ItemsSource = list;
            ModStatus.Text = list.Count == 0 ? "Ничего не найдено. Измените фильтры." : $"Показано: {list.Count} (Modrinth)";
        }
        catch (Exception ex) { ModStatus.Text = "Каталог недоступен: " + ex.Message; }
    }

    async void Download_Click(object s, RoutedEventArgs e)
    {
        var mod = (ModItem)((Button)s).DataContext;
        var build = Current;
        if (build.Loader == "Vanilla") { MessageBox.Show("Выберите сборку с Fabric, Forge или NeoForge."); return; }
        try
        {
            ModStatus.Text = $"Скачивание в «{build.Name}»…";
            await Install(mod.Id, build, new HashSet<string>());
            ModStatus.Text = $"{mod.Title} установлен в «{build.Name}».";
            RefreshMods();
        }
        catch (Exception ex) { ModStatus.Text = "Не удалось скачать: " + ex.Message; }
    }

    // Ставит мод и его обязательные зависимости под версию и загрузчик сборки.
    async Task Install(string id, GameBuild b, HashSet<string> done)
    {
        if (!done.Add(id)) return;
        using var json = await Modrinth($"project/{id}/version?loaders={Enc(new[] { b.Loader.ToLower() })}&game_versions={Enc(new[] { b.Version })}");
        if (json.RootElement.GetArrayLength() == 0) throw new Exception($"нет файла для {b.Loader} {b.Version}");
        var version = json.RootElement[0];
        foreach (var d in version.GetProperty("dependencies").EnumerateArray())
            if (d.GetProperty("dependency_type").GetString() == "required" && d.GetProperty("project_id").GetString() is string dep)
                await Install(dep, b, done);
        var files = version.GetProperty("files").EnumerateArray().ToList();
        var file = files.Where(f => f.GetProperty("primary").GetBoolean()).DefaultIfEmpty(files[0]).First();
        var bytes = await Http.GetByteArrayAsync(file.GetProperty("url").GetString());
        var dir = Path.Combine(b.Folder, "mods");
        Directory.CreateDirectory(dir);
        await File.WriteAllBytesAsync(Path.Combine(dir, Path.GetFileName(file.GetProperty("filename").GetString())), bytes);
    }
}
