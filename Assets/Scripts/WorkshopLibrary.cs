using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

internal static class WorkshopLibrary
{
    [Serializable]
    internal sealed class Song
    {
        public string id;
        public string title;
        public string artist;
        public string extension;
        public string sourceSongId;
        public float bpm = 120f;
        public float gridOffset;
        public List<ChartJsonData> charts = new List<ChartJsonData>();
    }

    private static string Root => Path.Combine(Application.persistentDataPath, "Workshop");
    private static string Folder(Song song) => Path.Combine(Root, song.id);
    internal static string AudioPath(Song song) => Path.Combine(Folder(song), "audio" + song.extension);

    internal static List<Song> ReadSongs()
    {
        var songs = new List<Song>();
        if (!Directory.Exists(Root))
            return songs;

        foreach (string folder in Directory.GetDirectories(Root))
        {
            string path = Path.Combine(folder, "song.json");
            if (!File.Exists(path))
                continue;
            try
            {
                Song song = JsonUtility.FromJson<Song>(File.ReadAllText(path));
                if (song != null && Guid.TryParseExact(song.id, "N", out _) &&
                    Path.GetFileName(folder) == song.id && song.charts != null &&
                    (UsesBuiltInAudio(song) ||
                     (GetAudioType(song.extension) != AudioType.UNKNOWN && File.Exists(AudioPath(song)))))
                {
                    song.charts.RemoveAll(chart => chart == null);
                    foreach (ChartJsonData chart in song.charts)
                    {
                        if (chart.notes == null)
                            chart.notes = new List<NoteData>();
                        chart.notes.RemoveAll(note => note == null || note.lane < 0 || note.lane > 3 ||
                            note.time < 0f || float.IsNaN(note.time) || float.IsInfinity(note.time));
                    }
                    songs.Add(song);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("无法读取本地工坊曲目：" + exception.Message);
            }
        }
        songs.Sort((a, b) => string.Compare(a.title, b.title, StringComparison.CurrentCultureIgnoreCase));
        return songs;
    }

    internal static bool UsesBuiltInAudio(Song song) => !string.IsNullOrEmpty(song.sourceSongId);

    internal static SongConfig CreateConfig(Song song, SongConfig source)
    {
        SongConfig config = ScriptableObject.CreateInstance<SongConfig>();
        config.songId = song.id;
        config.title = song.title;
        config.artist = song.artist;
        if (source != null)
        {
            config.audioClip = source.audioClip;
            config.coverSprite = source.coverSprite;
            config.previewStartTime = source.previewStartTime;
            config.previewDuration = source.previewDuration;
        }
        foreach (ChartJsonData chart in song.charts)
        {
            if (chart == null || chart.notes == null || chart.notes.Count == 0)
                continue;
            chart.offset = song.gridOffset;
            var asset = new TextAsset(JsonUtility.ToJson(chart)) { name = song.id + "_" + chart.difficulty };
            switch (chart.difficulty)
            {
                case "Easy": config.easyChart = asset; break;
                case "Normal": config.normalChart = asset; break;
                case "Hard": config.hardChart = asset; break;
                default: UnityEngine.Object.Destroy(asset); break;
            }
        }
        return config;
    }

    internal static void ReleaseConfig(SongConfig config)
    {
        if (config == null)
            return;
        if (config.ownsRuntimeAudio)
            UnityEngine.Object.Destroy(config.audioClip);
        UnityEngine.Object.Destroy(config.easyChart);
        UnityEngine.Object.Destroy(config.normalChart);
        UnityEngine.Object.Destroy(config.hardChart);
        UnityEngine.Object.Destroy(config);
    }

    internal static void Save(Song song, string sourcePath)
    {
        string folder = Folder(song);
        Directory.CreateDirectory(folder);
        string audioPath = AudioPath(song);
        if (!UsesBuiltInAudio(song) && !File.Exists(audioPath))
        {
            string audioPending = audioPath + ".tmp";
            File.Copy(sourcePath, audioPending, true);
            File.Move(audioPending, audioPath);
        }

        string path = Path.Combine(folder, "song.json");
        string pending = path + ".tmp";
        File.WriteAllText(pending, JsonUtility.ToJson(song, true));
        if (File.Exists(path))
            File.Replace(pending, path, null);
        else
            File.Move(pending, path);
    }

    internal static IEnumerator LoadAudio(string path, Action<AudioClip, string> finished)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path) ||
            GetAudioType(Path.GetExtension(path)) == AudioType.UNKNOWN)
        {
            finished(null, "请选择 MP3、OGG 或 WAV 音频。");
            yield break;
        }

        if (new FileInfo(path).Length > 64L * 1024 * 1024)
        {
            finished(null, "音频文件须小于 64 MB。");
            yield break;
        }

        using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, GetAudioType(Path.GetExtension(path))))
        {
            yield return request.SendWebRequest();
            AudioClip clip = request.result == UnityWebRequest.Result.Success
                ? DownloadHandlerAudioClip.GetContent(request)
                : null;
            if (clip == null || clip.length <= 0f)
            {
                UnityEngine.Object.Destroy(clip);
                finished(null, "无法解码音频，请尝试重新导出为 WAV 或 OGG。");
                yield break;
            }
            if (clip.length > 600f || (long)clip.samples * clip.channels > 60_000_000L)
            {
                UnityEngine.Object.Destroy(clip);
                finished(null, "音频最长支持 10 分钟，请使用单声道或立体声歌曲。");
                yield break;
            }
            finished(clip, null);
        }
    }

    private static AudioType GetAudioType(string extension)
    {
        switch (extension?.ToLowerInvariant())
        {
            case ".mp3": return AudioType.MPEG;
            case ".ogg": return AudioType.OGGVORBIS;
            case ".wav": return AudioType.WAV;
            default: return AudioType.UNKNOWN;
        }
    }
}
