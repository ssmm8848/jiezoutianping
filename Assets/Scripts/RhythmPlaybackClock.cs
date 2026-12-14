using System;
using UnityEngine;

internal sealed class RhythmPlaybackClock
{
    private AudioSource source;
    private double zero;
    private double frozenTime;
    private double origin;
    private double rate = 1d;
    private bool paused;
    private bool audioStopped;
    private double resumeReadyAt;

    internal double Time => paused ? frozenTime : origin + (AudioSettings.dspTime - zero) * rate;
    internal double Duration { get; private set; }
    internal bool IsResumeApproach => !paused && AudioSettings.dspTime < resumeReadyAt;
    internal double ResumeChartTime => Math.Max(frozenTime, origin);

    internal void Start(AudioSource audio, AudioClip clip, float leadIn, float start = 0f, float speed = 1f)
    {
        source = audio;
        Duration = clip == null ? 0d : clip.samples / (double)clip.frequency;
        int startSample = clip != null
            ? Mathf.Clamp(Mathf.RoundToInt(start * clip.frequency), 0, clip.samples - 1) : 0;
        origin = clip != null ? startSample / (double)clip.frequency : 0d;
        rate = speed;
        zero = AudioSettings.dspTime + Math.Max(0.10d, leadIn);
        paused = false;
        audioStopped = false;
        resumeReadyAt = 0d;
        if (source == null || clip == null)
            return;
        source.Stop();
        source.clip = clip;
        source.pitch = speed;
        source.volume = GamePreferences.MusicVolume;
        source.timeSamples = startSample;
        source.PlayScheduled(zero);
    }

    internal void Pause()
    {
        if (paused)
            return;
        frozenTime = IsResumeApproach ? origin : Time;
        paused = true;
        if (source != null)
            source.Stop();
    }

    internal void StopAudio()
    {
        audioStopped = true;
        if (source != null)
            source.Stop();
    }

    internal void ResumeFromTop(float travelTime, float earliestPendingTime, float offsetSeconds)
    {
        if (!paused)
            return;
        origin = ResumeChartTime;
        AudioClip clip = source != null ? source.clip : null;
        bool play = clip != null && !audioStopped && origin < Duration;
        int sample = play ? Mathf.Clamp((int)Math.Round(origin * clip.frequency), 0, clip.samples - 1) : 0;
        if (play)
            origin = sample / (double)clip.frequency;

        // The visual clock runs ahead of the resume point while judgment and music stay frozen.
        double approach = (travelTime + Math.Max(0d, origin + offsetSeconds * rate - earliestPendingTime)) / rate;
        zero = AudioSettings.dspTime + Math.Max(0.10d, approach);
        resumeReadyAt = zero;
        paused = false;
        if (play)
        {
            source.timeSamples = sample;
            source.PlayScheduled(zero);
        }
    }
}
