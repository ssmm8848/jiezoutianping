using UnityEngine;

internal static class GamePreferences
{
    private const string MasterKey = "GB_MasterVolume";
    private const string MusicKey = "GB_MusicVolume";
    private const string EffectsKey = "GB_EffectsVolume";
    private const string FpsKey = "GB_FrameRate";
    private const string SyncKey = "GB_VSync";
    private const string FpsCounterKey = "GB_ShowFPS";
    private const string WidthKey = "GB_DisplayWidth";
    private const string HeightKey = "GB_DisplayHeight";
    private const string ModeKey = "GB_FullScreenMode";

    internal static float MasterVolume => ReadVolume(MasterKey);
    internal static float MusicVolume => ReadVolume(MusicKey);
    internal static float EffectsVolume => ReadVolume(EffectsKey);
    internal static int FrameRate => PlayerPrefs.GetInt(FpsKey, -1);
    internal static bool VSync => PlayerPrefs.GetInt(SyncKey, QualitySettings.vSyncCount > 0 ? 1 : 0) != 0;
    internal static bool ShowFps => PlayerPrefs.GetInt(FpsCounterKey, 0) != 0;
    internal static FullScreenMode WindowMode => (FullScreenMode)PlayerPrefs.GetInt(ModeKey, (int)Screen.fullScreenMode);
    internal static Vector2Int Resolution => new Vector2Int(
        PlayerPrefs.GetInt(WidthKey, Screen.width), PlayerPrefs.GetInt(HeightKey, Screen.height));

    internal static bool CanChangeDisplay
    {
        get
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    private static float ReadVolume(string key)
    {
        float value = PlayerPrefs.GetFloat(key, 1f);
        return float.IsNaN(value) ? 1f : Mathf.Clamp01(value);
    }

    internal static void SetMaster(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(MasterKey, value);
    }

    internal static void SetMusic(float value) => PlayerPrefs.SetFloat(MusicKey, value);
    internal static void SetEffects(float value) => PlayerPrefs.SetFloat(EffectsKey, value);

    internal static void SetFrameRate(int value)
    {
        PlayerPrefs.SetInt(FpsKey, value);
        ApplyFrameSettings();
        PlayerPrefs.Save();
    }

    internal static void SetVSync(bool value)
    {
        PlayerPrefs.SetInt(SyncKey, value ? 1 : 0);
        ApplyFrameSettings();
        PlayerPrefs.Save();
    }

    internal static void SetShowFps(bool value)
    {
        PlayerPrefs.SetInt(FpsCounterKey, value ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal static void SetDisplay(Vector2Int size, FullScreenMode mode)
    {
        if (!CanChangeDisplay || size.x <= 0 || size.y <= 0)
            return;
        Screen.SetResolution(size.x, size.y, mode);
        PlayerPrefs.SetInt(WidthKey, size.x);
        PlayerPrefs.SetInt(HeightKey, size.y);
        PlayerPrefs.SetInt(ModeKey, (int)mode);
        PlayerPrefs.Save();
    }

    private static void ApplyFrameSettings()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if (PlayerPrefs.HasKey(SyncKey))
            QualitySettings.vSyncCount = VSync ? 1 : 0;
#endif
        if (PlayerPrefs.HasKey(FpsKey))
            Application.targetFrameRate = FrameRate;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        AudioListener.volume = MasterVolume;
        ApplyFrameSettings();
        if (CanChangeDisplay && PlayerPrefs.HasKey(ModeKey))
        {
            Vector2Int size = Resolution;
            if (size.x > 0 && size.y > 0)
                Screen.SetResolution(size.x, size.y, WindowMode);
        }
        var counter = new GameObject("FPS Counter");
        Object.DontDestroyOnLoad(counter);
        counter.AddComponent<FrameRateDisplay>();
    }
}
