using UnityEngine;

internal static class NoteScrollSpeed
{
    internal const float Min = 4f;
    internal const float Max = 48f;
    internal const float Default = 8f;
    internal const float FastestTravelTime = 0.20f;
    private const string Key = "GB_NoteSpeed";

    internal static float Read() => Clamp(PlayerPrefs.GetFloat(Key, Default));

    internal static float Clamp(float value) =>
        float.IsNaN(value) ? Default : Mathf.Clamp(value, Min, Max);

    internal static void Save(float value)
    {
        PlayerPrefs.SetFloat(Key, Clamp(value));
        PlayerPrefs.Save();
    }

    internal static float TravelTime(float speed)
    {
        if (speed <= 12f)
            return Mathf.Lerp(3.2f, 1f, Mathf.InverseLerp(Min, 12f, speed));
        if (speed <= 24f)
            return Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(12f, 24f, speed));
        return Mathf.Lerp(0.55f, FastestTravelTime, Mathf.InverseLerp(24f, Max, speed));
    }

    internal static float FromTravelTime(float time)
    {
        if (time >= 1f)
            return Mathf.Lerp(Min, 12f, Mathf.InverseLerp(3.2f, 1f, time));
        if (time >= 0.55f)
            return Mathf.Lerp(12f, 24f, Mathf.InverseLerp(1f, 0.55f, time));
        return Mathf.Lerp(24f, Max, Mathf.InverseLerp(0.55f, FastestTravelTime, time));
    }

    internal static string Label(float speed) => $"{speed:F1}  ·  {TravelTime(speed):F2} 秒";
}
