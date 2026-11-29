namespace NHSE.iOS.Pages;

public partial class WalletPage : ContentPage
{
    private readonly SaveSession _session;

    public WalletPage(SaveSession session)
    {
        InitializeComponent();
        _session = session;
        var p = _session.CurrentPlayer!.Personal;
        EntWallet.Text = p.Wallet.Value.ToString();
        EntBank.Text = p.Bank.Value.ToString();
        EntMiles.Text = p.NookMiles.Value.ToString();
        EntTotalMiles.Text = p.TotalNookMiles.Value.ToString();
    }

    private async void OnApplyClicked(object? sender, EventArgs e)
    {
        var p = _session.CurrentPlayer!.Personal;
        if (!TryParse(EntWallet.Text, out var wallet) || !TryParse(EntBank.Text, out var bank) ||
            !TryParse(EntMiles.Text, out var miles) || !TryParse(EntTotalMiles.Text, out var total))
        {
            await DisplayAlertAsync("提示", "四项都必须是 0 或正整数。", "好");
            return;
        }

        // EncryptedInt32 是 record：读出 -> 改 Value -> 写回（setter 负责重新加密+校验和）
        var w = p.Wallet; w.Value = wallet; p.Wallet = w;
        var b = p.Bank; b.Value = bank; p.Bank = b;
        var m = p.NookMiles; m.Value = miles; p.NookMiles = m;
        var t = p.TotalNookMiles; t.Value = total; p.TotalNookMiles = t;

        await DisplayAlertAsync("已应用", "已写入内存中的存档，返回主页点“保存”才会落盘。", "好");
        await Navigation.PopAsync();
    }

    private static bool TryParse(string? s, out uint value) => uint.TryParse(s, out value);
}
