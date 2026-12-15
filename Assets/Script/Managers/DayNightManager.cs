// DayNightManager.cs — gắn vào GameObject DontDestroyOnLoad (cùng object với NetworkManager).
// Nhận trạng thái ngày/đêm từ server, đổi ánh sáng + bắn event cho các system khác (farm, UI...).
// Mọi thông số visual chỉnh trong Inspector, không cần đụng code.
// Không có server thì tự chạy chu kỳ tại chỗ (localCycleWhenOffline) để test solo; có server thì server thắng.
using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[Serializable]
public class DayNightStateData
{
    public string phase;       // "day" | "night"
    public int cycle;
    public int totalCycles;
    public int timeLeftSec;
    public int dayDurationSec;
    public int nightDurationSec;
    public bool running;
}

public class DayNightManager : MonoBehaviour
{
    public static DayNightManager Instance;

    [Header("Ánh sáng ngày")]
    [Tooltip("Kéo Global Light 2D vào đây (để trống = tự tìm)")]
    public Light2D globalLight;
    public Color dayColor = new Color(1f, 0.96f, 0.88f);
    [Range(0f, 2f)] public float dayIntensity = 1f;

    [Header("Ánh sáng đêm")]
    public Color nightColor = new Color(0.35f, 0.45f, 0.75f);
    [Range(0f, 2f)] public float nightIntensity = 0.55f;

    [Header("Chuyển cảnh")]
    [Tooltip("Mất bao lâu để sáng/tối dần (giây)")]
    public float transitionDuration = 5f;

    [Header("Chạy offline (không có server)")]
    [Tooltip("Bật: nếu chưa nhận được trạng thái từ server thì tự chạy chu kỳ ngày/đêm tại chỗ (để test solo); có server thì server vẫn thắng")]
    public bool localCycleWhenOffline = true;
    [Tooltip("Độ dài ngày/đêm (giây) khi chạy tại chỗ — chỉnh nhỏ lại (ví dụ ngày 20s) để test đêm nhanh")]
    public int localDayDurationSec = 150;
    public int localNightDurationSec = 90;

    // State hiện tại (server-authoritative)
    public string CurrentPhase { get; private set; } = "day";
    public int Cycle { get; private set; } = 1;
    public int TotalCycles { get; private set; } = 6;
    public int TimeLeftSec { get; private set; } = 0;
    public int DayDurationSec { get; private set; } = 150;
    public int NightDurationSec { get; private set; } = 90;
    public bool IsRunning { get; private set; } = false;

    // Events cho các system khác
    public event Action<DayNightStateData> OnStateUpdated;
    public event Action<string> OnPhaseChanged; // "day" | "night"
    public event Action OnMatchEnded;

    Color targetColor;
    float targetIntensity;
    Color currentColor;
    float currentIntensity;
    bool subscribedToNetwork;
    bool gotServerUpdate;
    float localTimer;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else Destroy(gameObject);
    }

    void Start()
    {
        if (globalLight == null)
            globalLight = FindFirstObjectByType<Light2D>();

        currentColor = dayColor;
        currentIntensity = dayIntensity;
        targetColor = dayColor;
        targetIntensity = dayIntensity;

        TrySubscribeToNetwork();
    }

    void TrySubscribeToNetwork()
    {
        if (subscribedToNetwork) return;
        var nm = NetworkManager.Instance;
        if (nm == null) return;
        nm.OnDayNightUpdate += HandleStateUpdate;
        nm.OnDayNightPhaseChanged += HandlePhaseChanged;
        nm.OnMatchEnded += HandleMatchEnded;
        subscribedToNetwork = true;
    }

    void OnDestroy()
    {
        if (subscribedToNetwork && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnDayNightUpdate -= HandleStateUpdate;
            NetworkManager.Instance.OnDayNightPhaseChanged -= HandlePhaseChanged;
            NetworkManager.Instance.OnMatchEnded -= HandleMatchEnded;
        }
    }

    void Update()
    {
        // Tự đăng ký lại nếu NetworkManager xuất hiện sau (tránh lỡ mất event server)
        TrySubscribeToNetwork();
        // Chạy chu kỳ tại chỗ khi chưa có server (test solo): server tới là server thắng, chạy local không kết thúc match
        if (localCycleWhenOffline && !gotServerUpdate)
        {
            int dur = CurrentDuration();
            if (dur > 0)
            {
                localTimer += Time.deltaTime;
                TimeLeftSec = Mathf.Max(0, dur - Mathf.FloorToInt(localTimer));
                if (localTimer >= dur)
                {
                    localTimer = 0f;
                    SetPhaseLocal(IsDay() ? "night" : "day");
                }
            }
        }
        // Chuyển sáng/tối mượt
        if (globalLight != null)
        {
            float t = Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.01f, transitionDuration));
            currentColor = Color.Lerp(currentColor, targetColor, t);
            currentIntensity = Mathf.Lerp(currentIntensity, targetIntensity, t);
            globalLight.color = currentColor;
            globalLight.intensity = currentIntensity;
        }
    }

    // ── PUBLIC API (các system khác gọi) ──────────────────────────────

    public bool IsDay() => CurrentPhase == "day";
    public bool IsNight() => CurrentPhase == "night";

    public string GetTimeString()
    {
        int m = TimeLeftSec / 60;
        int s = TimeLeftSec % 60;
        return $"{m:00}:{s:00}";
    }

    // Độ dài phase đang chạy: local thì dùng localDay/NightDurationSec, có server thì dùng số server gửi
    int CurrentDuration()
    {
        if (localCycleWhenOffline && !gotServerUpdate)
            return IsDay() ? localDayDurationSec : localNightDurationSec;
        return IsDay() ? DayDurationSec : NightDurationSec;
    }

    // Đổi phase tại chỗ (chỉ dùng khi chạy local): đổi sáng/tối + banner + event như server
    void SetPhaseLocal(string phase)
    {
        string oldPhase = CurrentPhase;
        CurrentPhase = phase;
        IsRunning = true;
        if (phase == "day" && oldPhase == "night") Cycle++;
        if (phase == "day")
        {
            targetColor = dayColor;
            targetIntensity = dayIntensity;
        }
        else
        {
            targetColor = nightColor;
            targetIntensity = nightIntensity;
        }
        Debug.Log($"[DayNight] (local) Chuyển sang {(phase == "day" ? "NGÀY" : "ĐÊM")} — chu kỳ {Cycle}");
        var setup = FindFirstObjectByType<FarmGameSetup>();
        if (setup != null)
        {
            if (phase == "day")
                setup.ShowPhaseBanner($"☀ NGÀY {Cycle}", new Color(1f, 0.85f, 0.3f));
            else
                setup.ShowPhaseBanner($"🌙 ĐÊM {Cycle}", new Color(0.5f, 0.6f, 1f));
        }
        OnPhaseChanged?.Invoke(phase);
    }

    // Tiến trình phase hiện tại: 0 = mới bắt đầu, 1 = sắp chuyển phase (để vẽ đồng hồ)
    public float GetPhaseProgress()
    {
        int dur = CurrentDuration();
        if (dur <= 0) return 0f;
        return Mathf.Clamp01(1f - (float)TimeLeftSec / dur);
    }

    // ── SOCKET HANDLERS ───────────────────────────────────────────────

    void HandleStateUpdate(DayNightStateData data)
    {
        gotServerUpdate = true;
        CurrentPhase = data.phase;
        Cycle = data.cycle;
        TotalCycles = data.totalCycles;
        TimeLeftSec = data.timeLeftSec;
        if (data.dayDurationSec > 0) DayDurationSec = data.dayDurationSec;
        if (data.nightDurationSec > 0) NightDurationSec = data.nightDurationSec;
        IsRunning = data.running;
        OnStateUpdated?.Invoke(data);
    }

    void HandlePhaseChanged(DayNightStateData data)
    {
        HandleStateUpdate(data);
        if (data.phase == "day")
        {
            targetColor = dayColor;
            targetIntensity = dayIntensity;
        }
        else
        {
            targetColor = nightColor;
            targetIntensity = nightIntensity;
        }
        Debug.Log($"[DayNight] Chuyển sang {(data.phase == "day" ? "NGÀY" : "ĐÊM")} — chu kỳ {data.cycle}/{data.totalCycles}");
        var setup = FindFirstObjectByType<FarmGameSetup>();
        if (setup != null)
        {
            if (data.phase == "day")
                setup.ShowPhaseBanner($"☀ NGÀY {data.cycle}", new Color(1f, 0.85f, 0.3f));
            else
                setup.ShowPhaseBanner($"🌙 ĐÊM {data.cycle}", new Color(0.5f, 0.6f, 1f));
        }
        OnPhaseChanged?.Invoke(data.phase);
    }

    void HandleMatchEnded()
    {
        IsRunning = false;
        Debug.Log("[DayNight] Match kết thúc!");
        OnMatchEnded?.Invoke();
    }
}
