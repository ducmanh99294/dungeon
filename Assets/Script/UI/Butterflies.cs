// Butterflies.cs — bướm bay ban ngày: lượn vòng, vỗ cánh, tránh player.
// Gắn vào 1 GameObject trống (hoặc để FarmMapGenerator tự tạo).
// v63: list sprite bướm (mỗi con chọn ngẫu nhiên 1 sprite); FarmMapGenerator nối qua.
// v64: quầng phát sáng sau mỗi con bướm (mỗi con random 1 màu, nhấp nháy).
// v65: biến thể bướm (mỗi dòng = sprite + màu sáng riêng + tỉ trọng); tổng số con chỉnh ngoài Inspector.
// v66: chỉ giữ biến thể — xóa list sprite đơn, sprite đơn, bảng màu quầng cũ.
// v67: bỏ quầng sáng — thân bướm tự sáng (material unlit + màu biến thể + nhân độ sáng, nhấp nháy).
using UnityEngine;
using System.Collections.Generic;

public class Butterflies : MonoBehaviour
{
    [Header("Bướm")]
    public int butterflyCount = 20;
    [Header("🦋 BIẾN THỂ BƯỚM (sprite + màu sáng + tỉ trọng)")]
    [Tooltip("Mỗi dòng = 1 sprite + màu phát sáng riêng + tỉ trọng xuất hiện")]
    public ButterflyVariant[] butterflyVariants;
    [Header("🦋 Phát sáng (thân bướm tự sáng, không quầng)")]
    [Tooltip("Bật: thân bướm tự sáng (material unlit + màu biến thể + nhân độ sáng, nhấp nháy)")]
    public bool butterflyGlow = true;
    [Tooltip("Độ sáng thân bướm (1 = màu gốc, 1.5 = sáng hơn 50%)")]
    public float glowBrightness = 1.5f;
    [Tooltip("Tốc độ nhấp nháy độ sáng")]
    public float glowPulseSpeed = 2f;
    public float glowPulseAmount = 0.35f;
    public float areaRadius = 40f;
    public float flySpeed = 1.5f;
    public float flapSpeed = 10f;
    public float fleeRadius = 3f;
    public int butterflyOrder = 6;
    [Tooltip("Chỉ bay ban ngày (cần DayNightManager; không có thì luôn bay)")]
    public bool onlyDuringDay = true;

    class Fly
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector3 target;
        public float flapPhase;
        public float speed;
        public Color glowCol;
        public bool glowOn;
    }

    List<Fly> flies = new List<Fly>();
    Vector3 center;
    Transform player;
    float baseScale = 1f;
    float minX, maxX, minY, maxY;
    bool lastNight;
    float nightTimer;
    bool nightValue;

    void Start()
    {
        var fm = FarmMapGenerator.Instance;
        float ts = fm != null ? fm.tileSize : 1f;
        baseScale = ts;
        int w = fm != null ? fm.MapWidth : 128;
        int h = fm != null ? fm.MapHeight : 128;
        center = new Vector3(w * ts / 2f, h * ts / 2f, 0);
        if (fm != null)
        {
            minX = 0; maxX = w * ts; minY = 0; maxY = h * ts;
        }
        else
        {
            minX = center.x - areaRadius; maxX = center.x + areaRadius;
            minY = center.y - areaRadius; maxY = center.y + areaRadius;
        }
        Material glowMat = butterflyGlow ? MakeGlowMaterial() : null;
        for (int i = 0; i < butterflyCount; i++)
        {
            var go = new GameObject("Butterfly");
            var sr = go.AddComponent<SpriteRenderer>();
            int vi = PickVariantIndex();
            Sprite pickedSprite;
            Color pickedGlow;
            if (vi >= 0)
            {
                pickedSprite = butterflyVariants[vi].sprite;
                pickedGlow = butterflyVariants[vi].glowColor;
            }
            else
            {
                // Không có biến thể: tự vẽ bướm 3 màu, sáng trắng
                pickedSprite = MakeButterflySprite(i % 3);
                pickedGlow = Color.white;
            }
            sr.sprite = pickedSprite;
            sr.sortingOrder = butterflyOrder;
            var f = new Fly
            {
                t = go.transform,
                sr = sr,
                speed = flySpeed * Random.Range(0.7f, 1.3f),
                flapPhase = Random.Range(0f, 6.28f)
            };
            f.t.position = new Vector3(Random.Range(minX, maxX), Random.Range(minY, maxY), 0);
            f.t.SetParent(transform, true);
            f.target = RandomTarget();
            f.glowCol = pickedGlow;
            f.glowOn = butterflyGlow;
            if (glowMat != null) sr.sharedMaterial = glowMat;
            if (f.glowOn)
            {
                Color c0 = pickedGlow * glowBrightness;
                c0.a = 1f;
                sr.color = c0;
            }
            flies.Add(f);
        }
        lastNight = onlyDuringDay && IsNight();
        ApplyNight(lastNight);
    }

    // Chọn biến thể theo tỉ trọng: nhập số nào cũng được (30/30/50 hay 3/3/5 đều như nhau), code tự chia theo tổng
    // Trả -1 nếu không có biến thể hợp lệ (rơi về tự vẽ 3 màu, sáng trắng)
    int PickVariantIndex()
    {
        if (butterflyVariants == null) return -1;
        float total = 0f;
        foreach (var v in butterflyVariants)
            if (v != null && v.sprite != null && v.weight > 0f) total += v.weight;
        if (total <= 0f) return -1;
        float roll = Random.Range(0f, total);
        float acc = 0f;
        int lastValid = -1;
        for (int i = 0; i < butterflyVariants.Length; i++)
        {
            var v = butterflyVariants[i];
            if (v == null || v.sprite == null || v.weight <= 0f) continue;
            lastValid = i;
            acc += v.weight;
            if (roll < acc) return i;
        }
        return lastValid;
    }

    // Material unlit dùng chung cho bướm phát sáng: không bị ánh sáng ngày/đêm làm tối nên thân luôn sáng
    // (URP 2D dùng Sprite-Unlit-Default, pipeline khác rơi về Sprites/Default; không tìm được thì trả null = giữ material mặc định)
    Material MakeGlowMaterial()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null)
        {
            Debug.LogWarning("[Butterflies] Không tìm được shader unlit cho bướm phát sáng — dùng material mặc định.");
            return null;
        }
        return new Material(sh);
    }

    Vector3 RandomTarget()
    {
        return new Vector3(Random.Range(minX, maxX), Random.Range(minY, maxY), 0);
    }

    void ApplyNight(bool night)
    {
        foreach (var f in flies) f.sr.enabled = !night;
    }

    void Update()
    {
        if (onlyDuringDay)
        {
            bool night = IsNight();
            if (night != lastNight) { lastNight = night; ApplyNight(night); }
            if (night) return;
        }
        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        foreach (var f in flies)
        {
            Vector3 dest = f.target;
            if (player != null && Vector3.Distance(f.t.position, player.position) < fleeRadius)
            {
                dest = f.t.position + (f.t.position - player.position).normalized * 5f;
                dest.x = Mathf.Clamp(dest.x, minX, maxX);
                dest.y = Mathf.Clamp(dest.y, minY, maxY);
            }
            else if (Vector3.Distance(f.t.position, f.target) < 0.5f)
                f.target = RandomTarget();
            f.t.position = Vector3.MoveTowards(f.t.position, dest, f.speed * Time.deltaTime);
            float flap = 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(Time.time * flapSpeed + f.flapPhase));
            f.t.localScale = new Vector3(flap * baseScale, baseScale, 1f);
            f.t.rotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 2f + f.flapPhase) * 10f);
            if (f.glowOn)
            {
                float pulse = 1f + glowPulseAmount * Mathf.Sin(Time.time * glowPulseSpeed + f.flapPhase);
                Color c = f.glowCol * (glowBrightness * pulse);
                c.a = 1f;
                f.sr.color = c;
            }
        }
    }

    // Hỏi DayNightManager có phải ban đêm không (dùng reflection để không bắt buộc file đó phải có sẵn).
    // Trả về false (coi như ban ngày) nếu không tìm thấy DayNightManager.
    bool IsNight()
    {
        nightTimer -= Time.deltaTime;
        if (nightTimer > 0) return nightValue;
        nightTimer = 2f;
        nightValue = false;
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb.GetType().Name != "DayNightManager") continue;
            var mNight = mb.GetType().GetMethod("IsNight");
            if (mNight != null) { nightValue = (bool)mNight.Invoke(mb, null); break; }
            var mDay = mb.GetType().GetMethod("IsDay");
            if (mDay != null) { nightValue = !(bool)mDay.Invoke(mb, null); break; }
        }
        return nightValue;
    }

    Sprite MakeButterflySprite(int variant)
    {
        Color[] wingCols = new Color[]
        {
            new Color(1f, 0.6f, 0.15f),
            new Color(0.95f, 0.95f, 0.9f),
            new Color(0.7f, 0.5f, 1f)
        };
        int sz = 16;
        var px = new Color[sz * sz];
        for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
        Color wing = wingCols[Mathf.Clamp(variant, 0, 2)];
        Color body = new Color(0.2f, 0.15f, 0.1f);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dl = Mathf.Sqrt((x - 4.5f) * (x - 4.5f) + (y - 8f) * (y - 8f));
                float dr = Mathf.Sqrt((x - 11.5f) * (x - 11.5f) + (y - 8f) * (y - 8f));
                if (dl <= 3.5f || dr <= 3.5f) px[y * sz + x] = wing;
            }
        for (int y = 4; y <= 12; y++) px[y * sz + 8] = body;
        var tex = new Texture2D(sz, sz);
        tex.SetPixels(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16);
    }
}

// Một biến thể bướm: sprite + màu phát sáng riêng + tỉ trọng xuất hiện
// (nhập số nào cũng được, không cần cộng đúng 100 — code tự chia theo tổng weight)
[System.Serializable]
public class ButterflyVariant
{
    public Sprite sprite;
    public Color glowColor = Color.white;
    [Tooltip("Tỉ trọng xuất hiện (ví dụ 30, 30, 50 — không cần cộng đúng 100, code tự chia theo tổng)")]
    public float weight = 1f;
}
