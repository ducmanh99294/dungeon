// FarmInventory.cs — túi đồ farm (client, solo): gỗ / đá / nông sản.
// Gắn vào 1 GameObject trong scene (vd: "Inventory"). Các hệ farm/chặt/đập
// cộng đồ vào đây. Kéo 1 Text UI vào ô inventoryText để hiện số lượng.
// Code KHÔNG tự tạo UI, KHÔNG tự tìm manager — bạn tạo Text rồi kéo tay vào.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FarmInventory : MonoBehaviour
{
    public static FarmInventory Instance;

    [Header("Hiển thị (tùy chọn)")]
    [Tooltip("Kéo Text UI của bạn vào đây để hiện danh sách đồ. Để trống = chỉ ghi log, túi vẫn chạy.")]
    public Text inventoryText;

    [Header("Tên hiển thị")]
    public string woodLabel = "Gỗ";
    public string stoneLabel = "Đá";
    public string carrotLabel = "Cà rốt";
    public string cornLabel = "Bắp";
    public string pumpkinLabel = "Bí ngô";

    // itemId -> số lượng. itemId: "wood", "stone", "carrot", "corn", "pumpkin"
    Dictionary<string, int> items = new Dictionary<string, int>();

    public event Action OnChanged;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        RefreshUI();
    }

    public void AddItem(string itemId, int count)
    {
        if (string.IsNullOrEmpty(itemId) || count <= 0) return;
        if (!items.ContainsKey(itemId)) items[itemId] = 0;
        items[itemId] += count;
        Debug.Log($"[Inventory] +{count} {GetDisplayName(itemId)} (tổng {items[itemId]})");
        RefreshUI();
        OnChanged?.Invoke();
    }

    // Trừ đồ (dùng sau này cho xây nhà / chế tạo). Trả false nếu không đủ.
    public bool TryRemove(string itemId, int count)
    {
        if (string.IsNullOrEmpty(itemId) || count <= 0) return false;
        if (GetCount(itemId) < count) return false;
        items[itemId] -= count;
        Debug.Log($"[Inventory] -{count} {GetDisplayName(itemId)} (còn {items[itemId]})");
        RefreshUI();
        OnChanged?.Invoke();
        return true;
    }

    public int GetCount(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        return items.TryGetValue(itemId, out int n) ? n : 0;
    }

    public string GetDisplayName(string itemId)
    {
        switch (itemId)
        {
            case "wood": return woodLabel;
            case "stone": return stoneLabel;
            case "carrot": return carrotLabel;
            case "corn": return cornLabel;
            case "pumpkin": return pumpkinLabel;
            default: return itemId;
        }
    }

    // Text hiện 1 dòng / 1 loại có đồ. Không có đồ thì hiện "Túi trống".
    public void RefreshUI()
    {
        if (inventoryText == null) return;
        var lines = new System.Collections.Generic.List<string>();
        foreach (var kv in items)
        {
            if (kv.Value > 0) lines.Add($"{GetDisplayName(kv.Key)}: {kv.Value}");
        }
        inventoryText.text = lines.Count > 0 ? string.Join("\n", lines) : "Túi trống";
    }
}
