using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Menu "Director/Capture camera stills": plays the scene and, at one moment of the fight, renders what each of the
/// five Cinemachine cameras sees to Report/figures/still_N_Name.png (for the report). Each camera's own state is
/// rendered, so the stills don't depend on which camera is live or on blends.
/// </summary>
public static class CameraStills
{
    const string Key = "CameraStills.Active";
    const float At = 45f; // seconds into the episode
    const int Width = 960, Height = 540;

    [MenuItem("Director/Capture camera stills")]
    static void Capture()
    {
        if (EditorApplication.isPlaying) return;
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Init() => EditorApplication.update += Tick;

    static void Tick()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(Key, false)) return;
        var episode = Object.FindAnyObjectByType<EpisodeManager>();
        var director = Object.FindAnyObjectByType<CameraDirector>();
        if (episode == null || director == null || episode.EpisodeTime < At) return;
        SessionState.SetBool(Key, false);

        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Report", "figures"));
        Directory.CreateDirectory(dir);

        var go = new GameObject("Still camera");
        var cam = go.AddComponent<Camera>();
        cam.CopyFrom(Camera.main);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing;
        var rt = new RenderTexture(Width, Height, 24);
        cam.targetTexture = rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

        for (int c = 0; c < CameraDirector.CameraCount; c++)
        {
            var state = director.Cameras[c].State;
            go.transform.SetPositionAndRotation(state.GetFinalPosition(), state.GetFinalOrientation());
            cam.fieldOfView = state.Lens.FieldOfView;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, $"still_{c + 1}_{(Shot)c}.png"), tex.EncodeToPNG());
        }

        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
        rt.Release();
        Debug.Log($"Camera stills: seed {episode.Seed} at {At} s written to {dir}");
        EditorApplication.isPlaying = false;
    }
}
