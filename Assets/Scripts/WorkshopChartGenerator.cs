using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

internal enum WorkshopChartStyle { Jack, Stream, Chordstream }
internal enum WorkshopChartDensity { Light, Standard, Dense }

internal sealed class WorkshopAudioAnalysis
{
    internal readonly struct Onset
    {
        internal readonly float Time, Strength, Energy, Timbre;

        internal Onset(float time, float strength, float energy, float timbre)
        {
            Time = time;
            Strength = strength;
            Energy = energy;
            Timbre = timbre;
        }
    }

    internal readonly List<Onset> Onsets;
    internal readonly float Bpm, Offset;

    internal WorkshopAudioAnalysis(List<Onset> onsets, float bpm, float offset)
    {
        Onsets = onsets;
        Bpm = bpm;
        Offset = offset;
    }
}

internal static class WorkshopChartGenerator
{
    internal const int NoteLimit = 12000;
    private const int FftSize = 512;
    private const int Hop = 128;
    private static readonly int[][] Motifs =
    {
        new[] { 0, 2, 1, 3 }, new[] { 0, 1, 2, 3 }, new[] { 1, 3, 0, 2 }, new[] { 1, 0, 3, 2 }
    };
    private static readonly int[] Masks = { 1, 2, 4, 8, 5, 10, 9, 6, 3, 12 };

    internal static IEnumerator Analyze(AudioClip clip, Action<float> progress,
        Action<WorkshopAudioAnalysis, string> done, float referenceBpm = 0f)
    {
        if (clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();
        float deadline = Time.realtimeSinceStartup + 12f;
        while (clip.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < deadline)
            yield return null;
        if (clip.loadState != AudioDataLoadState.Loaded)
        {
            done(null, "音频采样还未就绪，请稍后重试。");
            yield break;
        }

        int stride = Math.Max(1, clip.frequency / 11025);
        int sampleRate = clip.frequency / stride;
        if (clip.samples / stride < FftSize)
        {
            done(null, "音频太短，无法生成谱面。");
            yield break;
        }
        int frameBlock = stride * 4096;
        var block = new float[frameBlock * clip.channels];
        var mono = new float[clip.samples / stride];
        for (int offset = 0; offset < clip.samples; offset += frameBlock)
        {
            if (!clip.GetData(block, offset))
            {
                done(null, "无法读取音频采样。请尝试重新导入 WAV 或 OGG。");
                yield break;
            }
            int length = Math.Min(frameBlock, clip.samples - offset) / stride;
            int samplesPerPoint = stride * clip.channels;
            for (int i = 0; i < length; i++)
            {
                float sum = 0f;
                for (int j = 0; j < samplesPerPoint; j++)
                    sum += block[i * samplesPerPoint + j];
                mono[offset / stride + i] = sum / samplesPerPoint;
            }
            if ((offset / frameBlock & 7) == 0)
            {
                progress(0.32f * offset / clip.samples);
                yield return null;
            }
        }

        int count = (mono.Length + Hop - 1) / Hop;
        var flux = new float[3][] { new float[count], new float[count], new float[count] };
        var energy = new float[count];
        var spectrum = new Spectrum(sampleRate);
        for (int frame = 0; frame < count; frame++)
        {
            spectrum.Measure(mono, frame * Hop, flux, energy, frame);
            if ((frame & 127) == 0)
            {
                progress(0.32f + 0.58f * frame / count);
                yield return null;
            }
        }

        progress(0.92f);
        yield return null;
        var analysis = FindOnsets(flux, energy, (float)Hop / sampleRate, clip.length, referenceBpm);
        done(analysis, analysis == null ? "音频里没有检测到足够清晰的起音。" : null);
    }

    private static WorkshopAudioAnalysis FindOnsets(float[][] flux, float[] energy, float hop, float duration,
        float referenceBpm)
    {
        float energyReference = Percentile(energy, 0.82f);
        if (energyReference < 0.001f && Percentile(energy, 0.995f) < 0.001f)
            return null;
        energyReference = Math.Max(energyReference, 0.003f);
        var strength = new float[energy.Length];
        var rhythm = new float[energy.Length];
        var timbre = new float[energy.Length];
        var baseline = new double[energy.Length + 1];
        var scales = new float[3];
        for (int i = 0; i < scales.Length; i++)
            scales[i] = Math.Max(0.004f, Percentile(flux[i], 0.94f));
        for (int frame = 0; frame < strength.Length; frame++)
        {
            float bass = Mathf.Clamp(flux[0][frame] / scales[0], 0f, 3f);
            float mid = Mathf.Clamp(flux[1][frame] / scales[1], 0f, 3f);
            float high = Mathf.Clamp(flux[2][frame] / scales[2], 0f, 3f);
            float gate = Mathf.Clamp01((energy[frame] / energyReference - 0.035f) / 0.13f);
            strength[frame] = gate * (0.29f * bass + 0.48f * mid + 0.23f * high);
            rhythm[frame] = gate * (0.64f * bass + 0.28f * mid + 0.08f * high);
            timbre[frame] = (0.5f * mid + high) / (bass + mid + high + 0.001f);
            baseline[frame + 1] = baseline[frame] + strength[frame];
        }

        var onsets = new List<WorkshopAudioAnalysis.Onset>();
        int radius = Math.Max(1, Mathf.RoundToInt(0.032f / hop));
        int background = Math.Max(2, Mathf.RoundToInt(0.23f / hop));
        for (int frame = 0; frame < strength.Length; frame++)
        {
            int first = Math.Max(0, frame - background);
            int end = Math.Min(strength.Length, frame + background + 1);
            float threshold = (float)(baseline[end] - baseline[first]) / (end - first);
            if (strength[frame] < Math.Max(0.19f, threshold * 1.2f))
                continue;

            bool peak = true;
            for (int near = Math.Max(0, frame - radius); near < Math.Min(strength.Length, frame + radius + 1); near++)
            {
                if (strength[near] > strength[frame] || (near < frame && strength[near] == strength[frame]))
                {
                    peak = false;
                    break;
                }
            }
            if (!peak)
                continue;

            float time = Mathf.Clamp((frame + 0.45f) * hop, 0f, Math.Max(0f, duration - 0.015f));
            float localEnergy = Mathf.Clamp(energy[frame] / energyReference, 0f, 1.4f);
            onsets.Add(new WorkshopAudioAnalysis.Onset(time, strength[frame], localEnergy, timbre[frame]));
        }
        if (onsets.Count < 2)
            return null;

        MeasureBeatGrid(rhythm, hop, onsets[0].Time, referenceBpm, out float bpm, out float offset);
        return new WorkshopAudioAnalysis(onsets, bpm, offset);
    }

    private static void MeasureBeatGrid(float[] rhythm, float hop, float firstOnset, float referenceBpm,
        out float bpm, out float offset)
    {
        bpm = 0f;
        offset = 0f;
        if (rhythm.Length * hop < 2.5f)
            return;
        float mean = 0f;
        foreach (float sample in rhythm)
            mean += sample;
        mean /= rhythm.Length;
        var centered = new float[rhythm.Length];
        double power = 0d;
        for (int i = 0; i < centered.Length; i++)
        {
            centered[i] = rhythm[i] - mean;
            power += centered[i] * centered[i];
        }
        if (power < 0.01d)
            return;

        int shortest = Mathf.RoundToInt(60f / (220f * hop));
        int longest = Mathf.RoundToInt(60f / (72f * hop));
        var corr = new float[longest * 3 + 1];
        for (int lag = shortest - 1; lag < corr.Length; lag++)
        {
            double sum = 0d;
            for (int i = lag; i < centered.Length; i++)
                sum += centered[i] * centered[i - lag];
            corr[lag] = (float)(sum / power);
        }

        float best = 0.09f;
        float bestLag = 0f;
        for (int lag = shortest; lag <= longest; lag++)
        {
            float peak = corr[lag];
            if (peak < corr[lag - 1] || peak < corr[lag + 1])
                continue;
            float score = peak * 0.70f + corr[lag * 2] * 0.21f + corr[lag * 3] * 0.09f;
            // Prefer the clear pulse over an equally strong period two beats long.
            score -= 0.018f * (lag - shortest) / (longest - shortest);
            if (score <= best)
                continue;
            best = score;
            float curvature = corr[lag - 1] - 2f * peak + corr[lag + 1];
            float adjustment = Mathf.Abs(curvature) > 0.0001f
                ? 0.5f * (corr[lag - 1] - corr[lag + 1]) / curvature : 0f;
            bestLag = lag + Mathf.Clamp(adjustment, -0.5f, 0.5f);
        }
        if (bestLag == 0f)
            return;

        float period = bestLag * hop;
        // Existing built-in charts can distinguish the beat from its half-time
        // or double-time pulse. Keep the measured tempo within that octave.
        float measured = 60f / period;
        if (referenceBpm > 0f && Mathf.Abs(measured * 0.5f / referenceBpm - 1f) < 0.07f)
            period *= 2f;
        else if (referenceBpm > 0f && Mathf.Abs(measured * 2f / referenceBpm - 1f) < 0.07f)
            period *= 0.5f;
        bpm = (float)Math.Round(60f / period, 2);
        int bins = Math.Max(1, Mathf.RoundToInt(period / hop));
        var phases = new float[bins];
        // Establish phase near the beginning so tempo drift later in the song
        // does not move its first beat.
        int start = Math.Max(0, Mathf.FloorToInt((firstOnset - 0.08f) / hop));
        int limit = Math.Min(rhythm.Length, start + Mathf.RoundToInt(18f / hop));
        for (int i = start; i < limit; i++)
        {
            int bin = Mathf.FloorToInt(Mathf.Repeat((i + 0.45f) * hop, period) / period * bins) % bins;
            phases[bin] += rhythm[i] * rhythm[i];
        }
        int strongest = 0;
        float phaseScore = float.NegativeInfinity;
        for (int i = 0; i < bins; i++)
        {
            float score = phases[i] + 0.55f * (phases[(i + bins - 1) % bins] + phases[(i + 1) % bins]);
            if (score <= phaseScore)
                continue;
            phaseScore = score;
            strongest = i;
        }
        offset = (strongest + 0.5f) * period / bins;
        if (period - offset < 0.022f)
            offset = 0f;
    }

    internal static List<NoteData> Generate(WorkshopAudioAnalysis audio, float duration, float bpm,
        float offset, int difficulty, WorkshopChartStyle style, WorkshopChartDensity density = WorkshopChartDensity.Standard)
    {
        float period = 60f / bpm;
        float step = period / (difficulty == 0 ? 2f : 4f);
        float secondsPerPhrase = period * 4f;
        float minGap = difficulty == 0 ? 0.28f : difficulty == 1 ? 0.145f : 0.085f;
        if (style == WorkshopChartStyle.Jack && difficulty > 0)
            minGap = difficulty == 1 ? 0.178f : 0.142f;
        else if (density == WorkshopChartDensity.Dense)
            minGap *= 0.80f;
        float target = difficulty == 0 ? 2.3f : difficulty == 1 ? 4.4f : 7.2f;
        target *= density == WorkshopChartDensity.Light ? 0.70f : density == WorkshopChartDensity.Dense ? 1.25f : 1f;
        var events = new List<WorkshopAudioAnalysis.Onset>();
        var phrase = new List<(WorkshopAudioAnalysis.Onset hit, float priority)>();
        var picked = new List<WorkshopAudioAnalysis.Onset>();
        for (int i = 0; i < audio.Onsets.Count;)
        {
            int section = Mathf.FloorToInt((audio.Onsets[i].Time - offset) / secondsPerPhrase);
            phrase.Clear();
            float energy = 0f;
            do
            {
                var onset = audio.Onsets[i++];
                float gridTime = offset + Mathf.Round((onset.Time - offset) / step) * step;
                float delta = Mathf.Abs(onset.Time - gridTime);
                float snap = Mathf.Min(0.022f, step * 0.24f);
                float aligned = delta <= snap && gridTime >= 0f && gridTime < duration - 0.012f ? gridTime : onset.Time;
                float beat = Mathf.Abs((aligned - offset) / period - Mathf.Round((aligned - offset) / period));
                float priority = onset.Strength * 0.75f + 0.18f * onset.Energy +
                    (beat < 0.12f ? 0.25f : delta <= snap ? 0.10f : 0f);
                var hit = new WorkshopAudioAnalysis.Onset(aligned, onset.Strength, onset.Energy, onset.Timbre);
                phrase.Add((hit, priority));
                energy += onset.Energy;
            } while (i < audio.Onsets.Count &&
                     Mathf.FloorToInt((audio.Onsets[i].Time - offset) / secondsPerPhrase) == section);

            float intensity = Mathf.Clamp01(energy / phrase.Count);
            int budget = Math.Max(1, Mathf.RoundToInt(target * secondsPerPhrase * Mathf.Lerp(0.52f, 1f, intensity)));
            phrase.Sort((a, b) => b.priority.CompareTo(a.priority));
            picked.Clear();
            float previous = events.Count > 0 ? events[events.Count - 1].Time : float.NegativeInfinity;
            foreach (var candidate in phrase)
            {
                if (candidate.hit.Time - previous < minGap)
                    continue;
                if (picked.Exists(hit => Mathf.Abs(hit.Time - candidate.hit.Time) < minGap))
                    continue;
                picked.Add(candidate.hit);
                if (picked.Count == budget)
                    break;
            }
            picked.Sort((a, b) => a.Time.CompareTo(b.Time));
            events.AddRange(picked);
        }

        return AssignLanes(events, difficulty, style, secondsPerPhrase, offset);
    }

    private static List<NoteData> AssignLanes(List<WorkshopAudioAnalysis.Onset> events, int difficulty,
        WorkshopChartStyle style, float secondsPerPhrase, float offset)
    {
        var notes = new List<NoteData>(events.Count);
        float[] last = { -10f, -10f, -10f, -10f };
        int[] used = new int[4];
        float minLaneGap = difficulty == 0 ? 0.25f : difficulty == 1 ? 0.173f : 0.137f;
        int previousMask = 0, olderMask = 0, run = 1, phrase = int.MinValue, index = 0, lastChord = -4;
        int[] motif = Motifs[0];
        float previousTime = -10f;
        float previousTimbre = 0f, localStrength = 1f;
        for (int i = 0; i < events.Count && notes.Count < NoteLimit; i++)
        {
            var hit = events[i];
            int section = Mathf.FloorToInt((hit.Time - offset) / secondsPerPhrase);
            if (section != phrase)
            {
                index = 0;
                phrase = section;
                run = 1;
                lastChord = -4;
                motif = Motifs[((section / 2) & 1) * 2 + (hit.Timbre > 0.55f ? 1 : 0)];
                localStrength = hit.Strength;
            }

            float gap = hit.Time - previousTime;
            float jackWindow = difficulty == 0 ? 0.54f : 0.39f;
            localStrength = Mathf.Lerp(localStrength, hit.Strength, 0.22f);
            bool accent = hit.Strength >= Mathf.Max(0.67f, localStrength * 1.12f);
            bool jack = style == WorkshopChartStyle.Jack && index > 0 && gap < jackWindow
                && run < (difficulty == 0 ? 2 : 3) && Mathf.Abs(hit.Timbre - previousTimbre) < 0.23f;
            int chordSpacing = difficulty == 0 ? 5 : difficulty == 1 ? 3 : 2;
            bool chord = style == WorkshopChartStyle.Chordstream
                ? index - lastChord >= chordSpacing && (accent ||
                    difficulty > 0 && hit.Strength > 0.58f && index - lastChord > chordSpacing)
                : accent && index - lastChord >= (style == WorkshopChartStyle.Jack ? 4 : 8) && difficulty > 0;
            if (jack)
                chord = IsPair(previousMask) && difficulty == 2;
            int preferred = motif[index % motif.Length];
            if ((section & 1) != 0)
                preferred = 3 - preferred;

            int mask = 0;
            float best = float.NegativeInfinity;
            foreach (int option in Masks)
            {
                bool pair = IsPair(option);
                if (pair && (!chord || notes.Count + 2 > NoteLimit))
                    continue;
                bool same = (option & previousMask) != 0;
                if (same && (style == WorkshopChartStyle.Jack ? !jack && gap < jackWindow : gap < 0.31f))
                    continue;
                float score = pair ? 2.7f : 0f;
                score += (option & (1 << preferred)) != 0 ? 0.44f : 0f;
                if (jack && same)
                    score += option == previousMask ? 4.5f : 2.5f;
                if (pair && (option & 3) != 0 && (option & 12) != 0)
                    score += 0.38f;
                if (!pair && style != WorkshopChartStyle.Jack && gap < 0.26f && !IsPair(previousMask))
                {
                    if ((option < 4) != (previousMask < 4))
                        score += 0.39f;
                    if (option == olderMask)
                        score -= 0.34f;
                }
                for (int lane = 0; lane < 4; lane++)
                {
                    if ((option & (1 << lane)) == 0)
                        continue;
                    float interval = hit.Time - last[lane];
                    if (interval + 0.0001f < minLaneGap)
                    {
                        score = float.NegativeInfinity;
                        break;
                    }
                    score += 0.80f * Mathf.Min(interval, 0.55f) - used[lane] * 0.012f;
                }
                if (score > best)
                {
                    best = score;
                    mask = option;
                }
            }
            if (mask == 0)
                continue;
            run = (mask & previousMask) != 0 && gap < jackWindow ? run + 1 : 1;
            olderMask = previousMask;
            previousMask = mask;
            previousTime = hit.Time;
            previousTimbre = hit.Timbre;
            if (IsPair(mask))
                lastChord = index;
            index++;
            for (int lane = 0; lane < 4; lane++)
            {
                if ((mask & (1 << lane)) == 0)
                    continue;
                last[lane] = hit.Time;
                used[lane]++;
                notes.Add(new NoteData { time = hit.Time, lane = lane, type = NoteType.Tap, weightType = "Normal" });
            }
        }
        return notes;
    }

    private static bool IsPair(int mask) => (mask & (mask - 1)) != 0;

    private static float Percentile(float[] values, float portion)
    {
        var sorted = (float[])values.Clone();
        Array.Sort(sorted);
        return sorted[Mathf.RoundToInt((sorted.Length - 1) * portion)];
    }

    private sealed class Spectrum
    {
        private readonly float[] window = new float[FftSize];
        private readonly float[] real = new float[FftSize];
        private readonly float[] imag = new float[FftSize];
        private readonly int[] reversed = new int[FftSize];
        private readonly float[] cosine = new float[FftSize / 2];
        private readonly float[] sine = new float[FftSize / 2];
        private readonly float[] previous = new float[FftSize / 2];
        private readonly int[] band = new int[FftSize / 2];
        private readonly int[] bandCount = new int[3];

        internal Spectrum(int sampleRate)
        {
            for (int i = 0; i < FftSize; i++)
            {
                window[i] = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / (FftSize - 1));
                for (int source = i, bits = FftSize; bits > 1; source >>= 1, bits >>= 1)
                    reversed[i] = (reversed[i] << 1) | (source & 1);
            }
            for (int i = 0; i < FftSize / 2; i++)
            {
                float angle = -2f * Mathf.PI * i / FftSize;
                cosine[i] = Mathf.Cos(angle);
                sine[i] = Mathf.Sin(angle);
                float hz = (float)i * sampleRate / FftSize;
                band[i] = hz < 220f ? 0 : hz < 2200f ? 1 : 2;
                if (i > 0)
                    bandCount[band[i]]++;
            }
        }

        internal void Measure(float[] audio, int center, float[][] flux, float[] energy, int frame)
        {
            float square = 0f;
            for (int i = 0; i < FftSize; i++)
            {
                int source = center + i - FftSize / 2;
                float sample = source >= 0 && source < audio.Length ? audio[source] * window[i] : 0f;
                square += sample * sample;
                real[reversed[i]] = sample;
                imag[reversed[i]] = 0f;
            }
            energy[frame] = Mathf.Sqrt(square / FftSize);
            for (int size = 2; size <= FftSize; size *= 2)
            {
                int half = size / 2;
                int stride = FftSize / size;
                for (int start = 0; start < FftSize; start += size)
                {
                    for (int index = 0; index < half; index++)
                    {
                        int left = start + index;
                        int right = left + half;
                        int phase = index * stride;
                        float x = real[right] * cosine[phase] - imag[right] * sine[phase];
                        float y = real[right] * sine[phase] + imag[right] * cosine[phase];
                        real[right] = real[left] - x;
                        imag[right] = imag[left] - y;
                        real[left] += x;
                        imag[left] += y;
                    }
                }
            }
            for (int i = 1; i < FftSize / 2; i++)
            {
                float magnitude = Mathf.Log(1f + Mathf.Sqrt(real[i] * real[i] + imag[i] * imag[i]));
                flux[band[i]][frame] += Mathf.Max(0f, magnitude - previous[i]);
                previous[i] = magnitude;
            }
            for (int i = 0; i < flux.Length; i++)
                flux[i][frame] /= Math.Max(1, bandCount[i]);
        }
    }
}
