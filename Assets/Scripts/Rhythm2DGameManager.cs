using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Rhythm2DGameManager : MonoBehaviour
{
    private const float PerfectWindow = 0.05f;
    private const float GoodWindow = 0.10f;
    private const float BadWindow = 0.15f;
    private static Sprite circleSprite;

    private static readonly KeyCode[] LaneKeys =
    {
        KeyCode.S,
        KeyCode.D,
        KeyCode.J,
        KeyCode.K
    };

    private sealed class NoteView
    {
        public NoteData data;
        public RectTransform rect;
        public float spawnTime;
        public float travelDuration;
    }

    private sealed class Sparkle
    {
        public RectTransform rect;
        public Image image;
        public Vector2 home;
        public float phase;
        public float speed;
        public float size;
    }

    private readonly List<NoteData> chartNotes = new List<NoteData>();
    private readonly List<NoteView> activeNotes = new List<NoteView>();
    private readonly List<Sparkle> backgroundSparkles = new List<Sparkle>();

    private Canvas gameplayCanvas;
    private RectTransform canvasRect;
    private RectTransform trackRect;
    private AnimatedBackdropRawImage animatedBackdrop;
    private Stage2DVisuals stageVisuals;
    private StageHud stageHud;
    private TMP_Text leadInText;
    private GameObject pausePanel;
    private GameObject resultPanel;
    private TMP_Text resultTitleText;
    private TMP_Text resultDetailsText;
    private TimingResultsView resultTimingView;
    private MistakePracticeView mistakePracticeView;
    private RectTransform resultRetry, resultSelect;
    private TMP_Text pauseNoteSpeedLabel;
    private Slider pauseNoteSpeedSlider;
    private TMP_Text pauseOffsetLabel;
    private Slider pauseOffsetSlider;

    private AudioSource musicSource;
    private AudioSource hitAudio;
    private readonly RhythmPlaybackClock playback = new RhythmPlaybackClock();
    private readonly float[] pressStrength = new float[4];
    private ScoreManager scoreManager;
    private PracticeRun practiceRun;
    private PracticeHud practiceHud;
    private float PlaybackSpeed => practiceRun != null ? practiceRun.Options.Speed : 1f;
    private SongConfig selectedSong;
    private ChartJsonData chartData;

    private float trackWidth;
    private float trackHeight;
    private float spawnY;
    private float judgeY;
    private float laneWidth;
    private float fallDuration;
    private float noteSpeed;
    private float currentSongTime;
    private float inputOffsetSeconds;
    private float backgroundElapsed;
    private int nextNoteIndex;
    private float lastNoteTime;
    private bool isPaused;
    private bool isFinished;
    private float resumeAt;

    private void Awake()
    {
        EnsureMainCamera();
        EnsureEventSystem();

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 1f;
        hitAudio = RhythmFeedback.CreateSoundSource(gameObject);
    }

    private void Start()
    {
        PracticeOptions options = SelectedSongData.Instance != null ? SelectedSongData.Instance.Practice : null;
        if (options != null)
            practiceRun = new PracticeRun(options);
        BuildUserInterface();
        LoadSelectedChart();
        SetupScoreManager();
        SetupSelectedSong();

        if (chartData == null || selectedSong == null || selectedSong.audioClip == null)
        {
            ShowLoadError();
            return;
        }

        if (practiceRun != null)
            practiceHud = new PracticeHud(canvasRect, new Vector2(42f, -132f), practiceRun, FinishRun);
        BeginRun();
    }

    private void Update()
    {
        if (isFinished)
        {
            return;
        }
        if (resumeAt > 0f)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                resumeAt = 0f;
                leadInText.enabled = false;
                pausePanel.SetActive(true);
            }
            else
            {
                float remaining = resumeAt - Time.unscaledTime;
                leadInText.text = Mathf.Max(1, Mathf.CeilToInt(remaining)).ToString();
                if (remaining <= 0f)
                {
                    resumeAt = 0f;
                    isPaused = false;
                    ResumeNotesFromTop();
                    stageHud.SetFeedbackVisible(true);
                    practiceHud?.SetVisible(true);
                }
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }

        if (isPaused)
        {
            return;
        }

        if (chartData == null || selectedSong == null)
        {
            UpdateBackgroundSparkles();
            return;
        }

        UpdateSongClock();
        SpawnDueNotes();
        UpdateNotes();
        HandleLaneInput();
        stageVisuals.Tick(currentSongTime + inputOffsetSeconds * PlaybackSpeed, chartData.bpm, chartData.offset, chartData.beatTimes,
            fallDuration, practiceRun?.Options.Start ?? 0f, practiceRun?.Options.End ?? (float)playback.Duration);
        float progressTime = playback.IsResumeApproach ? (float)playback.ResumeChartTime : currentSongTime;
        stageHud.Refresh(scoreManager, progressTime, (float)playback.Duration);
        UpdateBackgroundSparkles();
        if (!playback.IsResumeApproach)
            UpdateRunCompletion();
    }

    private void EnsureMainCamera()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            mainCamera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        }

        if (mainCamera.GetComponent<AudioListener>() == null)
        {
            mainCamera.gameObject.AddComponent<AudioListener>();
        }

        mainCamera.orthographic = true;
        mainCamera.orthographicSize = 5f;
        mainCamera.clearFlags = CameraClearFlags.SolidColor;
        mainCamera.backgroundColor = new Color32(4, 12, 31, 255);
    }

    private void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject(
            "EventSystem",
            typeof(EventSystem),
            typeof(StandaloneInputModule)
        );
    }

    private void BuildUserInterface()
    {
        GameObject canvasObject = new GameObject(
            "Vertical 2D Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );
        canvasObject.layer = 5;
        gameplayCanvas = canvasObject.GetComponent<Canvas>();
        gameplayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        gameplayCanvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect = canvasObject.GetComponent<RectTransform>();
        CreateBackground(canvasRect);
        Canvas.ForceUpdateCanvases();

        trackWidth = Mathf.Min(540f, canvasRect.rect.width * 0.52f);
        trackHeight = Mathf.Min(930f, canvasRect.rect.height * 0.92f);
        laneWidth = trackWidth / LaneKeys.Length;
        spawnY = trackHeight * 0.5f - 62f;
        judgeY = -trackHeight * 0.5f + trackHeight * 0.20f;

        CreateBackgroundSparkles();
        CreateTrack();
        CreateHud();
        CreatePausePanel();
        CreateResultPanel();
    }

    private void CreateBackground(RectTransform parent)
    {
        GameObject backgroundObject = CreateUiObject("Stage Background", parent, typeof(AnimatedBackdropRawImage));
        RectTransform rect = backgroundObject.GetComponent<RectTransform>();
        Stretch(rect);

        animatedBackdrop = backgroundObject.GetComponent<AnimatedBackdropRawImage>();
        RawImage background = animatedBackdrop;
        background.texture = Resources.Load<Texture2D>("Vertical2DStage");
        background.color = Color.white;
        background.raycastTarget = false;

        GameObject shadeObject = CreateUiObject("Stage Shade", parent, typeof(Image));
        RectTransform shadeRect = shadeObject.GetComponent<RectTransform>();
        Stretch(shadeRect);
        Image shade = shadeObject.GetComponent<Image>();
        shade.color = new Color32(2, 9, 25, 72);
        shade.raycastTarget = false;
    }

    private void CreateTrack()
    {
        stageVisuals = new Stage2DVisuals(canvasRect, trackWidth, trackHeight, spawnY, judgeY, LaneKeys);
        trackRect = stageVisuals.Track;
    }

    private void CreateHud()
    {
        stageHud = new StageHud(canvasRect, trackRect, spawnY, judgeY);

        leadInText = CreateText("Lead In", trackRect, new Vector2(0f, trackHeight * 0.5f - 29f),
            new Vector2(150f, 43f), 32f);
        RhythmUITheme.StyleText(leadInText, 31f, RhythmUITheme.Gold, true);

        Button pauseButton = CreateButton("Pause Button", canvasRect, Vector2.zero, new Vector2(106f, 44f),
            "暂停", RhythmUITheme.PanelRaised, 19f, PauseGame);
        RectTransform pauseRect = pauseButton.GetComponent<RectTransform>();
        pauseRect.anchorMin = pauseRect.anchorMax = pauseRect.pivot = new Vector2(1f, 1f);
        pauseRect.anchoredPosition = new Vector2(-24f, -185f);
    }

    private void CreateBackgroundSparkles()
    {
        float width = canvasRect.rect.width;
        float height = canvasRect.rect.height;

        for (int i = 0; i < 28; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float horizontalRange = UnityEngine.Random.Range(width * 0.23f, width * 0.47f);
            float x = side * horizontalRange;
            float y = UnityEngine.Random.Range(-height * 0.43f, height * 0.43f);
            float size = UnityEngine.Random.Range(4f, 11f);

            RectTransform rect = CreateRect("Stage Sparkle " + i, canvasRect);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(x, y);
            rect.localRotation = Quaternion.Euler(0f, 0f, i % 3 == 0 ? 45f : 0f);

            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = GetCircleSprite();
            image.color = i % 3 == 0
                ? new Color32(255, 226, 132, 150)
                : new Color32(162, 225, 255, 140);
            image.raycastTarget = false;

            backgroundSparkles.Add(new Sparkle
            {
                rect = rect,
                image = image,
                home = new Vector2(x, y),
                phase = i * 0.71f,
                speed = 0.45f + (i % 5) * 0.17f,
                size = size
            });
        }
    }

    private void CreatePausePanel()
    {
        pausePanel = CreateOverlay("Pause Overlay", out RectTransform cardRect);
        SetCenteredRect(cardRect, new Vector2(680f, 640f), Vector2.zero);
        SetPanelImage(cardRect.gameObject, new Color32(6, 18, 39, 248), new Color32(76, 203, 237, 220));

        TMP_Text title = CreateText("Pause Title", cardRect, new Vector2(0f, 267f), new Vector2(560f, 64f), 42f);
        title.text = "暂停演奏";
        title.alignment = TextAlignmentOptions.Center;
        RhythmUITheme.StyleText(title, 40f, RhythmUITheme.Text, true);

        pauseNoteSpeedLabel = CreateText("Pause Note Speed Label", cardRect, new Vector2(0f, 204f), new Vector2(500f, 34f), 20f);
        pauseNoteSpeedLabel.alignment = TextAlignmentOptions.Center;
        pauseNoteSpeedLabel.color = new Color32(196, 224, 242, 255);
        pauseNoteSpeedSlider = CreatePauseSlider(cardRect, "Pause Note Speed Slider", 165f, NoteScrollSpeed.Min, NoteScrollSpeed.Max);
        pauseNoteSpeedSlider.onValueChanged.AddListener(OnPauseNoteSpeedChanged);

        CreateButton("Resume Button", cardRect, new Vector2(0f, 95f), new Vector2(390f, 62f), "继续", new Color32(17, 147, 174, 255), 25f, ResumeGame);
        CreateButton("Retry Button", cardRect, new Vector2(0f, 14f), new Vector2(390f, 62f), "重新开始", new Color32(35, 69, 105, 255), 25f, RetryGame);
        CreateButton("Pause Select Button", cardRect, new Vector2(0f, -67f), new Vector2(390f, 62f), "返回选曲", new Color32(85, 52, 83, 255), 25f, ReturnToSongSelect);
        CreateButton("Pause Menu Button", cardRect, new Vector2(0f, -148f), new Vector2(390f, 62f), "返回主菜单", new Color32(84, 41, 51, 255), 25f, ReturnToMainMenu);

        pauseOffsetLabel = CreateText("Pause Offset Label", cardRect, new Vector2(0f, -215f), new Vector2(500f, 30f), 19f);
        pauseOffsetLabel.color = new Color32(196, 224, 242, 255);
        pauseOffsetSlider = CreatePauseSlider(cardRect, "Pause Offset Slider", -252f,
            RhythmTiming.MinOffsetMs, RhythmTiming.MaxOffsetMs);
        pauseOffsetSlider.wholeNumbers = true;
        pauseOffsetSlider.onValueChanged.AddListener(value =>
        {
            inputOffsetSeconds = value / 1000f;
            RhythmTiming.SaveOffset(value);
            UpdatePauseOffsetLabel(value);
        });
        pausePanel.SetActive(false);
    }

    private Slider CreatePauseSlider(Transform parent, string name, float y, float min, float max)
    {
        GameObject sliderObject = CreateUiObject(name, parent, typeof(Image), typeof(Slider));
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        SetCenteredRect(sliderRect, new Vector2(440f, 28f), new Vector2(0f, y));

        Image trackImage = sliderObject.GetComponent<Image>();
        trackImage.color = new Color32(31, 47, 70, 255);
        trackImage.sprite = RhythmUITheme.RoundedSprite;
        trackImage.type = Image.Type.Sliced;

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;

        RectTransform fillArea = CreateRect("Fill Area", sliderRect);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.offsetMin = new Vector2(12f, -4f);
        fillArea.offsetMax = new Vector2(-12f, 4f);

        RectTransform fillRect = CreateRect("Fill", fillArea);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImage = fillRect.gameObject.AddComponent<Image>();
        fillImage.sprite = RhythmUITheme.RoundedSprite;
        fillImage.type = Image.Type.Sliced;
        fillImage.color = new Color32(0, 205, 228, 255);

        RectTransform handleArea = CreateRect("Handle Slide Area", sliderRect);
        handleArea.anchorMin = new Vector2(0f, 0.5f);
        handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);

        RectTransform handleRect = CreateRect("Handle", handleArea);
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        handleRect.sizeDelta = new Vector2(22f, 30f);
        Image handleImage = handleRect.gameObject.AddComponent<Image>();
        handleImage.sprite = RhythmUITheme.RoundedSprite;
        handleImage.type = Image.Type.Sliced;
        handleImage.color = new Color32(236, 249, 255, 255);

        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        return slider;
    }

    private void UpdatePauseOffsetLabel(float milliseconds)
    {
        pauseOffsetLabel.text = $"判定偏移  {milliseconds:+0;-0;0} ms";
    }

    private void OnPauseNoteSpeedChanged(float value)
    {
        noteSpeed = NoteScrollSpeed.Clamp(value);
        fallDuration = NoteScrollSpeed.TravelTime(noteSpeed);
        NoteScrollSpeed.Save(noteSpeed);
        UpdatePauseNoteSpeedLabel(noteSpeed);
    }

    private void UpdatePauseNoteSpeedLabel(float value)
    {
        if (pauseNoteSpeedLabel != null)
        {
            pauseNoteSpeedLabel.text = "音符流速  " + NoteScrollSpeed.Label(value);
        }
    }

    private void CreateResultPanel()
    {
        resultPanel = CreateOverlay("Result Overlay", out RectTransform cardRect);
        SetCenteredRect(cardRect, new Vector2(780f, 750f), Vector2.zero);
        SetPanelImage(cardRect.gameObject, new Color32(6, 18, 39, 250), new Color32(255, 209, 119, 220));

        resultTitleText = CreateText("Result Title", cardRect, new Vector2(0f, 285f), new Vector2(680f, 70f), 48f);
        resultTitleText.alignment = TextAlignmentOptions.Center;
        RhythmUITheme.StyleText(resultTitleText, 46f, RhythmUITheme.Gold, true);

        resultDetailsText = CreateText("Result Details", cardRect, new Vector2(0f, 132f), new Vector2(690f, 206f), 25f);
        resultDetailsText.alignment = TextAlignmentOptions.Center;
        RhythmUITheme.StyleText(resultDetailsText, 24f, RhythmUITheme.Text);
        resultTimingView = new TimingResultsView(cardRect, new Vector2(0f, -112f), resultTitleText.font);

        mistakePracticeView = new MistakePracticeView(cardRect, resultTitleText.font, RetryGame);
        resultRetry = (RectTransform)CreateButton("Result Retry Button", cardRect, new Vector2(-165f, -282f), new Vector2(250f, 60f), "再玩一次", new Color32(17, 147, 174, 255), 24f, RetryGame).transform;
        resultSelect = (RectTransform)CreateButton("Result Select Button", cardRect, new Vector2(165f, -282f), new Vector2(250f, 60f), "返回选曲", new Color32(35, 69, 105, 255), 24f, ReturnToSongSelect).transform;

        resultPanel.SetActive(false);
    }

    private GameObject CreateOverlay(string objectName, out RectTransform cardRect)
    {
        GameObject overlay = CreateUiObject(objectName, canvasRect, typeof(Image));
        RectTransform overlayRect = overlay.GetComponent<RectTransform>();
        Stretch(overlayRect);
        Image overlayImage = overlay.GetComponent<Image>();
        overlayImage.color = new Color32(1, 6, 17, 205);
        overlayImage.raycastTarget = true;

        cardRect = CreateRect(objectName + " Card", overlayRect);
        SetCenteredRect(cardRect, new Vector2(650f, 520f), Vector2.zero);
        return overlay;
    }

    private void LoadSelectedChart()
    {
        if (SelectedSongData.Instance == null || SelectedSongData.Instance.selectedChart == null)
        {
            return;
        }

        chartData = ChartJsonData.Read(SelectedSongData.Instance.selectedChart);
        if (chartData == null)
        {
            return;
        }

        if (chartData.notes == null)
        {
            chartData.notes = new List<NoteData>();
        }

        chartData.notes.RemoveAll(note => note == null || note.lane < 0 || note.lane >= LaneKeys.Length);
        if (practiceRun != null)
            chartData.notes.RemoveAll(note => !practiceRun.Options.Contains(note));
        chartData.notes.Sort((first, second) => first.time.CompareTo(second.time));
        chartNotes.AddRange(chartData.notes);
        lastNoteTime = chartNotes.Count > 0 ? chartNotes[chartNotes.Count - 1].time : 0f;
    }

    private void SetupSelectedSong()
    {
        if (SelectedSongData.Instance == null)
        {
            return;
        }

        selectedSong = SelectedSongData.Instance.selectedSong;
        if (selectedSong != null && selectedSong.audioClip != null)
        {
            musicSource.clip = selectedSong.audioClip;
        }

        string title = selectedSong != null ? selectedSong.title : "未知曲目";
        string difficulty = SelectedSongData.Instance.selectedDifficulty;
        if (chartData != null && chartData.level > 0)
            difficulty += $" Lv.{chartData.level}";
        stageHud.SetSong(title, difficulty, chartData != null ? chartData.bpm : 0f, false);
        stageHud.SetChartNoteCount(chartNotes.Count);
    }

    private void SetupScoreManager()
    {
        scoreManager = GetComponent<ScoreManager>();
        if (scoreManager == null)
        {
            scoreManager = gameObject.AddComponent<ScoreManager>();
        }

        scoreManager.ResetScore();
    }

    private void BeginRun()
    {
        noteSpeed = NoteScrollSpeed.Read();
        fallDuration = NoteScrollSpeed.TravelTime(noteSpeed);
        if (pauseNoteSpeedSlider != null)
        {
            pauseNoteSpeedSlider.SetValueWithoutNotify(noteSpeed);
            UpdatePauseNoteSpeedLabel(noteSpeed);
        }
        inputOffsetSeconds = RhythmTiming.ReadOffset() / 1000f;

        float firstNoteTime = chartNotes.Count > 0 ? chartNotes[0].time : 0f;
        NoteSkins.SpriteFor(NoteSkins.Selected);
        if (practiceRun != null)
            StartPracticeRound();
        else
            playback.Start(musicSource, musicSource.clip, Mathf.Max(0.75f, fallDuration - firstNoteTime));
        currentSongTime = (float)playback.Time;
        nextNoteIndex = 0;
        isPaused = false;
        isFinished = false;
        stageHud.SetFeedbackVisible(true);
        stageHud.Refresh(scoreManager, currentSongTime, (float)playback.Duration);

    }

    private void StartPracticeRound()
    {
        while (activeNotes.Count > 0)
            RemoveNoteAt(activeNotes.Count - 1);
        nextNoteIndex = 0;
        scoreManager?.ResetRoundScore();
        stageHud.ClearJudgement();
        stageVisuals.Reset();
        System.Array.Clear(pressStrength, 0, pressStrength.Length);
        float first = chartNotes.Count > 0 ? chartNotes[0].time : practiceRun.Options.Start;
        practiceRun.Start(playback, musicSource, musicSource.clip, fallDuration, first);
        practiceHud?.Refresh(practiceRun, practiceRun.Options.Start);
    }

    private void UpdateSongClock()
    {
        currentSongTime = (float)playback.Time;
        if (leadInText != null)
        {
            float remaining = practiceRun != null
                ? (practiceRun.Options.Start - currentSongTime) / practiceRun.Options.Speed : -currentSongTime;
            leadInText.enabled = remaining > 0f && !playback.IsResumeApproach;
            if (leadInText.enabled)
                leadInText.text = remaining > 0.65f ? Mathf.CeilToInt(remaining).ToString() : "GO";
        }
    }

    private void SpawnDueNotes()
    {
        while (nextNoteIndex < chartNotes.Count &&
               currentSongTime + inputOffsetSeconds * PlaybackSpeed >= chartNotes[nextNoteIndex].time - fallDuration)
        {
            SpawnNote(chartNotes[nextNoteIndex]);
            nextNoteIndex++;
        }
    }

    private void SpawnNote(NoteData data)
    {
        int lane = data.lane;
        float noteHeight = GetNoteHeight(data.GetWeightType());
        float noteWidth = laneWidth * 0.78f;
        float centerX = -trackWidth * 0.5f + laneWidth * (lane + 0.5f);

        RectTransform noteRect = CreateRect("Note " + lane + " @ " + data.time.ToString("F2"), trackRect);
        SetCenteredRect(noteRect, new Vector2(noteWidth, noteHeight), new Vector2(centerX, spawnY));

        Image noteImage = noteRect.gameObject.AddComponent<Image>();
        noteImage.sprite = NoteSkins.SpriteFor(NoteSkins.Selected);
        noteImage.color = RhythmFeedback.WeightColor(data.GetWeightType());
        noteImage.raycastTarget = false;

        Outline outline = noteRect.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.Lerp(noteImage.color, Color.white, 0.28f);
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;

        activeNotes.Add(new NoteView
        {
            data = data,
            rect = noteRect,
            spawnTime = data.time - fallDuration,
            travelDuration = fallDuration
        });
    }

    private void UpdateNotes()
    {
        float speed = PlaybackSpeed;
        float judgementTime = currentSongTime + inputOffsetSeconds * speed;
        float songWindow = BadWindow * speed;

        for (int i = activeNotes.Count - 1; i >= 0; i--)
        {
            NoteView note = activeNotes[i];
            if (!note.rect.gameObject.activeSelf)
            {
                if (playback.IsResumeApproach && judgementTime < note.spawnTime)
                    continue;
                note.rect.gameObject.SetActive(true);
            }
            float progress = Mathf.Clamp01((judgementTime - note.spawnTime) / note.travelDuration);
            Vector2 position = note.rect.anchoredPosition;
            position.y = Mathf.Lerp(spawnY, judgeY, progress);
            note.rect.anchoredPosition = position;

            float proximity = 1f - Mathf.Clamp01(Mathf.Abs(judgementTime - note.data.time) / songWindow);
            float scale = 1f + proximity * 0.07f;
            note.rect.localScale = new Vector3(scale, scale, 1f);

            if (!playback.IsResumeApproach && judgementTime > note.data.time + songWindow)
            {
                stageVisuals.Hit(note.data.lane, JudgeResult.Miss);
                ApplyJudgement(JudgeResult.Miss, note.data.time);
                RemoveNoteAt(i);
            }
        }
    }

    private void HandleLaneInput()
    {
        for (int lane = 0; lane < LaneKeys.Length; lane++)
        {
            if (Input.GetKeyDown(LaneKeys[lane]))
            {
                pressStrength[lane] = 0.55f;
                if (!playback.IsResumeApproach)
                    TryHitLane(lane);
            }
            float pulse = pressStrength[lane];
            stageVisuals.SetLane(lane, pulse, Input.GetKey(LaneKeys[lane]));
            pressStrength[lane] = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 7f);
        }
    }

    private void TryHitLane(int lane)
    {
        float speed = PlaybackSpeed;
        float judgementTime = currentSongTime + inputOffsetSeconds * speed;
        int nearestIndex = -1;
        float nearestDifference = float.MaxValue;

        for (int i = 0; i < activeNotes.Count; i++)
        {
            NoteView note = activeNotes[i];
            if (note.data.lane != lane)
            {
                continue;
            }

            float difference = Mathf.Abs(judgementTime - note.data.time) / speed;
            if (difference <= BadWindow && difference < nearestDifference)
            {
                nearestDifference = difference;
                nearestIndex = i;
            }
        }

        if (nearestIndex < 0)
        {
            return;
        }

        JudgeResult result = nearestDifference <= PerfectWindow
            ? JudgeResult.Perfect
            : nearestDifference <= GoodWindow
                ? JudgeResult.Good
                : JudgeResult.Bad;

        float hitTime = activeNotes[nearestIndex].data.time;
        float delta = (judgementTime - hitTime) / speed;
        ApplyJudgement(result, hitTime, delta);
        pressStrength[lane] = result == JudgeResult.Perfect ? 1f : result == JudgeResult.Good ? 0.82f : 0.62f;
        stageVisuals.Hit(lane, result, delta);
        RemoveNoteAt(nearestIndex);
    }

    private void ApplyJudgement(JudgeResult result, float noteTime, float delta = 0f)
    {
        if (scoreManager != null)
        {
            scoreManager.ApplyTimedJudgement(result, delta, noteTime);
        }
        RhythmFeedback.PlayHit(hitAudio, result);
        stageHud.ShowJudgement(result, delta);
    }

    private void UpdateBackgroundSparkles()
    {
        backgroundElapsed += Time.unscaledDeltaTime;
        float time = backgroundElapsed;
        if (animatedBackdrop != null)
        {
            animatedBackdrop.SetAnimationTime(time);
        }

        for (int i = 0; i < backgroundSparkles.Count; i++)
        {
            Sparkle sparkle = backgroundSparkles[i];
            float wave = Mathf.Sin(time * sparkle.speed + sparkle.phase);
            sparkle.rect.anchoredPosition = sparkle.home + new Vector2(
                Mathf.Cos(time * sparkle.speed * 0.63f + sparkle.phase) * 4f,
                wave * 12f
            );

            float brightness = 0.22f + (wave + 1f) * 0.15f;
            Color color = sparkle.image.color;
            color.a = brightness;
            sparkle.image.color = color;
            float scale = 0.82f + (wave + 1f) * 0.18f;
            sparkle.rect.localScale = Vector3.one * scale;
        }
    }

    private void UpdateRunCompletion()
    {
        if (practiceRun != null)
        {
            practiceHud?.Refresh(practiceRun, currentSongTime);
            if (!practiceRun.UpdateEnd(currentSongTime, playback) ||
                nextNoteIndex < chartNotes.Count || activeNotes.Count > 0)
                return;

            practiceRun.CompleteRound(scoreManager);
            if (practiceRun.Options.Loop)
                StartPracticeRound();
            else
                FinishRun();
            return;
        }
        if (nextNoteIndex >= chartNotes.Count && activeNotes.Count == 0 &&
            currentSongTime > System.Math.Max(playback.Duration, lastNoteTime) + 0.25d)
        {
            FinishRun();
        }
    }

    private void FinishRun()
    {
        if (isFinished)
        {
            return;
        }

        isFinished = true;
        stageHud.SetFeedbackVisible(false);
        practiceHud?.SetVisible(false);
        if (musicSource != null)
        {
            musicSource.Stop();
        }

        if (scoreManager != null && practiceRun == null)
        {
            string songId = selectedSong != null ? selectedSong.songId : chartData.songId;
            string difficulty = SelectedSongData.Instance != null
                ? SelectedSongData.Instance.selectedDifficulty
                : chartData.difficulty;
            scoreManager.FinalizeRun(songId + "_Vertical2D", difficulty, chartData.recordRevision);
        }

        UpdateResultPanel();
        resultPanel.SetActive(true);
    }

    private void UpdateResultPanel()
    {
        resultTimingView?.Show(scoreManager != null ? scoreManager.Timing : null);
        if (mistakePracticeView.Show(scoreManager?.Mistakes, (float)playback.Duration, practiceRun?.Options))
        {
            resultRetry.anchoredPosition = new Vector2(resultRetry.anchoredPosition.x, -332f);
            resultSelect.anchoredPosition = new Vector2(resultSelect.anchoredPosition.x, -332f);
        }
        if (scoreManager == null)
        {
            resultTitleText.text = "演奏结束";
            resultDetailsText.text = "本局数据暂不可用";
            return;
        }

        string grade = scoreManager.GetGrade();
        resultTitleText.text = practiceRun != null ? "练习结算" : grade + " 评级";
        resultTitleText.color = grade == "S"
            ? new Color32(255, 224, 126, 255)
            : grade == "A"
                ? new Color32(99, 230, 203, 255)
                : new Color32(172, 205, 255, 255);

        resultDetailsText.text =
            $"{selectedSong.title} · {SelectedSongData.Instance.selectedDifficulty}\n" +
            $"得分  {scoreManager.score:N0}     准确率  {scoreManager.GetAccuracy():F1}%\n" +
            $"最高连击  {scoreManager.maxCombo}\n" +
            $"PERFECT {scoreManager.perfectCount}    GOOD {scoreManager.goodCount}    " +
            $"BAD {scoreManager.badCount}    MISS {scoreManager.missCount}\n" +
            (practiceRun != null ? practiceRun.Summary :
                $"本曲最佳  {scoreManager.bestScore:N0} / 连击 {scoreManager.bestCombo}");
    }

    private void PauseGame()
    {
        if (isPaused || isFinished)
        {
            return;
        }

        isPaused = true;
        practiceHud?.SetVisible(false);
        playback.Pause();
        stageVisuals.Reset();
        stageHud.SetFeedbackVisible(false);
        leadInText.enabled = false;
        foreach (NoteView note in activeNotes)
            note.rect.gameObject.SetActive(false);

        if (pauseNoteSpeedSlider != null)
        {
            pauseNoteSpeedSlider.SetValueWithoutNotify(noteSpeed);
            UpdatePauseNoteSpeedLabel(noteSpeed);
        }
        pauseOffsetSlider.SetValueWithoutNotify(inputOffsetSeconds * 1000f);
        UpdatePauseOffsetLabel(inputOffsetSeconds * 1000f);
        pausePanel.SetActive(true);
    }

    private void ResumeGame()
    {
        if (!isPaused || isFinished || resumeAt > 0f)
        {
            return;
        }

        pausePanel.SetActive(false);
        resumeAt = Time.unscaledTime + ResumeCountdownUI.ResumeSeconds;
        leadInText.text = "3";
        leadInText.enabled = true;
    }

    private void ResumeNotesFromTop()
    {
        float earliest = (float)playback.ResumeChartTime;
        foreach (NoteView note in activeNotes)
        {
            earliest = Mathf.Min(earliest, note.data.time);
            note.travelDuration = fallDuration;
            note.spawnTime = note.data.time - fallDuration;
            note.rect.anchoredPosition = new Vector2(note.rect.anchoredPosition.x, spawnY);
        }
        playback.ResumeFromTop(fallDuration, earliest, inputOffsetSeconds);
    }

    private void RetryGame()
    {
        StopMusic();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void ReturnToSongSelect()
    {
        StopMusic();
        SceneManager.LoadScene("SongSelectScene");
    }

    private void ReturnToMainMenu()
    {
        StopMusic();
        SceneManager.LoadScene("MainMenuScene");
    }

    private void StopMusic()
    {
        if (musicSource != null)
        {
            musicSource.Stop();
        }
    }

    private void RemoveNoteAt(int index)
    {
        NoteView note = activeNotes[index];
        activeNotes.RemoveAt(index);
        if (note.rect != null)
        {
            Destroy(note.rect.gameObject);
        }
    }

    private void ShowLoadError()
    {
        stageHud.SetSong("无法读取所选歌曲或谱面", "—", 0f, false);

        if (resultTitleText != null)
        {
            resultTitleText.text = "谱面载入失败";
            resultTitleText.color = new Color32(255, 130, 145, 255);
        }

        if (resultDetailsText != null)
        {
            resultDetailsText.text = "请返回选曲页重新选择歌曲和难度。";
        }

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }

        isFinished = true;
    }

    private TMP_Text CreateText(string objectName, Transform parent, Vector2 position, Vector2 size, float fontSize)
    {
        GameObject textObject = CreateUiObject(objectName, parent, typeof(TextMeshProUGUI));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.fontSizeMin = Mathf.Max(14f, fontSize - 6f);
        text.fontSizeMax = fontSize;
        text.enableAutoSizing = true;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(
        string objectName,
        Transform parent,
        Vector2 position,
        Vector2 size,
        string label,
        Color color,
        float fontSize,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject buttonObject = CreateUiObject(objectName, parent, typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Button button = buttonObject.GetComponent<Button>();
        RhythmUITheme.StyleButton(button, color, Color.white);
        button.onClick.AddListener(onClick);

        TMP_Text buttonText = CreateText("Label", buttonObject.transform, Vector2.zero, size - new Vector2(18f, 8f), fontSize);
        buttonText.rectTransform.anchorMin = Vector2.zero;
        buttonText.rectTransform.anchorMax = Vector2.one;
        buttonText.rectTransform.offsetMin = new Vector2(8f, 4f);
        buttonText.rectTransform.offsetMax = new Vector2(-8f, -4f);
        buttonText.text = label;
        buttonText.color = Color.white;
        buttonText.fontStyle = FontStyles.Bold;
        buttonText.raycastTarget = false;
        return button;
    }

    private void SetPanelImage(GameObject panelObject, Color color, Color outlineColor)
    {
        Image image = panelObject.GetComponent<Image>();
        if (image == null)
        {
            image = panelObject.AddComponent<Image>();
        }
        RhythmUITheme.StylePanel(image, color);
        image.raycastTarget = true;

        Outline outline = panelObject.GetComponent<Outline>();
        if (outline == null)
        {
            outline = panelObject.AddComponent<Outline>();
        }
        outline.effectColor = Color.Lerp(outlineColor, RhythmUITheme.Primary, 0.28f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private static GameObject CreateUiObject(string objectName, Transform parent, params System.Type[] components)
    {
        List<System.Type> componentTypes = new List<System.Type> { typeof(RectTransform), typeof(CanvasRenderer) };
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] != typeof(RectTransform) && components[i] != typeof(CanvasRenderer))
            {
                componentTypes.Add(components[i]);
            }
        }

        GameObject uiObject = new GameObject(objectName, componentTypes.ToArray());
        uiObject.layer = 5;
        uiObject.transform.SetParent(parent, false);
        return uiObject;
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        return CreateUiObject(objectName, parent).GetComponent<RectTransform>();
    }

    private static void SetCenteredRect(RectTransform rect, Vector2 size, Vector2 position)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null)
        {
            return circleSprite;
        }

        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Vertical Rhythm Sparkle Texture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pixels = new Color32[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.46f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius + 1f - distance));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        circleSprite.name = "Vertical Rhythm Sparkle";
        circleSprite.hideFlags = HideFlags.HideAndDontSave;
        return circleSprite;
    }

    private static float GetNoteHeight(WeightType weightType)
    {
        switch (weightType)
        {
            case WeightType.Heavy: return 38f;
            case WeightType.Light: return 24f;
            case WeightType.Stabilize: return 31f;
            default: return 30f;
        }
    }
}
