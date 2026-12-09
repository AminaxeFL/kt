using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(Camera))]
public class RTXCyclesCameraRenderer : MonoBehaviour
{
    public int width = 1920;
    public int height = 1080;
    public int samples = 16;
    public int samplesPerPass = 4;
    public int syncEveryNSamples = 2;
    public int startFrame = 0;
    public int totalFrames = 120;
    public int frameRate = 30;
    public int crf = 18;
    public bool syncAllTimelinesOnRender = true;
    public float timelineStartOffset = 0f;
    public string ffmpegPath = "ffmpeg";
    public string outputFolder = "Assets/Renders";
    public string fileNamePrefix = "CyclesRender";

    private static void SyncGpu(RenderTexture syncRt)
    {
        GL.Flush();
        AsyncGPUReadbackRequest req = AsyncGPUReadback.Request(syncRt);
        req.WaitForCompletion();
    }

    [ContextMenu("Render Cycles Picture")]
    public string RenderOnePicture()
    {
        Camera cam = GetComponent<Camera>();
        int w = Mathf.Max(64, width);
        int h = Mathf.Max(64, height);
        int spp = Mathf.Max(1, samples);
        int sppPerPass = Mathf.Max(1, samplesPerPass);
        int passCount = Mathf.CeilToInt((float)spp / sppPerPass);
        int syncInterval = Mathf.Max(1, syncEveryNSamples);

        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        RenderTexture syncRt = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        syncRt.Create();

        string savedPath = string.Empty;
        bool canceled = false;
        int fps = Mathf.Max(1, frameRate);
        int firstFrame = Mathf.Max(0, startFrame);
        List<TimelineMasterSync.DirectorSnapshot> timelineSnapshots = syncAllTimelinesOnRender
            ? TimelineMasterSync.CaptureSceneSnapshot()
            : null;

        try
        {
            if (syncAllTimelinesOnRender)
            {
                double renderTime = timelineStartOffset + (double)firstFrame / fps;
                TimelineMasterSync.EvaluateSnapshotAtTime(timelineSnapshots, renderTime);
            }

            cam.targetTexture = rt;

            for (int p = 0; p < passCount; p++)
            {
                int passSpp = Mathf.Min(sppPerPass, spp - p * sppPerPass);
                int doneSpp = Mathf.Min((p + 1) * sppPerPass, spp);
#if UNITY_EDITOR
                if (EditorUtility.DisplayCancelableProgressBar("RTX Cycles Render", $"Rendering sample {doneSpp} / {spp} ({w}x{h})...", (float)doneSpp / spp))
                {
                    canceled = true;
                    break;
                }
#endif
                RTXShadowsFeature.OverrideSamplesPerPixel = passSpp;
                RTXShadowsFeature.SkipSpatialAndComposite = p < passCount - 1;
                RTXShadowsFeature.FreezeRTASForAccumulation = p > 0;
                cam.Render();
                if (((p + 1) % syncInterval == 0) || (p == passCount - 1))
                {
                    SyncGpu(syncRt);
                }
            }

            if (canceled)
            {
                return string.Empty;
            }

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);

            byte[] rawBytes = tex.GetRawTextureData();
            GraphicsFormat gfxFormat = tex.graphicsFormat;
            DestroyImmediate(tex);

            if (!Directory.Exists(outputFolder))
            {
                Directory.CreateDirectory(outputFolder);
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            savedPath = Path.Combine(outputFolder, $"{fileNamePrefix}_{stamp}.png").Replace("\\", "/");
            string targetPath = savedPath;

            Task.Run(() =>
            {
                byte[] png = ImageConversion.EncodeArrayToPNG(rawBytes, gfxFormat, (uint)w, (uint)h);
                File.WriteAllBytes(targetPath, png);
            });

            UnityEngine.Debug.Log($"[RTXCyclesCameraRenderer] Saved {spp} spp render ({w}x{h}) -> {savedPath}");
        }
        finally
        {
            RTXShadowsFeature.SkipSpatialAndComposite = false;
            RTXShadowsFeature.FreezeRTASForAccumulation = false;
            RTXShadowsFeature.OverrideSamplesPerPixel = 0;
            if (syncAllTimelinesOnRender)
            {
                TimelineMasterSync.RestoreSceneSnapshot(timelineSnapshots);
            }
#if UNITY_EDITOR
            EditorUtility.ClearProgressBar();
#endif
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            rt.Release();
            DestroyImmediate(rt);
            syncRt.Release();
            DestroyImmediate(syncRt);
        }

        return savedPath;
    }

    [ContextMenu("Render Cycles Video (MP4)")]
    public string RenderMP4()
    {
        Camera cam = GetComponent<Camera>();
        int w = (Mathf.Max(64, width) / 2) * 2;
        int h = (Mathf.Max(64, height) / 2) * 2;
        int spp = Mathf.Max(1, samples);
        int sppPerPass = Mathf.Max(1, samplesPerPass);
        int passCount = Mathf.CeilToInt((float)spp / sppPerPass);
        int syncInterval = Mathf.Max(1, syncEveryNSamples);
        int firstFrame = Mathf.Max(0, startFrame);
        int frames = Mathf.Max(1, totalFrames);
        int fps = Mathf.Max(1, frameRate);

        if (!Directory.Exists(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
        }

        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string mp4Path = Path.Combine(outputFolder, $"{fileNamePrefix}_{stamp}.mp4").Replace("\\", "/");
        string fullMp4Path = Path.GetFullPath(mp4Path);

        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        int prevCaptureFps = Time.captureFramerate;
        Time.captureFramerate = fps;

        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        RenderTexture syncRt = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        syncRt.Create();
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

        ProcessStartInfo psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = $"-f rawvideo -pixel_format rgba -video_size {w}x{h} -framerate {fps} -i - -vf vflip -c:v libx264 -profile:v baseline -level 3.1 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc iec61966-2-1 -color_range tv -crf {crf} -preset fast -movflags +faststart -threads 0 -y \"{fullMp4Path}\"",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        Process ffmpeg = Process.Start(psi);
        ffmpeg.BeginErrorReadLine();
        Stream stdin = ffmpeg.StandardInput.BaseStream;
        BlockingCollection<byte[]> frameQueue = new BlockingCollection<byte[]>(2);
        Task writerTask = Task.Run(() =>
        {
            foreach (byte[] buf in frameQueue.GetConsumingEnumerable())
            {
                stdin.Write(buf, 0, buf.Length);
            }
        });

        bool canceled = false;
        List<TimelineMasterSync.DirectorSnapshot> timelineSnapshots = syncAllTimelinesOnRender
            ? TimelineMasterSync.CaptureSceneSnapshot()
            : null;

        try
        {
            cam.targetTexture = rt;

            for (int f = 0; f < frames; f++)
            {
                int currentFrame = firstFrame + f;
                if (syncAllTimelinesOnRender)
                {
                    double renderTime = timelineStartOffset + (double)currentFrame / fps;
                    TimelineMasterSync.EvaluateSnapshotAtTime(timelineSnapshots, renderTime);
                }

                for (int p = 0; p < passCount; p++)
                {
                    int passSpp = Mathf.Min(sppPerPass, spp - p * sppPerPass);
                    int doneSpp = Mathf.Min((p + 1) * sppPerPass, spp);
#if UNITY_EDITOR
                    if (EditorUtility.DisplayCancelableProgressBar("RTX Cycles MP4 Render", $"Rendering frame {currentFrame} ({f + 1}/{frames}), sample {doneSpp}/{spp} ({w}x{h})...", (float)(f * passCount + p + 1) / (frames * passCount)))
                    {
                        canceled = true;
                        break;
                    }
#endif
                    RTXShadowsFeature.OverrideSamplesPerPixel = passSpp;
                    RTXShadowsFeature.SkipSpatialAndComposite = p < passCount - 1;
                    RTXShadowsFeature.FreezeRTASForAccumulation = p > 0;
                    cam.Render();
                    if (((p + 1) % syncInterval == 0) || (p == passCount - 1))
                    {
                        SyncGpu(syncRt);
                    }
                }

                if (canceled)
                {
                    break;
                }

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);

                byte[] rawBytes = tex.GetRawTextureData();
                frameQueue.Add(rawBytes);
            }

            frameQueue.CompleteAdding();
            writerTask.Wait();
            stdin.Flush();
            stdin.Close();
            ffmpeg.WaitForExit();

            if (!canceled && ffmpeg.ExitCode == 0)
            {
#if UNITY_EDITOR
                AssetDatabase.Refresh();
#endif
                UnityEngine.Debug.Log($"[RTXCyclesCameraRenderer] Saved {frames} frames ({fps} fps, {spp} spp) -> {mp4Path}");
                return mp4Path;
            }
        }
        finally
        {
            RTXShadowsFeature.SkipSpatialAndComposite = false;
            RTXShadowsFeature.FreezeRTASForAccumulation = false;
            RTXShadowsFeature.OverrideSamplesPerPixel = 0;
            if (!frameQueue.IsAddingCompleted)
            {
                frameQueue.CompleteAdding();
            }
            if (!writerTask.IsCompleted)
            {
                try
                {
                    writerTask.Wait();
                }
                catch
                {
                }
            }
            frameQueue.Dispose();

            if (syncAllTimelinesOnRender)
            {
                TimelineMasterSync.RestoreSceneSnapshot(timelineSnapshots);
            }
#if UNITY_EDITOR
            EditorUtility.ClearProgressBar();
#endif
            Time.captureFramerate = prevCaptureFps;
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            rt.Release();
            DestroyImmediate(rt);
            syncRt.Release();
            DestroyImmediate(syncRt);
            DestroyImmediate(tex);
            if (!ffmpeg.HasExited)
            {
                ffmpeg.Kill();
            }
            ffmpeg.Dispose();
        }

        return string.Empty;
    }
}
