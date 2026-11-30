using NHSE.Core;

namespace NHSE.iOS;

/// <summary>
/// 存档会话：持有从“工作副本”加载的 HorizonSave。
/// 流程（见 DESIGN.md）：选文件夹 -> 复制到 AppData/working（工作副本）-> Core 加载
/// -> 编辑 -> 保存时先整夹备份到 AppData/backups，再 Core.Save 写工作副本，最后回拷原文件夹。
/// 这样避免直接在 security-scoped 外部路径上做大量随机读写。
/// </summary>
public sealed class SaveSession
{
    public HorizonSave? Save { get; private set; }
    public string? SourceFolder { get; private set; }
    /// <summary>选择器返回的 security-scoped URL；保存回拷时要靠它重新开作用域。</summary>
    public Foundation.NSUrl? SourceUrl { get; private set; }
    public string? WorkingFolder { get; private set; }
    public Player? CurrentPlayer { get; set; }
    public bool IsLoaded => Save is not null;
    public string? LastBackupFolder { get; private set; }

    private static string RootDir => FileSystem.AppDataDirectory;

    public async Task LoadFromFolderAsync(string sourceFolder, Foundation.NSUrl? sourceUrl = null)
    {
        SourceFolder = sourceFolder;
        SourceUrl = sourceUrl;
        WorkingFolder = Path.Combine(RootDir, "working");
        if (Directory.Exists(WorkingFolder))
            Directory.Delete(WorkingFolder, recursive: true);
        using var access = SecurityScope.Begin(sourceUrl);
        await Task.Run(() => CopyFolder(sourceFolder, WorkingFolder));

        var sav = await Task.Run(() => HorizonSave.FromFolder(WorkingFolder));
        Save = sav;
        CurrentPlayer = sav.Players.Count > 0 ? sav.Players[0] : null;
    }

    /// <summary>保存：先备份原文件夹整夹，再由 Core 哈希+加密写回工作副本，最后回拷。</summary>
    public async Task SaveAsync()
    {
        if (Save is null || WorkingFolder is null || SourceFolder is null)
            throw new InvalidOperationException("尚未加载存档。");

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var backup = Path.Combine(RootDir, "backups", stamp);
        LastBackupFolder = backup;
        using var access = SecurityScope.Begin(SourceUrl);
        await Task.Run(() =>
        {
            CopyFolder(SourceFolder, backup);          // 备份的是用户原档（未改状态）
            Save.Save((uint)DateTime.Now.Ticks);        // 与 WinForms Editor.cs 一致：seed = (uint)DateTime.Now.Ticks
            CopyFolder(WorkingFolder, SourceFolder);    // 回拷原文件夹
        });
    }

    public static void CopyFolder(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var dir in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(src, dst));
        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(src, dst), overwrite: true);
    }
}
