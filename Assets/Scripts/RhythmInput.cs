using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-10)]
public class RhythmInput : MonoBehaviour
{
    [Header("References")]
    public GameManager gameManager;
    public NoteSpawner noteSpawner;
    public JudgeSystem judgeSystem;
    public JudgeLineController judgeLineController;

    [Header("Input Keys")]
    public KeyCode lane0Key = KeyCode.S;
    public KeyCode lane1Key = KeyCode.D;
    public KeyCode lane2Key = KeyCode.J;
    public KeyCode lane3Key = KeyCode.K;
    public KeyCode calibrationKey = KeyCode.Space;

    [Header("Search Settings")]
    public float searchWindow = 0.2f;

    private readonly SpriteRenderer[] receptors = new SpriteRenderer[4];
    private readonly float[] flashUntil = new float[4];
    private Camera playCamera;

    internal KeyCode GetLaneKey(int lane)
    {
        switch (lane)
        {
            case 0: return lane0Key;
            case 1: return lane1Key;
            case 2: return lane2Key;
            default: return lane3Key;
        }
    }

    internal float GetLanePulse(int lane)
    {
        if (gameManager == null || !gameManager.CanJudgeNotes)
            return 0f;
        return Mathf.Max(Mathf.Clamp01((flashUntil[lane] - Time.unscaledTime) / 0.14f),
            Input.GetKey(GetLaneKey(lane)) ? 0.28f : 0f);
    }

    private void Start()
    {
        playCamera = Camera.main;
        if (noteSpawner == null || noteSpawner.judgePoints == null)
            return;
        for (int lane = 0; lane < Mathf.Min(4, noteSpawner.judgePoints.Length); lane++)
        {
            Transform point = noteSpawner.judgePoints[lane];
            if (point == null)
                continue;
            GameObject marker = new GameObject("Lane Receptor " + (lane + 1), typeof(SpriteRenderer));
            marker.transform.SetParent(point, false);
            receptors[lane] = marker.GetComponent<SpriteRenderer>();
            receptors[lane].sprite = NoteSkins.SpriteFor(3);
        }
    }

    private void LateUpdate()
    {
        for (int lane = 0; lane < receptors.Length; lane++)
        {
            SpriteRenderer marker = receptors[lane];
            if (marker == null)
                continue;
            float pulse = GetLanePulse(lane);
            Color color = Color.Lerp(StagePalette.Alpha(StagePalette.Lane(lane), 0.72f), Color.white, pulse * 0.8f);
            marker.color = color;
            if (playCamera != null)
            {
                marker.transform.rotation = playCamera.transform.rotation;
                marker.transform.position = marker.transform.parent.position - playCamera.transform.forward * 0.06f;
            }
            marker.transform.localScale = new Vector3(0.68f, 0.50f, 1f) * (1f + pulse * 0.28f);
        }
    }

    private void Update()
    {
        if (gameManager == null || !gameManager.CanJudgeNotes)
        {
            return;
        }

        if (Input.GetKeyDown(lane0Key))
        {
            TryHitLane(0);
        }

        if (Input.GetKeyDown(lane1Key))
        {
            TryHitLane(1);
        }

        if (Input.GetKeyDown(lane2Key))
        {
            TryHitLane(2);
        }

        if (Input.GetKeyDown(lane3Key))
        {
            TryHitLane(3);
        }

        if (Input.GetKeyDown(calibrationKey))
        {
            TryUseCalibration();
        }
    }

    private void TryUseCalibration()
    {
        if (judgeLineController == null)
        {
            Debug.LogWarning("RhythmInput 缺少 JudgeLineController 引用");
            return;
        }

        float bpm = gameManager.chartData != null ? gameManager.chartData.bpm : 0f;
        float beatDuration = bpm > 0f ? 60f / bpm : 0.5f;
        judgeLineController.TryUseCalibration(beatDuration * 4f);
    }

    private void TryHitLane(int lane)
    {
        flashUntil[lane] = Time.unscaledTime + 0.075f;

        if (judgeSystem == null)
        {
            Debug.LogWarning("RhythmInput 缺少 JudgeSystem 引用");
            return;
        }

        float time = judgeSystem.GetAdjustedMusicTime();
        Note nearestNote = FindNearestNoteInLane(lane, time);
        if (nearestNote != null && judgeSystem.JudgeAt(nearestNote, time) != JudgeResult.Miss)
            flashUntil[lane] = Time.unscaledTime + 0.14f;
    }

    private Note FindNearestNoteInLane(int lane, float currentMusicTime)
    {
        if (noteSpawner == null)
        {
            return null;
        }

        List<Note> notes = noteSpawner.GetSpawnedNotes();

        Note nearestNote = null;
        float nearestTimeDiff = float.MaxValue;
        float searchLimit = Mathf.Min(searchWindow, judgeSystem.badWindow) * gameManager.PlaybackSpeed;

        for (int i = 0; i < notes.Count; i++)
        {
            Note note = notes[i];

            if (note == null)
            {
                continue;
            }

            if (note.hasBeenHit || note.hasMissed)
            {
                continue;
            }

            if (note.lane != lane)
            {
                continue;
            }

            float timeDiff = Mathf.Abs(currentMusicTime - note.hitTime);

            if (timeDiff > searchLimit)
            {
                continue;
            }

            if (timeDiff < nearestTimeDiff)
            {
                nearestTimeDiff = timeDiff;
                nearestNote = note;
            }
        }

        return nearestNote;
    }
}
