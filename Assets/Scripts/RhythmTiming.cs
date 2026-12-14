using System;
using UnityEngine;

internal static class RhythmTiming
{
    internal const float MinOffsetMs = -200f;
    internal const float MaxOffsetMs = 200f;
    internal const int NearCenterMs = 8;
    internal const string OffsetKey = "GB_InputOffsetMs";

    internal static float ReadOffset() => ClampOffset(PlayerPrefs.GetFloat(OffsetKey, 0f));

    internal static float ClampOffset(float milliseconds)
    {
        return float.IsNaN(milliseconds) || float.IsInfinity(milliseconds)
            ? 0f : Mathf.Clamp(milliseconds, MinOffsetMs, MaxOffsetMs);
    }

    internal static void SaveOffset(float milliseconds)
    {
        PlayerPrefs.SetFloat(OffsetKey, ClampOffset(milliseconds));
        PlayerPrefs.Save();
    }

    internal static string FormatOffset(float milliseconds)
    {
        int rounded = Mathf.RoundToInt(milliseconds);
        return $"{rounded:+0;-0;0} ms";
    }

    internal static float Median(float[] samples)
    {
        Array.Sort(samples);
        int middle = samples.Length / 2;
        return samples.Length % 2 == 0 ? (samples[middle - 1] + samples[middle]) * 0.5f : samples[middle];
    }
}

internal sealed class TimingDistribution
{
    internal const int BinCount = 13;
    internal const int CenterBin = BinCount / 2;
    internal const int BinWidthMs = 25;
    private readonly int[] bins = new int[BinCount];
    private double sum;

    internal int Early { get; private set; }
    internal int Centered { get; private set; }
    internal int Late { get; private set; }
    internal int Count => Early + Centered + Late;
    internal float Mean => Count == 0 ? 0f : (float)(sum / Count);
    internal int GetBin(int index) => bins[index];

    internal void Record(float seconds)
    {
        if (float.IsNaN(seconds) || float.IsInfinity(seconds))
            return;

        float ms = seconds * 1000f;
        int rounded = Mathf.RoundToInt(ms);
        int bin = Mathf.Clamp(Mathf.FloorToInt(ms / BinWidthMs + CenterBin + 0.5f), 0, BinCount - 1);
        if (rounded <= -RhythmTiming.NearCenterMs)
        {
            Early++;
            bin = Mathf.Min(bin, CenterBin - 1);
        }
        else if (rounded >= RhythmTiming.NearCenterMs)
        {
            Late++;
            bin = Mathf.Max(bin, CenterBin + 1);
        }
        else
        {
            Centered++;
            bin = CenterBin;
        }

        bins[bin]++;
        sum += ms;
    }

    internal void Clear()
    {
        Array.Clear(bins, 0, bins.Length);
        Early = Centered = Late = 0;
        sum = 0d;
    }
}
