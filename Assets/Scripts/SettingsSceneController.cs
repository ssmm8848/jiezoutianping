using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SettingsSceneController : MonoBehaviour
{
    private const float ContentWidth = 1048f;
    private static readonly string[] Sections = { "音频", "演奏", "显示" };
    private static readonly int[] FrameRates = { -1, 60, 90, 120, 144, 165, 240, 360 };
    private static readonly Color Rule = new Color32(51, 74, 102, 145);
    private readonly RectTransform[] pages = new RectTransform[Sections.Length];
    private readonly Button[] tabs = new Button[Sections.Length];
    private TMP_FontAsset font;
    private TimingCalibrationPanel calibration;
    private AudioSource hitPreview;
    private Slider offsetSlider;
    private TMP_Text offsetValue;
    private int activeTab;

    private void Start()
    {
        if (Camera.main == null)
        {
            var cameraObject = new GameObject("Settings Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RhythmUITheme.Ink;
            camera.cullingMask = 0;
        }
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasObject = new GameObject("Settings Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        font = TMP_Settings.defaultFontAsset;
        hitPreview = RhythmFeedback.CreateSoundSource(gameObject);
        RectTransform root = (RectTransform)canvas.transform;
        Image background = TimingPanelUi.ImageAt(root, "Backdrop", Vector2.zero, Vector2.zero, RhythmUITheme.Ink);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        RhythmUITheme.ApplyBackdrop(background, "GameplayPanorama", new Color32(53, 77, 108, 255));

        Image header = Panel(root, "Header", new Vector2(0f, 330f), new Vector2(1360f, 112f));
        TimingPanelUi.ButtonAt(header.transform, "返回主菜单", new Vector2(-554f, 0f), new Vector2(176f, 54f),
            font, ReturnToMenu);
        Label(header.transform, "设置", new Vector2(0f, 0f), new Vector2(380f, 60f), 40f, RhythmUITheme.Text, true);
        Label(header.transform, "GRAVITY BEAT", new Vector2(543f, 0f), new Vector2(210f, 30f), 18f, RhythmUITheme.Primary, true);

        Image sidebar = Panel(root, "Sections", new Vector2(-553f, -35f), new Vector2(254f, 582f));
        Image content = Panel(root, "Content", new Vector2(135f, -35f), new Vector2(1090f, 582f));
        for (int i = 0; i < Sections.Length; i++)
        {
            int index = i;
            tabs[i] = TimingPanelUi.ButtonAt(sidebar.transform, Sections[i], new Vector2(0f, 207f - i * 82f),
                new Vector2(198f, 61f), font, () => ShowTab(index));
            pages[i] = TimingPanelUi.Rect(content.transform, Sections[i], Vector2.zero, new Vector2(ContentWidth, 544f));
        }
        BuildAudio(pages[0]);
        BuildPlay(pages[1]);
        BuildDisplay(pages[2]);
        calibration = TimingCalibrationPanel.Create(root, font, ApplyCalibration, CloseCalibration);
        ShowTab(0);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape))
            return;
        if (calibration != null && calibration.gameObject.activeSelf)
            CloseCalibration();
        else
            ReturnToMenu();
    }

    private void ShowTab(int tab)
    {
        activeTab = tab;
        for (int i = 0; i < pages.Length; i++)
        {
            bool selected = i == tab;
            pages[i].gameObject.SetActive(selected);
            RhythmUITheme.StyleButton(tabs[i], selected ? RhythmUITheme.Primary : RhythmUITheme.PanelRaised,
                selected ? RhythmUITheme.Ink : RhythmUITheme.Text);
        }
    }

    private void BuildAudio(RectTransform page)
    {
        Header(page, "音频", "分别调整歌曲和击打反馈的音量。");
        AddSlider(Row(page, 0, "主音量"), 0f, 1f, GamePreferences.MasterVolume, GamePreferences.SetMaster, Percentage);
        AddSlider(Row(page, 1, "音乐音量"), 0f, 1f, GamePreferences.MusicVolume, GamePreferences.SetMusic, Percentage);
        AddSlider(Row(page, 2, "效果音量"), 0f, 1f, GamePreferences.EffectsVolume, GamePreferences.SetEffects, Percentage);
        Transform hitRow = Row(page, 3, "击打音效");
        Toggle(hitRow, () => RhythmFeedback.HitSoundEnabled, value => RhythmFeedback.HitSoundEnabled = value);
        TimingPanelUi.ButtonAt(hitRow, "试听", new Vector2(91f, 0f), new Vector2(140f, 40f), font,
            () => RhythmFeedback.PlayHit(hitPreview, JudgeResult.Perfect));
    }

    private void BuildPlay(RectTransform page)
    {
        Header(page, "演奏", "流速和判定偏移同时应用于 2D 与 3D 轨道。");
        AddSlider(Row(page, 0, "音符流速"), NoteScrollSpeed.Min, NoteScrollSpeed.Max, NoteScrollSpeed.Read(),
            NoteScrollSpeed.Save, NoteScrollSpeed.Label);
        offsetSlider = AddSlider(Row(page, 1, "判定偏移"), RhythmTiming.MinOffsetMs, RhythmTiming.MaxOffsetMs,
            RhythmTiming.ReadOffset(), RhythmTiming.SaveOffset, RhythmTiming.FormatOffset);
        offsetValue = offsetSlider.transform.parent.Find("Value").GetComponent<TMP_Text>();
        TimingPanelUi.ButtonAt(Row(page, 2, "跟拍校准"), "开始校准", new Vector2(290f, 0f), new Vector2(218f, 44f),
            font, OpenCalibration);

        Transform skinRow = Row(page, 3, "音符皮肤");
        Image preview = TimingPanelUi.ImageAt(skinRow, "Skin Preview", new Vector2(64f, 0f), new Vector2(76f, 36f),
            RhythmFeedback.WeightColor(WeightType.Normal));
        preview.sprite = NoteSkins.SpriteFor(NoteSkins.Selected);
        Picker(skinRow, () => NoteSkins.Names[NoteSkins.Selected], direction =>
        {
            NoteSkins.Selected = Wrap(NoteSkins.Selected, direction, NoteSkins.Names.Length);
            preview.sprite = NoteSkins.SpriteFor(NoteSkins.Selected);
        });
    }

    private void BuildDisplay(RectTransform page)
    {
        bool canChangeDisplay = GamePreferences.CanChangeDisplay;
#if UNITY_EDITOR
        const string platformHint = "编辑器分辨率由 Game 视图控制，窗口模式可在桌面版切换。";
#elif UNITY_WEBGL
        const string platformHint = "网页的显示尺寸和窗口模式由浏览器控制。";
#else
        const string platformHint = "选择窗口模式和分辨率后，点击应用显示设置。";
#endif
        Header(page, "显示", platformHint);

        Transform resolutionRow = Row(page, 0, "分辨率");
        Transform modeRow = Row(page, 1, "窗口模式");
        if (canChangeDisplay)
        {
            List<Vector2Int> sizes = GetResolutions();
            int sizeIndex = Mathf.Max(0, sizes.IndexOf(GamePreferences.Resolution));
            var modes = new List<FullScreenMode> { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow };
#if UNITY_STANDALONE_WIN
            modes.Add(FullScreenMode.ExclusiveFullScreen);
#endif
            int modeIndex = Mathf.Max(0, modes.IndexOf(GamePreferences.WindowMode));
            Picker(resolutionRow, () => $"{sizes[sizeIndex].x} × {sizes[sizeIndex].y}",
                direction => sizeIndex = Wrap(sizeIndex, direction, sizes.Count));
            Picker(modeRow, () => ModeLabel(modes[modeIndex]),
                direction => modeIndex = Wrap(modeIndex, direction, modes.Count));
            TimingPanelUi.ButtonAt(page, "应用显示设置", new Vector2(382f, -226f), new Vector2(218f, 48f), font,
                () => GamePreferences.SetDisplay(sizes[sizeIndex], modes[modeIndex]), true);
        }
        else
        {
            Value(resolutionRow, $"{Screen.width} × {Screen.height}");
            Value(modeRow, "由宿主控制");
        }

        int fpsIndex = Mathf.Max(0, Array.IndexOf(FrameRates, GamePreferences.FrameRate));
        Transform fpsRow = Row(page, 2, "帧率上限");
        Button[] fpsButtons = Picker(fpsRow, () => FrameRateLabel(FrameRates[fpsIndex]), direction =>
        {
            fpsIndex = Wrap(fpsIndex, direction, FrameRates.Length);
            GamePreferences.SetFrameRate(FrameRates[fpsIndex]);
        });
        Transform syncRow = Row(page, 3, "垂直同步");
#if UNITY_WEBGL && !UNITY_EDITOR
        Value(syncRow, "由浏览器控制");
#else
        void RefreshLimit()
        {
            foreach (Button button in fpsButtons)
                button.interactable = !GamePreferences.VSync;
        }
        Toggle(syncRow, () => GamePreferences.VSync, value =>
        {
            GamePreferences.SetVSync(value);
            RefreshLimit();
        });
        RefreshLimit();
        Label(page, "开启垂直同步后，帧率随显示器刷新率。", new Vector2(-243f, -226f),
            new Vector2(490f, 40f), 17f, RhythmUITheme.MutedText).alignment = TextAlignmentOptions.Left;
#endif
        Toggle(Row(page, 4, "显示 FPS"), () => GamePreferences.ShowFps, GamePreferences.SetShowFps);
    }

    private void Header(Transform parent, string title, string hint)
    {
        Label(parent, title, new Vector2(-265f, 219f), new Vector2(450f, 51f), 33f,
            RhythmUITheme.Text, true).alignment = TextAlignmentOptions.Left;
        Label(parent, hint, new Vector2(-18f, 172f), new Vector2(944f, 34f), 19f,
            RhythmUITheme.MutedText).alignment = TextAlignmentOptions.Left;
        TimingPanelUi.ImageAt(parent, "Header Rule", new Vector2(0f, 140f), new Vector2(980f, 1f), Rule);
    }

    private Transform Row(Transform parent, int index, string title)
    {
        RectTransform row = TimingPanelUi.Rect(parent, title, new Vector2(0f, 105f - index * 65f),
            new Vector2(980f, 65f));
        Label(row, title, new Vector2(-343f, 0f), new Vector2(294f, 42f), 21f,
            RhythmUITheme.Text, true).alignment = TextAlignmentOptions.Left;
        TimingPanelUi.ImageAt(row, "Rule", new Vector2(0f, -32f), new Vector2(980f, 1f), Rule);
        return row;
    }

    private Slider AddSlider(Transform row, float min, float max, float value, Action<float> apply, Func<float, string> format)
    {
        const float width = 422f;
        RectTransform control = TimingPanelUi.Rect(row, "Slider", new Vector2(80f, 0f), new Vector2(width, 44f),
            typeof(Image), typeof(Slider));
        control.GetComponent<Image>().color = Color.clear;
        Slider slider = control.GetComponent<Slider>();
        TimingPanelUi.ImageAt(control, "Rail", Vector2.zero, new Vector2(width, 8f), RhythmUITheme.PanelRaised);

        RectTransform area = TimingPanelUi.Rect(control, "Slide Area", Vector2.zero, new Vector2(width - 12f, 8f));
        Image fill = TimingPanelUi.ImageAt(area, "Fill", Vector2.zero, Vector2.zero, RhythmUITheme.Primary);
        fill.rectTransform.anchorMin = new Vector2(0f, 0f);
        fill.rectTransform.anchorMax = new Vector2(1f, 1f);
        Image handle = TimingPanelUi.ImageAt(area, "Handle", Vector2.zero, new Vector2(14f, 27f), RhythmUITheme.Text);
        RhythmUITheme.StylePanel(handle, RhythmUITheme.Text, false);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        TMP_Text readout = Label(row, format(value), new Vector2(400f, 0f), new Vector2(180f, 36f), 19f,
            RhythmUITheme.Primary, true);
        readout.gameObject.name = "Value";
        slider.onValueChanged.AddListener(next =>
        {
            apply(next);
            readout.text = format(next);
        });
        return slider;
    }

    private void Toggle(Transform row, Func<bool> read, Action<bool> apply)
    {
        Button toggle = null;
        toggle = TimingPanelUi.ButtonAt(row, read() ? "开启" : "关闭", new Vector2(289f, 0f), new Vector2(218f, 42f),
            font, () =>
            {
                apply(!read());
                toggle.GetComponentInChildren<TMP_Text>().text = read() ? "开启" : "关闭";
                StyleToggle(toggle, read());
            });
        StyleToggle(toggle, read());
    }

    private static void StyleToggle(Button button, bool enabled) =>
        RhythmUITheme.StyleButton(button, enabled ? new Color32(24, 76, 90, 255) : RhythmUITheme.PanelRaised,
            enabled ? new Color32(130, 243, 242, 255) : RhythmUITheme.Text);

    private Button[] Picker(Transform row, Func<string> current, Action<int> change)
    {
        TMP_Text value = Value(row, current());
        Button Arrow(string title, int direction, float x) =>
            TimingPanelUi.ButtonAt(row, title, new Vector2(x, 0f), new Vector2(47f, 40f), font, () =>
            {
                change(direction);
                value.text = current();
            });
        return new[] { Arrow("<", -1, 157f), Arrow(">", 1, 421f) };
    }

    private TMP_Text Value(Transform row, string value) =>
        Label(row, value, new Vector2(289f, 0f), new Vector2(210f, 41f), 20f, RhythmUITheme.Primary, true);

    private TMP_Text Label(Transform parent, string label, Vector2 position, Vector2 size, float points, Color color, bool bold = false) =>
        TimingPanelUi.Label(parent, label, label, position, size, font, points, color, bold);

    private static Image Panel(Transform parent, string name, Vector2 position, Vector2 size)
    {
        Image panel = TimingPanelUi.ImageAt(parent, name, position, size, RhythmUITheme.Panel);
        RhythmUITheme.StylePanel(panel, RhythmUITheme.Panel);
        return panel;
    }

    private static List<Vector2Int> GetResolutions()
    {
        var sizes = new List<Vector2Int>();
        foreach (Resolution resolution in Screen.resolutions)
        {
            var size = new Vector2Int(resolution.width, resolution.height);
            if (size.x >= 800 && size.y >= 450 && !sizes.Contains(size))
                sizes.Add(size);
        }
        Vector2Int current = GamePreferences.Resolution;
        if (!sizes.Contains(current))
            sizes.Add(current);
        sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return sizes;
    }

    private static string ModeLabel(FullScreenMode mode)
    {
        switch (mode)
        {
            case FullScreenMode.ExclusiveFullScreen: return "独占全屏";
            case FullScreenMode.FullScreenWindow: return "无边框全屏";
            default: return "窗口";
        }
    }

    private static string FrameRateLabel(int value)
    {
        if (value > 0)
            return value + " FPS";
#if UNITY_WEBGL && !UNITY_EDITOR
        return "浏览器默认";
#else
        return "不限制";
#endif
    }

    private static int Wrap(int current, int direction, int count) => (current + direction + count) % count;
    private static string Percentage(float value) => $"{value:P0}";

    private void OpenCalibration()
    {
        pages[activeTab].transform.parent.gameObject.SetActive(false);
        calibration.Open();
    }

    private void CloseCalibration()
    {
        calibration.gameObject.SetActive(false);
        pages[activeTab].transform.parent.gameObject.SetActive(true);
    }

    private void ApplyCalibration(float milliseconds)
    {
        RhythmTiming.SaveOffset(milliseconds);
        offsetSlider.SetValueWithoutNotify(milliseconds);
        offsetValue.text = RhythmTiming.FormatOffset(milliseconds);
    }

    private void ReturnToMenu() => SceneManager.LoadScene("MainMenuScene");

    private void OnDestroy() => PlayerPrefs.Save();
}
