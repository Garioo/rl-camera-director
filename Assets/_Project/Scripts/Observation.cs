using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// The one shared state vector. Recording, the classifiers, Q-learning and PPO all read exactly this.
///
/// Layout (H = 3 heroes, C = 5 cameras, 106 floats):
///   per hero h (31 floats each):
///     [0]            importance / 4         (0 = dead, 0.25 normal, up to 1 = attacking and low health)
///     per camera c (6 floats each):
///       [1 + 6c + 0]   viewport x           (0..1 on screen, clamped to -1..2; -1 when behind the camera)
///       [1 + 6c + 1]   viewport y           (same)
///       [1 + 6c + 2]   in frame             (1 if in front of the camera and inside the viewport)
///       [1 + 6c + 3]   occlusion            (0, 0.5 or 1: share of body/head rays blocked by walls or pillars)
///       [1 + 6c + 4]   size                 (hero height as a share of screen height, clamped to 1; 0 behind)
///       [1 + 6c + 5]   target visible       (the enemy the hero is fighting: in frame * (1 - occlusion); 0 if none)
///   global (13 floats), starting at H * 31:
///     [0..4]   live camera, one-hot
///     [5]      time since last cut / 10 s, clamped to 1
///     [6]      enemy count / 25
///     [7]      elite present (0/1)
///     [8..12]  elite clearly visible per camera: in frame * (1 - occlusion)
///
/// Camera poses come from Cinemachine's camera state, which the brain updates in FixedUpdate,
/// and the aspect ratio is fixed, so the vector does not depend on frame rate or window size.
/// </summary>
public static class Observation
{
    public const int HeroCount = 3;
    public const int CameraCount = CameraDirector.CameraCount;
    public const int PerCamera = 6;
    public const int PerHero = 1 + CameraCount * PerCamera;
    public const int GlobalStart = HeroCount * PerHero;
    public const int Size = GlobalStart + CameraCount + 3 + CameraCount;

    public const float Aspect = 16f / 9f;
    const float HeadOffset = 0.8f; // second occlusion ray aims this far above the centre
    const float HeroHeight = 2f;   // capsule height, for on-screen size

    public static void Build(EpisodeManager episode, CameraDirector director, float[] obs)
    {
        System.Array.Clear(obs, 0, obs.Length);

        for (int h = 0; h < HeroCount; h++)
        {
            var hero = episode.Heroes[h];
            int i = h * PerHero;
            obs[i] = hero.Importance / 4f;
            for (int c = 0; c < CameraCount; c++)
            {
                int j = i + 1 + c * PerCamera;
                if (hero.IsDead) { obs[j] = obs[j + 1] = -1f; continue; }
                See(director.Cameras[c], episode.Arena, hero.transform.position, out obs[j], out obs[j + 1], out obs[j + 2], out obs[j + 3], out obs[j + 4]);
                if (hero.Target)
                {
                    See(director.Cameras[c], episode.Arena, hero.Target.transform.position, out _, out _, out float inFrame, out float occlusion, out _);
                    obs[j + 5] = inFrame * (1f - occlusion);
                }
            }
        }

        int g = GlobalStart;
        obs[g + (int)director.Live] = 1f;
        obs[g + 5] = Mathf.Min(director.TimeSinceCut / 10f, 1f);
        obs[g + 6] = episode.Enemies.Count / 25f;

        var elite = director.NearestElite();
        if (elite)
        {
            obs[g + 7] = 1f;
            for (int c = 0; c < CameraCount; c++)
            {
                See(director.Cameras[c], episode.Arena, elite.transform.position, out _, out _, out float inFrame, out float occlusion, out _);
                obs[g + 8 + c] = inFrame * (1f - occlusion);
            }
        }
    }

    /// <summary>Where a world point lands in a camera's view, and how much of it walls and pillars hide.</summary>
    static void See(CinemachineCamera cam, Arena arena, Vector3 point, out float x, out float y, out float inFrame, out float occlusion, out float size)
    {
        var state = cam.State;
        Vector3 camPos = state.GetFinalPosition();
        Vector3 local = Quaternion.Inverse(state.GetFinalOrientation()) * (point - camPos);
        inFrame = occlusion = size = 0f;

        if (local.z < 0.01f) { x = y = -1f; return; } // behind the camera

        float tanHalf = Mathf.Tan(state.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        size = Mathf.Min(1f, HeroHeight / (2f * local.z * tanHalf)); // share of the screen height the hero fills
        x = Mathf.Clamp(0.5f + 0.5f * local.x / (local.z * tanHalf * Aspect), -1f, 2f);
        y = Mathf.Clamp(0.5f + 0.5f * local.y / (local.z * tanHalf), -1f, 2f);
        if (x < 0f || x > 1f || y < 0f || y > 1f) return;

        inFrame = 1f;
        occlusion = 0.5f * ((arena.IsOccluded(camPos, point) ? 1f : 0f) +
                            (arena.IsOccluded(camPos, point + Vector3.up * HeadOffset) ? 1f : 0f));
    }

    /// <summary>Column names in layout order, for the CSV header and for printing.</summary>
    public static string[] Names()
    {
        var names = new string[Size];
        string[] feature = { "x", "y", "inframe", "occl", "size", "target" };
        for (int h = 0; h < HeroCount; h++)
        {
            int i = h * PerHero;
            names[i] = $"h{h}_importance";
            for (int c = 0; c < CameraCount; c++)
                for (int f = 0; f < PerCamera; f++)
                    names[i + 1 + c * PerCamera + f] = $"h{h}_c{c + 1}_{feature[f]}";
        }
        int g = GlobalStart;
        for (int c = 0; c < CameraCount; c++) names[g + c] = $"live_c{c + 1}";
        names[g + 5] = "time_since_cut";
        names[g + 6] = "enemy_count";
        names[g + 7] = "elite_present";
        for (int c = 0; c < CameraCount; c++) names[g + 8 + c] = $"elite_c{c + 1}_visible";
        return names;
    }
}
