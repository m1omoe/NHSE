using NHSE.Core;

namespace NHSE.iOS.Pages;

public partial class IslandPage : ContentPage
{
    private readonly SaveSession _session;
    private static readonly string[] AirportNames = ["蓝色", "黄色", "橙色", "绿色"];
    private static readonly string[] FlowerNames = ["银莲花", "风信子", "郁金香", "玫瑰", "波斯菊", "百合", "菊花", "三色堇"];
    private readonly ushort[] _fruitIds;

    public IslandPage(SaveSession session)
    {
        InitializeComponent();
        _session = session;
        var main = _session.Save!.Main;

        PickAirport.ItemsSource = AirportNames;
        PickAirport.SelectedIndex = (int)main.AirportThemeColor;

        _fruitIds = GameLists.Fruits.ToArray();
        var fruitNames = _fruitIds.Select(id => GameInfo.Strings.GetItemName(id)).ToArray();
        PickFruit.ItemsSource = fruitNames;
        PickSisterFruit.ItemsSource = fruitNames;
        PickFruit.SelectedIndex = Math.Max(0, Array.IndexOf(_fruitIds, main.SpecialtyFruit));
        PickSisterFruit.SelectedIndex = Math.Max(0, Array.IndexOf(_fruitIds, main.SisterFruit));

        PickFlower.ItemsSource = FlowerNames;
        PickSisterFlower.ItemsSource = FlowerNames;
        PickFlower.SelectedIndex = (int)main.SpecialtyFlower;
        PickSisterFlower.SelectedIndex = (int)main.SisterFlower;
    }

    private async void OnApplyClicked(object? sender, EventArgs e)
    {
        var main = _session.Save!.Main;
        if (PickAirport.SelectedIndex >= 0)
            main.AirportThemeColor = (AirportColor)PickAirport.SelectedIndex;
        if (PickFruit.SelectedIndex >= 0)
            main.SpecialtyFruit = _fruitIds[PickFruit.SelectedIndex];
        if (PickSisterFruit.SelectedIndex >= 0)
            main.SisterFruit = _fruitIds[PickSisterFruit.SelectedIndex];
        if (PickFlower.SelectedIndex >= 0)
            main.SpecialtyFlower = (IslandFlowers)PickFlower.SelectedIndex;
        if (PickSisterFlower.SelectedIndex >= 0)
            main.SisterFlower = (IslandFlowers)PickSisterFlower.SelectedIndex;

        await DisplayAlertAsync("已应用", "已写入内存存档，返回主页点“保存”才会落盘。", "好");
        await Navigation.PopAsync();
    }
}
