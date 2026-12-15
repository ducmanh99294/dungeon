// CloudShadows.cs — bóng mây lớn trôi chậm trên map, phủ tối nhẹ cả cây/player.
// Gắn vào 1 GameObject trống (hoặc để FarmMapGenerator tự tạo).
// v56: mỗi đám mây là 1 blob mềm vẽ ngẫu nhiên bằng code (không dùng sprite/tile);
// v58: gắn lại ô cloudSprite (để trống = blob ngẫu nhiên, gán = dùng sprite riêng, giữ tỉ lệ gốc).
// v59: sprite riêng vẽ theo tỉ lệ gốc như cây/đá + random cỡ/lật ngang mỗi đám (không ép theo cloudSize).
// v60: thêm cloudTileScale (nhân vào tile riêng, chỉnh live; 1 = đúng gốc).
// v61: list tile mây (mỗi đám chọn ngẫu nhiên 1 tile); sprite đơn còn lại làm fallback.
// v62: tile riêng phóng theo cloudSize như blob cũ (không còn kích thước gốc).
// hình blob hơi méo ngẫu nhiên nên mỗi đám khác nhau, nhưng luôn là 1 khối liền.
// v54: thông số chỉnh lúc Play áp dụng ngay.
using UnityEngine;
using System.Collections.Generic;

public class CloudShadows : MonoBehaviour
{
    [Header("Bóng mây")]
    public int cloudCount = 3;
    public float cloudSize = 30f;
    public float driftSpeed = 0.5f;
    public Vector2 windDirection = new Vector2(1f, 0.25f);
    public float maxAlpha = 0.32f;
    public Color shadowTint = new Color(0.1f, 0.1f, 0.15f);
    public int cloudOrder = 10;
    [Tooltip("Danh sách tile mây — mỗi đám chọn ngẫu nhiên 1 tile trong list (ưu tiên hơn sprite đơn bên dưới)")]
    public Sprite[] cloudTiles;
    [Tooltip("Sprite mây đơn (dùng khi list trống) — để trống cả 2 thì code tự vẽ blob ngẫu nhiên")]
    public Sprite cloudSprite;
    [Tooltip("Tỉ lệ cỡ tile mây so với cloudSize (1 = đúng cloudSize, 2 = gấp đôi; chỉ áp dụng khi gán tile riêng)")]
    public float cloudTileScale = 1f;

    class Cloud
    {
        public Transform t;
        public float speedFactor;
        public float scaleFactor;
        public bool useTile;
    }

    List<Cloud> clouds = new List<Cloud>();
    float mapW, mapH;
    // Giá trị đã áp dụng lần cuối (để phát hiện user chỉnh Inspector lúc Play)
    int cacheCount;
    float cacheSize, cacheAlpha;
    Color cacheTint;
    int cacheOrder;
    Sprite cacheSprite;
    Sprite[] cacheTiles;
    int cacheTilesLength;
    float cacheTileScale;
    bool cacheInit;

    void Start()
    {
        var fm = FarmMapGenerator.Instance;
        float ts = fm != null ? fm.tileSize : 1f;
        mapW = (fm != null ? fm.MapWidth : 128) * ts;
        mapH = (fm != null ? fm.MapHeight : 128) * ts;
        CreateClouds();
        SaveCache();
    }

    // Chọn tile mây: ưu tiên list (ngẫu nhiên 1 tile), sau đó sprite đơn, cuối cùng blob code (null)
    Sprite PickCloudSprite()
    {
        if (cloudTiles != null)
        {
            for (int a = 0; a < cloudTiles.Length; a++)
            {
                Sprite s = cloudTiles[Random.Range(0, cloudTiles.Length)];
                if (s != null) return s;
            }
        }
        if (cloudSprite != null) return cloudSprite;
        return null;
    }

    void CreateClouds()
    {
        for (int i = 0; i < cloudCount; i++)
        {
            var go = new GameObject("CloudShadow");
            var sr = go.AddComponent<SpriteRenderer>();
            Sprite picked = PickCloudSprite();
            bool useTile = picked != null;
            sr.sprite = useTile ? picked : MakeCloudSprite();
            if (useTile) sr.flipX = Random.Range(0, 2) == 0;
            sr.color = new Color(shadowTint.r, shadowTint.g, shadowTint.b, maxAlpha);
            sr.sortingOrder = cloudOrder;
            float r = Random.Range(0.8f, 1.4f);
            go.transform.position = new Vector3(Random.Range(0, mapW), Random.Range(0, mapH), 0);
            // Tile riêng: phóng theo cloudSize như blob cũ (scale đều = cloudSize x r x cloudTileScale, giữ tỉ lệ gốc)
            // Blob code: theo cloudSize, dẹt ngang x1.8
            float sx = useTile ? cloudSize * r * cloudTileScale : cloudSize * 1.8f * r;
            float sy = useTile ? cloudSize * r * cloudTileScale : cloudSize * r;
            go.transform.localScale = new Vector3(sx, sy, 1f);
            go.transform.SetParent(transform, true);
            clouds.Add(new Cloud { t = go.transform, speedFactor = Random.Range(0.7f, 1.3f), scaleFactor = r, useTile = useTile });
        }
    }

    void SaveCache()
    {
        cacheCount = cloudCount;
        cacheSize = cloudSize;
        cacheAlpha = maxAlpha;
        cacheTint = shadowTint;
        cacheOrder = cloudOrder;
        cacheSprite = cloudSprite;
        cacheTiles = cloudTiles;
        cacheTilesLength = cloudTiles != null ? cloudTiles.Length : 0;
        cacheTileScale = cloudTileScale;
        cacheInit = true;
    }

    void RebuildClouds()
    {
        foreach (var c in clouds) Destroy(c.t.gameObject);
        clouds.Clear();
        CreateClouds();
        SaveCache();
    }

    void ApplyCloudStyle()
    {
        foreach (var c in clouds)
        {
            var sr = c.t.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = new Color(shadowTint.r, shadowTint.g, shadowTint.b, maxAlpha);
                sr.sortingOrder = cloudOrder;
            }
            float sx = c.useTile ? cloudSize * c.scaleFactor * cloudTileScale : cloudSize * 1.8f * c.scaleFactor;
            float sy = c.useTile ? cloudSize * c.scaleFactor * cloudTileScale : cloudSize * c.scaleFactor;
            c.t.localScale = new Vector3(sx, sy, 1f);
        }
        SaveCache();
    }

    void Update()
    {
        // Tốc độ + hướng gió đọc trực tiếp mỗi frame nên chỉnh là trôi khác ngay
        Vector2 wind = windDirection.normalized;
        // Số lượng đổi -> tạo lại; cỡ/màu/đậm/order đổi -> sửa đám mây sẵn có (giữ vị trí)
        if (!cacheInit) SaveCache();
        else if (cloudCount != cacheCount || cloudSprite != cacheSprite || cloudTiles != cacheTiles || (cloudTiles != null && cloudTiles.Length != cacheTilesLength)) RebuildClouds();
        else if (cloudSize != cacheSize || maxAlpha != cacheAlpha || shadowTint != cacheTint || cloudOrder != cacheOrder || cloudTileScale != cacheTileScale) ApplyCloudStyle();

        float mx = cloudSize * 1.8f;
        foreach (var c in clouds)
        {
            c.t.position += new Vector3(wind.x, wind.y, 0) * driftSpeed * c.speedFactor * Time.deltaTime;
            Vector3 pos = c.t.position;
            if (pos.x < -mx) pos.x = mapW + mx;
            else if (pos.x > mapW + mx) pos.x = -mx;
            if (pos.y < -cloudSize) pos.y = mapH + cloudSize;
            else if (pos.y > mapH + cloudSize) pos.y = -cloudSize;
            c.t.position = pos;
        }
    }

    // Blob mềm ngẫu nhiên: hình tròn méo theo góc (mỗi đám 1 pha ngẫu nhiên).
    // Bán kính theo góc luôn > 0 nên blob luôn là 1 khối liền, không tách mảnh.
    // Texture 128x128, ppu 128 -> 1 unit; scale x1.8 để mây dẹt ngang như trước.
    Sprite MakeCloudSprite()
    {
        int size = 128;
        float p1 = Random.Range(0f, Mathf.PI * 2f);
        float p2 = Random.Range(0f, Mathf.PI * 2f);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float th = Mathf.Atan2(dy, dx);
                float rad = 0.75f * (1f + 0.22f * Mathf.Sin(3f * th + p1) + 0.12f * Mathf.Sin(7f * th + p2));
                float t = Mathf.Clamp01(1f - d / rad);
                pixels[y * size + x] = new Color(1f, 1f, 1f, t * t);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f);
    }
}
