using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class Stage2DVisuals
{
    private const int LaneCount = 4;
    private static Sprite columnGlow;
    private static readonly Color LineColor = new Color32(162, 226, 255, 255);
    private readonly Image[] guides = new Image[36];
    private readonly Image[] laneGlows = new Image[LaneCount];
    private readonly Image[] receptors = new Image[LaneCount];
    private readonly Image[] keycaps = new Image[LaneCount];
    private readonly JudgementImpactView impacts;
    private readonly float laneWidth, spawnY, judgeY;

    internal RectTransform Track { get; }

    internal Stage2DVisuals(Transform parent, float width, float height, float spawn, float judge, KeyCode[] keys)
    {
        laneWidth = width / LaneCount;
        spawnY = spawn;
        judgeY = judge;
        Image plate = TimingPanelUi.ImageAt(parent, "Vertical Track", Vector2.zero,
            new Vector2(width, height), RhythmUITheme.Ink);
        RhythmUITheme.StylePanel(plate, new Color32(5, 11, 24, 246));
        Outline frame = plate.gameObject.AddComponent<Outline>();
        frame.effectColor = new Color32(97, 154, 206, 120);
        frame.effectDistance = new Vector2(1.5f, -1.5f);
        Track = plate.rectTransform;

        float fieldHeight = spawnY - judgeY;
        for (int lane = 0; lane < LaneCount; lane++)
        {
            float x = LaneX(lane);
            Color tint = StagePalette.Lane(lane);
            Plate("Lane Surface", x, (spawnY + judgeY) / 2f, laneWidth - 3f, fieldHeight,
                lane % 2 == 0 ? new Color32(15, 27, 48, 245) : new Color32(20, 31, 57, 245));
            Plate("Inner Rail", x - laneWidth * 0.5f + 2f, (spawnY + judgeY) / 2f, 2f, fieldHeight,
                StagePalette.Alpha(tint, 0.31f));
            Plate("Entry Light", x, spawnY + 8f, laneWidth - 15f, 2f, StagePalette.Alpha(tint, 0.66f));
            laneGlows[lane] = Plate("Lane Light", x, judgeY + fieldHeight * 0.37f, laneWidth - 6f,
                fieldHeight * 0.74f, StagePalette.Alpha(tint, 0f));
            laneGlows[lane].sprite = GetColumnGlow();
        }
        for (int i = 0; i < guides.Length; i++)
        {
            guides[i] = Plate("Beat Guide", 0f, judgeY, width - 5f, 1f, Color.clear);
            guides[i].enabled = false;
        }

        Plate("Lower Deck", 0f, (-height * 0.5f + judgeY) * 0.5f, width - 10f, judgeY + height * 0.5f,
            new Color32(15, 26, 47, 255));
        Image glow = Plate("Judgement Glow", 0f, judgeY, width - 8f, 24f, new Color32(99, 190, 247, 45));
        glow.sprite = RhythmUITheme.RoundedSprite;
        Plate("Judgement Core", 0f, judgeY, width - 10f, 3f, LineColor);

        for (int lane = 0; lane < LaneCount; lane++)
        {
            Color tint = StagePalette.Lane(lane);
            float x = LaneX(lane);
            receptors[lane] = Plate("Lane Receiver", x, judgeY, laneWidth * 0.85f, 36f,
                StagePalette.Alpha(tint, 0.65f));
            receptors[lane].sprite = NoteSkins.SpriteFor(0);
            keycaps[lane] = Plate("Keycap", x, -height * 0.5f + 38f, laneWidth * 0.59f, 42f, RhythmUITheme.PanelRaised);
            RhythmUITheme.StylePanel(keycaps[lane], RhythmUITheme.PanelRaised, false);
            TimingPanelUi.Label(keycaps[lane].rectTransform, "Key", keys[lane].ToString(), Vector2.zero,
                new Vector2(54f, 32f), TMP_Settings.defaultFontAsset, 22f, tint, true);
        }
        impacts = JudgementImpactView.Create((RectTransform)parent);
        Reset();
    }

    internal void Reset()
    {
        impacts.Clear();
        for (int lane = 0; lane < LaneCount; lane++)
            SetLane(lane, 0f, false);
    }

    internal void Hit(int lane, JudgeResult result, float delta = 0f)
    {
        var center = new Vector3(LaneX(lane), judgeY, 0f);
        var edge = center + Vector3.right * (laneWidth * 0.47f);
        impacts.Play(Track.TransformPoint(center), Track.TransformPoint(edge), result, delta);
    }

    internal void SetLane(int lane, float pulse, bool held)
    {
        Color accent = StagePalette.Lane(lane);
        float brightness = Mathf.Max(pulse, held ? 0.25f : 0f);
        receptors[lane].color = Color.Lerp(StagePalette.Alpha(accent, 0.66f), Color.white, brightness * 0.79f);
        keycaps[lane].color = Color.Lerp(RhythmUITheme.PanelRaised, accent, brightness * 0.48f);
        laneGlows[lane].color = StagePalette.Alpha(accent, brightness * 0.32f);
    }

    internal void Tick(float time, float bpm, float beatOffset, float[] beatTimes, float travel, float sectionStart, float sectionEnd)
    {
        UpdateGuides(time, bpm, beatOffset, beatTimes, travel, sectionStart, sectionEnd);
    }

    private void UpdateGuides(float time, float bpm, float offset, float[] beatTimes, float travel, float sectionStart, float sectionEnd)
    {
        int used = 0;
        if (travel > 0f)
        {
            var beats = new StageBeatCursor(beatTimes, Mathf.Max(time, sectionStart), bpm, offset);
            float limit = Mathf.Min(time + travel, sectionEnd);
            while (used < guides.Length && beats.Next(limit, out float beatTime, out bool bar))
            {
                float distance = Mathf.Clamp01((beatTime - time) / travel);
                Image guide = guides[used++];
                guide.enabled = true;
                guide.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(judgeY, spawnY, distance));
                guide.color = new Color(0.61f, 0.79f, 1f, (bar ? 0.32f : 0.15f) * (1f - distance * 0.85f));
            }
        }
        for (int i = used; i < guides.Length; i++)
            guides[i].enabled = false;
    }

    private float LaneX(int lane) => (lane - (LaneCount - 1) * 0.5f) * laneWidth;

    private Image Plate(string name, float x, float y, float width, float height, Color color) =>
        TimingPanelUi.ImageAt(Track, name, new Vector2(x, y), new Vector2(width, height), color);

    private static Sprite GetColumnGlow()
    {
        if (columnGlow != null)
            return columnGlow;
        const int height = 32;
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags = HideFlags.DontSave;
        var pixels = new Color[height];
        for (int i = 0; i < height; i++)
        {
            float fade = 1f - i / (height - 1f);
            pixels[i] = new Color(1f, 1f, 1f, fade * fade);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        columnGlow = Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
        columnGlow.hideFlags = HideFlags.DontSave;
        return columnGlow;
    }
}
