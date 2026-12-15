// FarmItems.cs — định nghĩa đồ farm (gỗ/đá/nông sản) dưới dạng ItemData của túi dungeon.
// ItemData là ScriptableObject — thay vì tạo 5 file .asset tay trong Editor,
// code tạo trực tiếp lúc chạy (CreateInstance) để khỏi phải tạo tay.
// Icon để trống (null) — muốn có icon thì tạo ItemData asset trong Editor rồi gán vào đây sau.
// Thêm đồ mới (trang bị, vật phẩm nhặt): thêm 1 dòng Add(...) ở dưới, rồi gọi
// FarmItems.Get("id_moi") ở chỗ cộng đồ — túi dungeon nhận mọi ItemData, không cần sửa túi.
using System.Collections.Generic;
using UnityEngine;

public static class FarmItems
{
    static Dictionary<string, ItemData> byId;

    public static ItemData Get(string itemId)
    {
        EnsureInit();
        if (string.IsNullOrEmpty(itemId)) return null;
        byId.TryGetValue(itemId, out ItemData d);
        return d;
    }

    public static ItemData Wood => Get("wood");
    public static ItemData Stone => Get("stone");
    public static ItemData Carrot => Get("carrot");
    public static ItemData Corn => Get("corn");
    public static ItemData Pumpkin => Get("pumpkin");

    static void EnsureInit()
    {
        if (byId != null) return;
        byId = new Dictionary<string, ItemData>();
        // Material (gỗ/đá): stack lớn, nhẹ — túi 100kg chứa được cả map
        Add("wood", "Gỗ", ItemType.Material, ItemRarity.Common, 0.1f, 999, "Gỗ chặt từ cây, dùng để xây nhà.");
        Add("stone", "Đá", ItemType.Material, ItemRarity.Common, 0.2f, 999, "Đá đập từ mỏ, dùng để xây nhà.");
        // Nông sản: stack lớn, nhẹ — thu hoạch vào túi, ship lấy điểm (cà rốt 2 / bắp 5 / bí 10)
        Add("carrot", "Cà rốt", ItemType.Consumable, ItemRarity.Common, 0.1f, 999, "Cà rốt — ship được 2 điểm.");
        Add("corn", "Bắp", ItemType.Consumable, ItemRarity.Common, 0.1f, 999, "Bắp — ship được 5 điểm.");
        Add("pumpkin", "Bí ngô", ItemType.Consumable, ItemRarity.Common, 0.2f, 999, "Bí ngô — ship được 10 điểm.");
    }

    static void Add(string id, string name, ItemType type, ItemRarity rarity, float weight, int maxStack, string desc)
    {
        var d = ScriptableObject.CreateInstance<ItemData>();
        d.itemName = name;
        d.type = type;
        d.rarity = rarity;
        d.weight = weight;
        d.maxStack = maxStack;
        d.description = desc;
        d.sellValue = 0;
        byId[id] = d;
    }
}
