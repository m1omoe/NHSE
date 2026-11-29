using NHSE.Core;

namespace NHSE.iOS.Pages;

public partial class UnlockPage : ContentPage
{
    private readonly SaveSession _session;

    public UnlockPage(SaveSession session)
    {
        InitializeComponent();
        _session = session;
    }

    private async void OnGiveAllRecipesClicked(object? sender, EventArgs e)
    {
        var ok = await DisplayAlertAsync("确认", "为当前玩家解锁全部 DIY 配方？", "解锁", "取消");
        if (!ok)
            return;
        var personal = _session.CurrentPlayer!.Personal;
        var book = personal.GetRecipeBook();
        book.GiveAll(RecipeList.Recipes);
        personal.SetRecipeBook(book);
        await DisplayAlertAsync("完成", "已写入内存存档，返回主页保存后生效。", "好");
    }

    private async void OnGiveAllCollectClicked(object? sender, EventArgs e)
    {
        var ok = await DisplayAlertAsync("确认", "点亮当前玩家全部物品收集记录（图鉴）？", "点亮", "取消");
        if (!ok)
            return;
        var personal = _session.CurrentPlayer!.Personal;
        var items = GameInfo.Strings.itemlistdisplay;
        var skip = GameLists.NoCheckReceived.ToArray();
        var ofs = personal.Offsets.ItemCollectBit;
        var data = personal.Data;
        for (ushort i = 1; i < items.Length; i++)
        {
            if (string.IsNullOrEmpty(items[i]))
                continue;
            if (Array.IndexOf(skip, i) >= 0)
                continue;
            FlagUtil.SetFlag(data, ofs, i, true);
        }
        await DisplayAlertAsync("完成", "已写入内存存档，返回主页保存后生效。", "好");
    }
}
