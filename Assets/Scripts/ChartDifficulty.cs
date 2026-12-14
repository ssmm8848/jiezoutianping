using System;
using System.Collections.Generic;
using UnityEngine;

internal static class ChartDifficulty
{
    private const float ChordWindow = 0.009f;
    private const float RepeatWindow = 0.235f;
    private const float TransitionWindow = 0.24f;
    private const float SustainedWindow = 8f;
    private const float BurstWindow = 2f;

    private readonly struct Attack
    {
        internal readonly float Time;
        internal readonly float Strain;

        internal Attack(float time, float strain)
        {
            Time = time;
            Strain = strain;
        }
    }

    internal static int Calculate(IReadOnlyList<NoteData> notes)
    {
        if (notes == null || notes.Count == 0)
            return 0;

        // The workshop chart is editable. Keep its order and contents intact.
        var sorted = new List<NoteData>(notes.Count);
        foreach (NoteData note in notes)
        {
            if (note != null && note.lane >= 0 && note.lane < 4 && note.time >= 0f && !float.IsInfinity(note.time))
                sorted.Add(note);
        }
        if (sorted.Count == 0)
            return 0;

        sorted.Sort((a, b) => a.time.CompareTo(b.time));
        List<Attack> attacks = CollectAttacks(sorted);
        float[] sustained = WindowRates(attacks, SustainedWindow);
        float[] bursts = WindowRates(attacks, BurstWindow);
        Array.Sort(sustained);
        Array.Sort(bursts);

        // Use active passages for the sustained score. The busiest two seconds
        // also count, but a single isolated spike cannot set the whole level.
        float strain = 0.48f * Percentile(sustained, 0.80f) +
                       0.37f * Percentile(bursts, 0.90f) +
                       0.15f * bursts[bursts.Length - 1];
        return Mathf.Clamp(Mathf.RoundToInt(14f * Mathf.Log(1f + strain / 2f)), 1, 99);
    }

    private static List<Attack> CollectAttacks(List<NoteData> notes)
    {
        var attacks = new List<Attack>(notes.Count);
        float[] lastLaneHit = { float.NegativeInfinity, float.NegativeInfinity,
            float.NegativeInfinity, float.NegativeInfinity };
        int lastMask = 0, lastSize = 0;
        float lastTime = float.NegativeInfinity;

        for (int i = 0; i < notes.Count;)
        {
            float time = notes[i].time;
            int mask = 0, size = 0;
            float repeats = 0f;
            do
            {
                NoteData note = notes[i++];
                int bit = 1 << note.lane;
                if ((mask & bit) != 0)
                    continue;

                mask |= bit;
                size++;
                float interval = note.time - lastLaneHit[note.lane];
                repeats += 0.9f * Mathf.Clamp01((RepeatWindow - interval) / 0.14f);
                lastLaneHit[note.lane] = note.time;
            } while (i < notes.Count && notes[i].time - time <= ChordWindow);

            float gap = time - lastTime;
            float chordChanges = mask != lastMask && (size > 1 || lastSize > 1)
                ? 0.32f * Mathf.Clamp01((TransitionWindow - gap) / 0.18f)
                : 0f;
            float strain = size + 0.22f * (size - 1) + repeats + chordChanges;
            attacks.Add(new Attack(time, strain));
            lastTime = time;
            lastSize = size;
            lastMask = mask;
        }

        return attacks;
    }

    private static float[] WindowRates(List<Attack> attacks, float seconds)
    {
        var rates = new float[attacks.Count];
        int end = 0;
        double total = 0d;
        for (int start = 0; start < attacks.Count; start++)
        {
            while (end < attacks.Count && (double)attacks[end].Time - attacks[start].Time < seconds)
                total += attacks[end++].Strain;
            rates[start] = (float)(total / seconds);
            total -= attacks[start].Strain;
        }
        return rates;
    }

    private static float Percentile(float[] sorted, float fraction)
    {
        float index = (sorted.Length - 1) * fraction;
        int lower = (int)index;
        return Mathf.Lerp(sorted[lower], sorted[Math.Min(lower + 1, sorted.Length - 1)], index - lower);
    }
}
