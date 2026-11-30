using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;

namespace NHSE.iOS;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>() // 不打包字体文件，使用系统字体，避免缺字体文件导致构建/运行失败
            .UseMauiCommunityToolkit();

        builder.Services.AddSingleton<SaveSession>();
#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
