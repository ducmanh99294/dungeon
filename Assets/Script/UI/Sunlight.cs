// Sunlight.cs — tia nắng chéo (god ray) neo đầu trên map, đuôi xoay quanh đầu theo giờ mặt trời.
// Gắn vào 1 GameObject trống (hoặc để FarmMapGenerator tự tạo).
// v55: đổi vệt tròn thành tia nắng dài chéo góc; gán beamSprite thì dùng sprite của bạn.
// v57: nắng đi theo giờ mặt trời (bình minh -> trưa -> hoàng hôn) qua DayNightManager.
// v62: vệt nắng di chuyển theo đường vòng cung (beamArcMotion/beamArcHeight).
// v63: bỏ trôi/dạt vị trí — đầu tia neo cố định trên map, đuôi xoay quanh đầu theo góc mặt trời.
// Thông số chỉnh lúc Play áp dụng ngay (số lượng đổi -> tạo lại, còn lại sửa tại chỗ).
using UnityEngine;
using System.Collections.Generic;

public class Sunlight : MonoBehaviour
{
    [Header("Tia nắng")]
    public int beamCount = 6;
    public float beamLength = 80f;
    public float beamWidth = 14f;
    [Tooltip("Góc nghiêng tia nắng khi KHÔNG theo giờ (độ, tính từ phương thẳng đứng; 30 = đỉnh nghiêng về phía trên-phải)")]
    public float beamAngle = 30f;
    [Tooltip("Bật: nắng xoay/sáng/màu theo giờ mặt trời (cần DayNightManager có GetPhaseProgress); tắt: dùng beamAngle cố định")]
    public bool sunFollowsTime = true;
    [Tooltip("Góc tia lúc bình minh (mặt trời bên trái)")]
    public float morningAngle = -40f;
    [Tooltip("Góc tia lúc hoàng hôn (mặt trời bên phải)")]
    public float eveningAngle = 40f;
    [Tooltip("Màu nắng lúc bình minh/hoàng hôn (vàng cam đậm, trưa nhạt dần về sunTint)")]
    public Color sunsetTint = new Color(1f, 0.55f, 0.25f);
    public float maxAlpha = 0.30f;
    public Color sunTint = new Color(1f, 0.9f, 0.6f);
    public int sunlightOrder = 6;
    public bool fadeAtNight = true;
    [Tooltip("Sprite tia nắng của bạn (trắng, nền trong suốt, mờ dần 2 đầu) — để trống thì code tự vẽ")]
    public Sprite beamSprite;

    // t = điểm neo (đầu tia, cố định trên map); visual = hình tia con, gốc ở đầu tia nên xoay quanh đầu
    class Beam
    {
        public Transform t;
        public Transform visual;
        public SpriteRenderer sr;
        public float scaleFactor;
    }

    List<Beam> beams = new List<Beam>();
    float mapW, mapH;
    float nightTimer;
    bool nightValue;
    float timeTimer;
    float timeValue;
    bool hasTimeValue;
    // Giá trị đã áp dụng lần cuối (để phát hiện user chỉnh Inspector lúc Play)
    int cacheCount;
    float cacheLength, cacheWidth, cacheAngle, cacheAlpha;
    Color cacheTint;
    int cacheOrder;
    bool cacheInit;

    void Start()
    {
        var fm = FarmMapGenerator.Instance;
        float ts = fm != null ? fm.tileSize : 1f;
        mapW = (fm != null ? fm.MapWidth : 128) * ts;
        mapH = (fm != null ? fm.MapHeight : 128) * ts;
        CreateBeams();
        SaveCache();
    }

    void CreateBeams()
    {
        for (int i = 0; i < beamCount; i++)
        {
            // Điểm neo (đầu tia) cố định trên map; hình tia là con, gốc ở đầu tia để xoay quanh đầu
            var go = new GameObject("SunBeam");
            go.transform.position = new Vector3(Random.Range(0, mapW), Random.Range(0, mapH), 0);
            go.transform.rotation = Quaternion.Euler(0, 0, -beamAngle);
            go.transform.SetParent(transform, true);
            var vis = new GameObject("BeamVisual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = beamSprite != null ? beamSprite : MakeBeamSprite();
            sr.color = new Color(sunTint.r, sunTint.g, sunTint.b, maxAlpha);
            sr.sortingOrder = sunlightOrder;
            float r = Random.Range(0.7f, 1.3f);
            float len = beamLength * r;
            vis.transform.localPosition = new Vector3(0, len / 2f, 0);
            vis.transform.localScale = new Vector3(beamWidth * r, len, 1f);
            beams.Add(new Beam { t = go.transform, visual = vis.transform, sr = sr, scaleFactor = r });
        }
    }

    void SaveCache()
    {
        cacheCount = beamCount;
        cacheLength = beamLength;
        cacheWidth = beamWidth;
        cacheAngle = beamAngle;
        cacheAlpha = maxAlpha;
        cacheTint = sunTint;
        cacheOrder = sunlightOrder;
        cacheInit = true;
    }

    void RebuildBeams()
    {
        foreach (var b in beams) Destroy(b.t.gameObject);
        beams.Clear();
        CreateBeams();
        SaveCache();
    }

    void ApplyBeamStyle()
    {
        foreach (var b in beams)
        {
            b.sr.color = new Color(sunTint.r, sunTint.g, sunTint.b, maxAlpha);
            b.sr.sortingOrder = sunlightOrder;
            float len = beamLength * b.scaleFactor;
            b.visual.localScale = new Vector3(beamWidth * b.scaleFactor, len, 1f);
            b.visual.localPosition = new Vector3(0, len / 2f, 0);
            b.t.rotation = Quaternion.Euler(0, 0, -beamAngle);
        }
        SaveCache();
    }

    void Update()
    {
        // Số lượng đổi -> tạo lại; dài/rộng/góc/màu/đậm/order đổi -> sửa tia sẵn có (giữ vị trí đầu neo)
        if (!cacheInit) SaveCache();
        else if (beamCount != cacheCount) RebuildBeams();
        else if (beamLength != cacheLength || beamWidth != cacheWidth || beamAngle != cacheAngle
            || maxAlpha != cacheAlpha || sunTint != cacheTint || sunlightOrder != cacheOrder) ApplyBeamStyle();

        // Nắng theo giờ: góc xoay trái->phải, trưa sáng nhất, sớm/chiều vàng + mờ + tia dài hơn
        float sunAlpha = maxAlpha;
        float dayT = 0f;
        bool sunActive = sunFollowsTime && TryGetDayProgress(out dayT);
        if (sunActive)
        {
            float elev = Mathf.Sin(Mathf.PI * dayT);
            float ang = Mathf.Lerp(morningAngle, eveningAngle, dayT);
            Color tint = Color.Lerp(sunTint, sunsetTint, 1f - elev);
            float lenF = 1.4f - 0.6f * elev;
            foreach (var b in beams)
            {
                b.t.rotation = Quaternion.Euler(0, 0, -ang);
                float len = beamLength * b.scaleFactor * lenF;
                b.visual.localScale = new Vector3(beamWidth * b.scaleFactor, len, 1f);
                b.visual.localPosition = new Vector3(0, len / 2f, 0);
                Color c0 = b.sr.color;
                b.sr.color = new Color(tint.r, tint.g, tint.b, c0.a);
            }
            sunAlpha = maxAlpha * elev;
        }

        float target = sunActive ? sunAlpha : ((fadeAtNight && IsNight()) ? 0f : maxAlpha);
        foreach (var b in beams)
        {
            Color c = b.sr.color;
            c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 0.2f);
            b.sr.color = c;
        }
    }

    // Hỏi DayNightManager có phải ban đêm không (dùng reflection để không bắt buộc file đó phải có sẵn).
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

    // Tiến trình ngày hiện tại (0 = bình minh, 1 = hoàng hôn) qua DayNightManager, cache 2s.
    // Trả false nếu không có DayNightManager, không phải ban ngày, hoặc bản cũ không có GetPhaseProgress.
    bool TryGetDayProgress(out float t)
    {
        t = 0f;
        timeTimer -= Time.deltaTime;
        if (timeTimer > 0) { t = timeValue; return hasTimeValue; }
        timeTimer = 2f;
        hasTimeValue = false;
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb.GetType().Name != "DayNightManager") continue;
            var mDay = mb.GetType().GetMethod("IsDay");
            var mNight = mb.GetType().GetMethod("IsNight");
            bool isDay = true;
            if (mDay != null) isDay = (bool)mDay.Invoke(mb, null);
            else if (mNight != null) isDay = !(bool)mNight.Invoke(mb, null);
            if (!isDay) break;
            var mProg = mb.GetType().GetMethod("GetPhaseProgress");
            if (mProg != null)
            {
                t = Mathf.Clamp01((float)mProg.Invoke(mb, null));
                timeValue = t;
                hasTimeValue = true;
            }
            break;
        }
        if (!hasTimeValue) timeValue = 0f;
        return hasTimeValue;
    }

    // Vệt sáng dài: mờ dần về 2 mép ngang, sáng nhất ở khoảng trên, mờ dần xuống dưới.
    // Texture 128x128, ppu 128 -> 1 unit; scale (beamWidth, beamLength) ra đúng kích thước.
    Sprite MakeBeamSprite()
    {
        int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (x - center) / center;
                float ny = (y - center) / center;
                float across = Mathf.Clamp01(1f - Mathf.Abs(nx));
                across = across * across;
                float along;
                if (ny > 0.3f) along = Mathf.Clamp01((1f - ny) / 0.7f);
                else along = Mathf.Clamp01((ny + 1f) / 1.3f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, across * along);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f);
    }
}
