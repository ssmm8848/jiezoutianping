using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class WorkshopNavigation
{
    internal const string SceneName = "WorkshopScene";
    internal static WorkshopLibrary.Song LocalSong;
    internal static SongConfig SourceSong;
    internal static float SourceBpm;
    internal static (string songId, string difficulty) ReturnSelection;
}

public sealed class WorkshopEditor : MonoBehaviour
{
    internal static readonly string[] Difficulties = { "Easy", "Normal", "Hard" };
    private static readonly KeyCode[] Keys = { KeyCode.S, KeyCode.D, KeyCode.J, KeyCode.K };
    private static readonly string[] Weights = { "普通", "重音", "轻音", "稳定" };
    private static readonly int[] Divisions = { 0, 1, 2, 4 };
    private static readonly float[] ViewLengths = { 2f, 4f, 8f, 16f, 32f };
    private const float PlayheadPosition = 0.14f;
    private const float EditorWidth = 1240f;
    private readonly Stack<Action> undo = new Stack<Action>();
    private WorkshopLibrary.Song song;
    private ChartJsonData chart;
    private string sourcePath;
    private AudioSource audioSource;
    private AudioClip clip;
    private WorkshopTimeline timeline, overview;
    private TMP_FontAsset font;
    private TMP_Text status, clock, rangeEnd, noteCount, snapLabel, playLabel, zoomLabel, chartLevel;
    private readonly TMP_Text[] difficultyLabels = new TMP_Text[Difficulties.Length];
    private readonly TMP_Text[] weightLabels = new TMP_Text[Weights.Length];
    private readonly TMP_Text[] toolLabels = new TMP_Text[2];
    private readonly TMP_Text[] rulerTicks = new TMP_Text[12];
    private RectTransform ruler;
    private RectTransform canvasRoot, entryView;
    private WorkshopLibrary.Song selectedLocalSong;
    private SongConfig selectedSourceSong;
    private float selectedSourceBpm;
    private int selectedEntryDifficulty;
    private TMP_InputField titleInput, artistInput, bpmInput, offsetInput;
    private Slider scrub;
    private int difficulty = 1, subdivision = 2, weight;
    private int tool, zoom = 2;
    private float cursor, ratingRefreshAt;
    private bool dirty, updating, loading, wasPlaying;
    private bool ownsClip, leaving;
    private string discardAction;
    private static readonly string[] ChartStyles = { "叠谱", "乱谱", "切谱" };
    private static readonly string[] ChartStyleDetails =
        { "相近音色用短同轨连打，音色变化时换轨", "跨轨单键为主，快段左右换手", "重音优先用双押，双押之间穿插单键" };
    private static readonly string[] DensityLabels = { "疏", "标准", "密" };
    private readonly TMP_Text[] styleOptions = new TMP_Text[3];
    private readonly TMP_Text[] densityOptions = new TMP_Text[3];
    private GameObject autoChartDialog;
    private TMP_Text styleDetail, timingOption, generationStatus, generateAction;
    private TMP_Text previewSummary, previewAudioAction, previewClock, applyAction;
    private WorkshopTimeline previewTimeline;
    private Slider previewScrub;
    private ChartJsonData generatedPreview;
    private float previewTime;
    private WorkshopChartStyle chartStyle = WorkshopChartStyle.Stream;
    private WorkshopChartDensity chartDensity = WorkshopChartDensity.Standard;
    private bool useDetectedTiming = true;
    private bool canChangeTiming;
    private Coroutine generation;
    private WorkshopAudioAnalysis audioAnalysis;

    private void Start()
    {
        font = TMP_Settings.defaultFontAsset;
        if (Camera.main == null)
        {
            var cameraObject = new GameObject("Workshop Camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RhythmUITheme.Ink;
            camera.cullingMask = 0;
        }
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.8f * GamePreferences.MusicVolume;
        if (FindObjectOfType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();
        if (EventSystem.current == null)
            new GameObject("Workshop Event System", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasObject = new GameObject("Workshop Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
        canvasObject.layer = 5;
        canvasObject.transform.SetParent(transform, false);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        Image backdrop = canvasObject.GetComponent<Image>();
        backdrop.color = RhythmUITheme.Ink;
        backdrop.raycastTarget = false;
        canvasRoot = (RectTransform)canvasObject.transform;
        selectedLocalSong = WorkshopNavigation.LocalSong;
        selectedSourceSong = WorkshopNavigation.SourceSong;
        selectedSourceBpm = WorkshopNavigation.SourceBpm > 0f ? WorkshopNavigation.SourceBpm : 120f;
        selectedEntryDifficulty = Array.IndexOf(Difficulties, WorkshopNavigation.ReturnSelection.difficulty);
        WorkshopNavigation.LocalSong = null;
        WorkshopNavigation.SourceSong = null;
        WorkshopNavigation.SourceBpm = 0f;
        BuildEntry();
    }

    private void BuildEntry()
    {
        entryView = Region(canvasRoot, "Workshop Entry", 0f, 0f, 1f, 1f, 0, 0, 0, 0);
        Image background = entryView.gameObject.AddComponent<Image>();
        RhythmUITheme.ApplyBackdrop(background, "GameplayPanorama", new Color32(75, 95, 130, 255));
        RectTransform card = Box(entryView, "Song Choice", 0, 0, 716, 399);
        Surface(card, RhythmUITheme.Panel);
        TMP_Text heading = Label(card, "选择制谱用的歌曲", 0, 146, 600, 50, 32);
        RhythmUITheme.StyleText(heading, 32f, RhythmUITheme.Text, true);
        string title = selectedLocalSong?.title ?? (selectedSourceSong != null ? selectedSourceSong.title : null);
        if (!string.IsNullOrEmpty(title))
        {
            Label(card, title, 0, 91, 620, 32, 22).color = RhythmUITheme.MutedText;
            ButtonAt(card, selectedLocalSong != null ? "编辑当前歌曲的谱面" : "为当前歌曲创建谱面",
                0, 40, 518, OpenSelectedSong, true);
        }
        ButtonAt(card, "导入本地歌曲", 0, -20, 518, Import, string.IsNullOrEmpty(title));
        ButtonAt(card, "返回选曲", 0, -136, 250, Close);
        status = Label(card, "支持 MP3、OGG 和 WAV", 0, -75, 620, 34, 17);
        status.color = RhythmUITheme.Gold;
    }

    private void OpenSelectedSong()
    {
        if (loading || leaving)
            return;
        var entry = selectedLocalSong;
        if (entry != null && !WorkshopLibrary.UsesBuiltInAudio(entry))
        {
            StartCoroutine(Load(entry, WorkshopLibrary.AudioPath(entry), selectedEntryDifficulty));
            return;
        }

        if (selectedSourceSong == null || selectedSourceSong.audioClip == null)
        {
            status.text = "当前歌曲的音频不可用，请返回选曲或导入本地歌曲。";
            return;
        }
        if (entry == null)
        {
            entry = new WorkshopLibrary.Song
            {
                id = Guid.NewGuid().ToString("N"),
                sourceSongId = selectedSourceSong.songId,
                title = selectedSourceSong.title,
                artist = selectedSourceSong.artist,
                bpm = selectedSourceBpm
            };
        }
        OpenEditor(entry, selectedSourceSong.audioClip, null, selectedEntryDifficulty, false);
    }

    private void Build(RectTransform root)
    {
        // Keep the chart readable in wide Game views while using the full height.
        RectTransform content = Region(root, "Editor Content", 0.5f, 0f, 0.5f, 1f,
            -EditorWidth * 0.5f, 0, EditorWidth * 0.5f, 0);
        RectTransform top = Region(content, "Header", 0f, 1f, 1f, 1f, 0, -75, 0, 0);
        Surface(top, new Color32(15, 27, 46, 255));
        RectTransform topLeft = Region(top, "Navigation", 0f, 0f, 0f, 1f, 14, 0, 314, 0);
        TopButton(topLeft, "返回选曲", 0, 37, 266, Close);
        TopLabel(top, "玩家工坊", 0, 36, 530, 50, 32);
        RectTransform topRight = Region(top, "Chart Actions", 1f, 0f, 1f, 1f, -260, 0, -14, 0);
        TopButton(topRight, "自动制谱", 0, 37, 212, OpenAutoChart, true);

        RectTransform left = Region(content, "Song and Charts", 0f, 0f, 0f, 1f, 16, 119, 312, -89);
        RectTransform right = Region(content, "Editor Tools", 1f, 0f, 1f, 1f, -292, 119, -16, -89);
        RectTransform center = Region(content, "Timeline Workspace", 0f, 0f, 1f, 1f, 326, 119, -306, -89);
        Surface(left, RhythmUITheme.Panel);
        Surface(right, RhythmUITheme.Panel);
        Surface(center, new Color32(9, 18, 32, 255));

        BuildMetadata(left);
        BuildTracks(center);
        BuildTools(right);

        RectTransform transport = Region(content, "Transport", 0f, 0f, 1f, 0f, 16, 14, -16, 106);
        Surface(transport, RhythmUITheme.Panel);
        RectTransform playback = Region(transport, "Playback Controls", 0f, 0f, 0f, 1f, 0, 0, 296, 0);
        playLabel = TopButton(playback, "播放", -77, 45, 116, TogglePlay, true);
        TopButton(playback, "上一小节", 29, 45, 88, () => MoveByBeats(-4));
        TopButton(playback, "下一小节", 122, 45, 88, () => MoveByBeats(4));

        RectTransform seekArea = Region(transport, "Seek Area", 0f, 0f, 1f, 1f, 326, 0, -262, 0);
        scrub = MakeScrub(seekArea, value =>
        {
            if (clip != null && !loading)
                Seek(value * clip.length, true);
        });
        status = TopLabel(seekArea, "", 0, 61, 660, 38, 17f);
        status.rectTransform.anchorMin = new Vector2(0f, 1f);
        status.rectTransform.anchorMax = new Vector2(1f, 1f);
        status.rectTransform.sizeDelta = new Vector2(-12f, 38f);
        status.color = RhythmUITheme.Gold;
        RectTransform timeArea = Region(transport, "Time Readout", 1f, 0f, 1f, 1f, -247, 0, 0, 0);
        clock = TopLabel(timeArea, "", 0, 30, 220, 36, 25);
        rangeEnd = TopLabel(timeArea, "", 0, 64, 220, 25, 15);
        rangeEnd.color = RhythmUITheme.MutedText;

        foreach (TMP_InputField field in new[] { titleInput, artistInput, bpmInput, offsetInput })
            field.onValueChanged.AddListener(_ => MarkDirty());
        bpmInput.onEndEdit.AddListener(_ => RefreshTimeline());
        offsetInput.onEndEdit.AddListener(_ => RefreshTimeline());
        BuildAutoChartDialog(root);
        SetFields();
    }

    private void BuildAutoChartDialog(RectTransform root)
    {
        RectTransform shade = Region(root, "Auto Chart Dialog", 0f, 0f, 1f, 1f, 0, 0, 0, 0, typeof(Image));
        shade.GetComponent<Image>().color = new Color32(3, 9, 20, 226);
        autoChartDialog = shade.gameObject;
        RectTransform card = Box(shade, "Auto Chart Card", 0, 0, 936, 676);
        Surface(card, RhythmUITheme.Panel);
        TopLabel(card, "自动制谱", 0, 48, 800, 48, 32);

        RectTransform options = Region(card, "Generation Options", 0f, 0f, 0.5f, 1f, 28, 0, -20, 0);
        Section(options, "键型", 111, 390);
        for (int i = 0; i < ChartStyles.Length; i++)
        {
            int index = i;
            styleOptions[i] = TopButton(options, ChartStyles[i], (i - 1) * 134f, 163, 124, () =>
            {
                chartStyle = (WorkshopChartStyle)index;
                AutoChartOptionsChanged();
            });
        }
        styleDetail = TopLabel(options, "", 0, 211, 390, 40, 17, TextAlignmentOptions.Left);
        styleDetail.color = RhythmUITheme.MutedText;

        Section(options, "音符密度", 269, 390);
        for (int i = 0; i < DensityLabels.Length; i++)
        {
            int index = i;
            densityOptions[i] = TopButton(options, DensityLabels[i], (i - 1) * 134f, 322, 124, () =>
            {
                chartDensity = (WorkshopChartDensity)index;
                AutoChartOptionsChanged();
            });
        }
        timingOption = TopButton(options, "", 0, 387, 390, () =>
        {
            useDetectedTiming = !useDetectedTiming;
            AutoChartOptionsChanged();
        });
        generationStatus = TopLabel(options, "", 0, 473, 390, 100, 17, TextAlignmentOptions.Left);
        generationStatus.color = RhythmUITheme.Gold;
        TopButton(options, "关闭", -124, 620, 140, CloseAutoChart);
        generateAction = TopButton(options, "生成预览", 77, 620, 232, BeginAutoChart, true);

        RectTransform preview = Region(card, "Generation Preview", 0.5f, 0f, 1f, 1f, 16, 0, -28, 0);
        Section(preview, "谱面预览", 111, 390);
        previewSummary = TopLabel(preview, "", 0, 155, 390, 32, 17, TextAlignmentOptions.Left);
        previewSummary.color = RhythmUITheme.Primary;
        RectTransform tracks = Box(preview, "Preview Tracks", 0, 0, 390, 310,
            typeof(CanvasRenderer), typeof(WorkshopTimeline));
        AnchorTop(tracks, 0, 334);
        previewTimeline = tracks.GetComponent<WorkshopTimeline>();
        previewTimeline.Span = 4f;
        previewTimeline.Subdivision = 4;
        previewTimeline.Edit = (_, time, button) =>
        {
            if (button == PointerEventData.InputButton.Left && generatedPreview != null)
                SeekAutoChartPreview(time);
        };
        for (int i = 0; i < Keys.Length; i++)
            TopLabel(preview, Keys[i].ToString(), (i - 1.5f) * 97.5f, 501, 92, 24, 14);
        RectTransform scrubArea = Region(preview, "Preview Seek Area", 0.5f, 1f, 0.5f, 1f, -200, -555, 200, -513);
        previewScrub = MakeScrub(scrubArea, fraction => SeekAutoChartPreview(fraction * clip.length));
        previewAudioAction = TopButton(preview, "试听", -128, 579, 136, ToggleAutoChartPlayback);
        previewClock = TopLabel(preview, "", 87, 579, 207, 24, 17, TextAlignmentOptions.Right);
        applyAction = TopButton(preview, "应用到当前难度", 0, 630, 390, ApplyAutoChart, true);
        autoChartDialog.SetActive(false);
    }

    private void OpenAutoChart()
    {
        if (chart == null || clip == null || loading || leaving)
            return;

        PausePreview();
        canChangeTiming = !song.charts.Exists(other => other != chart && other?.notes?.Count > 0);
        generatedPreview = null;
        previewTimeline.Chart = null;
        previewTimeline.Duration = clip.length;
        previewTimeline.Bpm = GetBpm();
        previewTimeline.GridOffset = GetOffset();
        previewSummary.text = $"{chart.difficulty} · {FormatTime(clip.length)}";
        generationStatus.text = chart.notes.Count > 0
            ? $"当前 {chart.difficulty} 有 {chart.notes.Count} 个音符。应用预览时将替换，可用 Ctrl+Z 恢复。"
            : $"将为当前 {chart.difficulty} 难度生成草稿。";
        applyAction.text = chart.notes.Count > 0 ? "替换当前谱面" : "应用到当前难度";
        autoChartDialog.SetActive(true);
        SeekAutoChartPreview(cursor);
        RefreshAutoChartOptions();
    }

    private void AutoChartOptionsChanged()
    {
        if (generatedPreview != null)
            BeginAutoChart();
        else
            RefreshAutoChartOptions();
    }

    private void RefreshAutoChartOptions()
    {
        bool ready = generation == null;
        for (int i = 0; i < styleOptions.Length; i++)
            SetAutoChartChoice(styleOptions[i], i == (int)chartStyle, ready);
        for (int i = 0; i < densityOptions.Length; i++)
            SetAutoChartChoice(densityOptions[i], i == (int)chartDensity, ready);

        styleDetail.text = ChartStyleDetails[(int)chartStyle];
        timingOption.text = !canChangeTiming ? "沿用当前节拍 · 其他难度共用"
            : useDetectedTiming ? "节拍 · 自动测拍" : "节拍 · 使用当前设置";
        timingOption.GetComponentInParent<Button>().interactable = canChangeTiming && ready;
        generateAction.GetComponentInParent<Button>().interactable = ready;
        bool hasPreview = ready && generatedPreview != null;
        applyAction.GetComponentInParent<Button>().interactable = hasPreview;
        previewAudioAction.GetComponentInParent<Button>().interactable = hasPreview;
        previewScrub.interactable = hasPreview;
    }

    private static void SetAutoChartChoice(TMP_Text option, bool active, bool enabled)
    {
        StyleChoice(option, active);
        option.GetComponentInParent<Button>().interactable = enabled;
    }

    private void CloseAutoChart()
    {
        if (generation != null)
        {
            StopCoroutine(generation);
            generation = null;
        }
        PauseAutoChartPlayback();
        autoChartDialog.SetActive(false);
        generatedPreview = null;
        previewTimeline.Chart = null;
    }

    private void BeginAutoChart()
    {
        if (generation != null)
            return;
        PauseAutoChartPlayback();
        generation = StartCoroutine(GenerateChart());
        RefreshAutoChartOptions();
    }

    private IEnumerator GenerateChart()
    {
        generationStatus.text = audioAnalysis == null ? "正在分析音频…" : "正在编排键型…";
        yield return null;
        string analysisError = null;
        if (audioAnalysis == null)
        {
            yield return WorkshopChartGenerator.Analyze(clip,
                progress => generationStatus.text = $"正在分析音频  {progress:P0}",
                (result, error) =>
                {
                    audioAnalysis = result;
                    analysisError = error;
                }, WorkshopLibrary.UsesBuiltInAudio(song) ? selectedSourceBpm : 0f);
        }
        generation = null;
        if (audioAnalysis == null)
        {
            generationStatus.text = analysisError;
            RefreshAutoChartOptions();
            yield break;
        }

        bool detect = canChangeTiming && useDetectedTiming;
        bool useAnalysisGrid = detect && audioAnalysis.Bpm > 0f;
        float bpm = useAnalysisGrid ? audioAnalysis.Bpm : GetBpm();
        float offset = useAnalysisGrid ? Mathf.Round(audioAnalysis.Offset * 1000f) / 1000f : GetOffset();
        List<NoteData> notes = WorkshopChartGenerator.Generate(audioAnalysis, clip.length, bpm, offset, difficulty, chartStyle, chartDensity);
        if (notes.Count == 0)
        {
            generatedPreview = null;
            previewTimeline.Chart = null;
            previewTimeline.SetVerticesDirty();
            previewSummary.text = chart.difficulty;
            generationStatus.text = "没有找到适合当前难度的音符。";
            RefreshAutoChartOptions();
            yield break;
        }

        float time = generatedPreview == null ? Mathf.Max(0f, notes[0].time - 0.35f) : previewTime;
        generatedPreview = new ChartJsonData
        {
            notes = notes, level = ChartDifficulty.Calculate(notes), bpm = bpm, offset = offset
        };
        previewTimeline.Chart = generatedPreview;
        previewTimeline.Bpm = bpm;
        previewTimeline.GridOffset = offset;
        int doubles = 0;
        for (int i = 1; i < notes.Count; i++)
            if (notes[i].time == notes[i - 1].time)
                doubles++;
        previewSummary.text = $"Lv.{generatedPreview.level}    {notes.Count:N0} 键    {doubles:N0} 双押";
        string source = detect && !useAnalysisGrid ? "节拍不明确，沿用当前设置。" :
            chart.notes.Count > 0 ? "试听后可应用并替换当前谱面。" : "试听后可应用到当前难度。";
        generationStatus.text = $"{bpm:0.##} BPM   ·   首拍 {offset * 1000f:0} ms\n{source}";
        SeekAutoChartPreview(time);
        RefreshAutoChartOptions();
    }

    private void SeekAutoChartPreview(float seconds)
    {
        previewTime = Mathf.Clamp(seconds, 0f, Mathf.Max(0f, clip.length - 0.01f));
        audioSource.timeSamples = Mathf.Clamp(Mathf.RoundToInt(previewTime * clip.frequency), 0, clip.samples - 1);
        RefreshAutoChartTimeline();
    }

    private void RefreshAutoChartTimeline()
    {
        previewTimeline.Cursor = previewTime;
        previewTimeline.StartTime = previewTime - previewTimeline.Span * 0.22f;
        previewTimeline.SetVerticesDirty();
        previewScrub.SetValueWithoutNotify(previewTime / clip.length);
        previewClock.text = $"{FormatTime(previewTime)} / {FormatTime(clip.length)}";
    }

    private void ToggleAutoChartPlayback()
    {
        if (generatedPreview == null || generation != null)
            return;
        if (audioSource.isPlaying)
        {
            PauseAutoChartPlayback();
            return;
        }
        SeekAutoChartPreview(previewTime >= clip.length - 0.05f ? 0f : previewTime);
        audioSource.Play();
        previewAudioAction.text = "暂停试听";
    }

    private void PauseAutoChartPlayback()
    {
        audioSource.Pause();
        previewAudioAction.text = "试听";
    }

    private void UpdateAutoChart()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseAutoChart();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Space) && generatedPreview != null && generation == null)
            ToggleAutoChartPlayback();
        if (audioSource.isPlaying)
        {
            previewTime = audioSource.timeSamples / (float)clip.frequency;
            RefreshAutoChartTimeline();
        }
        else if (previewAudioAction.text != "试听")
            previewAudioAction.text = "试听";
    }

    private void ApplyAutoChart()
    {
        if (generation != null || generatedPreview == null)
            return;

        ChartJsonData edited = chart;
        List<NoteData> previousNotes = chart.notes;
        float[] previousBeats = chart.beatTimes;
        string previousBpm = bpmInput.text, previousOffset = offsetInput.text;
        undo.Push(() =>
        {
            edited.notes = previousNotes;
            edited.beatTimes = previousBeats;
            bpmInput.SetTextWithoutNotify(previousBpm);
            offsetInput.SetTextWithoutNotify(previousOffset);
        });
        chart.notes = generatedPreview.notes;
        chart.beatTimes = null;
        if (canChangeTiming && useDetectedTiming && audioAnalysis.Bpm > 0f)
        {
            bpmInput.SetTextWithoutNotify(generatedPreview.bpm.ToString("0.##", CultureInfo.InvariantCulture));
            offsetInput.SetTextWithoutNotify((generatedPreview.offset * 1000f).ToString("0", CultureInfo.InvariantCulture));
        }
        CloseAutoChart();
        Seek(previewTime, true);
        ChangedNotes();
        RefreshRating();
        status.text = $"已应用 {ChartStyles[(int)chartStyle]} · {chart.notes.Count:N0} 音符 · Lv.{chart.level} · 未保存";
    }

    private void BuildMetadata(RectTransform panel)
    {
        Section(panel, "歌曲资料", 35, 248);
        TopLabel(panel, "曲名", 0, 80, 248, 24, 15, TextAlignmentOptions.Left);
        titleInput = TopField(panel, "歌曲名称", 0, 113, 248, 80);
        TopLabel(panel, "作者", 0, 156, 248, 24, 15, TextAlignmentOptions.Left);
        artistInput = TopField(panel, "作者", 0, 189, 248, 60);
        TopLabel(panel, "BPM", -66, 233, 116, 24, 15, TextAlignmentOptions.Left);
        TopLabel(panel, "首拍偏移 ms", 66, 233, 116, 24, 15, TextAlignmentOptions.Left);
        bpmInput = TopField(panel, "120", -66, 266, 116, 8);
        offsetInput = TopField(panel, "0", 66, 266, 116, 8);

        Section(panel, "谱面难度", 339, 248);
        for (int i = 0; i < Difficulties.Length; i++)
        {
            int index = i;
            difficultyLabels[i] = TopButton(panel, Difficulties[i], (i - 1) * 84f, 386, 80f,
                () => ChangeDifficulty(index));
        }
        TopLabel(panel, "自动等级", -55, 444, 138, 26, 17, TextAlignmentOptions.Left);
        chartLevel = TopLabel(panel, "—", 77, 444, 94, 34, 22, TextAlignmentOptions.Right);
        chartLevel.color = RhythmUITheme.Primary;
        noteCount = TopLabel(panel, "", 0, 503, 248, 28, 16, TextAlignmentOptions.Left);
        noteCount.color = RhythmUITheme.MutedText;
    }

    private void BuildTracks(RectTransform workspace)
    {
        RectTransform overviewBox = Region(workspace, "Overview", 0f, 0f, 0f, 1f, 12, 14, 103, -51,
            typeof(CanvasRenderer), typeof(WorkshopTimeline));
        overview = overviewBox.GetComponent<WorkshopTimeline>();
        overview.IsOverview = true;
        TopLabel(Region(workspace, "Overview Header", 0f, 1f, 0f, 1f, 12, -50, 103, 0),
            "全曲", 0, 24, 91, 35, 17);
        overview.Edit = (_, time, button) => Seek(time, true);
        ruler = Region(workspace, "Measure Ruler", 0f, 0f, 0f, 1f, 108, 14, 166, -51);
        for (int i = 0; i < rulerTicks.Length; i++)
        {
            rulerTicks[i] = Label(ruler, "", 0, 0, 52, 24, 15);
            rulerTicks[i].color = RhythmUITheme.MutedText;
        }

        RectTransform laneHeader = Region(workspace, "Lane Header", 0f, 1f, 1f, 1f, 169, -50, -13, 0);
        for (int i = 0; i < Keys.Length; i++)
        {
            RectTransform slot = Region(laneHeader, "Lane " + Keys[i], i / 4f, 0f, (i + 1) / 4f, 1f, 2, 3, -2, -5);
            Surface(slot, RhythmUITheme.PanelRaised);
            Label(slot, Keys[i].ToString(), 0, 0, 40, 32, 20);
        }

        RectTransform lanes = Region(workspace, "Four Lanes", 0f, 0f, 1f, 1f, 169, 14, -13, -51,
            typeof(CanvasRenderer), typeof(WorkshopTimeline));
        timeline = lanes.GetComponent<WorkshopTimeline>();
        timeline.Edit = EditAt;
        timeline.Scroll = distance => MoveByBeats(Mathf.Sign(distance));
    }

    private void BuildTools(RectTransform panel)
    {
        Section(panel, "编辑工具", 35, 230);
        toolLabels[0] = TopButton(panel, "落音", -59, 83, 112, () => SelectTool(0));
        toolLabels[1] = TopButton(panel, "删音", 59, 83, 112, () => SelectTool(1));
        SelectTool(0);
        for (int i = 0; i < Weights.Length; i++)
        {
            int index = i;
            weightLabels[i] = TopButton(panel, Weights[i], i % 2 == 0 ? -59f : 59f, 142 + i / 2 * 51, 112,
                () => SelectWeight(index));
        }
        SelectWeight(0);
        TopButton(panel, "撤销  Ctrl+Z", 0, 252, 230, Undo);

        Section(panel, "节拍与视图", 320, 230);
        snapLabel = TopButton(panel, "吸附 1/2 拍", 0, 365, 230, () =>
        {
            subdivision = (subdivision + 1) % Divisions.Length;
            snapLabel.text = Divisions[subdivision] == 0 ? "关闭吸附" : $"吸附 1/{Divisions[subdivision]} 拍";
            RefreshTimeline();
        });
        TopButton(panel, "－", -87, 420, 56, () => Zoom(1));
        zoomLabel = TopLabel(panel, "8 秒", 0, 420, 104, 42, 18);
        TopButton(panel, "＋", 87, 420, 56, () => Zoom(-1));
        BuildPreviewSpeedSlider(panel);
        TopLabel(panel, "滚轮前后定位 · 中键跳转\n试听时可用轨道键录入", 0, 546, 230, 56, 15).color = RhythmUITheme.MutedText;
        TMP_Text save = ButtonAt(panel, "保存谱面", 0, 42, 230, Save, true);
        RectTransform saveRect = (RectTransform)save.transform.parent;
        saveRect.anchorMin = saveRect.anchorMax = new Vector2(0.5f, 0f);
        saveRect.anchoredPosition = new Vector2(0f, 42f);
    }

    private void BuildPreviewSpeedSlider(RectTransform panel)
    {
        TMP_Text readout = TopLabel(panel, $"试听 {audioSource.pitch:F2}×", 0, 460, 230, 25, 17);
        RectTransform control = Box(panel, "Preview Rate", 0, 0, 230, 30, typeof(Image), typeof(Slider));
        AnchorTop(control, 0, 486);
        control.GetComponent<Image>().color = Color.clear;

        Image rail = Box(control, "Rail", 0, 0, 230, 12, typeof(Image)).GetComponent<Image>();
        RhythmUITheme.StylePanel(rail, RhythmUITheme.PanelRaised, false);
        rail.raycastTarget = false;
        RectTransform range = Box(control, "Rate Range", 0, 0, 216, 6);
        RectTransform fill = Region(range, "Fill", 0f, 0f, 1f, 1f, 0, 0, 0, 0, typeof(Image));
        fill.GetComponent<Image>().color = RhythmUITheme.Primary;
        fill.GetComponent<Image>().raycastTarget = false;
        Image handle = Box(range, "Rate Handle", 0, 0, 14, 24, typeof(Image)).GetComponent<Image>();
        RhythmUITheme.StylePanel(handle, RhythmUITheme.Text, false);

        Slider slider = control.GetComponent<Slider>();
        DisableNavigation(slider);
        slider.minValue = 10;
        slider.maxValue = 100;
        slider.wholeNumbers = true;
        slider.fillRect = fill;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.SetValueWithoutNotify(Mathf.RoundToInt(audioSource.pitch * 100f));
        slider.onValueChanged.AddListener(value =>
        {
            audioSource.pitch = value / 100f;
            readout.text = $"试听 {audioSource.pitch:F2}×";
        });

        TopLabel(panel, "0.10×", -84, 509, 62, 18, 13).color = RhythmUITheme.MutedText;
        TopLabel(panel, "1.00×", 84, 509, 62, 18, 13).color = RhythmUITheme.MutedText;
    }

    private void Update()
    {
        if (autoChartDialog != null && autoChartDialog.activeSelf)
        {
            UpdateAutoChart();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            return;
        }
        if (clip == null || loading)
            return;
        if (ratingRefreshAt > 0f && Time.unscaledTime >= ratingRefreshAt)
            RefreshRating();
        if (audioSource.isPlaying)
        {
            cursor = audioSource.timeSamples / (float)clip.frequency;
            wasPlaying = true;
            RefreshTimeline();
        }
        else if (wasPlaying)
        {
            wasPlaying = false;
            Seek(clip.length, false);
            playLabel.text = "播放";
        }

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null)
            return;

        if (Input.GetKeyDown(KeyCode.Z) &&
            (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            Undo();
        if (Input.GetKeyDown(KeyCode.Space))
            TogglePlay();
        for (int lane = 0; lane < Keys.Length; lane++)
            if (Input.GetKeyDown(Keys[lane]))
                AddNote(lane, cursor, !audioSource.isPlaying || Divisions[subdivision] != 0);
    }

    private void Import()
    {
        if (loading || leaving)
            return;
        if (!WorkshopFilePicker.CanOpen)
        {
            status.text = "当前版本无法选取本地文件，请使用 Unity 编辑器或 Windows 客户端导入。";
            return;
        }
        string path = WorkshopFilePicker.OpenAudio();
        if (string.IsNullOrEmpty(path))
            return;
        var entry = new WorkshopLibrary.Song
        {
            id = Guid.NewGuid().ToString("N"),
            title = Path.GetFileNameWithoutExtension(path),
            artist = "未知作者",
            extension = Path.GetExtension(path).ToLowerInvariant()
        };
        StartCoroutine(Load(entry, path));
    }

    private IEnumerator Load(WorkshopLibrary.Song entry, string path, int preferredDifficulty = -1)
    {
        loading = true;
        status.text = "正在读取音频…";
        yield return WorkshopLibrary.LoadAudio(path, (decoded, error) =>
        {
            if (decoded == null)
            {
                status.text = error;
                return;
            }
            OpenEditor(entry, decoded, path, preferredDifficulty, true);
        });
        loading = false;
    }

    private void OpenEditor(WorkshopLibrary.Song entry, AudioClip audio, string path, int preferredDifficulty, bool ownsAudio)
    {
        clip = audio;
        ownsClip = ownsAudio;
        audioSource.clip = clip;
        song = entry;
        sourcePath = path;
        difficulty = preferredDifficulty >= 0 ? preferredDifficulty : 1;
        entryView.gameObject.SetActive(false);
        Destroy(entryView.gameObject);
        Build(canvasRoot);
        status.text = "音频已就绪。保存后可在曲库试玩。";
    }

    private void SetFields()
    {
        updating = true;
        titleInput.SetTextWithoutNotify(song?.title ?? "");
        artistInput.SetTextWithoutNotify(song?.artist ?? "");
        bpmInput.SetTextWithoutNotify((song?.bpm ?? 120f).ToString("0.###", CultureInfo.InvariantCulture));
        offsetInput.SetTextWithoutNotify(((song?.gridOffset ?? 0f) * 1000f).ToString("0", CultureInfo.InvariantCulture));
        SelectChart();
        updating = false;
    }

    private void SelectChart()
    {
        string name = Difficulties[difficulty];
        chart = song?.charts.Find(c => c != null && c.difficulty == name);
        if (chart == null && song != null)
        {
            chart = new ChartJsonData { difficulty = name, spawnAheadTime = 2.5f, notes = new List<NoteData>() };
            song.charts.Add(chart);
        }
        if (chart != null && chart.notes == null)
            chart.notes = new List<NoteData>();
        RefreshRating();
        for (int i = 0; i < difficultyLabels.Length; i++)
            StyleChoice(difficultyLabels[i], i == difficulty);
        RefreshOverview();
        RefreshTimeline();
    }

    private void ChangeDifficulty(int next)
    {
        if (song == null || loading || next == difficulty)
            return;
        difficulty = next;
        undo.Clear();
        SelectChart();
    }

    private void TogglePlay()
    {
        if (clip == null || loading)
            return;
        if (audioSource.isPlaying)
        {
            PausePreview();
            return;
        }
        Seek(cursor >= clip.length - 0.01f ? 0f : cursor, false);
        audioSource.Play();
        playLabel.text = "暂停";
    }

    private void PausePreview()
    {
        audioSource.Pause();
        wasPlaying = false;
        playLabel.text = "播放";
    }

    private void Seek(float time, bool pause)
    {
        if (clip == null)
            return;
        if (pause)
            PausePreview();
        cursor = Mathf.Clamp(time, 0f, clip.length);
        audioSource.timeSamples = Mathf.Clamp(Mathf.RoundToInt(cursor * clip.frequency), 0, clip.samples - 1);
        RefreshTimeline();
    }

    private void EditAt(int lane, float time, PointerEventData.InputButton button)
    {
        if (chart == null || loading)
            return;
        if (button == PointerEventData.InputButton.Middle)
            Seek(time, true);
        else if (button == PointerEventData.InputButton.Right || (button == PointerEventData.InputButton.Left && tool == 1))
        {
            float tolerance = Mathf.Max(0.015f, timeline.Span * 10f / timeline.rectTransform.rect.height);
            NoteData note = FindNote(lane, time, tolerance);
            if (note == null)
                return;
            chart.notes.Remove(note);
            undo.Push(() => chart.notes.Add(note));
            ChangedNotes();
        }
        else if (button == PointerEventData.InputButton.Left)
            AddNote(lane, time, true);
    }

    private void AddNote(int lane, float time, bool snap)
    {
        if (chart == null || chart.notes.Count >= WorkshopChartGenerator.NoteLimit || time < 0f || time > clip.length)
            return;
        int division = Divisions[subdivision];
        if (snap && division > 0)
        {
            float step = 60f / GetBpm() / division;
            float offset = GetOffset();
            time = Mathf.Round((time - offset) / step) * step + offset;
        }
        time = Mathf.Clamp(time, 0f, Mathf.Max(0f, clip.length - 0.01f));
        NoteData existing = FindNote(lane, time, 0.004f);
        string kind = ((WeightType)weight).ToString();
        if (existing != null)
        {
            if (existing.weightType == kind)
                return;
            string previous = existing.weightType;
            existing.weightType = kind;
            undo.Push(() => existing.weightType = previous);
        }
        else
        {
            var note = new NoteData { time = time, lane = lane, type = NoteType.Tap, weightType = kind };
            chart.notes.Add(note);
            undo.Push(() => chart.notes.Remove(note));
        }
        ChangedNotes();
    }

    private NoteData FindNote(int lane, float time, float tolerance)
    {
        NoteData nearest = null;
        foreach (NoteData note in chart.notes)
        {
            float delta = Mathf.Abs(note.time - time);
            if (note.lane != lane || delta > tolerance)
                continue;
            tolerance = delta;
            nearest = note;
        }
        return nearest;
    }

    private void Undo()
    {
        if (loading || undo.Count == 0)
            return;
        undo.Pop().Invoke();
        ChangedNotes();
    }

    private void ChangedNotes()
    {
        MarkDirty();
        if (ratingRefreshAt == 0f)
            ratingRefreshAt = Time.unscaledTime + 0.18f;
        RefreshOverview();
        RefreshTimeline();
    }

    private void RefreshRating()
    {
        ratingRefreshAt = 0f;
        int level = ChartDifficulty.Calculate(chart?.notes);
        if (chart != null)
            chart.level = level;
        chartLevel.text = level > 0 ? $"Lv.{level}" : "—";
    }

    private void MarkDirty()
    {
        if (updating || song == null)
            return;
        dirty = true;
        discardAction = null;
        status.text = "有未保存的修改";
    }

    private void RefreshOverview()
    {
        overview.Chart = chart;
        overview.Duration = clip != null ? clip.length : 0f;
        overview.RefreshOverview();
    }

    private void RefreshTimeline()
    {
        if (timeline == null)
            return;
        timeline.Chart = chart;
        timeline.Cursor = cursor;
        timeline.Span = ViewLengths[zoom];
        timeline.StartTime = cursor - timeline.Span * PlayheadPosition;
        timeline.Duration = clip != null ? clip.length : 0f;
        timeline.Bpm = GetBpm();
        timeline.Subdivision = Divisions[subdivision];
        timeline.GridOffset = GetOffset();
        timeline.SetVerticesDirty();
        overview.Cursor = cursor;
        overview.Span = timeline.Span;
        overview.StartTime = timeline.StartTime;
        overview.SetVerticesDirty();
        UpdateRuler();
        if (scrub != null)
            scrub.SetValueWithoutNotify(clip == null ? 0f : cursor / clip.length);
        clock.text = FormatTime(cursor);
        rangeEnd.text = "全曲 " + FormatTime(timeline.Duration);
        noteCount.text = chart != null ? $"{chart.notes.Count} 个音符" : "暂无谱面";
    }

    private void UpdateRuler()
    {
        float measure = 240f / timeline.Bpm;
        int stride = Mathf.Max(1, Mathf.CeilToInt(timeline.Span / measure / (rulerTicks.Length - 1)));
        float step = measure * stride;
        int first = Mathf.Max(0, Mathf.CeilToInt((Mathf.Max(0f, timeline.StartTime) - timeline.GridOffset) / step));
        for (int i = 0; i < rulerTicks.Length; i++)
        {
            float time = timeline.GridOffset + (first + i) * step;
            float normalized = (time - timeline.StartTime) / timeline.Span;
            TMP_Text tick = rulerTicks[i];
            bool visible = time >= 0f && time < timeline.Duration && normalized >= 0f && normalized <= 1f;
            tick.gameObject.SetActive(visible);
            if (!visible)
                continue;
            tick.text = ((first + i) * stride + 1).ToString();
            tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = new Vector2(0.5f, Mathf.Clamp(normalized, 0.018f, 0.982f));
            tick.rectTransform.anchoredPosition = Vector2.zero;
        }
    }

    private static string FormatTime(float time)
    {
        int centiseconds = Mathf.Max(0, Mathf.FloorToInt(time * 100f));
        return $"{centiseconds / 6000:00}:{centiseconds / 100 % 60:00}.{centiseconds % 100:00}";
    }

    private void MoveByBeats(float beats)
    {
        if (loading)
            return;
        Seek(cursor + beats * (60f / GetBpm()), true);
    }

    private void Zoom(int delta)
    {
        zoom = Mathf.Clamp(zoom + delta, 0, ViewLengths.Length - 1);
        zoomLabel.text = $"{ViewLengths[zoom]:0} 秒";
        RefreshTimeline();
    }

    private void SelectTool(int index)
    {
        tool = index;
        for (int i = 0; i < toolLabels.Length; i++)
            StyleChoice(toolLabels[i], i == index);
    }

    private void SelectWeight(int index)
    {
        weight = index;
        for (int i = 0; i < weightLabels.Length; i++)
        {
            Color tint = RhythmFeedback.WeightColor((WeightType)i);
            RhythmUITheme.StyleButton(weightLabels[i].GetComponentInParent<Button>(),
                i == index ? tint : RhythmUITheme.PanelRaised, i == index ? RhythmUITheme.Ink : tint);
        }
    }

    private static void StyleChoice(TMP_Text text, bool active)
    {
        RhythmUITheme.StyleButton(text.GetComponentInParent<Button>(),
            active ? RhythmUITheme.Primary : RhythmUITheme.PanelRaised, active ? RhythmUITheme.Ink : RhythmUITheme.Text);
    }

    private void Save()
    {
        if (song == null || loading)
            return;
        song.title = titleInput.text.Trim();
        song.artist = string.IsNullOrWhiteSpace(artistInput.text) ? "未知作者" : artistInput.text.Trim();
        if (string.IsNullOrWhiteSpace(song.title))
        {
            status.text = "请输入曲名。";
            return;
        }
        song.bpm = GetBpm();
        song.gridOffset = GetOffset();
        RefreshRating();
        foreach (ChartJsonData item in song.charts)
        {
            item.songId = song.id;
            item.title = song.title;
            item.artist = song.artist;
            item.bpm = song.bpm;
            item.audioFile = WorkshopLibrary.UsesBuiltInAudio(song) ? "" : "audio" + song.extension;
            item.notes.Sort((a, b) => a.time.CompareTo(b.time));
            if (item != chart)
                item.level = ChartDifficulty.Calculate(item.notes);
        }
        try
        {
            WorkshopLibrary.Save(song, sourcePath);
            if (!WorkshopLibrary.UsesBuiltInAudio(song))
                sourcePath = WorkshopLibrary.AudioPath(song);
            dirty = false;
            discardAction = null;
            WorkshopNavigation.ReturnSelection = (song.id, Difficulties[difficulty]);
            status.text = chart.notes.Count > 0 ? "已保存。返回选曲可试听和开始演奏。" : "已保存草稿。当前难度至少需要一个音符才能演奏。";
        }
        catch (Exception exception)
        {
            status.text = "保存失败，请检查磁盘空间或目录权限。";
            Debug.LogWarning(exception.Message);
        }
    }

    private bool MayDiscard(string action)
    {
        if (!dirty || discardAction == action)
            return true;
        discardAction = action;
        status.text = $"有未保存的修改。请先保存，或再次选择「{action}」。";
        return false;
    }

    private void Close()
    {
        if (loading || leaving || !MayDiscard("返回选曲"))
            return;
        if (!Application.CanStreamedLevelBeLoaded("SongSelectScene"))
        {
            status.text = "选曲场景未加入构建列表。";
            return;
        }
        leaving = true;
        if (clip != null)
            PausePreview();
        SceneManager.LoadScene("SongSelectScene");
    }

    private void OnDestroy()
    {
        if (ownsClip)
            Destroy(clip);
    }

    private float GetBpm() => ReadNumber(bpmInput, 120f, 20f, 500f);
    private float GetOffset() => ReadNumber(offsetInput, 0f, -30000f, 30000f) / 1000f;
    private static float ReadNumber(TMP_InputField field, float fallback, float min, float max)
    {
        return float.TryParse(field.text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) &&
            !float.IsNaN(number) && !float.IsInfinity(number) ? Mathf.Clamp(number, min, max) : fallback;
    }

    private TMP_Text ButtonAt(Transform parent, string title, float x, float y, float width,
        UnityAction action, bool primary = false)
    {
        RectTransform rect = Box(parent, title, x, y, width, 42, typeof(Image), typeof(Button));
        Button button = rect.GetComponent<Button>();
        TMP_Text label = Label(rect, title, 0, 0, width - 8, 42, 18);
        DisableNavigation(button);
        RhythmUITheme.StyleButton(button, primary ? RhythmUITheme.Primary : RhythmUITheme.PanelRaised,
            primary ? RhythmUITheme.Ink : RhythmUITheme.Text);
        button.onClick.AddListener(action);
        return label;
    }

    private TMP_InputField Field(Transform parent, string placeholder, float x, float y, float width, int limit)
    {
        RectTransform rect = Box(parent, placeholder + " Input", x, y, width, 40, typeof(Image), typeof(TMP_InputField));
        RhythmUITheme.StylePanel(rect.GetComponent<Image>(), RhythmUITheme.Ink, false);
        RectTransform area = Box(rect, "Text Area", 0, 0, width - 16, 34, typeof(RectMask2D));
        TMP_Text text = Label(area, "", 0, 0, width - 16, 34, 18, TextAlignmentOptions.Left);
        text.enableAutoSizing = false;
        TMP_Text hint = Label(area, placeholder, 0, 0, width - 16, 34, 18, TextAlignmentOptions.Left);
        hint.color = RhythmUITheme.MutedText;
        TMP_InputField field = rect.GetComponent<TMP_InputField>();
        field.targetGraphic = rect.GetComponent<Image>();
        field.textViewport = area;
        field.textComponent = text;
        field.placeholder = hint;
        field.characterLimit = limit;
        DisableNavigation(field);
        return field;
    }

    private Slider MakeScrub(RectTransform parent, UnityAction<float> onChange)
    {
        RectTransform rect = Region(parent, "Seek", 0f, 1f, 1f, 1f, 5, -41, -5, -19);
        rect.gameObject.AddComponent<Image>();
        Slider slider = rect.gameObject.AddComponent<Slider>();
        RhythmUITheme.StylePanel(rect.GetComponent<Image>(), RhythmUITheme.Ink, false);
        RectTransform handleArea = Region(rect, "Handle Range", 0f, 0f, 1f, 1f, 9, 0, -9, 0);
        RectTransform handle = Box(handleArea, "Playhead", 0, 0, 16, 20, typeof(Image));
        RhythmUITheme.StylePanel(handle.GetComponent<Image>(), RhythmUITheme.Gold, false);
        DisableNavigation(slider);
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.onValueChanged.AddListener(onChange);
        return slider;
    }

    private TMP_Text TopLabel(RectTransform parent, string text, float x, float y, float width, float height,
        float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        TMP_Text label = Label(parent, text, x, -y, width, height, fontSize, alignment);
        AnchorTop(label.rectTransform, x, y);
        return label;
    }

    private TMP_Text TopButton(RectTransform parent, string text, float x, float y, float width,
        UnityAction action, bool primary = false)
    {
        TMP_Text label = ButtonAt(parent, text, x, -y, width, action, primary);
        AnchorTop((RectTransform)label.transform.parent, x, y);
        return label;
    }

    private TMP_InputField TopField(RectTransform parent, string text, float x, float y, float width, int limit)
    {
        TMP_InputField field = Field(parent, text, x, -y, width, limit);
        AnchorTop((RectTransform)field.transform, x, y);
        return field;
    }

    private void Section(RectTransform parent, string text, float y, float width)
    {
        TMP_Text title = TopLabel(parent, text, 0, y, width, 34, 22, TextAlignmentOptions.Left);
        RhythmUITheme.StyleText(title, 22f, RhythmUITheme.Text, true);
        Image rule = Box(parent, text + " Divider", 0, 0, width, 1, typeof(Image)).GetComponent<Image>();
        AnchorTop(rule.rectTransform, 0, y + 21f);
        rule.color = new Color32(72, 106, 134, 150);
        rule.raycastTarget = false;
    }

    private static void AnchorTop(RectTransform rect, float x, float y)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
    }

    private static void Surface(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        RhythmUITheme.StylePanel(image, color, false);
        image.raycastTarget = false;
    }

    private static RectTransform Region(Transform parent, string name, float minX, float minY, float maxX,
        float maxY, float left, float bottom, float right, float top, params Type[] components)
    {
        RectTransform rect = Box(parent, name, 0, 0, 0, 0, components);
        rect.anchorMin = new Vector2(minX, minY);
        rect.anchorMax = new Vector2(maxX, maxY);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(right, top);
        return rect;
    }

    private static void DisableNavigation(Selectable control)
    {
        Navigation navigation = control.navigation;
        navigation.mode = Navigation.Mode.None;
        control.navigation = navigation;
    }

    private TMP_Text Label(Transform parent, string value, float x, float y, float w, float h, float size,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        TMP_Text label = Box(parent, "Label", x, y, w, h, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        if (font != null)
            label.font = font;
        label.text = value;
        label.alignment = alignment;
        RhythmUITheme.StyleText(label, size, RhythmUITheme.Text);
        return label;
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, params Type[] types)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        foreach (Type type in types)
            obj.AddComponent(type);
        return rect;
    }
}
