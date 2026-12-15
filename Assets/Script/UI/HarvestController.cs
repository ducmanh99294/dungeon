// HarvestController.cs — bắt click chuột lên cây/đá để chặt/đập.
// Gắn vào 1 GameObject trong scene (vd: "HarvestController") rồi kéo MenuPanel
// vào ô Bag bên dưới trong Inspector. Code KHÔNG tự tạo object, KHÔNG tự tìm manager.
// v4 (28/11/2026): túi duy nhất = túi dungeon cũ (InventoryManager trên MenuPanel).
//   Đồ chặt/đập được cộng vào túi dungeon qua FarmItems (gỗ/đá/nông sản).
//   FarmInventory cũ không dùng nữa.
// v5 (30/11/2026): chỉ chặt được khi đang đứng yên + nhân vật tự quay về phía cây
//   (lật sprite trái/phải) trước khi chặt.
// v6 (13/12/2026): quay về cây chắc chắn hơn — so x nhân vật với x cây
//   (x nhân vật > x cây = quay trái, ngược lại quay phải), tự tìm
//   SpriteRenderer lớn nhất trên Player nếu ô Player Sprite để trống,
//   và báo rõ trong Console nếu chưa kéo Player.
// v7 (13/12/2026): bỏ Face Hold Time + Sprite Faces Right theo yêu cầu
//   của Nguyen — sprite gốc quay trái (bỏ tick là đúng) nên chốt cứng
//   flipX theo phía cây, quay xong giữ nguyên hướng đó, không lật lại.
// v8 (13/12/2026): animation cuốc đá riêng — cây (wood) gọi Chop Trigger,
//   đá (stone) gọi Mine Trigger + On Mine Hit riêng.
// v9 (13/12/2026): animation + quay mặt chuyển sang component dùng chung
//   PlayerActionAnimator (gắn trên Player, kéo vào ô Action Animator).
//   File này chỉ còn quyết định trigger nào: cây Chop, đá Mine.
// v10 (13/12/2026): 3 cải thiện — khoảng cách tương tác riêng từng vật
//   (Harvestable.interactRange, Max Range chung chỉ còn là dự phòng),
//   chống spam chặt/cuốc (Chop/Mine Cooldown), vùng click rộng hơn
//   (Click Radius quét vòng tròn quanh điểm click, chọn vật gần nhất).
// v11 (13/12/2026): khóa di chuyển khi chặt/cuốc — thời gian khóa bằng
//   Chop/Mine Cooldown (độ dài clip), PlayerActionAnimator ghim nhân vật.
// v12 (14/12/2026): đang bật chế độ cuốc đất (phím F, FarmManager v9) thì
//   click không chặt cây/đập đá nữa — click đó là để cuốc đất, tránh vừa
//   chặt cây vừa bị báo "gần cây quá không cuốc được".
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

public class HarvestController : MonoBehaviour
{
    [Header("Liên kết (kéo tay trong Inspector)")]
    [Tooltip("Kéo GameObject MenuPanel (có InventoryManager — túi dungeon) vào đây. Đồ chặt/đập được cộng vào túi này.")]
    public InventoryManager bag;

    [Header("Tương tác")]
    [Tooltip("Khoảng cách tương tác dự phòng khi vật không có khoảng cách riêng (Interact Range = 0). 0 = không giới hạn. Cây/đá sinh tự động lấy khoảng cách riêng từ FarmMapGenerator (Tree/Rock Interact Range).")]
    public float maxRange = 0f;
    [Tooltip("Kéo Player vào đây để kiểm tra khoảng cách tương tác + đứng yên. Để trống = không kiểm tra khoảng cách.")]
    public Transform playerTransform;
    [Tooltip("Bán kính vùng click quanh điểm chuột (unit): click gần cây/đá trong vòng này là ăn, chọn vật gần nhất. Tăng lên nếu click hay trượt, giảm xuống nếu hay chặt nhầm cây bên cạnh.")]
    public float clickRadius = 1.2f;
    [Tooltip("Chống spam chặt cây: thời gian chờ tối thiểu giữa 2 hit vào cây (giây). Đặt bằng độ dài clip chặt.")]
    public float chopCooldown = 0.5f;
    [Tooltip("Chống spam cuốc đá: thời gian chờ tối thiểu giữa 2 hit vào đá (giây). Đặt bằng độ dài clip cuốc.")]
    public float mineCooldown = 0.5f;

    [Header("🧍 ĐỨNG YÊN + QUAY VỀ CÂY")]
    [Tooltip("Bật = chỉ chặt được khi nhân vật đang đứng yên (không di chuyển).")]
    public bool requireStill = true;
    [Tooltip("Tốc độ tối đa (unit/giây) vẫn tính là đứng yên. Đi bộ thường 3–5 nên để 0.1 là đủ.")]
    public float stillSpeedThreshold = 0.1f;
    [Tooltip("Bật = nhân vật tự quay về phía cây/đá trước khi chặt (PlayerActionAnimator lo phần quay mặt).")]
    public bool faceTreeBeforeChop = true;

    [Header("Animation chặt / cuốc đá của bạn")]
    [Tooltip("Kéo Player (có component PlayerActionAnimator) vào đây. Chưa gắn component đó lên Player thì Add Component trước rồi mới kéo được.")]
    public PlayerActionAnimator actionAnimator;
    [Tooltip("Tên trigger chặt cây trong Animator của bạn (vd: Chop). Click cây là gọi trigger này.")]
    public string chopTrigger = "Chop";
    [Tooltip("Tên trigger cuốc đá trong Animator của bạn (vd: Mine). Click đá là gọi trigger này. Chưa có animation cuốc riêng thì gõ tạm Chop để dùng chung animation chặt.")]
    public string mineTrigger = "Mine";
    [Tooltip("Nối thêm gì cũng được ở đây (vd: phát âm thanh chặt) — chạy mỗi hit vào cây.")]
    public UnityEvent onChopHit;
    [Tooltip("Nối thêm gì cũng được ở đây (vd: phát âm thanh cuốc đá) — chạy mỗi hit vào đá.")]
    public UnityEvent onMineHit;

    private Vector3 lastPlayerPos;
    private float playerSpeed; // tốc độ di chuyển hiện tại của nhân vật (unit/giây)
    private bool hasLastPos;
    private float nextHitTime; // chống spam: hit tiếp theo chỉ tính sau thời điểm này

    void Update()
    {
        // Theo dõi tốc độ di chuyển của nhân vật (để kiểm tra đứng yên).
        if (playerTransform != null)
        {
            if (hasLastPos && Time.deltaTime > 0f)
                playerSpeed = Vector3.Distance(playerTransform.position, lastPlayerPos) / Time.deltaTime;
            lastPlayerPos = playerTransform.position;
            hasLastPos = true;
        }

        if (!Input.GetMouseButtonDown(0)) return;

        // Đang bật chế độ cuốc đất (phím F): click là để cuốc, không chặt/đập.
        if (FarmManager.Instance != null && FarmManager.Instance.IsTillMode) return;

        // Click trúng nút/UI thì không chặt (tránh vừa bấm nút vừa chặt cây)
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        // Chống spam: animation hit trước chưa chạy xong thì click này
        // không tính (spam cũng phải đủ số lần animation mới rụng).
        if (Time.time < nextHitTime) return;

        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
        Vector2 clickPos = new Vector2(mouseWorld.x, mouseWorld.y);

        // Vùng click: quét vòng tròn Click Radius quanh điểm chuột, chọn
        // cây/đá gần điểm click nhất (collider gốc thân cây nhỏ, click vào
        // tán hay lệch một chút vẫn ăn).
        Harvestable harvestable = null;
        float bestDist = float.MaxValue;
        foreach (var hit in Physics2D.OverlapCircleAll(clickPos, Mathf.Max(0.01f, clickRadius)))
        {
            // Cây: collider nằm ở con Trunk, Harvestable nằm ở gốc Tree_x_y → tìm ngược lên cha
            var candidate = hit.GetComponentInParent<Harvestable>();
            if (candidate == null || candidate.IsDepleted) continue;
            float dist = Vector2.Distance(clickPos, hit.ClosestPoint(clickPos));
            if (dist < bestDist)
            {
                bestDist = dist;
                harvestable = candidate;
            }
        }
        if (harvestable == null) return;

        // Khoảng cách tương tác riêng của vật này (0 = dùng Max Range chung).
        float range = harvestable.interactRange > 0f ? harvestable.interactRange : maxRange;
        if (range > 0f && playerTransform != null)
        {
            float d = Vector2.Distance(playerTransform.position, harvestable.transform.position);
            if (d > range)
            {
                Debug.Log($"[Harvest] Quá xa ({d:F1} > {range}) — lại gần hơn mới chặt được");
                Toast("Quá xa — lại gần hơn!");
                return;
            }
        }

        // Chỉ chặt khi đang đứng yên (nếu bật requireStill).
        if (requireStill && playerTransform != null && playerSpeed > stillSpeedThreshold)
        {
            Debug.Log($"[Harvest] Đang di chuyển ({playerSpeed:F1} u/s) — đứng yên mới chặt được");
            Toast("Đứng yên mới chặt được!");
            return;
        }

        bool depleted = harvestable.Hit();
        // Khóa hit tiếp theo tới khi animation này chạy xong (chống spam).
        nextHitTime = Time.time + Mathf.Max(0f,
            harvestable.itemId == "stone" ? mineCooldown : chopCooldown);
        // Animation riêng của bạn — cây Chop, đá Mine, chạy mỗi hit.
        // PlayerActionAnimator tự quay nhân vật về phía cây/đá trước.
        PlayHarvestAnimation(harvestable.itemId, harvestable.transform.position);
        if (depleted)
        {
            int count = harvestable.yieldCount;
            ItemData data = FarmItems.Get(harvestable.itemId);
            if (bag == null)
            {
                Debug.LogWarning("[Harvest] Chưa kéo MenuPanel (InventoryManager) vào ô Bag của HarvestController nên đồ bị mất!");
                Toast($"+{count} {harvestable.itemId}");
            }
            else if (data == null)
            {
                Debug.LogWarning($"[Harvest] Không có ItemData cho '{harvestable.itemId}' trong FarmItems!");
            }
            else if (bag.AddItem(data, count))
            {
                Toast($"+{count} {data.itemName}");
            }
            else
            {
                Toast("Túi đầy/quá nặng — đồ bị mất!");
            }
            // Harvestable tự đổ + mờ + xóa sau ~0.7s (không Destroy ở đây)
        }
        else
        {
            Toast($"🪓 Còn {harvestable.hitsLeft} hit");
        }
    }

    // Gọi animation theo loại tài nguyên: đá (stone) → Mine, còn lại
    // (cây/wood) → Chop. Quay mặt + gọi trigger + khóa di chuyển do
    // PlayerActionAnimator lo; thời gian khóa = cooldown (độ dài clip).
    void PlayHarvestAnimation(string itemId, Vector3 targetPos)
    {
        bool isStone = itemId == "stone";
        string trigger = isStone ? mineTrigger : chopTrigger;
        float lockDuration = Mathf.Max(0f, isStone ? mineCooldown : chopCooldown);
        if (actionAnimator == null)
            Debug.LogWarning("[Harvest] Chưa kéo Player (PlayerActionAnimator) vào ô Action Animator của HarvestController nên animation không chạy!");
        else if (faceTreeBeforeChop)
            actionAnimator.PlayAction(trigger, targetPos, lockDuration);
        else
            actionAnimator.PlayAction(trigger, lockDuration);
        if (isStone) onMineHit?.Invoke();
        else onChopHit?.Invoke();
    }

    void Toast(string msg)
    {
        var setup = FindFirstObjectByType<FarmGameSetup>();
        if (setup != null) setup.Toast(msg, Color.white);
    }
}
