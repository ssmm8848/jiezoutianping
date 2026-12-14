using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class PracticeSetupView
{
    private static readonly float[] Speeds = { 0.50f, 0.65f, 0.75f, 0.85f, 1f };
    private readonly RectTransform root;
    private readonly TMP_Text songText, message, loopLabel;
    private readonly TMP_InputField startField, endField;
    private readonly Button launch2D, launch3D;
    private readonly Button[] speedButtons = new Button[Speeds.Length];
    private readonly Action<bool, PracticeOptions> launch;
    private ChartJsonData chart;
    private float duration;
    private int speedIndex = 2;
    private bool loop = true;

    internal bool IsOpen => root.gameObject.activeSelf;

    internal PracticeSetupView(Transform parent, TMP_FontAsset font, Action<bool, PracticeOptions> launchPractice)
    {
        launch = launchPractice;
        root = TimingPanelUi.Rect(parent, "Practice Setup", Vector2.zero, Vector2.zero, typeof(Image));
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color32(3, 9, 20, 228);

        Image panel = TimingPanelUi.ImageAt(root, "Practice Card", Vector2.zero, new Vector2(760f, 536f), RhythmUITheme.Panel);
        RhythmUITheme.StylePanel(panel, RhythmUITheme.Panel);
        RectTransform card = panel.rectTransform;
        TimingPanelUi.Label(card, "Title", "分段练习", new Vector2(0f, 211f), new Vector2(620f, 54f),
            font, 34f, RhythmUITheme.Text, true);
        songText = TimingPanelUi.Label(card, "Song", "", new Vector2(0f, 155f), new Vector2(668f, 43f),
            font, 21f, RhythmUITheme.MutedText);
        TimingPanelUi.Label(card, "Start Label", "开始时间", new Vector2(-151f, 100f), new Vector2(240f, 30f),
            font, 18f, RhythmUITheme.Text);
        TimingPanelUi.Label(card, "End Label", "结束时间", new Vector2(151f, 100f), new Vector2(240f, 30f),
            font, 18f, RhythmUITheme.Text);
        startField = Field(card, "Start Time", new Vector2(-151f, 62f), font);
        endField = Field(card, "End Time", new Vector2(151f, 62f), font);
        startField.onValueChanged.AddListener(_ => Refresh());
        endField.onValueChanged.AddListener(_ => Refresh());
        TimingPanelUi.Label(card, "Time Format", "输入秒数或 分:秒", new Vector2(0f, 20f),
            new Vector2(620f, 26f), font, 15f, RhythmUITheme.MutedText);

        for (int i = 0; i < Speeds.Length; i++)
        {
            int index = i;
            speedButtons[i] = TimingPanelUi.ButtonAt(card, $"{Speeds[i]:0.##}×", new Vector2((i - 2) * 113f, -27f),
                new Vector2(101f, 40f), font, () =>
                {
                    speedIndex = index;
                    Refresh();
                });
        }
        Button loopButton = TimingPanelUi.ButtonAt(card, "循环", new Vector2(0f, -83f), new Vector2(250f, 39f), font,
            () =>
            {
                loop = !loop;
                Refresh();
            });
        loopLabel = loopButton.GetComponentInChildren<TMP_Text>();
        message = TimingPanelUi.Label(card, "Range Status", "", new Vector2(0f, -125f), new Vector2(648f, 36f),
            font, 17f, RhythmUITheme.Gold);
        launch2D = TimingPanelUi.ButtonAt(card, "开始 2D 练习", new Vector2(-150f, -180f), new Vector2(240f, 50f),
            font, () => StartPractice(true), true);
        launch3D = TimingPanelUi.ButtonAt(card, "开始 3D 练习", new Vector2(150f, -180f), new Vector2(240f, 50f),
            font, () => StartPractice(false), true);
        TimingPanelUi.ButtonAt(card, "返回选曲", new Vector2(0f, -234f), new Vector2(180f, 37f), font, Close);
        root.gameObject.SetActive(false);
    }

    internal void Open(SongConfig song, ChartJsonData selectedChart, string difficulty)
    {
        chart = selectedChart;
        duration = song.audioClip.length;
        songText.text = $"{song.title} · {difficulty}    全曲 {PracticeOptions.TimeLabel(duration)}";
        float first = duration;
        foreach (NoteData note in chart.notes)
            if (note != null && note.lane >= 0 && note.lane < 4 && note.time >= 0f && note.time < first)
                first = note.time;
        float start = Mathf.Clamp(Mathf.Floor(first), 0f, Mathf.Max(0f, duration - 1f));
        startField.SetTextWithoutNotify(start.ToString("0.###", CultureInfo.InvariantCulture));
        endField.SetTextWithoutNotify(Mathf.Min(duration, start + 20f).ToString("0.###", CultureInfo.InvariantCulture));
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        root.SetAsLastSibling();
        root.gameObject.SetActive(true);
        Refresh();
    }

    internal void Close()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        root.gameObject.SetActive(false);
    }

    private void Refresh()
    {
        bool valid = TryRange(out _, out string detail);
        message.text = detail;
        launch2D.interactable = valid;
        launch3D.interactable = valid;
        loopLabel.text = loop ? "区间循环 · 开" : "区间循环 · 关";
        for (int i = 0; i < speedButtons.Length; i++)
            RhythmUITheme.StyleButton(speedButtons[i], i == speedIndex ? RhythmUITheme.Primary : RhythmUITheme.PanelRaised,
                i == speedIndex ? RhythmUITheme.Ink : RhythmUITheme.Text);
    }

    private void StartPractice(bool vertical2D)
    {
        if (!TryRange(out PracticeOptions options, out _))
            return;
        Close();
        launch(vertical2D, options);
    }

    private bool TryRange(out PracticeOptions options, out string detail)
    {
        options = null;
        if (!TryTime(startField.text, out float start) || !TryTime(endField.text, out float end))
        {
            detail = "请输入有效的开始和结束时间。";
            return false;
        }
        if (start < 0f || end > duration + 0.001f)
        {
            detail = $"请选择全曲范围内的时间，当前曲长 {PracticeOptions.TimeLabel(duration)}。";
            return false;
        }
        end = Mathf.Min(end, duration);
        if (end - start < 1f)
        {
            detail = "结束时间需比开始时间至少晚 1 秒。";
            return false;
        }
        var candidate = new PracticeOptions(start, end, Speeds[speedIndex], loop);
        int count = 0;
        foreach (NoteData note in chart.notes)
            if (candidate.Contains(note) && note.lane >= 0 && note.lane < 4)
                count++;
        if (count == 0)
        {
            detail = "这段时间内没有可练习的音符。";
            return false;
        }
        detail = $"{count} 个音符  ·  练习成绩独立统计";
        options = candidate;
        return true;
    }

    private static bool TryTime(string text, out float seconds)
    {
        seconds = 0f;
        string[] parts = text.Trim().Replace('：', ':').Split(':');
        if (parts.Length == 1)
            return TryNumber(parts[0], out seconds);
        if (parts.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) ||
            !TryNumber(parts[1], out float remainder) || remainder < 0f || remainder >= 60f)
            return false;
        seconds = minutes * 60f + remainder;
        return true;
    }

    private static bool TryNumber(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        !float.IsNaN(value) && !float.IsInfinity(value);

    private static TMP_InputField Field(Transform parent, string name, Vector2 position, TMP_FontAsset font)
    {
        RectTransform rect = TimingPanelUi.Rect(parent, name, position, new Vector2(244f, 46f),
            typeof(Image), typeof(TMP_InputField));
        Image background = rect.GetComponent<Image>();
        RhythmUITheme.StylePanel(background, RhythmUITheme.Ink, false);
        RectTransform viewport = TimingPanelUi.Rect(rect, "Text Area", Vector2.zero, new Vector2(224f, 41f), typeof(RectMask2D));
        TMP_Text text = TimingPanelUi.Label(viewport, "Value", "", Vector2.zero, viewport.sizeDelta,
            font, 22f, RhythmUITheme.Text);
        text.enableAutoSizing = false;
        TMP_InputField field = rect.GetComponent<TMP_InputField>();
        field.targetGraphic = background;
        field.textViewport = viewport;
        field.textComponent = text;
        field.characterLimit = 12;
        Navigation navigation = field.navigation;
        navigation.mode = Navigation.Mode.None;
        field.navigation = navigation;
        return field;
    }
}
