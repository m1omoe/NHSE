using NHSE.Core;

namespace NHSE.iOS.Pages;

public partial class MainPage : ContentPage
{
    private readonly SaveSession _session;

    public MainPage(SaveSession session)
    {
        InitializeComponent();
        _session = session;
    }

    // 无参构造供 Shell 的 DataTemplate 使用：从 DI 容器取单例
    public MainPage() : this(IPlatformApplication.Current!.Services.GetRequiredService<SaveSession>())
    {
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_session.IsLoaded)
            RefreshInfo();
    }

    private async void OnDocsClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new FolderListPage(_session));

    private async void OnPickClicked(object? sender, EventArgs e)
    {
        try
        {
            var url = await IosFolderPicker.PickFolderAsync();
            if (url?.Path is null)
                return; // 用户取消

            var folder = url.Path;
            using var scope = SecurityScope.Begin(url);
            if (!File.Exists(Path.Combine(folder, "main.dat")))
            {
                await DisplayAlertAsync("提示", "所选文件夹里没有 main.dat，请选择存档根文件夹（内含 main.dat / mainHeader.dat / Villager0 等）。", "好");
                return;
            }

            LblStatus.Text = "正在加载…";
            await _session.LoadFromFolderAsync(folder, url);
            RefreshInfo();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("加载失败", ex.Message, "好");
            LblStatus.Text = "加载失败";
        }
    }

    private void RefreshInfo()
    {
        var sav = _session.Save!;
        var p = _session.CurrentPlayer!.Personal;
        var rev = sav.Main.Info.GetKnownRevisionIndex();
        LblStatus.Text = "已加载存档";
        LblIsland.Text = $"岛名：{p.TownName}　玩家：{p.PlayerName}";
        LblDetail.Text = $"存档修订索引：{rev}（31–34 对应 3.0.0–3.0.3）　尺寸校验：{(sav.ValidateSizes() ? "通过" : "未通过")}\n路径：{_session.SourceFolder}";
        foreach (var b in new[] { BtnWallet, BtnPocket, BtnChest, BtnUnlock, BtnVillagers, BtnIsland, BtnSave })
            b.IsEnabled = true;
    }

    private Player Personal0 => _session.CurrentPlayer!;

    private async void OnWalletClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new WalletPage(_session));

    private async void OnPocketClicked(object? sender, EventArgs e)
    {
        // Core 命名：Pocket = 槽位 1–20（Pockets2），Bag = 槽位 21–40（Pockets1）。UI 合并为 40 格。
        var page = new ItemsPage(_session, "口袋物品",
            () => Personal0.Personal.Pocket.Concat(Personal0.Personal.Bag).ToList(),
            items =>
            {
                Personal0.Personal.Pocket = items.Take(20).ToList();
                Personal0.Personal.Bag = items.Skip(20).Take(20).ToList();
            });
        await Navigation.PushAsync(page);
    }

    private async void OnChestClicked(object? sender, EventArgs e)
    {
        var page = new ItemsPage(_session, "仓库物品",
            () => Personal0.Personal.ItemChest.ToList(),
            items => Personal0.Personal.ItemChest = items);
        await Navigation.PushAsync(page);
    }

    private async void OnUnlockClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new UnlockPage(_session));

    private async void OnVillagersClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new VillagersPage(_session));

    private async void OnIslandClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new IslandPage(_session));

    private async void OnPickFileClicked(object? sender, EventArgs e)
    {
        try
        {
            var url = await IosFolderPicker.PickFileAsync();
            if (url?.Path is null)
                return; // 用户取消

            var folder = Path.GetDirectoryName(url.Path);
            if (folder is null)
                return;

            using var scope = SecurityScope.Begin(url);
            if (!File.Exists(Path.Combine(folder, "main.dat")))
            {
                await DisplayAlertAsync("提示", "请选择存档文件夹里的 main.dat 文件。", "好");
                return;
            }

            LblStatus.Text = "正在加载…";
            await _session.LoadFromFolderAsync(folder, url);
            RefreshInfo();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("加载失败", ex.Message, "好");
            LblStatus.Text = "加载失败";
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var ok = await DisplayAlertAsync("确认保存", "将先把原存档整夹备份到 App 数据目录 backups，再写回。继续？", "保存", "取消");
        if (!ok)
            return;
        try
        {
            await _session.SaveAsync();
            LblBackup.Text = $"已保存。备份位置：{_session.LastBackupFolder}";
            await DisplayAlertAsync("完成", "已保存并回拷原文件夹。", "好");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("保存失败", ex.Message, "好");
        }
    }
}
