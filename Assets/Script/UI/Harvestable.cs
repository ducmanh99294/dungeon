// Harvestable.cs — cây/đá chặt/đập được.
// FarmMapGenerator gắn component này vào mỗi cây/đá lúc sinh map (bạn không cần gán tay).
// Player click → HarvestController gọi Hit() → đủ số hit thì rụng, đồ trả về túi.
// v2 (28/11/2026): animation chặt — cây rung mỗi hit, cây đổ + mờ dần khi rụng, gỗ/đá văng ra.
// v3 (30/11/2026): lá rơi khi chặt — mỗi hit vài lá rụng từ tán, cây đổ thì rụng nhiều.
//   Chỉ cây mới rụng lá (đá không có lá). Sprite lá gán trên FarmMapGenerator
//   (mục "🍂 LÁ RƠI KHI CHẶT CÂY"); chưa gán sprite thì lá vẽ bằng code (hình lá xanh).
//   Thông số lá chỉnh trong Inspector của FarmMapGenerator, FMG truyền vào lúc sinh map
//   (component này tạo lúc chạy nên không chỉnh trực tiếp được).
// v4 (30/11/2026): lá tản rộng hơn khi rơi — thêm ô Leaf Spawn Spread (mặc định 1):
//   lá sinh ra trong khoảng ±spread quanh tán (ngang), dọc bằng một nửa, thay vì ±0.4 như trước.
// v5 (30/11/2026): delay cây phản ứng — thêm ô Hit Delay (mặc định 0.2s):
//   cây rung/rụng lá/văng mảnh/đổ sau hitDelay, để animation chặt của nhân vật chạy trước.
// v6 (30/11/2026): rung nhẹ camera mỗi hit + gốc cây sau khi chặt (tồn tại 30s rồi mờ dần biến mất).
// v7 (30/11/2026): sửa lá bị đứng giữa không trung ở hit cuối — lá và mảnh văng giờ là
//   component riêng trên từng object (FallingLeaf/FlyingChip) nên cây bị xóa lá/mảnh
//   vẫn rơi tiếp cho hết rồi tự biến mất (trước đây coroutine chạy trên cây, cây xóa là dừng).
// v8 (30/11/2026): lá tản rộng theo chiều X khi rơi — thêm ô Leaf Drift (mặc định 0.5):
//   mỗi lá trôi ngang ngẫu nhiên trong khoảng ±drift nên lá tản rộng ra theo X khi rơi,
//   thay vì chỉ đung đưa quanh chỗ cũ; đồng thời thu hẹp dải sinh theo chiều Y (0.5 → 0.25).
// (30/11/2026, Nguyen tự chỉnh): dải sinh lá đổi thành X ±spread*3.5, Y ±spread
//   (thay cho X ±spread, Y ±spread*0.25 của v8) để lá tản rộng theo X ngay từ lúc sinh.
// v9 (13/12/2026): khoảng cách tương tác riêng từng vật (interactRange) —
//   FMG gán theo loại cây/đá lúc sinh map; vật đặt tay thì chỉnh ô này
//   trong Inspector. 0 = dùng Max Range chung trên HarvestController.
using UnityEngine;
using System.Collections;

public class Harvestable : MonoBehaviour
{
    [Tooltip("Id đồ trả về: \"wood\" (gỗ) hoặc \"stone\" (đá)")]
    public string itemId = "wood";
    [Tooltip("Số hit cần để chặt/đập xong")]
    public int hitsNeeded = 3;
    [Tooltip("Số đồ nhận được khi chặt/đập xong")]
    public int yieldCount = 1;
    [Tooltip("Khoảng cách tối đa từ nhân vật tới vật này mới tương tác được (unit). 0 = dùng Max Range chung trên HarvestController. Cây/đá sinh tự động nhận giá trị từ FarmMapGenerator (Tree/Rock Interact Range).")]
    public float interactRange = 0f;

    // Animation (FMG gán lúc sinh map — xem mục "🪓 ANIMATION CHẶT CÂY" trên FarmMapGenerator)
    [Tooltip("Góc rung tối đa của cây mỗi hit (độ)")]
    public float shakeAngle = 4f;
    [Tooltip("Thời gian rung mỗi hit (giây)")]
    public float shakeDuration = 0.25f;
    [Tooltip("Thời gian cây đổ (giây)")]
    public float fallDuration = 0.45f;
    [Tooltip("Góc cây đổ (độ, đổ về bên phải)")]
    public float fallAngle = 80f;
    [Tooltip("Số mảnh gỗ/đá văng ra mỗi hit")]
    public int chipCount = 6;
    [Tooltip("Tốc độ mảnh văng ra")]
    public float chipSpeed = 3f;
    [Tooltip("Kích thước mỗi mảnh (unit)")]
    public float chipSize = 0.12f;
    [Tooltip("Thời gian chờ trước khi cây rung/rụng lá/văng mảnh (giây) — để animation chặt của nhân vật chạy trước, cây phản ứng khi rìu chạm vào. Đặt = thời điểm rìu chạm cây trong animation của bạn (mặc định 0.2).")]
    public float hitDelay = 0.2f;

    // Rung camera (FMG gán lúc sinh map — xem mục "📷 RUNG CAMERA KHI CHẶT" trên FarmMapGenerator)
    [Tooltip("Thời gian rung camera mỗi hit (giây)")]
    public float cameraShakeDuration = 0.15f;
    [Tooltip("Độ rung camera mỗi hit (unit — rung nhẹ thì để nhỏ, khoảng 0.05–0.1)")]
    public float cameraShakeAmount = 0.08f;

    // Lá rơi (FMG gán lúc sinh map — xem mục "🍂 LÁ RƠI KHI CHẶT CÂY" trên FarmMapGenerator)
    [Tooltip("Sprite lá rơi (kéo sprite lá của bạn vào). Để trống = lá vẽ bằng code (hình lá xanh).")]
    public Sprite leafSprite;
    [Tooltip("Số lá rụng mỗi hit thường")]
    public int leavesPerHit = 3;
    [Tooltip("Số lá rụng khi cây đổ (hit cuối)")]
    public int leavesOnFall = 10;
    [Tooltip("Tốc độ lá rơi (unit/giây)")]
    public float leafFallSpeed = 1.5f;
    [Tooltip("Biên độ lá đung đưa ngang khi rơi (unit)")]
    public float leafSway = 0.6f;
    [Tooltip("Thời gian lá tồn tại (giây)")]
    public float leafLifetime = 1.8f;
    [Tooltip("Kích thước mỗi lá (unit)")]
    public float leafSize = 0.18f;
    [Tooltip("Màu lá — chỉ tô cho lá vẽ bằng code (khi chưa gán sprite). Sprite của bạn giữ nguyên màu gốc.")]
    public Color leafColor = new Color(0.3f, 0.7f, 0.2f);
    [Tooltip("Độ tản lá khi rơi: lá sinh ra trong khoảng ±giá trị này quanh tán (ngang), dọc bằng một nửa (mặc định 1)")]
    public float leafSpawnSpread = 1f;
    [Tooltip("Tốc độ trôi ngang của lá khi rơi (unit/giây) — mỗi lá trôi ngẫu nhiên trong khoảng ±giá trị này, lá tản rộng ra theo chiều X khi rơi (mặc định 0.5)")]
    public float leafDrift = 0.5f;

    // Gốc cây (FMG gán lúc sinh map — xem mục "🪲 GỐC CÂY SAU KHI CHẶT" trên FarmMapGenerator)
    [Tooltip("Sprite gốc cây (kéo sprite gốc của bạn vào). Để trống = gốc vẽ bằng code (nâu, mặt cắt sáng).")]
    public Sprite stumpSprite;
    [Tooltip("Gốc cây tồn tại bao lâu rồi biến mất (giây)")]
    public float stumpLifetime = 30f;
    [Tooltip("Thời gian gốc mờ dần trước khi biến mất (giây)")]
    public float stumpFadeDuration = 1f;
    [Tooltip("Kích thước gốc cây (unit)")]
    public float stumpSize = 0.5f;

    public int hitsLeft { get; private set; }
    public bool IsDepleted { get; private set; } // đã chặt xong, đang đổ — click thêm bị bỏ qua

    private bool isShaking;
    private bool isCameraShaking;
    private static Sprite chipSprite; // sprite vuông 1x1 dùng chung cho mọi mảnh (tạo 1 lần lúc chạy)
    private static Sprite leafSpriteShared; // sprite lá vẽ bằng code, dùng chung (tạo 1 lần lúc chạy)
    private static Sprite stumpSpriteShared; // sprite gốc vẽ bằng code, dùng chung (tạo 1 lần lúc chạy)

    void Awake()
    {
        hitsLeft = Mathf.Max(1, hitsNeeded);
    }

    // FarmMapGenerator gọi sau AddComponent (Awake đã chạy trước nên cần hàm này).
    public void Setup(string itemId, int hitsNeeded, int yieldCount, float interactRange = 0f)
    {
        this.itemId = itemId;
        this.hitsNeeded = Mathf.Max(1, hitsNeeded);
        this.yieldCount = Mathf.Max(1, yieldCount);
        this.interactRange = Mathf.Max(0f, interactRange);
        hitsLeft = this.hitsNeeded;
    }

    // 1 hit chặt/đập. Trả về true khi hit này làm rụng cây/đá (đủ số hit).
    public bool Hit()
    {
        if (IsDepleted) return false; // đang đổ rồi, hit thêm không tính
        hitsLeft--;
        Debug.Log($"[Harvest] {gameObject.name}: còn {Mathf.Max(0, hitsLeft)} hit");
        bool depleted = hitsLeft <= 0;
        if (depleted) IsDepleted = true;
        StartCoroutine(HitReactionRoutine(depleted));
        return depleted;
    }

    // Phản ứng của cây sau khi bị chặt — chờ hitDelay để animation chặt của nhân vật
    // chạy trước, rồi cây mới rung/rụng lá/văng mảnh (và đổ nếu là hit cuối).
    IEnumerator HitReactionRoutine(bool depleted)
    {
        if (hitDelay > 0f) yield return new WaitForSeconds(hitDelay);
        SpawnChips();
        StartCoroutine(CameraShakeRoutine()); // rung nhẹ camera khi rìu chạm cây
        if (depleted)
        {
            SpawnLeaves(leavesOnFall); // cây đổ → lá rụng nhiều
            SpawnStump(); // để lại gốc cây
            StartCoroutine(FallRoutine());
        }
        else
        {
            SpawnLeaves(leavesPerHit); // mỗi hit → vài lá rụng từ tán
            StartCoroutine(ShakeRoutine());
        }
    }

    // Rung cả cây (thân + tán) quanh gốc, biên độ tắt dần. Bỏ qua nếu đang rung (click nhanh).
    IEnumerator ShakeRoutine()
    {
        if (isShaking) yield break;
        isShaking = true;
        float t = 0f;
        while (t < shakeDuration && !IsDepleted)
        {
            t += Time.deltaTime;
            float k = 1f - t / shakeDuration; // biên độ tắt dần về 0
            float angle = Mathf.Sin((t / shakeDuration) * Mathf.PI * 3f) * shakeAngle * k;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            yield return null;
        }
        if (!IsDepleted) transform.rotation = Quaternion.identity;
        isShaking = false;
    }

    // Cây đổ về bên phải rồi mờ dần, xong mới xóa hẳn (không biến mất đột ngột).
    // Tắt collider ngay để player không bị kẹt vào cây đang đổ.
    IEnumerator FallRoutine()
    {
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        var renderers = GetComponentsInChildren<SpriteRenderer>();
        const float fadeDuration = 0.25f;
        float t = 0f;
        Quaternion startRot = transform.rotation;
        Quaternion endRot = startRot * Quaternion.Euler(0f, 0f, -fallAngle);
        while (t < fallDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fallDuration);
            transform.rotation = Quaternion.Slerp(startRot, endRot, k * k); // nhanh dần
            yield return null;
        }
        transform.rotation = endRot;
        float f = 0f;
        while (f < fadeDuration)
        {
            f += Time.deltaTime;
            float a = 1f - Mathf.Clamp01(f / fadeDuration);
            foreach (var sr in renderers)
            {
                Color c = sr.color;
                c.a = a;
                sr.color = c;
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    // Văng vài mảnh gỗ (nâu) / đá (xám) ra quanh thân rồi rơi xuống, mờ dần.
    void SpawnChips()
    {
        Color chipColor = itemId == "stone"
            ? new Color(0.6f, 0.6f, 0.6f)   // đá: xám
            : new Color(0.55f, 0.35f, 0.15f); // gỗ: nâu
        for (int i = 0; i < chipCount; i++)
        {
            var chip = new GameObject("WoodChip");
            chip.transform.position = transform.position + new Vector3(0f, 0.5f, 0f);
            var sr = chip.AddComponent<SpriteRenderer>();
            sr.sprite = GetChipSprite();
            sr.color = chipColor;
            sr.sortingOrder = 10; // bay trên cây
            chip.transform.localScale = Vector3.one * chipSize;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            var fc = chip.AddComponent<FlyingChip>();
            fc.velocity = new Vector2(Mathf.Cos(ang), Mathf.Abs(Mathf.Sin(ang)) * 0.8f + 0.4f) * chipSpeed;
        }
    }

    // Sprite vuông 1x1 (PPU = 1 → 1 unit), tạo 1 lần rồi dùng chung. Mảnh lấy kích thước từ chipSize qua localScale.
    static Sprite GetChipSprite()
    {
        if (chipSprite != null) return chipSprite;
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        chipSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return chipSprite;
    }

    // ── LÁ RƠI ──────────────────────────────────────────────────────────
    // Chỉ cây mới rụng lá (đá không có lá). Lá rơi từ tán (con "Canopy"), không gắn
    // dưới cây nên cây đổ cũng không kéo theo.
    void SpawnLeaves(int count)
    {
        if (itemId != "wood") return;
        if (count <= 0) return;
        Vector3 top = LeafSpawnPos();
        for (int i = 0; i < count; i++)
        {
            var leaf = new GameObject("Leaf");
            leaf.transform.position = top + new Vector3(Random.Range(-leafSpawnSpread * 3.5f, leafSpawnSpread * 3.5f), Random.Range(-leafSpawnSpread, leafSpawnSpread), 0f);
            var sr = leaf.AddComponent<SpriteRenderer>();
            bool useOwnSprite = leafSprite != null;
            sr.sprite = useOwnSprite ? leafSprite : GetLeafSprite();
            // Sprite của bạn giữ nguyên màu gốc; lá vẽ bằng code thì tô màu leafColor.
            sr.color = useOwnSprite ? Color.white : leafColor;
            sr.sortingOrder = 10; // rơi trên cây
            leaf.transform.localScale = Vector3.one * leafSize * Random.Range(0.8f, 1.2f);
            leaf.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var fl = leaf.AddComponent<FallingLeaf>();
            fl.fallSpeed = leafFallSpeed * Random.Range(0.8f, 1.2f);
            fl.lifetime = leafLifetime * Random.Range(0.9f, 1.1f);
            fl.spin = Random.Range(-120f, 120f); // độ/giây, xoay chậm khi rơi
            fl.sway = leafSway;
            fl.swayFreq = Random.Range(1.5f, 2.5f);
            fl.drift = Random.Range(-leafDrift, leafDrift);
        }
    }

    // Vị trí tán lá (con "Canopy"); cây 1 lớp (không có tán) thì lấy gốc + 0.8 lên.
    Vector3 LeafSpawnPos()
    {
        var canopy = transform.Find("Canopy");
        if (canopy != null) return canopy.position;
        return transform.position + new Vector3(0f, 0.8f, 0f);
    }

    // Sprite lá vẽ bằng code (hình lá nhọn 2 đầu, màu trắng để tô bằng leafColor),
    // 32x32, PPU = 32 → 1 unit, tạo 1 lần rồi dùng chung.
    static Sprite GetLeafSprite()
    {
        if (leafSpriteShared != null) return leafSpriteShared;
        int w = 32, h = 32;
        var tex = new Texture2D(w, h);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - w / 2f) / (w / 2f); // -1..1
                float ny = (y - h / 2f) / (h / 2f); // -1..1
                // lá nhọn: bề rộng thu hẹp khi |ny| lớn (nhọn 2 đầu)
                float halfW = 0.9f * (1f - ny * ny * 0.6f);
                float d = (nx * nx) / (halfW * halfW) + ny * ny;
                tex.SetPixel(x, y, d <= 1f ? Color.white : new Color(0f, 0f, 0f, 0f));
            }
        }
        tex.Apply();
        leafSpriteShared = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
        return leafSpriteShared;
    }

    // Rung nhẹ camera khi rìu chạm cây. Dùng offset cộng/trừ (không lưu vị trí gốc)
    // nên camera đang follow người chơi cũng không bị lệch. Bỏ qua nếu đang rung.
    // Thời gian rung kẹp tối đa 0.5s để chắc chắn rung xong trước khi cây bị xóa.
    IEnumerator CameraShakeRoutine()
    {
        if (isCameraShaking) yield break;
        var cam = Camera.main;
        if (cam == null) yield break;
        isCameraShaking = true;
        float t = 0f;
        float dur = Mathf.Clamp(cameraShakeDuration, 0.05f, 0.5f);
        Vector3 lastOffset = Vector3.zero;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = 1f - t / dur; // rung mạnh lúc đầu, giảm dần
            cam.transform.position -= lastOffset;
            lastOffset = (Vector3)Random.insideUnitCircle * cameraShakeAmount * k;
            cam.transform.position += lastOffset;
            yield return null;
        }
        cam.transform.position -= lastOffset;
        isCameraShaking = false;
    }

    // Để lại gốc cây sau khi chặt xong (chỉ cây, đá không có gốc).
    // Gốc là object riêng (không gắn dưới cây) nên cây bị xóa cũng không mất.
    void SpawnStump()
    {
        if (itemId != "wood") return;
        var stump = new GameObject("Stump");
        stump.transform.position = transform.position;
        var sr = stump.AddComponent<SpriteRenderer>();
        sr.sprite = stumpSprite != null ? stumpSprite : GetStumpSprite();
        sr.color = Color.white;
        sr.sortingOrder = 2; // cùng lớp với thân cây
        stump.transform.localScale = Vector3.one * stumpSize;
        var s = stump.AddComponent<Stump>();
        s.lifetime = stumpLifetime;
        s.fadeDuration = stumpFadeDuration;
    }

    // Sprite gốc cây vẽ bằng code (thân nâu + mặt cắt sáng có vòng gỗ),
    // 32x32, PPU = 32 → 1 unit, pivot ở đáy để đặt lên mặt đất, tạo 1 lần rồi dùng chung.
    static Sprite GetStumpSprite()
    {
        if (stumpSpriteShared != null) return stumpSpriteShared;
        int w = 32, h = 32;
        var tex = new Texture2D(w, h);
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
        Color bark = new Color(0.45f, 0.3f, 0.15f);
        Color top = new Color(0.85f, 0.68f, 0.44f);
        Color ring = new Color(0.68f, 0.5f, 0.3f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Thân: y=2..19, nửa rộng 10 ở trên, loe nhẹ xuống đáy.
                float halfW = 10f + (19f - y) * 0.06f;
                bool body = y >= 2 && y <= 19 && Mathf.Abs(x - 16f) <= halfW;
                // Mặt cắt: ellipse tâm (16, 20), rx 11, ry 4.5.
                float ex = (x - 16f) / 11f, ey = (y - 20f) / 4.5f;
                float e = ex * ex + ey * ey;
                if (e <= 1f)
                {
                    // Vòng gỗ: ellipse nhỏ hơn, chỉ vẽ viền.
                    float rx = (x - 16f) / 6f, ry = (y - 20f) / 2.5f;
                    float e2 = rx * rx + ry * ry;
                    px[y * w + x] = (e2 <= 1f && e2 > 0.8f) ? ring : top;
                }
                else if (body)
                {
                    px[y * w + x] = bark;
                }
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        stumpSpriteShared = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 32f);
        return stumpSpriteShared;
    }
}

// Gốc cây còn lại sau khi chặt — tự mờ dần và biến mất sau một thời gian.
// Component riêng trên object gốc (không gắn dưới cây) nên cây bị xóa cũng không ảnh hưởng.
public class Stump : MonoBehaviour
{
    public float lifetime = 30f;
    public float fadeDuration = 1f;
    private SpriteRenderer sr;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        StartCoroutine(LifetimeRoutine());
    }

    IEnumerator LifetimeRoutine()
    {
        yield return new WaitForSeconds(lifetime);
        float t = 0f;
        float fade = Mathf.Max(0.05f, fadeDuration);
        Color c = sr.color;
        while (t < fade)
        {
            t += Time.deltaTime;
            c.a = 1f - t / fade;
            sr.color = c;
            yield return null;
        }
        Destroy(gameObject);
    }
}

// Lá rơi — component riêng trên từng lá (không gắn dưới cây) nên cây bị xóa
// lá vẫn rơi tiếp cho hết và tự biến mất.
public class FallingLeaf : MonoBehaviour
{
    public float fallSpeed = 1.5f;
    public float lifetime = 1.8f;
    public float spin = 0f; // độ/giây
    public float sway = 0.6f; // biên độ đung đưa
    public float swayFreq = 2f;
    public float drift = 0f; // tốc độ trôi ngang (unit/giây, âm = sang trái, dương = sang phải)
    private SpriteRenderer sr;
    private float t;
    private float startX;
    private float phase;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        startX = transform.position.x;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        Vector3 pos = transform.position;
        pos.y -= fallSpeed * Time.deltaTime;
        pos.x = startX + drift * t + Mathf.Sin(t * swayFreq + phase) * sway;
        transform.position = pos;
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        float fadeStart = lifetime * 0.7f;
        if (t > fadeStart)
        {
            Color c = sr.color;
            c.a = 1f - (t - fadeStart) / (lifetime - fadeStart);
            sr.color = c;
        }
    }
}

// Mảnh gỗ/đá văng ra — component riêng trên từng mảnh (không gắn dưới cây)
// nên cây bị xóa mảnh vẫn bay tiếp cho hết và tự biến mất.
public class FlyingChip : MonoBehaviour
{
    public Vector2 velocity;
    public float lifetime = 0.45f;
    private SpriteRenderer sr;
    private float t;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        velocity.y -= 9f * Time.deltaTime;
        transform.position += (Vector3)velocity * Time.deltaTime;
        Color c = sr.color;
        c.a = 1f - t / lifetime;
        sr.color = c;
    }
}
