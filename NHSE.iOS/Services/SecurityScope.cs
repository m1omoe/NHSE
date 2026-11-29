namespace NHSE.iOS;

/// <summary>
/// iOS security-scoped 资源访问：FolderPicker 选到的外部文件夹（S2Arm Documents 等）
/// 需要在访问期间持有书签作用域。MAUI 的 FolderPicker 在 iOS 上返回的路径通常已可
/// 直接读写（同为用户显式授权），但保险起见在复制期间尝试开启作用域；失败不阻断。
/// 非 iOS 平台为空操作。
/// </summary>
public static class SecurityScope
{
    public static IDisposable Begin(string path)
    {
#if IOS
        try
        {
            var url = Foundation.NSUrl.FromFilename(path);
            var ok = url.StartAccessingSecurityScopedResource();
            return new Scope(ok ? url : null);
        }
        catch
        {
            return new Scope(null);
        }
#else
        return new Scope(null);
#endif
    }

    private sealed class Scope(object? url) : IDisposable
    {
        public void Dispose()
        {
#if IOS
            (url as Foundation.NSUrl)?.StopAccessingSecurityScopedResource();
#endif
        }
    }
}
