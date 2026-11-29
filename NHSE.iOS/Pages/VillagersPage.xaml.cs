using NHSE.Core;

namespace NHSE.iOS.Pages;

public partial class VillagersPage : ContentPage
{
    private readonly SaveSession _session;

    private sealed record VillagerRow(int Index, string Display);

    public VillagersPage(SaveSession session)
    {
        InitializeComponent();
        _session = session;
        RefreshList();
    }

    private void RefreshList()
    {
        var villagers = _session.Save!.Main.GetVillagers();
        var rows = new List<VillagerRow>();
        for (int i = 0; i < villagers.Length; i++)
        {
            var v = villagers[i];
            var name = GameInfo.Strings.GetVillager(v.InternalName);
            rows.Add(new VillagerRow(i, $"{i + 1}. {name}（{v.InternalName}）{(v.MovingOut ? " · 搬家中" : string.Empty)}"));
        }
        List.ItemsSource = rows;
    }

    private async void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not VillagerRow row)
            return;
        List.SelectedItem = null;

        var action = await DisplayActionSheetAsync($"村民 {row.Index + 1}", "取消", null,
            "替换村民…", "标记/取消搬家", "好感度拉满", "改口头禅…");
        var sav = _session.Save!;
        var villager = sav.Main.GetVillager(row.Index);

        try
        {
            switch (action)
            {
                case "替换村民…":
                    await ReplaceAsync(row.Index);
                    break;
                case "标记/取消搬家":
                    villager.MovingOut = !villager.MovingOut;
                    sav.Main.SetVillager(villager, row.Index);
                    break;
                case "好感度拉满":
                    villager.SetFriendshipAll();
                    sav.Main.SetVillager(villager, row.Index);
                    break;
                case "改口头禅…":
                    var phrase = await DisplayPromptAsync("口头禅", "输入新口头禅", initialValue: villager.CatchPhrase, accept: "确定", cancel: "取消");
                    if (phrase is not null)
                    {
                        villager.CatchPhrase = phrase;
                        sav.Main.SetVillager(villager, row.Index);
                    }
                    break;
                default:
                    return;
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("失败", ex.Message, "好");
        }
        RefreshList();
    }

    private async Task ReplaceAsync(int index)
    {
        var query = await DisplayPromptAsync("替换村民", "输入目标村民名字（简中名，如：小润）或内部名（如：squ04）", accept: "下一步", cancel: "取消");
        if (string.IsNullOrWhiteSpace(query))
            return;
        query = query.Trim();

        string? internalName = VillagerTemplateStore.IsKnown(query) ? query : null;
        if (internalName is null)
        {
            // 按简中显示名反查内部名（GameStrings.VillagerMap：内部名 -> 显示名）
            internalName = GameInfo.Strings.VillagerMap
                .FirstOrDefault(z => string.Equals(z.Value, query, StringComparison.CurrentCultureIgnoreCase)).Key;
        }
        if (internalName is null || !VillagerTemplateStore.IsKnown(internalName))
        {
            await DisplayAlertAsync("提示", $"在村民模板库里找不到“{query}”。", "好");
            return;
        }

        var ok = await DisplayAlertAsync("确认替换", $"把第 {index + 1} 位村民替换为 {GameInfo.Strings.GetVillager(internalName)}（{internalName}）？", "替换", "取消");
        if (!ok)
            return;

        VillagerTemplateStore.ReplaceVillager(_session.Save!, index, internalName);
        await DisplayAlertAsync("完成", "已替换（内存存档），返回主页保存后生效。", "好");
    }
}
