using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TimingCalibrationPanel : MonoBehaviour
{
    private const int WarmupBeats = 4;
    private const int MeasuredBeats = 16;
    private const int MinimumSamples = 10;
    private const int TotalBeats = WarmupBeats + MeasuredBeats;
    private const double BeatSeconds = 0.5d;
    private const double TapWindow = 0.23d;
    private const float MaxDeviationMs = 45f;
    private const float ProgressWidth = 548f;

    private readonly List<float> samples = new List<float>(MeasuredBeats);
    private readonly bool[] tapped = new bool[MeasuredBeats];
    private TMP_Text currentText, progressText, feedbackText, resultText;
    private Image progressFill;
    private Button measureButton, verifyButton, applyButton;
    private AudioSource clickSource;
    private AudioClip clickTrack;
    private Action<float> applyOffset;
    private double startDsp;
    private float suggestedOffset, feedbackOffset, feedbackUntil;
    private bool running, verifying, suggestionAvailable;

    internal static TimingCalibrationPanel Create(Transform parent, TMP_FontAsset font, Action<float> apply, Action close)
    {
        RectTransform overlay = TimingPanelUi.Rect(parent, "Timing Calibration", Vector2.zero, Vector2.zero, typeof(Image));
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        Image shade = overlay.GetComponent<Image>();
        shade.color = new Color32(2, 7, 18, 248);
        shade.raycastTarget = true;
        var panel = overlay.gameObject.AddComponent<TimingCalibrationPanel>();
        panel.applyOffset = apply;
        panel.Build(overlay, font, close);
        overlay.gameObject.SetActive(false);
        return panel;
    }

    private void Build(RectTransform overlay, TMP_FontAsset font, Action close)
    {
        Image card = TimingPanelUi.ImageAt(overlay, "Calibration Card", Vector2.zero,
            new Vector2(744f, 598f), RhythmUITheme.Panel);
        RhythmUITheme.StylePanel(card, RhythmUITheme.Panel);
        RectTransform rect = card.rectTransform;
        TimingPanelUi.Label(rect, "Calibration Title", "跟拍校准", new Vector2(0f, 245f),
            new Vector2(620f, 56f), font, 37f, RhythmUITheme.Text, true);
        TimingPanelUi.Label(rect, "Instructions", "听到每一拍时按空格。前 4 拍用于找节奏，随后采样 16 拍。\n请使用平时打歌的耳机或扬声器。",
            new Vector2(0f, 171f), new Vector2(630f, 82f), font, 20f, RhythmUITheme.MutedText);
        currentText = TimingPanelUi.Label(rect, "Current Offset", "", new Vector2(0f, 105f),
            new Vector2(600f, 32f), font, 20f, RhythmUITheme.Text, true);
        progressText = TimingPanelUi.Label(rect, "Calibration State", "", new Vector2(0f, 47f),
            new Vector2(600f, 38f), font, 23f, RhythmUITheme.Text, true);
        TimingPanelUi.ImageAt(rect, "Progress Track", new Vector2(0f, 10f), new Vector2(ProgressWidth, 8f),
            RhythmUITheme.PanelRaised);
        progressFill = TimingPanelUi.ImageAt(rect, "Progress Fill", new Vector2(-ProgressWidth * 0.5f, 10f),
            new Vector2(0f, 8f), RhythmUITheme.Primary);
        progressFill.rectTransform.pivot = new Vector2(0f, 0.5f);
        feedbackText = TimingPanelUi.Label(rect, "Tap Feedback", "", new Vector2(0f, -26f),
            new Vector2(600f, 30f), font, 18f, RhythmUITheme.Primary);
        resultText = TimingPanelUi.Label(rect, "Calibration Result", "", new Vector2(0f, -101f),
            new Vector2(630f, 98f), font, 20f, RhythmUITheme.Gold);
        var size = new Vector2(180f, 48f);
        measureButton = TimingPanelUi.ButtonAt(rect, "开始测量", new Vector2(-199f, -192f), size, font,
            () => Begin(false), true);
        verifyButton = TimingPanelUi.ButtonAt(rect, "试听验证", new Vector2(0f, -192f), size, font,
            () => Begin(true));
        applyButton = TimingPanelUi.ButtonAt(rect, "应用建议", new Vector2(199f, -192f), size, font,
            ApplySuggestion);
        TimingPanelUi.ButtonAt(rect, "返回设置", new Vector2(0f, -252f), size, font, () => close());

        clickSource = gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 0f;
        clickSource.volume = 0.85f;
    }

    internal void Open()
    {
        gameObject.SetActive(true);
        suggestionAvailable = false;
        currentText.text = "当前判定偏移  " + RhythmTiming.FormatOffset(RhythmTiming.ReadOffset());
        progressText.text = "准备就绪";
        feedbackText.text = "";
        resultText.text = "测量完成后可验证建议，或手动应用到 2D 和 3D 演奏。";
        SetProgress(0f);
        RefreshButtons();
    }

    private void Begin(bool verify)
    {
        if (running || (verify && !suggestionAvailable))
            return;
        if (AudioListener.volume <= 0.001f)
        {
            resultText.text = "请先返回设置调高主音量。";
            return;
        }

        verifying = verify;
        feedbackOffset = verify ? suggestedOffset : RhythmTiming.ReadOffset();
        if (!verify)
            suggestionAvailable = false;
        Array.Clear(tapped, 0, tapped.Length);
        samples.Clear();
        if (clickTrack == null)
            clickTrack = CreateClickTrack();
        clickSource.Stop();
        clickSource.clip = clickTrack;
        startDsp = AudioSettings.dspTime + 0.25d;
        clickSource.PlayScheduled(startDsp);
        running = true;
        progressText.text = "准备跟拍";
        feedbackText.text = "";
        resultText.text = verify ? "试听使用建议偏移  " + RhythmTiming.FormatOffset(suggestedOffset) : "";
        SetProgress(0f);
        RefreshButtons();
    }

    private void Update()
    {
        if (!running)
            return;
        double elapsed = AudioSettings.dspTime - startDsp;
        if (elapsed >= TotalBeats * BeatSeconds)
        {
            Finish();
            return;
        }

        bool inSamplePhase = elapsed >= (WarmupBeats - 0.5d) * BeatSeconds;
        if (inSamplePhase && Input.GetKeyDown(KeyCode.Space))
            RecordTap(elapsed);
        progressText.text = inSamplePhase ? $"已采集  {samples.Count} / {MeasuredBeats} 拍" : "跟随节拍预备";
        SetProgress(Mathf.Clamp01((float)((elapsed - WarmupBeats * BeatSeconds) / (MeasuredBeats * BeatSeconds))));
        if (Time.unscaledTime >= feedbackUntil && feedbackText.text.Length != 0)
            feedbackText.text = "";
    }

    private void RecordTap(double elapsed)
    {
        int beat = (int)Math.Round(elapsed / BeatSeconds);
        int index = beat - WarmupBeats;
        double delta = elapsed - beat * BeatSeconds;
        if (index < 0 || index >= tapped.Length || tapped[index] || Math.Abs(delta) > TapWindow)
            return;
        tapped[index] = true;
        float rawMs = (float)(delta * 1000d);
        samples.Add(rawMs);
        int residual = Mathf.RoundToInt(rawMs + feedbackOffset);
        feedbackText.text = Mathf.Abs(residual) < RhythmTiming.NearCenterMs ? "准时" :
            $"偏{(residual < 0 ? "早" : "晚")} {Mathf.Abs(residual)} ms";
        feedbackUntil = Time.unscaledTime + 0.42f;
    }

    private void Finish()
    {
        running = false;
        clickSource.Stop();
        SetProgress(1f);
        feedbackText.text = "";
        progressText.text = $"完成 · {samples.Count} 个有效样本";
        if (samples.Count < MinimumSamples)
            resultText.text = $"至少需要 {MinimumSamples} 个有效样本，请跟着每拍重试。";
        else
        {
            float median = RhythmTiming.Median(samples.ToArray());
            var deviations = new float[samples.Count];
            for (int i = 0; i < deviations.Length; i++)
                deviations[i] = Mathf.Abs(samples[i] - median);
            float deviation = RhythmTiming.Median(deviations);
            if (deviation > MaxDeviationMs)
                resultText.text = "这轮的击打波动较大，请稳定跟拍后重试。";
            else if (verifying)
            {
                float currentResidual = median + RhythmTiming.ReadOffset();
                float trialResidual = median + suggestedOffset;
                resultText.text = $"同一轮击打的估计偏差\n当前 {RhythmTiming.FormatOffset(currentResidual)}   ·   建议 {RhythmTiming.FormatOffset(trialResidual)}";
            }
            else if (-median < RhythmTiming.MinOffsetMs || -median > RhythmTiming.MaxOffsetMs)
                resultText.text = "测得的偏移超出了可调范围，请检查音频设备后重试。";
            else
            {
                suggestedOffset = Mathf.Round(-median);
                suggestionAvailable = true;
                resultText.text = $"建议判定偏移  {RhythmTiming.FormatOffset(suggestedOffset)}\n可以先试听验证，再选择是否应用。";
            }
        }
        RefreshButtons();
    }

    private void ApplySuggestion()
    {
        if (!suggestionAvailable || running)
            return;
        applyOffset(suggestedOffset);
        currentText.text = "当前判定偏移  " + RhythmTiming.FormatOffset(RhythmTiming.ReadOffset());
        resultText.text = "偏移已保存，进入演奏时生效。";
        RefreshButtons();
    }

    private void SetProgress(float fraction)
    {
        progressFill.rectTransform.sizeDelta = new Vector2(ProgressWidth * fraction, 8f);
    }

    private void RefreshButtons()
    {
        measureButton.interactable = !running;
        verifyButton.interactable = !running && suggestionAvailable;
        applyButton.interactable = !running && suggestionAvailable &&
            Mathf.Abs(RhythmTiming.ReadOffset() - suggestedOffset) > 0.01f;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused || !running)
            return;
        StopCalibration();
        progressText.text = "校准已中断";
        feedbackText.text = "";
        resultText.text = "窗口失去焦点，请重新开始这一轮。";
        RefreshButtons();
    }

    private void OnDisable() => StopCalibration();

    private void StopCalibration()
    {
        running = false;
        if (clickSource != null)
            clickSource.Stop();
    }

    private void OnDestroy()
    {
        if (clickTrack != null)
            Destroy(clickTrack);
    }

    private static AudioClip CreateClickTrack()
    {
        const int rate = 44100;
        int interval = (int)(rate * BeatSeconds);
        int clickLength = (int)(rate * 0.05f);
        var data = new float[TotalBeats * interval];
        for (int beat = 0; beat < TotalBeats; beat++)
        {
            float frequency = beat % 4 == 0 ? 1150f : 920f;
            for (int i = 0; i < clickLength; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Min(1f, t * 1500f) * Mathf.Exp(-t * 90f) * (1f - i / (float)clickLength);
                data[beat * interval + i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.65f * envelope;
            }
        }
        var clip = AudioClip.Create("Calibration Click Track", data.Length, 1, rate, false);
        clip.hideFlags = HideFlags.DontSave;
        clip.SetData(data, 0);
        return clip;
    }
}
