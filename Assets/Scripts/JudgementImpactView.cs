using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class JudgementImpactView : MaskableGraphic
{
    private const int Capacity = 24;
    private const int RingSegments = 20;
    private static readonly Color ExactColor = new Color32(255, 218, 127, 255);
    private static readonly Vector2[] Circle = BuildCircle();
    private readonly Burst[] bursts = new Burst[Capacity];
    private Camera projectionCamera;
    private Camera eventCamera;
    private int next;
    private int active;

    private struct Burst
    {
        internal Vector3 Center;
        internal Vector3 Edge;
        internal float StartedAt;
        internal float Duration;
        internal JudgeResult Result;
        internal bool Exact;
    }

    internal static JudgementImpactView Create(RectTransform parent, Camera projection = null)
    {
        RectTransform rect = TimingPanelUi.Rect(parent, "Judgement Impacts", Vector2.zero, Vector2.zero,
            typeof(JudgementImpactView));
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        var effect = rect.GetComponent<JudgementImpactView>();
        effect.raycastTarget = false;
        effect.projectionCamera = projection;
        Canvas parentCanvas = parent.GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            effect.eventCamera = parentCanvas.worldCamera;
        return effect;
    }

    internal void Play(Vector3 center, Vector3 edge, JudgeResult result, float delta)
    {
        if (bursts[next].Duration == 0f)
            active++;
        bool exact = result == JudgeResult.Perfect && Mathf.Abs(Mathf.RoundToInt(delta * 1000f)) < RhythmTiming.NearCenterMs;
        bursts[next] = new Burst
        {
            Center = center,
            Edge = edge,
            StartedAt = Time.unscaledTime,
            Duration = result == JudgeResult.Perfect ? 0.28f : result == JudgeResult.Good ? 0.22f : 0.17f,
            Result = result,
            Exact = exact
        };
        next = (next + 1) % Capacity;
        SetVerticesDirty();
    }

    internal void Clear()
    {
        if (active == 0)
            return;
        Array.Clear(bursts, 0, bursts.Length);
        active = 0;
        SetVerticesDirty();
    }

    private void LateUpdate()
    {
        if (active == 0)
            return;
        float now = Time.unscaledTime;
        for (int i = 0; i < bursts.Length; i++)
        {
            Burst burst = bursts[i];
            if (burst.Duration > 0f && now - burst.StartedAt >= burst.Duration)
            {
                bursts[i].Duration = 0f;
                active--;
            }
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (active == 0)
            return;

        float now = Time.unscaledTime;
        for (int i = 0; i < bursts.Length; i++)
        {
            Burst burst = bursts[(next + i) % Capacity];
            if (burst.Duration == 0f || !Project(burst, out Vector2 center, out float radius))
                continue;

            float t = Mathf.Clamp01((now - burst.StartedAt) / burst.Duration);
            float fade = (1f - t) * (1f - t);
            float spread = 1f - fade;
            Color tint = burst.Exact ? ExactColor : RhythmFeedback.JudgeColor(burst.Result);
            switch (burst.Result)
            {
                case JudgeResult.Perfect:
                    DrawPerfect(mesh, center, radius, tint, t, fade, spread, burst.Exact);
                    break;
                case JudgeResult.Good:
                    DrawGood(mesh, center, radius, tint, fade, spread);
                    break;
                case JudgeResult.Bad:
                    DrawBad(mesh, center, radius, tint, fade, spread);
                    break;
                case JudgeResult.Miss:
                    DrawMiss(mesh, center, radius, tint, fade, spread);
                    break;
            }
        }
    }

    private bool Project(Burst burst, out Vector2 center, out float radius)
    {
        if (projectionCamera == null)
        {
            center = rectTransform.InverseTransformPoint(burst.Center);
            Vector2 edge = rectTransform.InverseTransformPoint(burst.Edge);
            radius = Mathf.Min(89f, Mathf.Abs(edge.x - center.x));
            return radius > 0f;
        }

        Vector3 screenCenter = projectionCamera.WorldToScreenPoint(burst.Center);
        Vector3 screenEdge = projectionCamera.WorldToScreenPoint(burst.Edge);
        radius = 0f;
        center = Vector2.zero;
        if (screenCenter.z <= 0f ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenCenter, eventCamera, out center) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenEdge, eventCamera, out Vector2 localEdge))
            return false;

        radius = Mathf.Min(89f, Mathf.Abs(localEdge.x - center.x));
        return radius > 0f;
    }

    private static void DrawPerfect(VertexHelper mesh, Vector2 center, float radius, Color tint,
        float t, float fade, float spread, bool exact)
    {
        float wave = (0.55f + spread * 0.52f) * radius;
        Ellipse(mesh, center, new Vector2(wave * 1.06f, wave * 0.69f), 0f, tint, fade * 0.52f, 0f);
        Ellipse(mesh, center, new Vector2(wave, wave * 0.50f), 0.86f, tint, fade * 0.94f, fade * 0.12f);
        if (exact)
            Ellipse(mesh, center, new Vector2(wave * 0.76f, wave * 0.39f), 0.87f, Color.white, fade * 0.75f, 0f);

        float flash = Mathf.Clamp01(1f - t * 3.3f);
        Diamond(mesh, center, Vector2.right, radius * (0.91f - spread * 0.33f), radius * 0.12f, tint, flash);
        Diamond(mesh, center, Vector2.up, radius * (exact ? 0.59f : 0.45f), radius * 0.09f,
            Color.white, flash * 0.92f);
        Diamond(mesh, center, Vector2.right, radius * 0.56f, radius * 0.06f, Color.white, flash);

        int sparks = exact ? 9 : 6;
        for (int i = 0; i < sparks; i++)
        {
            float angle = Mathf.Lerp(0.24f, Mathf.PI - 0.24f, i / (float)(sparks - 1));
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float travel = radius * (0.33f + spread * (i % 2 == 0 ? 0.66f : 0.49f));
            Vector2 at = center + direction * travel;
            Diamond(mesh, at, direction, radius * (0.08f + 0.11f * fade), radius * 0.031f,
                Color.Lerp(tint, Color.white, i % 2 == 0 ? 0.58f : 0.19f), fade);
        }
    }

    private static void DrawGood(VertexHelper mesh, Vector2 center, float radius, Color tint, float fade, float spread)
    {
        float wave = (0.48f + spread * 0.34f) * radius;
        Ellipse(mesh, center, new Vector2(wave, wave * 0.46f), 0.78f, tint, fade * 0.86f, 0f);
        Diamond(mesh, center, Vector2.right, radius * 0.54f, radius * 0.10f, tint, fade);
        for (int side = -1; side <= 1; side += 2)
        {
            var direction = new Vector2(side * 0.60f, 0.8f);
            Vector2 at = center + direction * (radius * (0.26f + spread * 0.39f));
            Diamond(mesh, at, direction, radius * 0.13f, radius * 0.037f, tint, fade);
        }
    }

    private static void DrawBad(VertexHelper mesh, Vector2 center, float radius, Color tint, float fade, float spread)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 at = center + new Vector2(side * (0.18f + spread * 0.29f), -spread * 0.14f) * radius;
            Diamond(mesh, at, new Vector2(side * 0.94f, -0.34f), radius * 0.25f, radius * 0.083f, tint, fade);
        }
    }

    private static void DrawMiss(VertexHelper mesh, Vector2 center, float radius, Color tint, float fade, float spread)
    {
        center += Vector2.down * (radius * (0.07f + spread * 0.13f));
        var diagonal = new Vector2(0.707f, 0.707f);
        Diamond(mesh, center, diagonal, radius * 0.21f, radius * 0.035f, tint, fade * 0.77f);
        Diamond(mesh, center, new Vector2(-diagonal.x, diagonal.y), radius * 0.21f, radius * 0.035f, tint, fade * 0.77f);
    }

    private static void Diamond(VertexHelper mesh, Vector2 center, Vector2 direction, float length, float width,
        Color tint, float opacity)
    {
        int vertex = mesh.currentVertCount;
        Vector2 side = new Vector2(-direction.y, direction.x) * width;
        Color32 edge = StagePalette.Alpha(tint, opacity * 0.22f);
        Color32 core = StagePalette.Alpha(tint, opacity);
        mesh.AddVert(center - direction * length, edge, Vector2.zero);
        mesh.AddVert(center + side, core, Vector2.zero);
        mesh.AddVert(center + direction * length, edge, Vector2.zero);
        mesh.AddVert(center - side, core, Vector2.zero);
        mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
        mesh.AddTriangle(vertex + 2, vertex + 3, vertex);
    }

    private static void Ellipse(VertexHelper mesh, Vector2 center, Vector2 scale, float innerRadius,
        Color tint, float innerAlpha, float outerAlpha)
    {
        int vertex = mesh.currentVertCount;
        Color32 inner = StagePalette.Alpha(tint, innerAlpha);
        Color32 outer = StagePalette.Alpha(tint, outerAlpha);
        for (int i = 0; i <= RingSegments; i++)
        {
            Vector2 point = Vector2.Scale(Circle[i], scale);
            mesh.AddVert(center + point * innerRadius, inner, Vector2.zero);
            mesh.AddVert(center + point, outer, Vector2.zero);
            if (i == 0)
                continue;
            int a = vertex + (i - 1) * 2;
            mesh.AddTriangle(a, a + 2, a + 1);
            mesh.AddTriangle(a + 1, a + 2, a + 3);
        }
    }

    private static Vector2[] BuildCircle()
    {
        var directions = new Vector2[RingSegments + 1];
        for (int i = 0; i <= RingSegments; i++)
        {
            float angle = i * (Mathf.PI * 2f / RingSegments);
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return directions;
    }
}
