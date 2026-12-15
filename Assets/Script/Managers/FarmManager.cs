// FarmManager.cs — client: hiển thị ruộng + tương tác trồng/thu hoạch.
// Gắn vào 1 GameObject trong scene. Mỗi player thấy ruộng của mình.
// Click ô trống → trồng (loại cây đang chọn). Click ô chín → thu hoạch.
// v3 (28/11/2026): 1 túi duy nhất = túi dungeon (InventoryManager trên MenuPanel).
//   Thu hoạch cộng nông sản vào túi dungeon qua FarmItems (FarmInventory cũ không dùng nữa).
// v4 (13/12/2026): animation trồng/thu hoạch qua component dùng chung
//   PlayerActionAnimator — click ô trống gọi Plant, click ô chín gọi
//   Pickup, nhân vật tự quay về phía ô đất. Kéo Player vào ô Action Animator.
// v5 (13/12/2026): khóa di chuyển khi trồng/thu hoạch (Plant/Pickup Lock
//   Duration, đặt bằng độ dài clip tương ứng).
// v6 (13/12/2026): cuốc đất tạo ô — bấm phím F bật/tắt chế độ cuốc, click
//   đất trong khu nhà để tạo ô (tối đa 10, snap lưới 2x2, không cuốc gần
//   cây/đá/hồ, tầm tương tác 2 ô lưới, chỉ ban ngày). Ô đất vẽ bằng code
//   (luống nâu) nếu chưa gán sprite. Server tạo ô qua event create_plot.
// v7 (13/12/2026): sửa đếm ô tối đa — server broadcast plot_updated của
//   MỌI người chơi nên plots.Count đếm cả ô người khác; giờ chỉ đếm ô của
//   mình (myPlotIds: lấy từ farm_plots + ô vừa cuốc khớp ô đang chờ server
//   xác nhận). Click ô người khác không trồng/thu hoạch nhầm nữa.
// v8 (14/12/2026): cuốc đất mà server không xác nhận sau 3 giây thì báo
//   toast rõ lý do cần kiểm tra (thường là server chưa chép/restart bản
//   FarmManager.js mới nên không có handler create_plot), đồng thời hủy
//   trạng thái chờ để ô người khác cuốc sau đó không bị nhận nhầm là của mình.
// v9 (14/12/2026): chế độ cuốc là chế độ riêng — đang bật F thì click ô đất
//   có sẵn KHÔNG trồng/thu hoạch nữa (trước đây click ô trống vừa trồng cây
//   vừa hiện toast "ô này đã có đất rồi"). HarvestController v12 đọc
//   IsTillMode để cũng không chặt cây/đập đá trong lúc đang cuốc.
// v10 (15/12/2026): nhận ô của mình bằng ownerId so với
//   NetworkManager.PlayerId (cùng cách ScoreManager/RaidManager đang dùng),
//   không nhận theo vị trí ô đang chờ nữa. Trước đây: cuốc 2 ô liên tiếp mà
//   server trả chậm hơn cooldown 0.5s thì ô đầu bị coi là của người khác
//   (không trồng được, đếm thiếu); ngược lại người khác cuốc trùng ô mình
//   đang chờ thì ô của họ bị nhận nhầm là của mình. myPlotIds chỉ còn là
//   dự phòng khi PlayerId chưa có.
// v11 (15/12/2026): lớp cây trên ô đất — hạt/mầm dùng chung 1 sprite cho
//   cả 3 loại cây lúc đang lớn (phóng to dần theo tiến độ), cây chín mỗi
//   loại 1 sprite riêng (cà rốt/bắp/bí ngô). Chưa gán sprite thì vẽ tạm
//   bằng code. Kéo sprite vào mục "Sprite cây trồng" trên FarmManager.
// v12 (15/12/2026): bỏ Growing/Ready Sprite + bỏ nhuộm ô đất — đất chỉ
//   còn 1 sprite duy nhất là đất đã cuốc (Soil Sprite), trạng thái cây
//   do lớp cây phía trên thể hiện.
// v13 (15/12/2026): bỏ đặt ô đất tay (Manual Plots/PlotSpot, Plot Spacing,
//   Farm Offset) — ô đất chỉ còn từ cuốc đất, vị trí theo ô lưới của map.
// v14 (15/12/2026): sửa collider ô đất bị nhân theo scale của ô (đất vẽ
//   bằng code scale 2 → collider rộng 3.8 unit, lấn sang ô kề, click có
//   thể trúng ô bên cạnh). Collider giờ bù scale, luôn đúng 95% ô lưới.
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PlotData
{
    public string plotId;
    public string ownerId;
    public int gridX;
    public int gridY;
    public string state; // empty | growing | ready
    public string cropType;
    public int readyInSec;
}

[Serializable]
public class FarmPlotsData { public PlotData[] plots; }
[Serializable]
public class PlotUpdatedData { public PlotData plot; }

public class FarmManager : MonoBehaviour
{
    public static FarmManager Instance;

    [Header("Sprite đất đã cuốc (để trống = đất vẽ bằng code)")]
    [Tooltip("Một sprite đất duy nhất cho mọi trạng thái ô. Trống/đang lớn/chín phân biệt bằng lớp cây phía trên.")]
    public Sprite soilSprite;

    [Header("Sprite cây trồng (để trống = vẽ tạm bằng code)")]
    [Tooltip("Mầm dùng chung cho cả 3 loại cây lúc đang lớn. Pivot Bottom ở gốc.")]
    public Sprite sproutSprite;
    [Tooltip("Cà rốt chín. Pivot Bottom ở gốc.")]
    public Sprite carrotReadySprite;
    [Tooltip("Bắp chín. Pivot Bottom ở gốc.")]
    public Sprite cornReadySprite;
    [Tooltip("Bí ngô chín. Pivot Bottom ở gốc.")]
    public Sprite pumpkinReadySprite;

    [Header("Font chữ trên ô đất")]
    [Tooltip("Kéo font của bạn vào đây cho chữ đếm ngược trên ô đất. Để trống = font mặc định.")]
    public Font labelFont;

    [Header("Túi đồ (kéo tay)")]
    [Tooltip("Kéo GameObject MenuPanel (có InventoryManager — túi dungeon) vào đây. Thu hoạch được server xác nhận sẽ cộng 1 nông sản vào túi.")]
    public InventoryManager bag;

    [Header("Animation trồng / thu hoạch (kéo tay)")]
    [Tooltip("Kéo Player (có component PlayerActionAnimator) vào đây. Để trống = trồng/thu hoạch không chạy animation nhân vật.")]
    public PlayerActionAnimator actionAnimator;
    [Tooltip("Tên trigger trồng cây trong Animator (vd: Plant). Click ô trống là gọi trigger này.")]
    public string plantTrigger = "Plant";
    [Tooltip("Tên trigger thu hoạch/nhặt đồ trong Animator (vd: Pickup). Click ô chín là gọi trigger này.")]
    public string pickupTrigger = "Pickup";
    [Tooltip("Khóa di chuyển khi trồng cây (giây). Đặt bằng độ dài clip Plant. 0 = không khóa.")]
    public float plantLockDuration = 0.5f;
    [Tooltip("Khóa di chuyển khi thu hoạch (giây). Đặt bằng độ dài clip Pickup. 0 = không khóa.")]
    public float pickupLockDuration = 0.5f;

    [Header("Cuốc đất tạo ô")]
    [Tooltip("Phím bật/tắt chế độ cuốc đất.")]
    public KeyCode tillKey = KeyCode.F;
    [Tooltip("Tên trigger animation cuốc đất trong Animator (dùng chung clip cuốc đá Mine cũng được).")]
    public string tillTrigger = "Mine";
    [Tooltip("Khóa di chuyển + chống spam khi cuốc (giây). Đặt bằng độ dài clip cuốc.")]
    public float tillLockDuration = 0.5f;
    [Tooltip("Số ô đất tối đa mỗi người.")]
    public int maxPlots = 10;
    [Tooltip("Tầm tương tác cuốc đất, tính bằng ô lưới (2 ô = 4 unit khi tile 2).")]
    public float tillRangeCells = 2f;

    // Loại cây đang chọn để trồng (UI gọi SetSelectedCrop để đổi)
    public string selectedCropType = "carrot";

    Dictionary<string, PlotData> plots = new Dictionary<string, PlotData>();
    Dictionary<string, GameObject> plotObjects = new Dictionary<string, GameObject>();
    Dictionary<string, TextMesh> plotLabels = new Dictionary<string, TextMesh>();
    Dictionary<string, float> plotCountdown = new Dictionary<string, float>();
    // Ô mình vừa bấm thu hoạch, chờ server xác nhận (tránh cộng trùng / cộng khi server từ chối)
    HashSet<string> pendingHarvest = new HashSet<string>();
    // Ô đất của CHÍNH mình (plots chứa cả ô người khác do server broadcast).
    HashSet<string> myPlotIds = new HashSet<string>();
    // ownerId của mình học từ farm_plots (server chỉ gửi ô của mình ở đó):
    // dự phòng nếu PlayerId và ownerId lệch định dạng.
    string learnedMyOwnerId;
    // Ô mình vừa cuốc, chờ server broadcast plot_updated để ghi nhận là của mình.
    bool hasPendingTillCell;
    Vector2Int pendingTillCell;
    float pendingTillDeadline; // quá hạn này mà server chưa xác nhận = cuốc thất bại
    Transform playerTransform;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) playerTransform = playerObj.transform;

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnFarmPlots += HandleFarmPlots;
            NetworkManager.Instance.OnPlotUpdated += HandlePlotUpdated;
            NetworkManager.Instance.OnConnected += RequestFarmData;
            RequestFarmData(); // thử ngay (nếu đã kết nối)
        }
    }

    void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnFarmPlots -= HandleFarmPlots;
            NetworkManager.Instance.OnPlotUpdated -= HandlePlotUpdated;
            NetworkManager.Instance.OnConnected -= RequestFarmData;
        }
    }

    // Gửi lại khi mới kết nối (tránh bị drop lúc socket chưa sẵn sàng)
    void RequestFarmData()
    {
        if (NetworkManager.Instance != null && NetworkManager.Instance.IsConnected)
        {
            NetworkManager.Instance.Emit("request_farm", "{}");
            Debug.Log("[Farm] Đã gửi request_farm");
        }
    }

    // UI gọi để đổi loại cây
    public void SetSelectedCrop(string cropType)
    {
        selectedCropType = cropType;
        Debug.Log($"[Farm] Chọn cây: {cropType}");
    }

    // ── NETWORK ───────────────────────────────────────────────────────

    void HandleFarmPlots(FarmPlotsData data)
    {
        foreach (var plot in data.plots)
        {
            myPlotIds.Add(plot.plotId); // farm_plots chỉ chứa ô của mình
            if (!string.IsNullOrEmpty(plot.ownerId)) learnedMyOwnerId = plot.ownerId;
            plots[plot.plotId] = plot;
            CreateOrUpdatePlotVisual(plot);
        }
    }

    void HandlePlotUpdated(PlotUpdatedData data)
    {
        // Thu hoạch được server xác nhận: ô vừa chín -> trống = cộng 1 nông sản vào túi.
        // Chỉ cộng khi chính mình vừa bấm thu hoạch ô đó (pendingHarvest), để khỏi cộng
        // nhầm ô của người khác (server broadcast plot_updated cho mọi client).
        if (plots.TryGetValue(data.plot.plotId, out PlotData prev)
            && prev.state == "ready" && data.plot.state == "empty"
            && pendingHarvest.Contains(data.plot.plotId))
        {
            pendingHarvest.Remove(data.plot.plotId);
            ItemData item = FarmItems.Get(prev.cropType);
            if (bag != null && item != null)
            {
                if (!bag.AddItem(item, 1))
                    Debug.LogWarning("[Farm] Túi đầy/quá nặng — nông sản bị mất!");
            }
            else if (bag == null)
                Debug.LogWarning("[Farm] Thu hoạch xong nhưng chưa kéo MenuPanel (InventoryManager) vào ô Bag của FarmManager nên nông sản không vào túi!");
        }
        // Ô của mình: so ownerId với PlayerId, không so vị trí ô đang chờ
        // (cuốc nhanh 2 ô / người khác cuốc trùng ô đều không nhận nhầm nữa).
        if (IsMyPlot(data.plot)) myPlotIds.Add(data.plot.plotId);
        // Server đã trả lời cho ô mình vừa cuốc: của mình thì xong, của
        // người khác nghĩa là họ cuốc trước và server từ chối mình — báo
        // rõ ngay thay vì chờ 3s rồi báo nhầm "chưa chép server".
        if (hasPendingTillCell
            && data.plot.gridX == pendingTillCell.x && data.plot.gridY == pendingTillCell.y)
        {
            hasPendingTillCell = false;
            if (!IsMyPlot(data.plot))
                ShowToast("Ô này người khác vừa cuốc trước rồi!");
        }
        plots[data.plot.plotId] = data.plot;
        CreateOrUpdatePlotVisual(data.plot);
    }

    // Ô này có phải của mình không: ownerId (server gửi kèm mọi plot) so
    // với PlayerId của mình, đọc trực tiếp lúc dùng vì lúc Start có thể
    // chưa kết nối nên PlayerId còn trống. PlayerId trống thì dự phòng
    // bằng myPlotIds (ô lấy từ farm_plots, vốn chỉ chứa ô của mình).
    bool IsMyPlot(PlotData plot)
    {
        if (myPlotIds.Contains(plot.plotId)) return true;
        if (string.IsNullOrEmpty(plot.ownerId)) return false;
        if (!string.IsNullOrEmpty(learnedMyOwnerId))
            return plot.ownerId == learnedMyOwnerId;
        string myId = NetworkManager.Instance != null ? NetworkManager.Instance.PlayerId : null;
        return !string.IsNullOrEmpty(myId) && plot.ownerId == myId;
    }

    int MyPlotCount()
    {
        int count = 0;
        foreach (var p in plots.Values)
            if (IsMyPlot(p)) count++;
        return count;
    }

    // ── VISUAL ────────────────────────────────────────────────────────

    void CreateOrUpdatePlotVisual(PlotData plot)
    {
        if (!plotObjects.TryGetValue(plot.plotId, out GameObject go))
        {
            go = new GameObject($"Plot_{plot.plotId}");
            go.transform.SetParent(transform);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 1;

            var col = go.AddComponent<BoxCollider2D>();
            float cell = FarmMapGenerator.Instance != null ? FarmMapGenerator.Instance.tileSize : 1f;
            col.size = Vector2.one * cell * 0.95f;

            var click = go.AddComponent<PlotClickHandler>();
            click.plotId = plot.plotId;
            click.manager = this;

            // Label hiển thị trạng thái (đếm ngược / tên cây)
            var labelGO = new GameObject("Label");
            labelGO.transform.SetParent(go.transform, false);
            labelGO.transform.localPosition = new Vector3(0, 0.7f, 0);
            var tm = labelGO.AddComponent<TextMesh>();
            tm.fontSize = 28;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.white;
            // Font: ưu tiên font bạn gán, không có thì font mặc định
            if (labelFont != null) tm.font = labelFont;
            else { try { tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { try { tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } } }
            plotLabels[plot.plotId] = tm;

            // Lớp cây nằm trên mặt đất (mầm dùng chung, chín riêng từng loại)
            var cropGO = new GameObject("Crop");
            cropGO.transform.SetParent(go.transform, false);
            cropGO.transform.localPosition = new Vector3(0, -0.35f, 0);
            var cropSr = cropGO.AddComponent<SpriteRenderer>();
            cropSr.sortingOrder = 2;

            plotObjects[plot.plotId] = go;
        }

        // Vị trí: ô cuốc đất nằm đúng ô lưới của map (gridX/gridY là tọa
        // độ ô lưới, tâm ô = (grid + 0.5) * tileSize).
        var fmg = FarmMapGenerator.Instance;
        float cellSize = fmg != null ? fmg.tileSize : 2f;
        go.transform.position = new Vector3(
            (plot.gridX + 0.5f) * cellSize,
            (plot.gridY + 0.5f) * cellSize,
            0f);

        RefreshPlotLabel(plot);

        var spriteRenderer = go.GetComponent<SpriteRenderer>();
        SetPlotAppearance(spriteRenderer);
        RefreshCropVisual(plot);
    }

    // Thời gian lớn từng loại cây (khớp server FarmManager.js).
    static float GrowTimeSec(string cropType) => cropType switch
    {
        "corn" => 120f,
        "pumpkin" => 180f,
        _ => 60f, // carrot
    };

    // Mầm dùng chung lúc đang lớn (phóng to dần theo tiến độ), cây chín
    // mỗi loại một sprite riêng. Ô trống thì ẩn lớp cây.
    void RefreshCropVisual(PlotData plot)
    {
        if (!plotObjects.TryGetValue(plot.plotId, out GameObject go)) return;
        var crop = go.transform.Find("Crop");
        if (crop == null) return;
        var sr = crop.GetComponent<SpriteRenderer>();
        if (sr == null) return;

        if (plot.state == "growing")
        {
            sr.enabled = true;
            sr.sprite = sproutSprite != null ? sproutSprite : MakeSproutSprite();
            float remain = plotCountdown.TryGetValue(plot.plotId, out float r) ? r : plot.readyInSec;
            float progress = Mathf.Clamp01(1f - remain / GrowTimeSec(plot.cropType));
            float scale = Mathf.Lerp(0.45f, 0.95f, progress);
            crop.localScale = Vector3.one * scale;
        }
        else if (plot.state == "ready")
        {
            sr.enabled = true;
            sr.sprite = plot.cropType switch
            {
                "corn" => cornReadySprite != null ? cornReadySprite : MakeRipeSprite("corn"),
                "pumpkin" => pumpkinReadySprite != null ? pumpkinReadySprite : MakeRipeSprite("pumpkin"),
                _ => carrotReadySprite != null ? carrotReadySprite : MakeRipeSprite("carrot"),
            };
            crop.localScale = Vector3.one;
        }
        else
        {
            sr.enabled = false;
        }
        // Bù scale của ô đất (ô scale theo tile) để cây giữ kích thước thật.
        if (go.transform.localScale.x > 0.01f)
            crop.localScale /= go.transform.localScale.x;
    }

    void Update()
    {
        // Đếm ngược mượt ở client (server chỉ gửi khi đổi trạng thái)
        var keys = new System.Collections.Generic.List<string>(plotCountdown.Keys);
        foreach (var plotId in keys)
        {
            plotCountdown[plotId] -= Time.deltaTime;
            // Mầm phóng to dần theo tiến độ lớn.
            if (plots.TryGetValue(plotId, out PlotData growingPlot)
                && growingPlot.state == "growing")
                RefreshCropVisual(growingPlot);
            if (plotLabels.TryGetValue(plotId, out TextMesh tm))
            {
                int sec = Mathf.Max(0, Mathf.CeilToInt(plotCountdown[plotId]));
                tm.text = sec > 0 ? sec + "s" : "...";
            }
            if (plotCountdown[plotId] <= -2f) plotCountdown.Remove(plotId);
        }

        HandleTillInput();

        // Cuốc đất chờ server xác nhận quá lâu: báo rõ thay vì im lặng,
        // và hủy trạng thái chờ (tránh nhận nhầm ô người khác cuốc sau đó).
        if (hasPendingTillCell && Time.time > pendingTillDeadline)
        {
            hasPendingTillCell = false;
            ShowToast("Server không xác nhận ô đất — đã chép FarmManager.js mới + restart server chưa?");
            Debug.LogWarning("[Farm] create_plot không được server xác nhận sau 3s. Kiểm tra server đã dùng FarmManager.js bản cuốc đất (v3 trở lên) và đã restart chưa.");
        }
    }

    // ── CUỐC ĐẤT TẠO Ô ────────────────────────────────────────────────
    bool tillMode;
    // HarvestController đọc cờ này: đang cuốc đất thì click không chặt/đập.
    public bool IsTillMode => tillMode;
    float nextTillTime;

    void HandleTillInput()
    {
        if (Input.GetKeyDown(tillKey))
        {
            tillMode = !tillMode;
            ShowToast(tillMode
                ? $"⛏ Chế độ cuốc đất BẬT ({MyPlotCount()}/{maxPlots} ô) — click đất trong khu nhà"
                : "⛏ Chế độ cuốc đất TẮT");
        }
        if (!tillMode || !Input.GetMouseButtonDown(0)) return;
        if (Time.time < nextTillTime) return; // chống spam cuốc
        if (UnityEngine.EventSystems.EventSystem.current != null
            && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;

        var fmg = FarmMapGenerator.Instance;
        if (fmg == null || !fmg.IsGenerated) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
        // Snap lưới: điểm click thuộc ô lưới nào thì cuốc ô đó.
        int gx = Mathf.FloorToInt(mouseWorld.x / fmg.tileSize);
        int gy = Mathf.FloorToInt(mouseWorld.y / fmg.tileSize);
        Vector3 cellCenter = new Vector3((gx + 0.5f) * fmg.tileSize, (gy + 0.5f) * fmg.tileSize, 0f);

        if (DayNightManager.Instance != null && !DayNightManager.Instance.IsDay())
        { ShowToast("🌙 Ban đêm không cuốc đất được!"); return; }
        if (!fmg.HomeZoneCells.Contains(new Vector2Int(gx, gy)))
        { ShowToast("Chỉ cuốc đất trong khu nhà của bạn!"); return; }
        if (MyPlotCount() >= maxPlots)
        { ShowToast($"Đã đủ {maxPlots} ô đất!"); return; }
        foreach (var p in plots.Values)
            if (p.gridX == gx && p.gridY == gy)
            { ShowToast("Ô này đã có đất rồi!"); return; }
        if (fmg.IsPlotCellBlocked(gx, gy))
        { ShowToast("Gần cây/đá/hồ quá, không cuốc được!"); return; }
        if (playerTransform != null
            && Vector2.Distance(playerTransform.position, cellCenter) > tillRangeCells * fmg.tileSize)
        { ShowToast("Quá xa — lại gần hơn mới cuốc được!"); return; }
        if (NetworkManager.Instance == null || !NetworkManager.Instance.IsConnected)
        { ShowToast("Chưa kết nối server!"); return; }

        nextTillTime = Time.time + Mathf.Max(0f, tillLockDuration);
        actionAnimator?.PlayAction(tillTrigger, cellCenter, tillLockDuration);
        hasPendingTillCell = true;
        pendingTillCell = new Vector2Int(gx, gy);
        pendingTillDeadline = Time.time + 3f;
        var payload = JsonUtility.ToJson(new CreatePlotPayload { gridX = gx, gridY = gy });
        NetworkManager.Instance.Emit("create_plot", payload);
    }

    void RefreshPlotLabel(PlotData plot)
    {
        if (!plotLabels.TryGetValue(plot.plotId, out TextMesh tm)) return;
        // Đồng bộ countdown với server
        if (plot.state == "growing") plotCountdown[plot.plotId] = plot.readyInSec;
        else plotCountdown.Remove(plot.plotId);
        switch (plot.state)
        {
            case "growing":
                tm.text = plot.readyInSec > 0 ? plot.readyInSec + "s" : "...";
                tm.color = Color.white;
                break;
            case "ready":
                tm.text = (plot.cropType ?? "?") + "!";
                tm.color = Color.yellow;
                break;
            default:
                tm.text = "";
                break;
        }
        // Giảm readyInSec mỗi giây ở client để đếm ngược mượt
        // (server sẽ gửi cập nhật chính xác)
    }

    void SetPlotAppearance(SpriteRenderer sr)
    {
        sr.sprite = soilSprite != null ? soilSprite : MakeSoilSprite();
        sr.color = Color.white;
        // Ô đất chiếm trọn 1 ô lưới (2x2 unit khi tile = 2).
        float cell = FarmMapGenerator.Instance != null ? FarmMapGenerator.Instance.tileSize : 1f;
        float spriteWorld = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
        if (spriteWorld > 0.01f)
            sr.transform.localScale = Vector3.one * (cell / spriteWorld);
        // Collider nằm trên chính ô đất nên bị nhân theo scale của ô:
        // bù lại để vùng click luôn đúng 95% ô lưới, không lấn ô kề.
        var col = sr.GetComponent<BoxCollider2D>();
        if (col != null && sr.transform.localScale.x > 0.01f)
            col.size = Vector2.one * (cell * 0.95f / sr.transform.localScale.x);
        // Label là con của ô đất: bù scale để chữ không to theo ô.
        var label = sr.transform.Find("Label");
        if (label != null && sr.transform.localScale.x > 0.01f)
            label.localScale = Vector3.one / sr.transform.localScale.x;
    }

    // Ô đất vẽ bằng code: nền nâu, luống ngang sẫm, viền tối, chấm đá nhỏ.
    // Kéo sprite thật vào Soil Sprite là code tự dùng sprite đó.
    static Sprite soilFallback;
    static Sprite MakeSoilSprite()
    {
        if (soilFallback != null) return soilFallback;
        const int S = 64;
        var tex = new Texture2D(S, S);
        tex.filterMode = FilterMode.Point;
        var baseCol = new Color(0.42f, 0.28f, 0.16f);
        var rowCol = new Color(0.30f, 0.19f, 0.10f);
        var edgeCol = new Color(0.24f, 0.15f, 0.08f);
        var stoneCol = new Color(0.55f, 0.50f, 0.45f);
        var rand = new System.Random(12345);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                Color c = baseCol;
                if (y % 16 < 5) c = rowCol;                 // rãnh luống
                if (x < 3 || x >= S - 3 || y < 3 || y >= S - 3) c = edgeCol; // viền
                if (rand.NextDouble() < 0.012) c = stoneCol; // chấm đá
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        soilFallback = Sprite.Create(tex, new Rect(0, 0, S, S),
            new Vector2(0.5f, 0.5f), S); // 1 unit khi chưa scale
        return soilFallback;
    }

    // Mầm vẽ tạm bằng code: thân xanh + 2 lá. Pivot Bottom ở gốc.
    static Sprite sproutFallback;
    static Sprite MakeSproutSprite()
    {
        if (sproutFallback != null) return sproutFallback;
        const int S = 48;
        var tex = new Texture2D(S, S);
        tex.filterMode = FilterMode.Point;
        var clear = new Color(0, 0, 0, 0);
        var stem = new Color(0.25f, 0.55f, 0.20f);
        var leaf = new Color(0.35f, 0.75f, 0.30f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                Color c = clear;
                if (x >= S / 2 - 2 && x < S / 2 + 2 && y < S * 2 / 3) c = stem;
                float dl = Vector2.Distance(new Vector2(x, y), new Vector2(S * 0.30f, S * 0.78f));
                float dr = Vector2.Distance(new Vector2(x, y), new Vector2(S * 0.70f, S * 0.78f));
                if (dl < S * 0.20f || dr < S * 0.20f) c = leaf;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        sproutFallback = Sprite.Create(tex, new Rect(0, 0, S, S),
            new Vector2(0.5f, 0f), S);
        return sproutFallback;
    }

    // Cây chín vẽ tạm bằng code theo loại: cà rốt cam chóp nhọn, bắp vàng
    // bầu dục, bí ngô cam tròn. Pivot Bottom ở gốc.
    static readonly Dictionary<string, Sprite> ripeFallback = new Dictionary<string, Sprite>();
    static Sprite MakeRipeSprite(string cropType)
    {
        if (ripeFallback.TryGetValue(cropType, out Sprite cached)) return cached;
        const int S = 48;
        var tex = new Texture2D(S, S);
        tex.filterMode = FilterMode.Point;
        var clear = new Color(0, 0, 0, 0);
        var leaf = new Color(0.30f, 0.65f, 0.25f);
        Color body = cropType == "corn"
            ? new Color(0.95f, 0.80f, 0.25f)
            : new Color(0.92f, 0.48f, 0.12f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                Color c = clear;
                float nx = (x - S / 2f) / (S / 2f); // -1..1
                float ny = y / (float)S;            // 0..1 từ gốc
                bool inBody = cropType switch
                {
                    // Cà rốt: chóp nhọn hướng xuống, rộng ở trên.
                    "carrot" => ny < 0.62f && Mathf.Abs(nx) < 0.55f * (ny / 0.62f + 0.15f),
                    // Bắp: bầu dục cao.
                    "corn" => (nx * nx) / 0.20f + Mathf.Pow(ny - 0.42f, 2f) / 0.20f < 1f,
                    // Bí ngô: tròn bẹt.
                    _ => (nx * nx) / 0.72f + Mathf.Pow(ny - 0.34f, 2f) / 0.13f < 1f,
                };
                if (inBody) c = body;
                // Chùm lá trên đỉnh.
                float dl = Vector2.Distance(new Vector2(x, y), new Vector2(S * 0.38f, S * 0.82f));
                float dr = Vector2.Distance(new Vector2(x, y), new Vector2(S * 0.62f, S * 0.82f));
                if (dl < S * 0.18f || dr < S * 0.18f) c = leaf;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, S, S),
            new Vector2(0.5f, 0f), S);
        ripeFallback[cropType] = sprite;
        return sprite;
    }

    // ── INTERACTION ───────────────────────────────────────────────────

    public void OnPlotClicked(string plotId)
    {
        // Đang bật chế độ cuốc: click này là để cuốc đất (HandleTillInput
        // đã báo "ô này đã có đất rồi"), không trồng/thu hoạch kèm theo.
        if (tillMode) return;
        if (!plots.TryGetValue(plotId, out PlotData plot)) return;
        if (!IsMyPlot(plot))
        { ShowToast("Ô đất của người khác!"); return; }

        // Vị trí ô đất để nhân vật quay mặt về đó khi trồng/thu hoạch.
        Vector3 plotPos = plotObjects.TryGetValue(plotId, out GameObject plotObj)
            ? plotObj.transform.position
            : Vector3.zero;

        if (plot.state == "empty")
        {
            // Trồng
            actionAnimator?.PlayAction(plantTrigger, plotPos, plantLockDuration);
            var payload = JsonUtility.ToJson(new PlantPayload
            {
                plotId = plotId,
                cropType = selectedCropType
            });
            NetworkManager.Instance.Emit("plant_crop", payload);
            ShowToast($"🌱 Đã trồng {selectedCropType}", new Color(0.5f, 0.9f, 0.5f));
        }
        else if (plot.state == "ready")
        {
            // Thu hoạch (đánh dấu để khi server xác nhận thì cộng vào túi)
            actionAnimator?.PlayAction(pickupTrigger, plotPos, pickupLockDuration);
            pendingHarvest.Add(plotId);
            var payload = JsonUtility.ToJson(new HarvestPayload { plotId = plotId });
            NetworkManager.Instance.Emit("harvest_crop", payload);
            ShowToast($"🧺 Thu hoạch {plot.cropType}!", new Color(1f, 0.85f, 0.3f));
        }
        // growing: chưa làm gì được
    }

    [Serializable] class CreatePlotPayload { public int gridX; public int gridY; }
    [Serializable] class PlantPayload { public string plotId; public string cropType; }
    [Serializable] class HarvestPayload { public string plotId; }

    void ShowToast(string msg, Color? color = null)
    {
        var setup = FindFirstObjectByType<FarmGameSetup>();
        if (setup != null) setup.Toast(msg, color);
    }
}

// Gắn vào mỗi ô đất để bắt click
public class PlotClickHandler : MonoBehaviour
{
    public string plotId;
    public FarmManager manager;

    void OnMouseDown()
    {
        manager?.OnPlotClicked(plotId);
    }
}
