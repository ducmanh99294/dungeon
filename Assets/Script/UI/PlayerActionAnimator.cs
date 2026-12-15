// PlayerActionAnimator.cs — component dùng chung cho mọi animation hành động
// của nhân vật: chặt cây (Chop), cuốc đá (Mine), thu hoạch/nhặt đồ (Pickup),
// trồng cây (Plant), mở rương (OpenChest), tấn công (Attack)...
//
// Cách dùng:
//   1. Gắn component này vào GameObject Player (Add Component →
//      Player Action Animator). Code KHÔNG tự tạo object.
//   2. Kéo Animator của nhân vật vào ô Player Animator bên dưới.
//      Ô Player Transform / Player Sprite để trống cũng được (xem tooltip).
//   3. Trong Animator: mỗi hành động = 1 Trigger + 1 state, transition từ
//      Any State vào state đó với Conditions = trigger, Has Exit Time tắt,
//      Transition Duration = 0; từ state đó về Idle với Has Exit Time bật.
//   4. Chỗ nào tương tác thì gọi 1 dòng:
//        actionAnimator.PlayAction("OpenChest", chest.transform.position);
//      Hàm tự quay nhân vật về phía mục tiêu rồi mới gọi trigger.
//
// Thêm hành động mới = thêm 1 trigger + 1 clip trong Animator + 1 dòng gọi.
// Không phải sửa HarvestController/FarmManager nữa.
//
// v2 (13/12/2026): khóa hướng quay — quay về phía mục tiêu xong giữ nguyên
// hướng đó (áp lại flipX mỗi frame ở LateUpdate, code di chuyển/Idle ghi
// đè cũng không lật lại được), chỉ nhả khóa khi nhân vật bắt đầu di chuyển.
// v3 (13/12/2026): khóa di chuyển cho mọi hoạt động — PlayAction nhận thêm
// lockDuration (giây): trong thời gian đó nhân vật bị ghim tại chỗ
// (LateUpdate đặt lại vị trí + triệt tiêu vận tốc Rigidbody2D nếu có),
// animation chạy xong mới đi lại được. Script gọi truyền độ dài clip vào.
using UnityEngine;

public class PlayerActionAnimator : MonoBehaviour
{
    [Header("Liên kết (kéo tay trong Inspector)")]
    [Tooltip("Kéo Animator của nhân vật vào đây. Để trống = chỉ quay mặt, không chạy animation (Console sẽ báo).")]
    public Animator playerAnimator;
    [Tooltip("Kéo Player vào đây để biết vị trí nhân vật khi quay mặt. Để trống = dùng vị trí của chính GameObject gắn component này (gắn trên Player thì để trống được).")]
    public Transform playerTransform;
    [Tooltip("SpriteRenderer của nhân vật (để lật trái/phải). Để trống = tự lấy SpriteRenderer lớn nhất dưới Player.")]
    public SpriteRenderer playerSprite;

    private SpriteRenderer resolvedSprite;
    private bool facingLocked;      // đang khóa hướng quay về mục tiêu
    private bool lockedFlipX;       // giá trị flipX bị khóa
    private Vector3 lockPosition;   // vị trí nhân vật lúc khóa (đi khỏi đây là nhả)
    private float moveLockUntil;    // khóa di chuyển tới thời điểm này
    private Vector3 moveLockPosition; // vị trí ghim nhân vật khi khóa di chuyển
    private Rigidbody2D playerBody; // Rigidbody2D của nhân vật (nếu có)

    // Đang bị khóa di chuyển vì animation hành động chưa chạy xong.
    // Code di chuyển của bạn có thể kiểm tra cờ này để bỏ qua input.
    public bool IsMovementLocked => Time.time < moveLockUntil;

    Transform PlayerPos => playerTransform != null ? playerTransform : transform;

    // Chạy 1 animation hành động + quay nhân vật về phía mục tiêu.
    // trigger: tên trigger trong Animator (vd "Chop", "Mine", "Pickup",
    // "Plant", "OpenChest"). targetPos: vị trí cây/đá/ô đất/rương...
    // lockDuration: khóa di chuyển bao nhiêu giây (độ dài clip).
    public void PlayAction(string trigger, Vector3 targetPos, float lockDuration = 0f)
    {
        FaceTarget(targetPos);
        PlayAction(trigger, lockDuration);
    }

    // Chạy 1 animation hành động, không quay mặt (vd tấn công theo hướng
    // đang đứng, hoặc hành động không có mục tiêu cụ thể).
    public void PlayAction(string trigger, float lockDuration = 0f)
    {
        if (string.IsNullOrEmpty(trigger)) return;
        if (playerAnimator == null)
        {
            Debug.LogWarning("[ActionAnimator] Chưa kéo Animator vào ô Player Animator của PlayerActionAnimator nên animation không chạy!");
            return;
        }
        playerAnimator.SetTrigger(trigger);
        LockMovement(lockDuration);
    }

    // Khóa di chuyển trong lockDuration giây: nhân vật ghim tại vị trí
    // hiện tại, bấm phím đi cũng không nhúc nhích, hết giờ mới đi lại.
    public void LockMovement(float lockDuration)
    {
        if (lockDuration <= 0f) return;
        moveLockUntil = Time.time + lockDuration;
        moveLockPosition = PlayerPos.position;
        if (playerBody == null) playerBody = PlayerPos.GetComponent<Rigidbody2D>();
        if (playerBody != null) playerBody.linearVelocity = Vector2.zero;
    }

    // Quay nhân vật về phía mục tiêu: x nhân vật > x mục tiêu (mục tiêu ở
    // bên trái) thì quay trái, ngược lại quay phải. Sprite gốc quay trái:
    // mục tiêu bên trái giữ flipX = false, bên phải lật flipX = true.
    // Quay xong giữ nguyên hướng đó, không lật lại hướng cũ.
    public void FaceTarget(Vector3 targetPos)
    {
        var sr = ResolvePlayerSprite();
        if (sr == null) return;
        float dx = targetPos.x - PlayerPos.position.x;
        if (Mathf.Abs(dx) < 0.05f) return; // mục tiêu gần như thẳng trên/dưới
        sr.flipX = dx > 0f;
        // Khóa hướng này: animation xong nhân vật vẫn quay về phía mục
        // tiêu, không lật lại hướng cũ. Di chuyển là nhả khóa.
        lockedFlipX = sr.flipX;
        lockPosition = PlayerPos.position;
        facingLocked = true;
    }

    // Chạy sau mọi Update khác: ghim vị trí khi khóa di chuyển (code di
    // chuyển chạy trong Update có thể đã dời nhân vật) + áp lại hướng đã
    // khóa (code di chuyển/Idle có thể đã ghi đè flipX theo hướng đi cũ).
    void LateUpdate()
    {
        if (IsMovementLocked)
        {
            PlayerPos.position = moveLockPosition;
            if (playerBody != null) playerBody.linearVelocity = Vector2.zero;
        }
        if (!facingLocked) return;
        // Nhân vật đã đi khỏi vị trí lúc khóa → nhả khóa hướng, code di
        // chuyển lại điều khiển hướng như bình thường. (Đang khóa di
        // chuyển thì vị trí bị ghim nên không nhả.)
        if (Vector3.Distance(PlayerPos.position, lockPosition) > 0.05f)
        {
            facingLocked = false;
            return;
        }
        var sr = ResolvePlayerSprite();
        if (sr != null) sr.flipX = lockedFlipX;
    }

    // Triệt tiêu vận tốc vật lý trong lúc khóa di chuyển (nếu nhân vật
    // di chuyển bằng Rigidbody2D).
    void FixedUpdate()
    {
        if (IsMovementLocked && playerBody != null)
            playerBody.linearVelocity = Vector2.zero;
    }

    // Sprite nhân vật để lật: ưu tiên ô Player Sprite kéo tay; để trống
    // thì lấy SpriteRenderer lớn nhất dưới Player (tránh lật nhầm bóng/
    // vũ khí là renderer con đầu tiên).
    SpriteRenderer ResolvePlayerSprite()
    {
        if (playerSprite != null) resolvedSprite = playerSprite;
        if (resolvedSprite != null) return resolvedSprite;
        var all = PlayerPos.GetComponentsInChildren<SpriteRenderer>();
        float bestArea = -1f;
        foreach (var sr in all)
        {
            if (sr.sprite == null) continue;
            float area = sr.bounds.size.x * sr.bounds.size.y;
            if (area > bestArea)
            {
                bestArea = area;
                resolvedSprite = sr;
            }
        }
        return resolvedSprite;
    }
}