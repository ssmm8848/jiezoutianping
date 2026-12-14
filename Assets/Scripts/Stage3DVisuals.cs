using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

internal sealed class Stage3DVisuals
{
    private const int Lanes = 4;
    private const int DeckSegments = 12;
    private const float DeckClearance = 0.42f;
    private readonly List<Vector3> vertices = new List<Vector3>(1184);
    private readonly List<Color> colors = new List<Color>(1184);
    private readonly List<int> triangles = new List<int>(1776);
    private readonly Vector3[] starts = new Vector3[Lanes], ends = new Vector3[Lanes];
    private readonly float[] laneDepths = new float[Lanes];
    private readonly Image[] keycaps = new Image[Lanes];
    private readonly Mesh mesh;
    private readonly Material material;
    private readonly NoteSpawner spawner;
    private readonly JudgeLineController judgeLine;
    private readonly RhythmInput input;
    private readonly RectTransform canvas;
    private readonly Camera camera;
    private readonly JudgementImpactView impacts;
    private readonly float baseFov;
    private readonly float halfLane;
    private readonly float gravityBend;
    private float lastAspect;

    internal static Stage3DVisuals Create(Transform owner, RectTransform overlay, NoteSpawner spawner,
        JudgeLineController judgeLine, RhythmInput input)
    {
        Shader shader = Resources.Load<Shader>("StageVertexColor");
        if (shader == null || !shader.isSupported || spawner == null || spawner.spawnPoints == null ||
            spawner.judgePoints == null || spawner.spawnPoints.Length < Lanes || spawner.judgePoints.Length < Lanes)
            return null;
        for (int i = 0; i < Lanes; i++)
            if (spawner.spawnPoints[i] == null || spawner.judgePoints[i] == null)
                return null;
        return new Stage3DVisuals(owner, overlay, spawner, judgeLine, input, shader);
    }

    private Stage3DVisuals(Transform owner, RectTransform overlay, NoteSpawner spawner,
        JudgeLineController judgeLine, RhythmInput input, Shader shader)
    {
        this.spawner = spawner;
        this.judgeLine = judgeLine;
        this.input = input;
        canvas = overlay;
        camera = Camera.main;
        baseFov = camera != null ? Mathf.Max(camera.fieldOfView, 56f) : 56f;
        if (spawner.notePrefab != null && spawner.notePrefab.TryGetComponent(out Note prefab))
            gravityBend = prefab.gravityBendStrength;
        float gap = Mathf.Abs(spawner.judgePoints[0].position.x - spawner.judgePoints[1].position.x);
        halfLane = Mathf.Clamp(gap * 0.47f, 0.35f, 0.99f);
        if (canvas != null && camera != null)
        {
            impacts = JudgementImpactView.Create(canvas, camera);
            impacts.transform.SetAsFirstSibling();
        }
        var deck = new GameObject("Stage Deck", typeof(MeshFilter), typeof(MeshRenderer));
        deck.transform.SetParent(owner, false);
        deck.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        mesh = new Mesh { name = "Gravity Beat Stage Deck", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        material = new Material(shader) { name = "Gravity Beat Stage Finish", hideFlags = HideFlags.DontSave };
        deck.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = deck.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        string[] defaults = { "S", "D", "J", "K" };
        for (int i = 0; i < Lanes; i++)
        {
            HideMarker(spawner.spawnPoints[i], "SpawnMarker");
            HideMarker(spawner.judgePoints[i], "JudgeMarker");
            if (canvas == null || camera == null)
                continue;
            keycaps[i] = TimingPanelUi.ImageAt(canvas, "Projected Lane Key", Vector2.zero, new Vector2(48f, 33f),
                RhythmUITheme.Panel);
            RhythmUITheme.StylePanel(keycaps[i], RhythmUITheme.Panel, false);
            keycaps[i].transform.SetAsFirstSibling();
            TimingPanelUi.Label(keycaps[i].transform, "Key Label", input != null ? input.GetLaneKey(i).ToString() : defaults[i],
                Vector2.zero, new Vector2(44f, 28f), TMP_Settings.defaultFontAsset, 19f, StagePalette.Lane(i), true);
        }
        GameObject legacyLanes = GameObject.Find("LaneRoot");
        if (legacyLanes != null)
            foreach (Renderer legacy in legacyLanes.GetComponentsInChildren<Renderer>(true))
                legacy.enabled = false;
        if (judgeLine != null && judgeLine.judgeLine != null)
        {
            Renderer legacy = judgeLine.judgeLine.GetComponent<Renderer>();
            if (legacy != null)
                legacy.enabled = false;
        }
        Draw(0f, 0f, 0f, null, 0f, 0f);
    }

    internal bool PlayImpact(Vector3 position, JudgeResult result, float delta)
    {
        if (impacts == null)
            return false;
        impacts.Play(position, position + Vector3.right * halfLane, result, delta);
        return true;
    }

    internal void ClearImpacts() => impacts?.Clear();

    internal bool TryGetNeutralJudgeHeight(out float height)
    {
        height = 0f;
        if (camera == null || canvas == null)
            return false;

        Vector3 midpoint = (ends[1] + ends[2]) * 0.5f;
        if (judgeLine != null)
            midpoint.y -= judgeLine.offsetY;
        Vector3 screen = camera.WorldToScreenPoint(midpoint);
        if (screen.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 local))
            return false;
        height = local.y - canvas.rect.center.y;
        return true;
    }

    internal void Draw(float time, float bpm, float beatOffset, float[] beatTimes, float sectionStart, float sectionEnd)
    {
        FitCamera();
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        float gravityOffset = judgeLine != null ? judgeLine.offsetY : 0f;
        for (int i = 0; i < Lanes; i++)
        {
            starts[i] = spawner.spawnPoints[i].position;
            ends[i] = spawner.judgePoints[i].position;
            laneDepths[i] = Mathf.Max(0.25f, Mathf.Abs(starts[i].z - ends[i].z));
            DrawLane(i, gravityOffset);
        }

        DrawBeats(time, bpm, beatOffset, beatTimes, sectionStart, sectionEnd, gravityOffset);
        float shake = judgeLine != null ? judgeLine.shakeOffsetY : 0f;
        Color neutral = new Color32(147, 223, 255, 255);
        Color field = gravityOffset >= 0f ? new Color32(101, 202, 255, 255) : new Color32(255, 156, 100, 255);
        Color line = Color.Lerp(neutral, field, Mathf.Clamp01(Mathf.Abs(gravityOffset)));
        if (judgeLine != null && Mathf.Abs(gravityOffset) >= judgeLine.visualDangerOffset)
            line = new Color32(255, 95, 129, 255);

        for (int lane = 0; lane < Lanes; lane++)
        {
            Vector3 judged = ends[lane];
            float pulse = input != null ? input.GetLanePulse(lane) : 0f;
            Vector3 baseCenter = judged - Vector3.up * 0.13f;
            Color deckColor = Color.Lerp(new Color32(18, 29, 52, 255), StagePalette.Lane(lane), pulse * 0.42f);
            Cross(baseCenter, halfLane * 0.95f, 0.18f, deckColor);
            Vector3 front = baseCenter + Vector3.back * 0.18f;
            Strip(front - Vector3.up * 0.08f, front, -halfLane * 0.95f, halfLane * 0.95f,
                new Color32(8, 15, 30, 255), Color.Lerp(deckColor, line, 0.22f));
            // Keep the impact animation on the receiver plane so it cannot move the note target.
            Vector3 stripe = baseCenter + Vector3.up * 0.009f + Vector3.forward * (shake * 0.6f);
            Cross(stripe, halfLane * 0.82f, 0.018f + Mathf.Abs(shake) * 0.065f, line);
            Cross(baseCenter + Vector3.up * 0.012f + Vector3.back * 0.14f, halfLane * 0.68f, 0.018f,
                Color.Lerp(deckColor, StagePalette.Lane(lane), 0.4f));
            UpdateKey(lane, judged, pulse);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0, false);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(50f, 24f, 80f));
    }

    private void DrawLane(int lane, float gravityOffset)
    {
        Color accent = StagePalette.Lane(lane);
        float pulse = input != null ? input.GetLanePulse(lane) : 0f;
        Color nearDeck = lane % 2 == 0 ? new Color32(15, 27, 49, 255) : new Color32(20, 30, 54, 255);
        Color farDeck = new Color32(7, 13, 29, 255);
        Color nearRail = Color.Lerp(nearDeck, accent, 0.48f + pulse * 0.42f);
        Color farRail = Color.Lerp(farDeck, accent, 0.24f);
        nearDeck = Color.Lerp(nearDeck, accent, pulse * 0.32f);

        float entry = 0.21f / laneDepths[lane];
        Vector3 lift = Vector3.up * 0.009f;
        Vector3 near = DeckPosition(lane, entry, gravityOffset);
        for (int segment = 1; segment <= DeckSegments; segment++)
        {
            float a = (segment - 1f) / DeckSegments;
            float b = segment / (float)DeckSegments;
            Vector3 far = DeckPosition(lane, Mathf.Lerp(entry, 1f, b), gravityOffset);
            Strip(near, far, -halfLane, halfLane, Color.Lerp(nearDeck, farDeck, a), Color.Lerp(nearDeck, farDeck, b));
            Color railA = Color.Lerp(nearRail, farRail, a);
            Color railB = Color.Lerp(nearRail, farRail, b);
            Strip(near + lift, far + lift, -halfLane, -halfLane + 0.035f, railA, railB);
            Strip(near + lift, far + lift, halfLane - 0.035f, halfLane, railA, railB);
            if (b <= 0.42f)
                Strip(near + lift, far + lift, -0.025f, 0.025f,
                    Color.Lerp(nearRail, nearDeck, a / 0.42f), Color.Lerp(nearRail, nearDeck, b / 0.42f));
            near = far;
        }
        Cross(near + lift, halfLane * 0.88f, 0.045f, Color.Lerp(farDeck, accent, 0.55f));
    }

    private Vector3 DeckPosition(int lane, float distance, float gravityOffset)
    {
        return Note.PathPosition(starts[lane], ends[lane], 1f - distance, gravityOffset, gravityBend)
            - Vector3.up * DeckClearance;
    }

    private void FitCamera()
    {
        if (camera == null || Mathf.Approximately(lastAspect, camera.aspect))
            return;
        lastAspect = camera.aspect;
        // Reserve vertical room for a lowered judge line, and horizontal room on narrower windows.
        float aspectFactor = Mathf.Max(1f, 1.68f / Mathf.Max(0.5f, lastAspect));
        float fov = 2f * Mathf.Atan(Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) * aspectFactor) * Mathf.Rad2Deg;
        camera.fieldOfView = Mathf.Min(78f, fov);
    }

    private void DrawBeats(float time, float bpm, float offset, float[] beatTimes, float sectionStart, float sectionEnd,
        float gravityOffset)
    {
        float travel = spawner.GetSpawnAheadTime();
        if (travel <= 0f)
            return;
        var beats = new StageBeatCursor(beatTimes, Mathf.Max(time, sectionStart), bpm, offset);
        float limit = Mathf.Min(time + travel, sectionEnd);
        for (int i = 0; i < 36 && beats.Next(limit, out float beatTime, out bool major); i++)
        {
            float progress = Mathf.Clamp01((beatTime - time) / travel);
            Color tint = Color.Lerp(new Color32(18, 31, 53, 255), new Color32(105, 182, 233, 255),
                (major ? 0.55f : 0.28f) * (1f - progress * 0.8f));
            for (int lane = 0; lane < Lanes; lane++)
            {
                if (progress * laneDepths[lane] < 0.24f)
                    continue;
                float halfDepth = (major ? 0.025f : 0.011f) / laneDepths[lane];
                Vector3 lift = Vector3.up * 0.023f;
                Vector3 near = DeckPosition(lane, progress - halfDepth, gravityOffset) + lift;
                Vector3 far = DeckPosition(lane, Mathf.Min(1f, progress + halfDepth), gravityOffset) + lift;
                Strip(near, far, -halfLane * 0.93f, halfLane * 0.93f, tint, tint);
            }
        }
    }

    private void UpdateKey(int lane, Vector3 position, float pulse)
    {
        Image key = keycaps[lane];
        if (key == null || camera == null)
            return;
        Vector3 screen = camera.WorldToScreenPoint(position);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 local))
            return;
        local.y = Mathf.Max(canvas.rect.yMin + 23f, local.y - 40f);
        key.rectTransform.localPosition = new Vector3(local.x, local.y, 0f);
        key.color = Color.Lerp(RhythmUITheme.Panel, StagePalette.Lane(lane), pulse * 0.42f);
    }

    private void Cross(Vector3 center, float width, float depth, Color tint)
    {
        Strip(center - Vector3.forward * depth, center + Vector3.forward * depth, -width, width, tint, tint);
    }

    private void Strip(Vector3 near, Vector3 far, float left, float right, Color nearColor, Color farColor)
    {
        int index = vertices.Count;
        vertices.Add(near + Vector3.right * left);
        vertices.Add(far + Vector3.right * left);
        vertices.Add(far + Vector3.right * right);
        vertices.Add(near + Vector3.right * right);
        colors.Add(nearColor);
        colors.Add(farColor);
        colors.Add(farColor);
        colors.Add(nearColor);
        triangles.Add(index);
        triangles.Add(index + 1);
        triangles.Add(index + 2);
        triangles.Add(index);
        triangles.Add(index + 2);
        triangles.Add(index + 3);
    }

    private static void HideMarker(Transform parent, string name)
    {
        Transform marker = parent.Find(name);
        if (marker != null)
            foreach (Renderer renderer in marker.GetComponentsInChildren<Renderer>())
                renderer.enabled = false;
    }

    internal void Dispose()
    {
        Object.Destroy(mesh);
        Object.Destroy(material);
    }
}
