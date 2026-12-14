using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal sealed class MistakePractice
{
    private const float ClusterLength = 8f;
    private const float PracticeLength = 12f;
    private const float LeadIn = 2f;
    private readonly List<(float Time, JudgeResult Result)> mistakes = new List<(float, JudgeResult)>();

    internal void Clear() => mistakes.Clear();

    internal void Record(float noteTime, JudgeResult result)
    {
        if ((result == JudgeResult.Miss || result == JudgeResult.Bad) && noteTime >= 0f && !float.IsInfinity(noteTime))
            mistakes.Add((noteTime, result));
    }

    internal PracticeOptions Recommend(float duration, PracticeOptions current, out int missed, out int bad)
    {
        missed = bad = 0;
        float start = current?.Start ?? 0f;
        float end = Mathf.Min(duration, current?.End ?? duration);
        if (end <= start || mistakes.Count == 0)
            return null;

        // An early and a late hit can be processed out of chart order.
        mistakes.Sort((a, b) => a.Time.CompareTo(b.Time));
        int left = 0;
        while (left < mistakes.Count && mistakes[left].Time < start)
            left++;
        int weight = 0;
        int missesInWindow = 0;
        int bestWeight = 0;
        int bestMisses = 0;
        float bestTime = start;
        for (int right = left; right < mistakes.Count && mistakes[right].Time < end; right++)
        {
            bool isMiss = mistakes[right].Result == JudgeResult.Miss;
            weight += isMiss ? 2 : 1;
            if (isMiss)
                missesInWindow++;
            while (mistakes[right].Time - mistakes[left].Time >= ClusterLength)
            {
                bool outgoingMiss = mistakes[left++].Result == JudgeResult.Miss;
                weight -= outgoingMiss ? 2 : 1;
                if (outgoingMiss)
                    missesInWindow--;
            }

            if (weight > bestWeight || (weight == bestWeight && missesInWindow > bestMisses))
            {
                bestWeight = weight;
                bestTime = mistakes[left].Time;
                bestMisses = missesInWindow;
            }
        }

        if (bestWeight == 0)
            return null;
        float length = Mathf.Min(PracticeLength, end - start);
        float from = Mathf.Clamp(bestTime - LeadIn, start, end - length);
        float to = Mathf.Min(end, from + length);
        foreach (var mistake in mistakes)
        {
            if (mistake.Time < from)
                continue;
            if (mistake.Time >= to)
                break;
            if (mistake.Result == JudgeResult.Miss)
                missed++;
            else
                bad++;
        }
        return new PracticeOptions(from, to, current?.Speed ?? 0.75f, true);
    }
}

internal sealed class MistakePracticeView
{
    private readonly Button button;
    private readonly TMP_Text label;
    private bool launching;
    private PracticeOptions options;

    internal MistakePracticeView(Transform parent, TMP_FontAsset font, UnityAction restart)
    {
        button = TimingPanelUi.ButtonAt(parent, "练习错段", new Vector2(0f, -271f), new Vector2(640f, 51f), font,
            () =>
            {
                SelectedSongData selection = SelectedSongData.Instance;
                if (launching || options == null || selection == null || selection.selectedChart == null ||
                    selection.selectedSong == null || selection.selectedSong.audioClip == null)
                    return;
                launching = true;
                selection.Practice = options;
                restart();
            });
        RhythmUITheme.StyleButton(button, new Color32(26, 70, 75, 255), RhythmUITheme.Text);
        label = button.GetComponentInChildren<TMP_Text>();
        button.gameObject.SetActive(false);
    }

    internal bool Show(MistakePractice mistakes, float duration, PracticeOptions current)
    {
        SelectedSongData selection = SelectedSongData.Instance;
        if (mistakes == null || selection == null || selection.selectedChart == null ||
            selection.selectedSong == null || selection.selectedSong.audioClip == null)
            return false;
        options = mistakes.Recommend(duration, current, out int missed, out int bad);
        if (options == null)
            return false;

        label.text = $"练习错段   {options.RangeLabel}   ·   {options.Speed:0.##}× 循环\n" +
                     $"区间内   MISS {missed}   BAD {bad}";
        button.gameObject.SetActive(true);
        return true;
    }
}
