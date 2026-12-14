using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal struct StageBeatCursor
{
    private readonly float[] times;
    private readonly float interval;
    private readonly float offset;
    private int index;

    internal StageBeatCursor(float[] times, float start, float bpm, float offset)
    {
        this.times = times != null && times.Length > 0 ? times : null;
        this.offset = offset;
        interval = StagePalette.BeatInterval(bpm);
        if (this.times != null)
        {
            int match = System.Array.BinarySearch(this.times, start);
            index = match < 0 ? ~match : match;
        }
        else
            index = interval > 0f && !float.IsNaN(offset) && !float.IsInfinity(offset)
                ? Mathf.CeilToInt((start - offset) / interval) : int.MaxValue;
    }

    internal bool Next(float limit, out float time, out bool bar)
    {
        time = 0f;
        bar = false;
        if (index == int.MaxValue || (times != null && index >= times.Length))
            return false;
        time = times == null ? offset + index * interval : times[index];
        bar = index % 4 == 0;
        index++;
        return time < limit;
    }
}

internal static class StagePalette
{
    private static readonly Color[] Accents =
    {
        new Color32(91, 212, 255, 255), new Color32(149, 143, 255, 255),
        new Color32(200, 148, 252, 255), new Color32(110, 232, 204, 255)
    };

    internal static Color Lane(int index) => Accents[index];

    internal static Color Alpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    internal static float BeatInterval(float bpm) => bpm >= 20f && bpm <= 500f ? 60f / bpm : 0f;
}

internal sealed class StageHud
{
    private const float CornerInset = 24f;
    private const float CornerTop = 20f;
    private const float SongWidth = 310f;
    private const float ProgressWidth = 278f;
    private const float JudgementHold = 0.48f;
    private const float JudgementFade = 0.23f;
    private readonly RectTransform canvas, songCard, scoreCard, feedback, comboBlock, judgementBlock;
    private readonly RectTransform verticalTrack;
    private readonly TMP_Text songTitle, songDetail, clockText, scoreText, comboText, accuracyText, judgedText;
    private readonly TMP_Text judgementText, timingText, contextText;
    private readonly CanvasGroup judgementOpacity;
    private readonly Image progressFill;
    private int lastSecond = -1, lastScore = -1, lastCombo = -1, lastJudgements = -1;
    private int chartNotes;
    private float judgementUntil;
    private Vector2 lastCanvasSize;

    internal StageHud(RectTransform canvasRoot, RectTransform track = null, float spawnY = 0f, float judgeY = 0f)
    {
        canvas = canvasRoot;
        verticalTrack = track;
        RectTransform root = TimingPanelUi.Rect(canvas, "Stage HUD", Vector2.zero, Vector2.zero);
        Stretch(root);
        if (track == null)
            root.SetAsFirstSibling();
        songCard = Card(root, "Now Playing", 0f, new Vector2(SongWidth, 113f));
        scoreCard = Card(root, "Performance", 1f, new Vector2(252f, 155f));
        songTitle = Text(songCard, "Title", "未知曲目", new Vector2(0f, 33f), new Vector2(278f, 38f), 24f, RhythmUITheme.Text, true);
        songTitle.overflowMode = TextOverflowModes.Ellipsis;
        songDetail = Text(songCard, "Chart Info", "", new Vector2(0f, 0f), new Vector2(278f, 25f), 16f, RhythmUITheme.MutedText);
        clockText = Text(songCard, "Elapsed Time", "", new Vector2(0f, -30f), new Vector2(278f, 24f), 16f, RhythmUITheme.MutedText);
        songTitle.alignment = songDetail.alignment = clockText.alignment = TextAlignmentOptions.Left;
        TimingPanelUi.ImageAt(songCard, "Playback Track", new Vector2(0f, -49f), new Vector2(ProgressWidth, 3f), RhythmUITheme.PanelRaised);
        progressFill = TimingPanelUi.ImageAt(songCard, "Playback Progress", new Vector2(-ProgressWidth * 0.5f, -49f),
            new Vector2(0f, 3f), RhythmUITheme.Primary);
        progressFill.rectTransform.pivot = new Vector2(0f, 0.5f);
        Text(scoreCard, "Accuracy Caption", "累计准确率", new Vector2(0f, 52f), new Vector2(216f, 22f), 17f, RhythmUITheme.Text);
        accuracyText = Text(scoreCard, "Cumulative Accuracy", "—", new Vector2(0f, 17f), new Vector2(218f, 54f), 42f, RhythmUITheme.Primary, true);
        judgedText = Text(scoreCard, "Judged Notes", "", new Vector2(0f, -24f), new Vector2(220f, 23f), 16f, RhythmUITheme.MutedText);
        scoreText = Text(scoreCard, "Score", "得分  0", new Vector2(0f, -53f), new Vector2(220f, 24f), 17f, RhythmUITheme.Text, true);

        feedback = TimingPanelUi.Rect(track != null ? track : root, "Playfield Feedback", Vector2.zero, Vector2.zero);
        Stretch(feedback);
        comboBlock = TimingPanelUi.Rect(feedback, "Streak", new Vector2(0f, spawnY - 107f), new Vector2(186f, 103f));
        TMP_Text caption = Text(comboBlock, "Combo Caption", "连击", new Vector2(0f, 37f),
            new Vector2(146f, 24f), 19f, RhythmUITheme.MutedText, true);
        caption.characterSpacing = 4f;
        AddTextOutline(caption);
        comboText = Text(comboBlock, "Combo Count", "0", new Vector2(0f, -8f),
            new Vector2(180f, 77f), 68f, RhythmUITheme.Text, true);
        comboText.fontSizeMin = 40f;
        AddTextOutline(comboText);

        judgementBlock = TimingPanelUi.Rect(feedback, "Judgement Feedback", new Vector2(0f, judgeY + 103f), new Vector2(248f, 89f));
        Color backing = new Color32(7, 16, 33, track == null ? (byte)120 : (byte)189);
        Image badge = TimingPanelUi.ImageAt(judgementBlock, "Judgement Backing", new Vector2(0f, 8f),
            new Vector2(206f, 69f), backing);
        RhythmUITheme.StylePanel(badge, backing, false);
        judgementOpacity = judgementBlock.gameObject.AddComponent<CanvasGroup>();
        judgementOpacity.blocksRaycasts = false;
        judgementOpacity.interactable = false;
        judgementText = Text(judgementBlock, "Latest Judgement", "", new Vector2(0f, 17f),
            new Vector2(229f, 47f), 37f, RhythmUITheme.Text, true);
        AddTextOutline(judgementText);
        timingText = Text(judgementBlock, "Timing Offset", "", new Vector2(0f, -16f),
            new Vector2(215f, 22f), 16f, RhythmUITheme.Text, true);
        contextText = Text(judgementBlock, "Gravity Feedback", "", new Vector2(0f, -44f),
            new Vector2(243f, 23f), 16f, RhythmUITheme.Text, true);
        AddTextOutline(contextText);
        ClearJudgement();
        SetFeedbackVisible(false);
        Layout();
    }

    internal static float GravityHudScale(float width)
    {
        float margin = CornerInset + SongWidth * CornerScale(width) + 15f;
        return Mathf.Clamp((width - 2f * margin) / 760f, 0.24f, 1f);
    }

    private static float CornerScale(float width) => Mathf.Clamp(width / 1440f, 0.45f, 1f);

    internal void SetSong(string title, string difficulty, float bpm, bool gravity)
    {
        songTitle.text = string.IsNullOrWhiteSpace(title) ? "未知曲目" : title;
        string mode = gravity ? "重力 3D" : "垂直 2D";
        songDetail.text = $"{mode}  ·  {difficulty}" + (bpm > 0f ? $"  ·  {bpm:0.#} BPM" : "");
    }

    internal void SetChartNoteCount(int count)
    {
        chartNotes = count;
        lastJudgements = -1;
    }

    internal void SetFeedbackVisible(bool visible)
    {
        feedback.gameObject.SetActive(visible);
        if (!visible)
            ClearJudgement();
    }

    internal void ShowJudgement(JudgeResult result, float delta)
    {
        judgementText.text = result.ToString().ToUpperInvariant();
        judgementText.color = RhythmFeedback.JudgeColor(result);
        timingText.text = result == JudgeResult.Miss ? "" : RhythmFeedback.TimingLabel(delta);
        judgementText.rectTransform.anchoredPosition = new Vector2(0f, timingText.text.Length > 0 ? 17f : 8f);
        contextText.text = "";
        judgementUntil = Time.unscaledTime + JudgementHold + JudgementFade;
        judgementOpacity.alpha = 1f;
        judgementBlock.gameObject.SetActive(true);
    }

    internal void SetJudgementContext(string text, Color color)
    {
        contextText.text = text;
        contextText.color = color;
    }

    internal void ClearJudgement()
    {
        judgementUntil = 0f;
        judgementBlock.gameObject.SetActive(false);
    }

    internal void SetProjectedJudgeHeight(float canvasY)
    {
        if (verticalTrack == null)
            judgementBlock.anchoredPosition = new Vector2(0f, canvasY + 87f * judgementBlock.localScale.y);
    }

    internal void Refresh(ScoreManager score, float time, float duration)
    {
        if (lastCanvasSize != canvas.rect.size)
            Layout();

        float elapsed = Mathf.Clamp(time, 0f, Mathf.Max(0f, duration));
        progressFill.rectTransform.sizeDelta = new Vector2(duration > 0f ? elapsed / duration * ProgressWidth : 0f, 3f);
        int whole = Mathf.FloorToInt(elapsed);
        if (lastSecond != whole)
        {
            lastSecond = whole;
            clockText.text = $"{whole / 60:00}:{whole % 60:00}  /  {(int)duration / 60:00}:{(int)duration % 60:00}";
        }
        int points = score != null ? score.score : 0;
        int combo = score != null ? score.combo : 0;
        int count = score != null ? score.GetTotalJudgements() : 0;
        if (points != lastScore)
            scoreText.text = $"得分  {points:N0}";
        if (combo != lastCombo)
        {
            comboText.text = combo.ToString();
            comboText.color = combo > 0 ? RhythmUITheme.Text : RhythmUITheme.MutedText;
        }
        if (count != lastJudgements || points != lastScore)
        {
            accuracyText.text = count > 0 ? $"{score.GetAccuracy():F2}%" : "—";
            judgedText.text = chartNotes > 0 ? $"已判定  {count:N0} / {chartNotes:N0}" : $"已判定  {count:N0}";
        }
        lastScore = points;
        lastCombo = combo;
        lastJudgements = count;

        float remaining = judgementUntil - Time.unscaledTime;
        if (judgementBlock.gameObject.activeSelf)
        {
            if (remaining <= 0f)
                ClearJudgement();
            else
                judgementOpacity.alpha = Mathf.Clamp01(remaining / JudgementFade);
        }
    }

    private void Layout()
    {
        lastCanvasSize = canvas.rect.size;
        float side = CornerScale(lastCanvasSize.x);
        songCard.localScale = scoreCard.localScale = Vector3.one * side;
        if (verticalTrack != null)
        {
            float scale = Mathf.Clamp(verticalTrack.rect.width / 480f, 0.6f, 1f);
            comboBlock.localScale = judgementBlock.localScale = Vector3.one * scale;
            return;
        }

        float feedbackScale = Mathf.Clamp(Mathf.Min(lastCanvasSize.x / 1180f, lastCanvasSize.y / 670f), 0.56f, 1.12f);
        comboBlock.localScale = judgementBlock.localScale = Vector3.one * feedbackScale;
        comboBlock.anchorMin = comboBlock.anchorMax = new Vector2(0.5f, 1f);
        float gravityBottom = 164f * GravityHudScale(lastCanvasSize.x);
        comboBlock.anchoredPosition = new Vector2(0f, -gravityBottom - 4f - 51f * feedbackScale);
        judgementBlock.anchoredPosition = new Vector2(0f, -lastCanvasSize.y * 0.22f);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static RectTransform Card(Transform parent, string name, float side, Vector2 size)
    {
        Image image = TimingPanelUi.ImageAt(parent, name, Vector2.zero, size, RhythmUITheme.Panel);
        RhythmUITheme.StylePanel(image, new Color32(11, 21, 41, 245));
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(side, 1f);
        rect.anchoredPosition = new Vector2(side == 0f ? CornerInset : -CornerInset, -CornerTop);
        return rect;
    }

    private static TMP_Text Text(Transform parent, string name, string value, Vector2 pos, Vector2 size,
        float points, Color color, bool bold = false)
    {
        TMP_Text text = TimingPanelUi.Label(parent, name, value, pos, size, TMP_Settings.defaultFontAsset, points, color, bold);
        text.enableWordWrapping = false;
        return text;
    }

    private static void AddTextOutline(TMP_Text text)
    {
        // TMP's SDF material provides the edge around the glyphs rather than a separate UI shadow mesh.
        text.outlineColor = new Color32(4, 9, 22, 245);
        text.outlineWidth = 0.20f;
    }
}
