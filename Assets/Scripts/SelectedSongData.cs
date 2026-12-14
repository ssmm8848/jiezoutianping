using UnityEngine;

public class SelectedSongData : MonoBehaviour
{
    public static SelectedSongData Instance;

    public SongConfig selectedSong;
    public TextAsset selectedChart;
    public string selectedDifficulty = "Normal";
    internal PracticeOptions Practice { get; set; }
    private bool ownsWorkshopSong;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    internal void ClearWorkshopSelection()
    {
        if (!ownsWorkshopSong)
            return;
        WorkshopLibrary.ReleaseConfig(selectedSong);
        selectedSong = null;
        selectedChart = null;
        ownsWorkshopSong = false;
    }

    public void SetSelection(SongConfig songConfig, TextAsset chart, string difficulty, bool workshopSong = false)
    {
        ClearWorkshopSelection();
        selectedSong = songConfig;
        selectedChart = chart;
        selectedDifficulty = difficulty;
        Practice = null;
        ownsWorkshopSong = workshopSong;

        Debug.Log(
    $"保存选曲结果：song={songConfig?.title}, " +
    $"difficulty={difficulty}, chart={chart?.name}"
);
    }
}
