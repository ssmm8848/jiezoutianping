using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class PracticeOptions
{
    internal readonly float Start, End, Speed;
    internal readonly bool Loop;

    internal PracticeOptions(float start, float end, float speed, bool loop)
    {
        Start = start;
        End = end;
        Speed = speed;
        Loop = loop;
    }

    internal bool Contains(NoteData note) => note != null && note.time >= Start && note.time < End;
    internal string RangeLabel => $"{TimeLabel(Start)} – {TimeLabel(End)}";

    internal static string TimeLabel(float value)
    {
        int tenths = Mathf.Max(0, Mathf.RoundToInt(value * 10f));
        return $"{tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
    }
}

internal sealed class PracticeRun
{
    internal PracticeOptions Options { get; }
    internal int CompletedRounds { get; private set; }
    internal float LastAccuracy { get; private set; }
    private float bestAccuracy;
    private bool audioEnded;

    internal PracticeRun(PracticeOptions options) => Options = options;

    internal void Start(RhythmPlaybackClock clock, AudioSource audio, AudioClip clip, float travelTime, float firstNote)
    {
        audioEnded = false;
        float leadIn = Mathf.Max(0.75f, (travelTime - (firstNote - Options.Start)) / Options.Speed);
        clock.Start(audio, clip, leadIn, Options.Start, Options.Speed);
    }

    internal bool UpdateEnd(double time, RhythmPlaybackClock clock)
    {
        if (!audioEnded && time >= Options.End)
        {
            audioEnded = true;
            clock.StopAudio();
        }

        // Leave time for a late input or miss to resolve at the end of the range.
        return time >= Options.End + 0.4d;
    }

    internal void CompleteRound(ScoreManager score)
    {
        CompletedRounds++;
        LastAccuracy = score != null ? score.GetAccuracy() : 0f;
        bestAccuracy = Mathf.Max(bestAccuracy, LastAccuracy);
    }

    internal string Summary => CompletedRounds > 0
        ? $"完整练习  {CompletedRounds} 轮   ·   最佳准确率  {bestAccuracy:F1}%"
        : "本次未完成完整的一轮";
}

internal sealed class PracticeHud
{
    private readonly GameObject root;
    private readonly TMP_Text status;
    private readonly Image fill;
    private const float ProgressWidth = 224f;

    internal PracticeHud(Transform canvas, Vector2 position, PracticeRun run, Action finish)
    {
        Image card = TimingPanelUi.ImageAt(canvas, "Practice HUD", Vector2.zero, new Vector2(270f, 133f),
            RhythmUITheme.Panel);
        RhythmUITheme.StylePanel(card, RhythmUITheme.Panel, false);
        RectTransform rect = card.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        root = rect.gameObject;
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TimingPanelUi.Label(rect, "Practice Range", $"练习  {run.Options.Speed:0.##}×   {run.Options.RangeLabel}",
            new Vector2(0f, 47f), new Vector2(254f, 26f), font, 16f, RhythmUITheme.Primary, true);
        status = TimingPanelUi.Label(rect, "Round Status", "", new Vector2(0f, 19f),
            new Vector2(254f, 25f), font, 15f, RhythmUITheme.MutedText);
        TimingPanelUi.ImageAt(rect, "Progress Track", new Vector2(0f, -3f), new Vector2(ProgressWidth, 4f),
            RhythmUITheme.PanelRaised);
        fill = TimingPanelUi.ImageAt(rect, "Progress", new Vector2(-ProgressWidth * 0.5f, -3f),
            new Vector2(0f, 4f), RhythmUITheme.Primary);
        fill.rectTransform.pivot = new Vector2(0f, 0.5f);
        TimingPanelUi.ButtonAt(rect, "结束练习", new Vector2(0f, -34f), new Vector2(174f, 37f),
            font, () => finish());
        Refresh(run, run.Options.Start);
    }

    internal void Refresh(PracticeRun run, float time)
    {
        status.text = run.CompletedRounds > 0
            ? $"第 {run.CompletedRounds + 1} 轮  ·  上轮 {run.LastAccuracy:F1}%"
            : (run.Options.Loop ? "第 1 轮  ·  循环开启" : "单轮练习");
        fill.rectTransform.sizeDelta = new Vector2(Mathf.InverseLerp(run.Options.Start, run.Options.End, time) *
            ProgressWidth, 4f);
    }

    internal void SetVisible(bool visible) => root.SetActive(visible);
}
