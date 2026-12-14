using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorkshopTimeline : MaskableGraphic, IPointerDownHandler, IScrollHandler, IDragHandler
{
    private const int OverviewRows = 240;
    private readonly Color32[,] overviewNotes = new Color32[OverviewRows, 4];
    internal ChartJsonData Chart;
    internal float StartTime, Span = 8f, Cursor, Bpm = 120f, GridOffset, Duration;
    internal int Subdivision = 2;
    internal bool IsOverview;
    internal Action<int, float, PointerEventData.InputButton> Edit;
    internal Action<float> Scroll;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        float column = rect.width / 4f;
        for (int lane = 0; lane < 4; lane++)
        {
            float x = rect.xMin + lane * column;
            Quad(mesh, x, rect.yMin, column - 1f, rect.height,
                lane % 2 == 0 ? new Color32(12, 23, 39, 255) : new Color32(17, 29, 48, 255));
        }

        if (IsOverview)
        {
            DrawOverview(mesh, rect, column);
            return;
        }

        if (StartTime < 0f)
            Quad(mesh, rect.xMin, rect.yMin, rect.width, ToY(rect, 0f) - rect.yMin,
                new Color32(4, 10, 20, 170));
        if (StartTime + Span > Duration)
        {
            float edge = ToY(rect, Duration);
            Quad(mesh, rect.xMin, edge, rect.width, rect.yMax - edge, new Color32(4, 10, 20, 170));
        }

        int division = Mathf.Max(1, Subdivision);
        float step = 60f / Bpm / division;
        int first = Mathf.CeilToInt((Mathf.Max(StartTime, 0f) - GridOffset) / step);
        for (int index = first; ; index++)
        {
            float time = GridOffset + index * step;
            if (time >= Mathf.Min(StartTime + Span, Duration))
                break;
            bool beat = index % division == 0;
            bool bar = index % (division * 4) == 0;
            Quad(mesh, rect.xMin, ToY(rect, time), rect.width, bar ? 2f : 1f,
                bar ? new Color32(145, 201, 224, 170) : beat ? new Color32(78, 165, 187, 125) :
                new Color32(154, 129, 236, 76));
        }

        if (Chart?.notes != null)
        {
            float height = Mathf.Clamp(rect.height / Span * 0.08f, 5f, 15f);
            foreach (NoteData note in Chart.notes)
            {
                if (mesh.currentVertCount > 62000)
                    break;
                if (note.time < StartTime || note.time > StartTime + Span)
                    continue;
                float x = rect.xMin + note.lane * column + 6f;
                float y = Mathf.Clamp(ToY(rect, note.time) - height * 0.5f, rect.yMin, rect.yMax - height);
                Color color = RhythmFeedback.WeightColor(note.GetWeightType());
                Quad(mesh, x, y, column - 12f, height, color);
                Quad(mesh, x + 2f, y + 2f, column - 16f, height - 4f,
                    Color.Lerp(color, RhythmUITheme.Ink, 0.60f));
            }
        }
        Quad(mesh, rect.xMin, ToY(rect, Cursor), rect.width, 2f, RhythmUITheme.Gold);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        HandlePointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (IsOverview && eventData.button == PointerEventData.InputButton.Left)
            HandlePointer(eventData);
    }

    public void OnScroll(PointerEventData eventData) => Scroll?.Invoke(eventData.scrollDelta.y);

    internal void RefreshOverview()
    {
        Array.Clear(overviewNotes, 0, overviewNotes.Length);
        if (Duration > 0f && Chart?.notes != null)
            foreach (NoteData note in Chart.notes)
            {
                int row = Mathf.Clamp(Mathf.FloorToInt(note.time / Duration * OverviewRows), 0, OverviewRows - 1);
                overviewNotes[row, note.lane] = RhythmFeedback.WeightColor(note.GetWeightType());
            }
        SetVerticesDirty();
    }

    private void DrawOverview(VertexHelper mesh, Rect rect, float column)
    {
        if (Duration <= 0f)
            return;
        float bottom = Mathf.Clamp01(StartTime / Duration);
        float top = Mathf.Clamp01((StartTime + Span) / Duration);
        Quad(mesh, rect.xMin, rect.yMin + bottom * rect.height, rect.width,
            Mathf.Max(3f, (top - bottom) * rect.height), new Color32(66, 192, 235, 46));

        float rowHeight = rect.height / OverviewRows;
        for (int row = 0; row < OverviewRows; row++)
            for (int lane = 0; lane < 4; lane++)
            {
                Color32 color = overviewNotes[row, lane];
                if (color.a != 0)
                    Quad(mesh, rect.xMin + lane * column + 2f, rect.yMin + row * rowHeight,
                        column - 4f, Mathf.Min(2f, rowHeight), color);
            }
        float y = Mathf.Lerp(rect.yMin, rect.yMax - 2f, Cursor / Duration);
        Quad(mesh, rect.xMin, y, rect.width, 2f, RhythmUITheme.Gold);
    }

    private void HandlePointer(PointerEventData eventData)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
            eventData.position, eventData.pressEventCamera, out Vector2 point))
            return;

        Rect rect = rectTransform.rect;
        float fraction = Mathf.InverseLerp(rect.yMin, rect.yMax, point.y);
        if (IsOverview)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Edit?.Invoke(-1, fraction * Duration, eventData.button);
            return;
        }
        int lane = Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(rect.xMin, rect.xMax, point.x) * 4f), 0, 3);
        Edit?.Invoke(lane, StartTime + fraction * Span, eventData.button);
    }

    private float ToY(Rect rect, float time) => Mathf.Lerp(rect.yMin, rect.yMax, (time - StartTime) / Span);

    private static void Quad(VertexHelper mesh, float x, float y, float width, float height, Color color)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x, y), color, Vector2.zero);
        mesh.AddVert(new Vector3(x, y + height), color, Vector2.zero);
        mesh.AddVert(new Vector3(x + width, y + height), color, Vector2.zero);
        mesh.AddVert(new Vector3(x + width, y), color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start + 2, start + 3, start);
    }
}
