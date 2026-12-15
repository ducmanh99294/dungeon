// LakeEffects.cs — gợn sóng lan trên mặt hồ + bọt mép bờ + lấp lánh.
// Gắn vào 1 GameObject trống (hoặc để FarmMapGenerator tự tạo).
// Kéo WaterTilemap vào (FarmMapGenerator tự gán khi tạo).
using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

public class LakeEffects : MonoBehaviour
{
    [Header("Hồ")]
    public Tilemap waterTilemap;
    public float rippleInterval = 0.8f;
    public float rippleMaxSize = 2.5f;
    public float rippleLife = 1.5f;
    public int foamCount = 30;
    public int sparkleCount = 20;
    public int effectOrder = 6;

    List<Vector3> waterCells = new List<Vector3>();
    List<Vector3> shoreCells = new List<Vector3>();

    class Dot
    {
        public SpriteRenderer sr;
        public float phase;
        public float speed;
        public float baseAlpha;
    }
    class Ripple
    {
        public GameObject go;
        public SpriteRenderer sr;
        public float age;
    }

    List<Dot> foamDots = new List<Dot>();
    List<Dot> sparkleDots = new List<Dot>();
    List<Ripple> ripples = new List<Ripple>();
    Sprite ringSprite;
    Sprite softSprite;
    Sprite starSprite;
    float rippleTimer;
    float retryTimer;
    float ts = 1f;

    void Start()
    {
        ts = FarmMapGenerator.Instance != null ? FarmMapGenerator.Instance.tileSize : 1f;
        ringSprite = MakeRingSprite();
        softSprite = MakeSoftSprite();
        starSprite = MakeStarSprite();
        // FarmMapGenerator đã gọi RefreshWater lúc tạo thì khỏi quét lại
        if (waterCells.Count == 0) RefreshWater();
    }

    // Quét lại ô nước + ô bờ từ tilemap (FarmMapGenerator gọi sau mỗi lần dựng map).
    public void RefreshWater()
    {
        if (waterTilemap == null && FarmMapGenerator.Instance != null)
            waterTilemap = FarmMapGenerator.Instance.WaterTilemap;
        if (waterTilemap == null) return;

        foreach (var d in foamDots) if (d.sr != null) Destroy(d.sr.gameObject);
        foreach (var d in sparkleDots) if (d.sr != null) Destroy(d.sr.gameObject);
        foreach (var r in ripples) if (r.go != null) Destroy(r.go);
        foamDots.Clear();
        sparkleDots.Clear();
        ripples.Clear();
        waterCells.Clear();
        shoreCells.Clear();

        var shoreSet = new HashSet<Vector3Int>();
        var bounds = waterTilemap.cellBounds;
        foreach (var cell in bounds.allPositionsWithin)
        {
            if (!waterTilemap.HasTile(cell)) continue;
            waterCells.Add(CellCenter(cell));
            foreach (var n in new Vector3Int[] {
                new Vector3Int(cell.x + 1, cell.y, 0), new Vector3Int(cell.x - 1, cell.y, 0),
                new Vector3Int(cell.x, cell.y + 1, 0), new Vector3Int(cell.x, cell.y - 1, 0) })
            {
                if (!waterTilemap.HasTile(n)) shoreSet.Add(n);
            }
        }
        foreach (var c in shoreSet) shoreCells.Add(CellCenter(c));

        for (int i = 0; i < foamCount && shoreCells.Count > 0; i++)
        {
            var go = new GameObject("Foam");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = softSprite;
            sr.color = new Color(1f, 1f, 1f, 0.3f);
            sr.sortingOrder = effectOrder;
            go.transform.position = shoreCells[Random.Range(0, shoreCells.Count)];
            go.transform.localScale = Vector3.one * Random.Range(0.4f, 0.7f) * ts;
            go.transform.SetParent(transform, true);
            foamDots.Add(new Dot { sr = sr, phase = Random.Range(0f, 6.28f), speed = Random.Range(1.5f, 3f), baseAlpha = 0.3f });
        }
        for (int i = 0; i < sparkleCount && waterCells.Count > 0; i++)
        {
            var go = new GameObject("Sparkle");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = starSprite;
            sr.color = new Color(1f, 1f, 1f, 0.8f);
            sr.sortingOrder = effectOrder;
            go.transform.position = waterCells[Random.Range(0, waterCells.Count)];
            go.transform.localScale = Vector3.one * Random.Range(0.25f, 0.45f) * ts;
            go.transform.SetParent(transform, true);
            sparkleDots.Add(new Dot { sr = sr, phase = Random.Range(0f, 6.28f), speed = Random.Range(2f, 4f), baseAlpha = 0.8f });
        }
        Debug.Log($"[LakeEffects] quét xong: {waterCells.Count} ô nước, {shoreCells.Count} ô bờ");
    }

    Vector3 CellCenter(Vector3Int cell)
    {
        Vector3 w = waterTilemap.CellToWorld(cell);
        w += new Vector3(waterTilemap.cellSize.x / 2f, waterTilemap.cellSize.y / 2f, 0);
        return w;
    }

    void Update()
    {
        if (waterCells.Count == 0)
        {
            retryTimer += Time.deltaTime;
            if (retryTimer > 2f) { retryTimer = 0f; RefreshWater(); }
            return;
        }
        rippleTimer += Time.deltaTime;
        if (rippleTimer >= rippleInterval)
        {
            rippleTimer = 0f;
            var go = new GameObject("Ripple");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ringSprite;
            sr.color = new Color(0.8f, 0.95f, 1f, 0.5f);
            sr.sortingOrder = effectOrder;
            go.transform.position = waterCells[Random.Range(0, waterCells.Count)];
            go.transform.localScale = Vector3.one * 0.3f * ts;
            go.transform.SetParent(transform, true);
            ripples.Add(new Ripple { go = go, sr = sr, age = 0f });
        }
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            var r = ripples[i];
            r.age += Time.deltaTime;
            float t = r.age / rippleLife;
            if (t >= 1f)
            {
                Destroy(r.go);
                ripples.RemoveAt(i);
                continue;
            }
            r.go.transform.localScale = Vector3.one * Mathf.Lerp(0.3f * ts, rippleMaxSize * ts, t);
            Color c = r.sr.color;
            c.a = 0.5f * (1f - t);
            r.sr.color = c;
        }
        foreach (var d in foamDots)
        {
            Color c = d.sr.color;
            c.a = d.baseAlpha * (0.6f + 0.4f * Mathf.Sin(Time.time * d.speed + d.phase));
            d.sr.color = c;
        }
        foreach (var d in sparkleDots)
        {
            float s = 0.5f + 0.5f * Mathf.Sin(Time.time * d.speed + d.phase);
            Color c = d.sr.color;
            c.a = s * s * d.baseAlpha;
            d.sr.color = c;
        }
    }

    Texture2D MakeRingTexture()
    {
        int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = (d > 0.75f && d <= 0.95f) ? 1f : 0f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    Texture2D MakeSoftTexture()
    {
        int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    Sprite MakeRingSprite()
    {
        var tex = MakeRingTexture();
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 64f);
    }

    Sprite MakeSoftSprite()
    {
        var tex = MakeSoftTexture();
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 32f);
    }

    Sprite MakeStarSprite()
    {
        int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - center) / center;
                float dy = Mathf.Abs(y - center) / center;
                float a = (dx + dy <= 0.7f) ? 1f : 0f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
    }
}
