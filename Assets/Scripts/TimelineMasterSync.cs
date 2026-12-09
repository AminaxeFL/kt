using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

public class TimelineMasterSync : MonoBehaviour
{
    public bool autoFindAllInScene = true;
    public bool syncInPlayMode = true;
    public List<PlayableDirector> timelines = new List<PlayableDirector>();

    private double _playTime;

    public struct DirectorSnapshot
    {
        public PlayableDirector director;
        public DirectorUpdateMode updateMode;
        public double time;
        public bool wasPlaying;
    }

    private void Start()
    {
        if (Application.isPlaying && syncInPlayMode)
        {
            _playTime = 0.0;
            PlayAll();
        }
    }

    private void Update()
    {
        if (!Application.isPlaying || !syncInPlayMode)
        {
            return;
        }

        _playTime += Time.deltaTime;
        EvaluateListAtTime(GetTargetDirectors(), _playTime);
    }

    [ContextMenu("Play All Timelines Together")]
    public void PlayAll()
    {
        _playTime = 0.0;
        List<PlayableDirector> list = GetTargetDirectors();
        for (int i = 0; i < list.Count; i++)
        {
            PlayableDirector d = list[i];
            if (!d.gameObject.activeInHierarchy || !d.enabled)
            {
                continue;
            }

            d.timeUpdateMode = DirectorUpdateMode.Manual;
            d.time = 0.0;
            d.Play();
            d.Evaluate();
        }
    }

    [ContextMenu("Stop All Timelines")]
    public void StopAll()
    {
        List<PlayableDirector> list = GetTargetDirectors();
        for (int i = 0; i < list.Count; i++)
        {
            PlayableDirector d = list[i];
            d.Stop();
        }
    }

    private List<PlayableDirector> GetTargetDirectors()
    {
        if (!autoFindAllInScene)
        {
            return timelines;
        }

        PlayableDirector[] found = FindObjectsByType<PlayableDirector>(FindObjectsInactive.Exclude);
        timelines.Clear();
        for (int i = 0; i < found.Length; i++)
        {
            timelines.Add(found[i]);
        }
        return timelines;
    }

    public static List<DirectorSnapshot> CaptureSceneSnapshot()
    {
        PlayableDirector[] found = FindObjectsByType<PlayableDirector>(FindObjectsInactive.Exclude);
        List<DirectorSnapshot> snapshots = new List<DirectorSnapshot>(found.Length);

        for (int i = 0; i < found.Length; i++)
        {
            PlayableDirector d = found[i];
            if (!d.enabled)
            {
                continue;
            }

            snapshots.Add(new DirectorSnapshot
            {
                director = d,
                updateMode = d.timeUpdateMode,
                time = d.time,
                wasPlaying = d.state == PlayState.Playing
            });

            d.timeUpdateMode = DirectorUpdateMode.Manual;
        }

        return snapshots;
    }

    public static void EvaluateSnapshotAtTime(List<DirectorSnapshot> snapshots, double timeSec)
    {
        for (int i = 0; i < snapshots.Count; i++)
        {
            PlayableDirector d = snapshots[i].director;
            double t = ResolveDirectorTime(d, timeSec);
            d.time = t;
            d.Evaluate();
        }
    }

    public static void RestoreSceneSnapshot(List<DirectorSnapshot> snapshots)
    {
        for (int i = 0; i < snapshots.Count; i++)
        {
            DirectorSnapshot s = snapshots[i];
            s.director.timeUpdateMode = s.updateMode;
            s.director.time = s.time;
            if (s.wasPlaying)
            {
                s.director.Play();
            }
            s.director.Evaluate();
        }
    }

    private static void EvaluateListAtTime(List<PlayableDirector> list, double timeSec)
    {
        for (int i = 0; i < list.Count; i++)
        {
            PlayableDirector d = list[i];
            if (!d.gameObject.activeInHierarchy || !d.enabled)
            {
                continue;
            }

            d.timeUpdateMode = DirectorUpdateMode.Manual;
            d.time = ResolveDirectorTime(d, timeSec);
            d.Evaluate();
        }
    }

    private static double ResolveDirectorTime(PlayableDirector d, double timeSec)
    {
        double dur = d.duration;
        if (dur <= 0.0)
        {
            return Math.Max(0.0, timeSec);
        }

        if (d.extrapolationMode == DirectorWrapMode.Loop)
        {
            double m = timeSec % dur;
            return m < 0.0 ? m + dur : m;
        }

        if (d.extrapolationMode == DirectorWrapMode.Hold)
        {
            return Math.Max(0.0, Math.Min(timeSec, dur));
        }

        return Math.Max(0.0, Math.Min(timeSec, dur));
    }
}
