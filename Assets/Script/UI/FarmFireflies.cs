// FarmFireflies.cs — đom đóm ban đêm (chuyển thể từ Fireflies của dungeon, bỏ màu theo tầng).
// Gắn vào 1 GameObject trống (hoặc để FarmMapGenerator tự tạo).
// Đom đóm bám theo Main Camera, chỉ hiện ban đêm (cần DayNightManager; không có thì luôn hiện).
using UnityEngine;

public class FarmFireflies : MonoBehaviour
{
    [Header("Đom đóm (chỉnh live được lúc Play)")]
    [Tooltip("Số hạt")]
    public int fireflyCount = 24;
    [Tooltip("Kích thước hạt")]
    public float minSize = 0.12f;
    public float maxSize = 0.28f;
    [Tooltip("Độ sáng — tăng lên nếu thấy mờ quá")]
    [Range(0.2f, 2f)]
    public float brightness = 1.2f;
    [Tooltip("Màu đom đóm")]
    public Color fireflyColor = new Color(1f, 0.85f, 0.4f);
    [Tooltip("Chỉ hiện ban đêm (cần DayNightManager; không có thì luôn hiện)")]
    public bool nightOnly = true;

    GameObject emitterGO;
    ParticleSystem ps;
    ParticleSystemRenderer psr;
    float curRate;
    float nightTimer;
    bool nightValue;

    void Start()
    {
        Build();
    }

    [ContextMenu("Rebuild Fireflies")]
    public void Rebuild()
    {
        if (emitterGO != null) Destroy(emitterGO);
        Build();
    }

    void Build()
    {
        float ts = FarmMapGenerator.Instance != null ? FarmMapGenerator.Instance.tileSize : 1f;
        Camera cam = Camera.main;
        Transform parent = cam != null ? cam.transform : transform;
        emitterGO = new GameObject("FirefliesEmitter");
        emitterGO.transform.SetParent(parent, false);
        emitterGO.transform.localPosition = Vector3.zero;

        ps = emitterGO.AddComponent<ParticleSystem>();
        psr = emitterGO.GetComponent<ParticleSystemRenderer>();

        Texture2D tex = MakeGlowTexture(64);
        Shader shader = Shader.Find("Sprites/Default");
        Material mat = shader != null ? new Material(shader) : new Material(psr.sharedMaterial);
        mat.mainTexture = tex;
        psr.material = mat;
        psr.sortingOrder = 6; // trên tilemap và tán cây

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 12f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize * ts, maxSize * ts);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;
        Color c = fireflyColor * brightness;
        c.a = 1f;
        main.startColor = new ParticleSystem.MinMaxGradient(c);

        var emission = ps.emission;
        emission.rateOverTime = fireflyCount / 8f;
        curRate = fireflyCount / 8f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        UpdateEmissionBox(cam);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = new ParticleSystem.MinMaxCurve(0.4f, 1f);
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.4f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.3f),
                new GradientAlphaKey(0.9f, 0.7f),
                new GradientAlphaKey(0f, 1f) }
        );
        col.color = new ParticleSystem.MinMaxGradient(g);

        ps.Play();
        Debug.Log($"[FarmFireflies] đã tạo {emitterGO.name}");
    }

    void OnValidate()
    {
        if (ps == null || !Application.isPlaying) return;
        float ts = FarmMapGenerator.Instance != null ? FarmMapGenerator.Instance.tileSize : 1f;
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize * ts, maxSize * ts);
        Color c = fireflyColor * brightness;
        c.a = 1f;
        main.startColor = new ParticleSystem.MinMaxGradient(c);
    }

    void Update()
    {
        if (ps == null) return;
        if (nightOnly)
        {
            float target = IsNight() ? fireflyCount / 8f : 0f;
            curRate = Mathf.MoveTowards(curRate, target, Time.deltaTime * 5f);
            var emission = ps.emission;
            emission.rateOverTime = curRate;
        }
    }

    void UpdateEmissionBox(Camera cam)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || ps == null) return;
        float h = cam.orthographicSize * 2f;
        float w = h * cam.aspect;
        var shape = ps.shape;
        shape.scale = new Vector3(w * 1.2f, h * 1.2f, 1f);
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

    Texture2D MakeGlowTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = Mathf.Pow(a, 2.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }
}
