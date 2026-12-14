using UnityEngine;

internal static class RhythmFeedback
{
    private const string SoundKey = "GB_HitSoundEnabled";
    private static AudioClip hitSound;
    internal static bool HitSoundEnabled
    {
        get => PlayerPrefs.GetInt(SoundKey, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(SoundKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    internal static AudioSource CreateSoundSource(GameObject owner)
    {
        AudioSource audio = owner.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        EnsureHitSound();
        return audio;
    }

    internal static void PlayHit(AudioSource audio, JudgeResult result)
    {
        if (audio == null || result == JudgeResult.Miss || !HitSoundEnabled)
            return;
        audio.PlayOneShot(hitSound, GamePreferences.EffectsVolume * (result == JudgeResult.Bad ? 0.10f : 0.15f));
    }

    private static void EnsureHitSound()
    {
        if (hitSound != null)
            return;
        const int sampleRate = 44100;
        float[] samples = new float[1852];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Min(t * 1300f, 1f) * Mathf.Exp(-t * 103f) * (1f - i / (float)samples.Length);
            samples[i] = envelope * (0.52f * Mathf.Sin(t * 2f * Mathf.PI * 970f) +
                0.22f * Mathf.Sin(t * 2f * Mathf.PI * 1760f));
        }
        hitSound = AudioClip.Create("Gravity Beat Tap", samples.Length, 1, sampleRate, false);
        hitSound.hideFlags = HideFlags.DontSave;
        hitSound.SetData(samples, 0);
    }

    internal static Color WeightColor(WeightType weight)
    {
        switch (weight)
        {
            case WeightType.Heavy: return new Color32(255, 161, 91, 255);
            case WeightType.Light: return new Color32(108, 236, 188, 255);
            case WeightType.Stabilize: return new Color32(255, 222, 119, 255);
            default: return new Color32(116, 207, 255, 255);
        }
    }

    internal static Color JudgeColor(JudgeResult result)
    {
        switch (result)
        {
            case JudgeResult.Perfect: return new Color32(137, 233, 255, 255);
            case JudgeResult.Good: return new Color32(154, 242, 199, 255);
            case JudgeResult.Bad: return new Color32(255, 201, 127, 255);
            default: return new Color32(255, 123, 151, 255);
        }
    }

    internal static string TimingLabel(float delta)
    {
        int ms = Mathf.RoundToInt(delta * 1000f);
        if (Mathf.Abs(ms) < RhythmTiming.NearCenterMs)
            return "";
        return ms < 0 ? $"EARLY {Mathf.Abs(ms)} ms" : $"LATE {ms} ms";
    }
}
