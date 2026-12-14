using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TimingResultsView
{
    private const float BarHeight = 72f;
    private const float BarBaseline = -41f;
    private static readonly Color EarlyColor = new Color32(126, 170, 255, 255);
    private static readonly Color CenterColor = new Color32(113, 235, 205, 255);
    private static readonly Color LateColor = new Color32(255, 181, 113, 255);
    private readonly Image[] bars = new Image[TimingDistribution.BinCount];
    private readonly TMP_Text bias, counts, empty;
    private readonly RectTransform plot;

    internal TimingResultsView(Transform parent, Vector2 position, TMP_FontAsset font)
    {
        Image panel = TimingPanelUi.ImageAt(parent, "Timing Distribution", position, new Vector2(640f, 210f),
            RhythmUITheme.Ink);
        RhythmUITheme.StylePanel(panel, RhythmUITheme.Ink, false);
        RectTransform rect = panel.rectTransform;
        TimingPanelUi.Label(rect, "Timing Title", "击打偏差", new Vector2(-232f, 80f),
            new Vector2(125f, 28f), font, 19, RhythmUITheme.Text, true);
        bias = TimingPanelUi.Label(rect, "Mean Bias", "", new Vector2(150f, 80f),
            new Vector2(275f, 28f), font, 18, RhythmUITheme.Text, true);
        counts = TimingPanelUi.Label(rect, "Timing Counts", "", new Vector2(0f, 52f),
            new Vector2(596f, 26f), font, 16, RhythmUITheme.MutedText);
        empty = TimingPanelUi.Label(rect, "No Timing Samples", "本局没有可统计的命中",
            new Vector2(0f, -19f), new Vector2(540f, 36f), font, 17, RhythmUITheme.MutedText);
        plot = TimingPanelUi.Rect(rect, "Histogram", Vector2.zero, new Vector2(600f, 120f));

        const float stride = 40f;
        Color ruleColor = new Color32(66, 92, 129, 180);
        TimingPanelUi.ImageAt(plot, "Baseline", new Vector2(0f, BarBaseline), new Vector2(532f, 1f), ruleColor);
        TimingPanelUi.ImageAt(plot, "Zero Guide", new Vector2(0f, BarBaseline + BarHeight * 0.5f),
            new Vector2(1f, BarHeight), ruleColor);
        for (int i = 0; i < bars.Length; i++)
        {
            int step = i - TimingDistribution.CenterBin;
            float x = step * stride;
            bars[i] = TimingPanelUi.ImageAt(plot, "Timing Bin " + i, new Vector2(x, BarBaseline),
                new Vector2(28f, 0f), step < 0 ? EarlyColor : step > 0 ? LateColor : CenterColor);
            bars[i].rectTransform.pivot = new Vector2(0.5f, 0f);
            bars[i].rectTransform.anchoredPosition = new Vector2(x, BarBaseline);
            if (step % 3 == 0)
            {
                int ms = step * TimingDistribution.BinWidthMs;
                TimingPanelUi.Label(plot, "Time Mark", RhythmTiming.FormatOffset(ms), new Vector2(x, -57f),
                    new Vector2(80f, 20f), font, 14f, RhythmUITheme.MutedText);
            }
        }
        TimingPanelUi.Label(rect, "Timing Scope", $"仅统计命中 · 偏差小于 {RhythmTiming.NearCenterMs} ms 计为准时", new Vector2(0f, -85f),
            new Vector2(596f, 24f), font, 14, RhythmUITheme.MutedText);
        Show(null);
    }

    internal void Show(TimingDistribution timing)
    {
        bool hasSamples = timing != null && timing.Count > 0;
        plot.gameObject.SetActive(hasSamples);
        empty.gameObject.SetActive(!hasSamples);
        if (!hasSamples)
        {
            bias.text = "";
            counts.text = "";
            return;
        }

        float mean = timing.Mean;
        bias.text = Mathf.Abs(mean) < 0.5f ? "平均  0 ms" :
            $"平均偏{(mean < 0f ? "早" : "晚")}  {Mathf.RoundToInt(Mathf.Abs(mean))} ms";
        counts.text = $"偏早  {timing.Early}      ·      准时  {timing.Centered}      ·      偏晚  {timing.Late}";
        int peak = 1;
        for (int i = 0; i < bars.Length; i++)
            peak = Mathf.Max(peak, timing.GetBin(i));
        for (int i = 0; i < bars.Length; i++)
        {
            int count = timing.GetBin(i);
            bars[i].enabled = count > 0;
            bars[i].rectTransform.sizeDelta = new Vector2(28f, Mathf.Max(3f, BarHeight * count / peak));
        }
    }
}
