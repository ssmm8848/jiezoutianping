using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-20)]
public class NoteSpawner : MonoBehaviour
{
    [Header("References")]
    public GameManager gameManager;
    public ChartData chartData;
    public JudgeSystem judgeSystem;

    [Header("Note Prefab")]
    public GameObject notePrefab;

    [Header("Spawn Points")]
    public Transform[] spawnPoints;

    [Header("Judge Points")]
    public Transform[] judgePoints;

    [Header("Roots")]
    public Transform noteRoot;

    [Header("Spawn Settings")]
    public bool useChartSpawnAheadTime = true;
    public float spawnAheadTime = 2f;

    [Header("Player Note Speed")]
    public bool useSavedNoteSpeed = true;
    public float noteSpeed = 8f;
    private bool replayingApproach;

    private int nextNoteIndex = 0;
    private readonly List<Note> spawnedNotes = new List<Note>();


    public List<Note> GetSpawnedNotes()
    {
        return spawnedNotes;
    }

    internal void RefreshChartSettings()
    {
        ApplyChartSettings();
        LoadSavedNoteSpeed();
    }

    private void ApplyChartSettings()
    {
        if (chartData == null)
        {
            return;
        }

        if (useChartSpawnAheadTime)
        {
            spawnAheadTime = chartData.spawnAheadTime;
        }

        Debug.Log($"NoteSpawner 使用提前生成时间：{spawnAheadTime}");
    }
    private void Update()
    {
        if (gameManager == null || !gameManager.IsPlaying())
        {
            return;
        }

        spawnedNotes.RemoveAll(note => note == null || note.hasBeenHit || note.hasMissed);
        if (replayingApproach)
        {
            float time = judgeSystem != null ? judgeSystem.GetAdjustedMusicTime() : gameManager.GetMusicTime();
            foreach (Note note in spawnedNotes)
            {
                if (!note.gameObject.activeSelf && (gameManager.CanJudgeNotes || time >= note.hitTime - spawnAheadTime))
                    note.gameObject.SetActive(true);
            }
            replayingApproach = !gameManager.CanJudgeNotes;
        }
        SpawnNotesByMusicTime();
    }

    private void SpawnNotesByMusicTime()
    {
        if (chartData == null || notePrefab == null)
        {
            return;
        }

        float currentMusicTime = judgeSystem != null ? judgeSystem.GetAdjustedMusicTime() : gameManager.GetMusicTime();

        while (nextNoteIndex < chartData.notes.Count)
        {
            NoteData noteData = chartData.notes[nextNoteIndex];

            if (currentMusicTime + spawnAheadTime < noteData.time)
            {
                break;
            }

            SpawnNote(noteData);
            nextNoteIndex++;
        }
    }

    private void SpawnNote(NoteData noteData)
    {
        if (!IsValidLane(noteData.lane))
        {
            Debug.LogWarning($"音符轨道编号无效：lane={noteData.lane}");
            return;
        }

        Transform spawnPoint = spawnPoints[noteData.lane];
        Transform judgePoint = judgePoints[noteData.lane];

        Transform parent = noteRoot != null ? noteRoot : transform;

        GameObject noteObject = Instantiate(
            notePrefab,
            spawnPoint.position,
            Quaternion.identity,
            parent
        );

        Note note = noteObject.GetComponent<Note>();

        if (note == null)
        {
            Debug.LogError("生成的 NotePrefab 上没有 Note.cs 组件");
            Destroy(noteObject);
            return;
        }

        note.Initialize(
            noteData.time,
            noteData.lane,
            noteData.GetWeightType()
        );

        note.SetMovementData(
        spawnPoint.position,
        judgePoint,
        spawnAheadTime
        );
        note.SetGameManager(gameManager);
        note.SetJudgeSystem(judgeSystem);

        spawnedNotes.Add(note);

    }

    private bool IsValidLane(int lane)
    {
        if (spawnPoints == null || judgePoints == null)
        {
            return false;
        }

        if (lane < 0)
        {
            return false;
        }

        if (lane >= spawnPoints.Length || lane >= judgePoints.Length)
        {
            return false;
        }

        if (spawnPoints[lane] == null || judgePoints[lane] == null)
        {
            return false;
        }

        return true;
    }

    public void SetSpawnAheadTime(float value)
    {
        spawnAheadTime = Mathf.Clamp(value, NoteScrollSpeed.FastestTravelTime, 4f);
    }

    public float GetSpawnAheadTime()
    {
        return spawnAheadTime;
    }

    public void SetNoteSpeed(float value, bool save)
    {
        noteSpeed = NoteScrollSpeed.Clamp(value);
        spawnAheadTime = NoteScrollSpeed.TravelTime(noteSpeed);

        if (save)
        {
            NoteScrollSpeed.Save(noteSpeed);
        }

        Debug.Log($"设置流速：{noteSpeed:F1}，SpawnAheadTime={spawnAheadTime:F2}");
    }

    public float GetNoteSpeed()
    {
        return noteSpeed;
    }

    private void LoadSavedNoteSpeed()
    {
        if (!useSavedNoteSpeed)
        {
            noteSpeed = NoteScrollSpeed.FromTravelTime(spawnAheadTime);
            return;
        }

        SetNoteSpeed(NoteScrollSpeed.Read(), false);
    }

    internal void HidePendingNotes()
    {
        spawnedNotes.RemoveAll(note => note == null || note.hasBeenHit || note.hasMissed);
        foreach (Note note in spawnedNotes)
            note.gameObject.SetActive(false);
    }

    internal float PrepareResume(float resumeChartTime)
    {
        float earliest = resumeChartTime;
        foreach (Note note in spawnedNotes)
        {
            earliest = Mathf.Min(earliest, note.hitTime);
            note.spawnAheadTime = spawnAheadTime;
            note.transform.position = note.spawnPosition;
            TrailRenderer trail = note.GetComponent<TrailRenderer>();
            if (trail != null)
                trail.Clear();
        }
        replayingApproach = true;
        return earliest;
    }

    public void ResetSpawner()
    {
        nextNoteIndex = 0;
        replayingApproach = false;

        for (int i = 0; i < spawnedNotes.Count; i++)
        {
            if (spawnedNotes[i] != null)
            {
                Destroy(spawnedNotes[i].gameObject);
            }
        }

        spawnedNotes.Clear();
    }

    internal bool HasPendingNotes()
    {
        if (chartData != null && nextNoteIndex < chartData.notes.Count)
            return true;
        foreach (Note note in spawnedNotes)
            if (note != null && !note.hasBeenHit && !note.hasMissed)
                return true;
        return false;
    }
}
