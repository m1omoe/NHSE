using System.Reflection;
using NHSE.Core;

namespace NHSE.iOS;

/// <summary>
/// 村民模板库：等价于 NHSE.Villagers.VillagerResources，但不引用 NHSE.Villagers 工程
/// （其 csproj 含 System.Drawing.Common / ResX 依赖，iOS 风险见 DESIGN.md）。
/// 模板 .bin 以嵌入资源 VillagerDb.{internalName}V.bin / {internalName}H.bin 链接自
/// NHSE.Villagers/Resources（Villagers 417 个 + Houses 417 个，上游原文件未改动）。
/// </summary>
public static class VillagerTemplateStore
{
    private static readonly Assembly Asm = typeof(VillagerTemplateStore).Assembly;
    private static readonly string[] ResourceNames = Asm.GetManifestResourceNames();

    public static bool IsKnown(string internalName)
        => ResourceNames.Any(n => n.EndsWith($".VillagerDb.{internalName}V.bin", StringComparison.Ordinal));

    public static (byte[] Villager, byte[] House) GetTemplate(string internalName)
    {
        var v = Read($".VillagerDb.{internalName}V.bin")
            ?? throw new ArgumentException($"村民模板不存在：{internalName}");
        var h = Read($".VillagerDb.{internalName}H.bin")
            ?? throw new ArgumentException($"村民房屋模板不存在：{internalName}");
        return (v, h);
    }

    private static byte[]? Read(string suffix)
    {
        var name = ResourceNames.FirstOrDefault(n => n.EndsWith(suffix, StringComparison.Ordinal));
        if (name is null)
            return null;
        using var stream = Asm.GetManifestResourceStream(name)!;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// 替换村民：逐行对应上游 WinForms VillagerEditor.B_ReplaceVillager_Click +
    /// NHSE.Villagers.VillagerSwap.GetReplacementVillager/AdaptVillager 的行为。
    /// 注意：AdaptVillager 里对房屋的处理在上游即为“构造 VillagerHouse1 并回填
    /// NPC1/NPC2/BuildPlayer 后由调用方写回”，此处保持一致（见 DESIGN.md 未确认项）。
    /// </summary>
    public static void ReplaceVillager(HorizonSave sav, int index, string internalName)
    {
        var villagers = sav.Main.GetVillagers();
        if (villagers[index] is not Villager2 current)
            throw new InvalidOperationException("当前存档村民不是 Villager2 格式（1.5+ / 3.0 存档应为 Villager2），无法替换。");

        var houses = sav.Main.GetVillagerHouses();
        var houseIndex = Array.FindIndex(houses, z => z.NPC1 == index);
        if (houseIndex < 0)
            throw new InvalidOperationException("找不到该村民对应的房屋记录。");

        var (vBytes, hBytes) = GetTemplate(internalName);
        var nv = new Villager2(vBytes);

        // AdaptVillager：保留新村民模板 Memory0 的 PlayerId，其余用旧村民 Memory0 覆盖
        var templateMemory = nv.GetMemory(0);
        var oldMemory = current.GetMemory(0);
        oldMemory.PlayerId = templateMemory.PlayerId;
        nv.SetMemory(oldMemory, 0);

        var oldHouse = houses[houseIndex];
        var newHouse = new VillagerHouse1(hBytes)
        {
            NPC1 = oldHouse.NPC1,
            NPC2 = oldHouse.NPC2,
            BuildPlayer = oldHouse.BuildPlayer,
        };

        sav.Main.SetVillagerHouse(newHouse, houseIndex);
        sav.Main.SetVillager(nv, index);
    }
}
