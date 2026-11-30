namespace NHSE.iOS.Pages;

/// <summary>
/// App 文档目录内的存档选择页：不走系统文档选择器（重签 App 里系统选择器 UI 可能点不动），
/// 改为扫描本 App 沙盒 Documents（用户可用「文件」App 把存档文件夹复制进来），
/// 列出所有含 main.dat 的文件夹，点选即加载。沙盒内路径无需 security scope。
/// </summary>
public partial class FolderListPage : ContentPage
{
    private readonly SaveSession _session;

    public FolderListPage(SaveSession session)
    {
        InitializeComponent();
        _session = session;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Scan();
    }

    private void OnRescanClicked(object? sender, EventArgs e) => Scan();

    private void Scan()
    {
        var found = new List<FolderEntry>();
        foreach (var root in CandidateRoots())
            Collect(root, root, depth: 0, found);
        LstFolders.ItemsSource = found;
        LblEmpty.IsVisible = found.Count == 0;
    }

    private static IEnumerable<string> CandidateRoots()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrEmpty(docs))
            yield return docs;
        var appData = FileSystem.AppDataDirectory;
        if (!string.IsNullOrEmpty(appData) && !string.Equals(appData, docs, StringComparison.OrdinalIgnoreCase))
            yield return appData;
    }

    private static void Collect(string root, string dir, int depth, List<FolderEntry> found)
    {
        try
        {
            if (File.Exists(Path.Combine(dir, "main.dat")))
            {
                var rel = Path.GetRelativePath(root, dir);
                found.Add(new FolderEntry(rel == "." ? "（文档根目录）" : rel, dir));
                return; // 存档根目录内部不再深入
            }
            if (depth >= 3)
                return;
            foreach (var sub in Directory.GetDirectories(dir))
                Collect(root, sub, depth + 1, found);
        }
        catch
        {
            // 无权限/不存在等直接跳过
        }
    }

    private async void OnFolderTapped(object? sender, ItemTappedEventArgs e)
    {
        if (e.Item is not FolderEntry entry)
            return;
        LstFolders.SelectedItem = null;
        try
        {
            await _session.LoadFromFolderAsync(entry.Path);
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("加载失败", ex.Message, "好");
        }
    }

    private sealed record FolderEntry(string Name, string Path);
}
