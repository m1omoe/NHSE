using NHSE.Core;

namespace NHSE.iOS;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        // 简体中文字符串表：GameLanguage.LanguageCodes = [en,jp,de,es,fr,it,ko,zhs,zht]，zhs 下标 7。
        // 对应 NHSE.Core 内嵌资源 Resources/text/zhs/text_item_zhs.txt 等。
        GameInfo.SetLanguage2Char(7);
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
