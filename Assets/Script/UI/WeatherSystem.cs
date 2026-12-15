// WeatherSystem.cs — gắn vào WeatherSystem object
// v3 (28/11/2026): mưa/tuyết/sương FOLLOW CAMERA (mặc định) — chỉ phát quanh vùng camera thấy,
//   đỡ tốn hạt hơn kiểu khớp kín map (v2). Tắt ô Follow Camera để dùng lại kiểu khớp map (v2).
//   - Mưa/tuyết: dải ngang rộng bằng màn hình + margin, ngay trên mép trên màn hình, hạt rơi xuống.
//   - Sương: hộp phủ kín màn hình + margin, tâm ở giữa camera, hạt trôi ngang ở mặt đất.
//   - Chạy trong LateUpdate (sau khi camera đã di chuyển) để emitter không trễ 1 frame.
//   - Giữ sửa của v2: case Fog có Play() fogParticle (trước đây sương hạt chưa bao giờ chạy).
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum WeatherType { None, Rain, Snow, Fog, Storm }
public enum Season { Spring, Summer, Autumn, Winter }

public class WeatherSystem : MonoBehaviour
{
    public static WeatherSystem Instance;

    [Header("References")]
    public ParticleSystem rainParticle;
    public ParticleSystem snowParticle;
    public ParticleSystem fogParticle;
    public Image fogOverlay;

    [Header("Weather Text")]
    public TMP_Text weatherText;
    public float notifyDuration = 2f;   // hiện bao lâu
    public float fadeDuration = 0.5f; // fade out bao lâu

    [Header("Weather Settings")]
    public float minWeatherDuration = 60f;  // thời gian thời tiết tối thiểu (giây)
    public float maxWeatherDuration = 180f; // tối đa

    [Header("Rain Overlay")]
    public Color rainOverlayColor = new Color(0.1f, 0.1f, 0.2f, 0.2f); // tối nhẹ khi mưa
    public Color lightFogColor = new Color(0.8f, 0.8f, 0.8f, 0.3f);
    public Color heavyFogColor = new Color(0.6f, 0.6f, 0.7f, 0.5f);

    [Header("Follow camera (mưa/tuyết/sương đi theo camera)")]
    public bool followCamera = true; // bật: hạt chỉ phát quanh vùng camera thấy; tắt: khớp kín map như v2
    public Camera targetCamera; // kéo Main Camera vào (để trống thì tự lấy Camera.main)
    public float viewMargin = 5f; // hộp phát rộng hơn tầm nhìn bao nhiêu (để hạt không hiện đột ngột ở mép màn hình)
    public float rainHeightAboveView = 5f; // mưa/tuyết bắt đầu rơi cao hơn mép trên màn hình bao nhiêu

    [Header("Khớp kích thước map (chỉ dùng khi TẮT Follow Camera)")]
    public FarmMapGenerator mapGenerator; // kéo object FarmMapGenerator vào (để trống thì tự lấy FarmMapGenerator.Instance)

    // State
    private WeatherType currentWeather = WeatherType.None;
    private Season currentSeason = Season.Spring;
    private float weatherTimer = 0f;
    private Coroutine notifyRoutine;
    private bool weatherFitted; // đã khớp vùng phát theo map chưa (chỉ dùng khi tắt Follow Camera)
    private bool followStarted; // đã log lần đầu follow camera chưa
    private bool followWarned; // đã cảnh báo thiếu camera/particle chưa (log 1 lần, không spam)
    private Vector3 lastRainBox; // kích thước hộp mưa lần cuối đã set (chỉ set lại khi đổi)
    private Vector3 lastSnowBox; // kích thước hộp tuyết lần cuối đã set (mưa/tuyết KHÔNG dùng chung cache — dùng chung thì cái sau sẽ bỏ qua, không được set shape)
    private Vector3 lastFogBox; // kích thước hộp sương lần cuối đã set

    // Weather names
    static readonly string[] weatherNames =
    {
        "", "🌧 Mưa", "❄ Tuyết", "🌫 Sương mù", "⛈ Bão"
    };

    [System.Serializable]
    public class SeasonWeatherChance
    {
        public string seasonName;
        [Range(0f, 1f)] public float chanceNone;
        [Range(0f, 1f)] public float chanceRain;
        [Range(0f, 1f)] public float chanceSnow;
        [Range(0f, 1f)] public float chanceFog;
        [Range(0f, 1f)] public float chanceStorm;
    }

    [Header("Season Weather Chances")]
    public SeasonWeatherChance[] seasonChances = new SeasonWeatherChance[]
    {
        new SeasonWeatherChance { seasonName="Spring", chanceNone=0.3f, chanceRain=0.4f, chanceSnow=0f,   chanceFog=0.3f, chanceStorm=0f   },
        new SeasonWeatherChance { seasonName="Summer", chanceNone=0.5f, chanceRain=0.3f, chanceSnow=0f,   chanceFog=0f,   chanceStorm=0.2f },
        new SeasonWeatherChance { seasonName="Autumn", chanceNone=0.3f, chanceRain=0.3f, chanceSnow=0f,   chanceFog=0.4f, chanceStorm=0f   },
        new SeasonWeatherChance { seasonName="Winter", chanceNone=0.3f, chanceRain=0f,   chanceSnow=0.5f, chanceFog=0f,   chanceStorm=0.2f },
    };

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        if (weatherText != null)
        {
            weatherText.alpha = 0f;
            weatherText.gameObject.SetActive(false);
        }

        // Lắng nghe ngày mới để đổi mùa
        if (DayNightSystem.Instance != null)
            DayNightSystem.Instance.OnNewDay += OnNewDay;

        // Random thời tiết đầu game
        ChangeWeather(GetRandomWeather());
    }

    void Update()
    {
        weatherTimer -= Time.deltaTime;
        if (weatherTimer <= 0f)
            ChangeWeather(GetRandomWeather());

        // Chỉ dùng khi TẮT Follow Camera: chờ map gen xong rồi khớp vùng phát kín map 1 lần
        if (!followCamera && !weatherFitted) TryFitWeatherToMap();
    }

    void LateUpdate()
    {
        // Chạy sau khi camera đã di chuyển trong frame này để emitter không trễ 1 frame
        if (followCamera) FollowCamera();
    }

    // Mưa/tuyết/sương đi theo camera: hộp phát tính từ tầm nhìn camera (orthographic) + margin.
    // Hạt dùng Simulation Space = World nên khi camera di chuyển, hạt cũ ở lại chỗ cũ (không bị
    // kéo theo), hạt mới phát ở vị trí mới — mưa không "dính" vào màn hình.
    void FollowCamera()
    {
        if (targetCamera == null) targetCamera = Camera.main; // camera có tag MainCamera
        if (targetCamera == null)
        {
            if (!followWarned)
            {
                followWarned = true;
                Debug.LogWarning("[Weather] Không tìm thấy camera — kéo Main Camera vào ô Target Camera trên WeatherSystem (hoặc gắn tag MainCamera cho camera).");
            }
            return;
        }

        float viewH = targetCamera.orthographicSize * 2f; // chiều cao màn hình (unit)
        float viewW = viewH * targetCamera.aspect; // chiều rộng màn hình (unit)
        Vector3 cam = targetCamera.transform.position;

        // Mưa/tuyết: dải ngang rộng bằng màn hình + margin, ngay trên mép trên màn hình
        Vector3 stripPos = new Vector3(cam.x, cam.y + viewH * 0.5f + rainHeightAboveView, 0f);
        Vector3 stripBox = new Vector3(viewW + viewMargin * 2f, 1f, 1f);
        FollowParticle(rainParticle, stripPos, stripBox, ref lastRainBox, "Mưa");
        FollowParticle(snowParticle, stripPos, stripBox, ref lastSnowBox, "Tuyết");

        // Sương: hộp phủ kín màn hình + margin, tâm ở giữa camera
        FollowParticle(fogParticle, new Vector3(cam.x, cam.y, 0f),
            new Vector3(viewW + viewMargin * 2f, viewH + viewMargin * 2f, 1f), ref lastFogBox, "Sương");

        if (!followStarted)
        {
            followStarted = true;
            Debug.Log($"[Weather] Mưa/tuyết/sương đang follow camera (màn hình {viewW:F0}x{viewH:F0}, margin {viewMargin})");
        }
    }

    // Di chuyển emitter theo camera mỗi frame. Chỉ chỉnh shape khi kích thước hộp đổi
    // (zoom/aspect đổi), và không log mỗi frame để khỏi spam Console.
    void FollowParticle(ParticleSystem ps, Vector3 position, Vector3 boxSize, ref Vector3 lastBox, string label)
    {
        if (ps == null)
        {
            if (!followWarned)
            {
                followWarned = true;
                Debug.LogWarning($"[Weather] {label}: ô particle đang trống — kéo đúng component ParticleSystem (không phải ParticleSystemRenderer) vào ô tương ứng trên WeatherSystem.");
            }
            return;
        }
        ps.transform.position = position;
        if (lastBox != boxSize)
        {
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box; // hộp chữ nhật mới khớp được màn hình chữ nhật
            shape.scale = boxSize; // Box: scale = kích thước hộp phát
            lastBox = boxSize;
        }
    }

    // Chờ tới khi map gen xong rồi khớp vùng phát 1 lần. Chỉ dùng khi TẮT Follow Camera.
    void TryFitWeatherToMap()
    {
        var gen = mapGenerator != null ? mapGenerator : FarmMapGenerator.Instance;
        if (gen == null) return;          // chưa có FarmMapGenerator, chờ frame sau
        if (!gen.IsGenerated) return;     // map chưa gen xong (tileSize còn chưa đồng bộ), chờ frame sau
        FitWeatherToMap(gen);
        weatherFitted = true;
    }

    // Đặt emitter + hộp phát của 3 particle phủ kín map.
    // Map chạy từ (0,0) tới (worldW, worldH), tâm ở giữa. Mưa/tuyết rơi từ trên đỉnh map xuống,
    // sương trôi ngang ở mặt đất nên hộp sương phủ kín cả map.
    public void FitWeatherToMap(FarmMapGenerator gen)
    {
        float worldW = gen.MapWidth * gen.tileSize;   // 128 ô x 2 = 256
        float worldH = gen.MapHeight * gen.tileSize;  // 256
        Vector3 center = new Vector3(worldW * 0.5f, worldH * 0.5f, 0f);

        FitParticle(rainParticle, new Vector3(center.x, worldH + 5f, 0f),
            new Vector3(worldW, 1f, 1f), "Mưa");
        FitParticle(snowParticle, new Vector3(center.x, worldH + 5f, 0f),
            new Vector3(worldW, 1f, 1f), "Tuyết");
        FitParticle(fogParticle, center,
            new Vector3(worldW, worldH, 1f), "Sương");

        Debug.Log($"[Weather] Mưa/tuyết/sương đã khớp map {worldW}x{worldH} (tâm {center.x},{center.y})");
    }

    void FitParticle(ParticleSystem ps, Vector3 position, Vector3 boxSize, string label)
    {
        if (ps == null)
        {
            Debug.LogWarning($"[Weather] {label}: ô particle đang trống — kéo đúng component ParticleSystem (không phải ParticleSystemRenderer) vào ô tương ứng trên WeatherSystem.");
            return;
        }
        ps.transform.position = position;
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // hạt không đi theo emitter nếu object di chuyển
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box; // hộp chữ nhật mới khớp được map chữ nhật
        shape.scale = boxSize; // Box: scale = kích thước hộp phát
        Debug.Log($"[Weather] {label}: emitter tại ({position.x:F0},{position.y:F0}), hộp {boxSize.x:F0}x{boxSize.y:F0}");
    }

    void OnNewDay(int day)
    {
        // Đổi mùa mỗi 7 ngày
        currentSeason = (Season)(((day - 1) / 7) % 4);
        Debug.Log($"[Weather] Mùa: {currentSeason}");
    }

    WeatherType GetRandomWeather()
    {
        var s = seasonChances[(int)currentSeason];
        float[] chances = { s.chanceNone, s.chanceRain, s.chanceSnow, s.chanceFog, s.chanceStorm };

        float roll = Random.value;
        float cumulative = 0f;
        for (int i = 0; i < chances.Length; i++)
        {
            cumulative += chances[i];
            if (roll <= cumulative) return (WeatherType)i;
        }
        return WeatherType.None;
    }

    public void ChangeWeather(WeatherType newWeather)
    {
        currentWeather = newWeather;
        weatherTimer = Random.Range(minWeatherDuration, maxWeatherDuration);

        // Tắt tất cả
        StopAllWeatherEffects();

        // Bật effect tương ứng
        switch (newWeather)
        {
            case WeatherType.Rain:
                if (rainParticle != null) rainParticle.Play();
                SetFog(rainOverlayColor); // tối nhẹ khi mưa
                break;

            case WeatherType.Snow:
                if (snowParticle != null) snowParticle.Play();
                SetFog(Color.clear);
                break;

            case WeatherType.Fog:
                if (fogParticle != null) fogParticle.Play(); // v2: trước đây sương hạt chưa bao giờ được bật, chỉ có overlay đổi màu
                SetFog(lightFogColor);
                break;

            case WeatherType.Storm:
                if (rainParticle != null)
                {
                    var emission = rainParticle.emission;
                    emission.rateOverTime = 300f; // mưa nhiều hơn
                    rainParticle.Play();
                }
                SetFog(heavyFogColor);
                break;

            case WeatherType.None:
                SetFog(Color.clear);
                break;
        }

        // Bật/tắt lightning
        bool hasLightning = newWeather == WeatherType.Rain || newWeather == WeatherType.Storm;
        LightningSystem.Instance?.SetActive(hasLightning);
        ShowWeatherNotify(weatherNames[(int)newWeather]);

        Debug.Log($"[Weather] Thời tiết: {newWeather} | Mùa: {currentSeason} | Kéo dài: {weatherTimer:F0}s");
    }

    void StopAllWeatherEffects()
    {
        if (rainParticle != null)
        {
            var emission = rainParticle.emission;
            emission.rateOverTime = 100f;
            rainParticle.Stop();
        }
        if (snowParticle != null) snowParticle.Stop();
        if (fogParticle != null) fogParticle.Stop();
    }

    void SetFog(Color color)
    {
        if (fogOverlay != null)
            fogOverlay.color = color;
    }

    void ShowWeatherNotify(string msg)
    {
        if (weatherText == null) return;
        if (notifyRoutine != null) StopCoroutine(notifyRoutine);
        notifyRoutine = StartCoroutine(NotifyRoutine(msg));
    }

    IEnumerator NotifyRoutine(string msg)
    {
        weatherText.text = msg;
        weatherText.alpha = 1f;
        weatherText.gameObject.SetActive(true);

        // Hiện trong notifyDuration giây
        yield return new WaitForSeconds(notifyDuration);

        // Fade out
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            weatherText.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
            yield return null;
        }

        weatherText.alpha = 0f;
        weatherText.gameObject.SetActive(false);
    }

    public WeatherType CurrentWeather => currentWeather;
    public Season CurrentSeason => currentSeason;
}
