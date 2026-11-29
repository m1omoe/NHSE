using NHSE.Core;

namespace NHSE.iOS.Pages;

/// <summary>
/// 通用物品格编辑器：口袋（40 格）与仓库（3.0 存档 9000 格）共用。
/// 数据经构造注入的 getter/setter 与 Personal 的 Item 数组互转；
/// 写回时机为每次编辑后立即 setter（仍需主页“保存”才落盘）。
/// </summary>
public partial class ItemsPage : ContentPage
{
    private readonly Func<IReadOnlyList<Item>> _get;
    private readonly Action<IReadOnlyList<Item>> _set;
    private List<Item> _items;
    private bool _nonEmptyOnly;

    public ItemsPage(SaveSession session, string title, Func<IReadOnlyList<Item>> get, Action<IReadOnlyList<Item>> set)
    {
        InitializeComponent();
        Title = title;
        _get = get;
        _set = set;
        _items = get().ToList();
        RefreshList();
    }

    private void RefreshList()
    {
        var query = Search?.Text?.Trim() ?? string.Empty;
        var slots = _items.Select((it, i) => new ItemSlot(it, i));
        if (_nonEmptyOnly)
            slots = slots.Where(s => !s.IsEmpty);
        if (query.Length > 0)
            slots = slots.Where(s => s.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        List.ItemsSource = slots.ToList();
    }

    private void OnSearchChanged(object? sender, TextChangedEventArgs e) => RefreshList();

    private void OnToggleNonEmptyClicked(object? sender, EventArgs e)
    {
        _nonEmptyOnly = !_nonEmptyOnly;
        RefreshList();
    }

    private async void OnAddClicked(object? sender, EventArgs e)
    {
        var idx = _items.FindIndex(i => i.IsNone);
        if (idx < 0)
        {
            await DisplayAlertAsync("提示", "没有空格子。", "好");
            return;
        }
        await EditSlotAsync(idx);
    }

    private async void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ItemSlot slot)
            return;
        List.SelectedItem = null;
        await EditSlotAsync(slot.Index);
    }

    private async Task EditSlotAsync(int index)
    {
        var item = _items[index];
        var current = item.IsNone ? string.Empty : item.ItemId.ToString();
        var idText = await DisplayPromptAsync($"第 {index + 1} 格",
            "输入物品 ID（十进制）。物品名参考搜索；填 65534 或选“清空”可清空格子。",
            initialValue: current, keyboard: Keyboard.Numeric, accept: "确定", cancel: "取消");
        if (idText is null)
            return;
        if (!ushort.TryParse(idText, out var id))
        {
            await DisplayAlertAsync("提示", "物品 ID 必须是 0–65535 的整数。", "好");
            return;
        }

        if (id == Item.NONE)
        {
            item.Delete();
        }
        else
        {
            var countText = await DisplayPromptAsync("数量", "堆叠数量（不可堆叠物品填 0 或 1）。",
                initialValue: item.IsNone ? "1" : item.Count.ToString(), keyboard: Keyboard.Numeric, accept: "确定", cancel: "取消");
            if (countText is null)
                return;
            if (!ushort.TryParse(countText, out var count))
            {
                await DisplayAlertAsync("提示", "数量必须是整数。", "好");
                return;
            }
            var fresh = new Item(id) { Count = count };
            item.CopyFrom(fresh);
            item.Count = count;
        }

        _set(_items);
        RefreshList();
    }
}
