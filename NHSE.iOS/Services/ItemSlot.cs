using NHSE.Core;

namespace NHSE.iOS;

/// <summary>物品格视图模型：包装 Core 的 Item（8 字节结构），编辑后写回数组。</summary>
public sealed class ItemSlot(Item item, int index)
{
    public Item Item { get; } = item;
    public int Index { get; } = index;

    public ushort ItemId => Item.ItemId;
    public bool IsEmpty => Item.IsNone;
    public string Name => IsEmpty ? "（空）" : GameInfo.Strings.GetItemName(Item);
    public string Display => IsEmpty
        ? $"{Index + 1}. （空）"
        : $"{Index + 1}. {Name}  ID:{ItemId}  数量:{Item.Count}";
}
