using System;
using UnityEngine;

/// <summary>Reward weights, exposed in the inspector so each term can be switched off for the ablation.</summary>
[Serializable]
public class RewardWeights
{
    [Tooltip("+ importance-weighted heroes in frame and not occluded, scaled by how big they are on screen")] public float visibility = 1f;
    [Tooltip("On-screen height (share of the screen) that earns full visibility credit. Smaller heroes earn proportionally less.")]
    public float fullCreditSize = 0.1f;
    [Tooltip("+ visible heroes close to a rule-of-thirds point")] public float framing = 0.5f;
    [Tooltip("- importance-weighted heroes in frame but hidden by walls or pillars")] public float occlusion = 2f;
    [Tooltip("- per step where no hero is visible at all")] public float emptyFrame = 1f;
    [Tooltip("+ the elite, when present, is clearly visible")] public float elite = 0.5f;
    [Tooltip("+ the most important hero clearly visible and big on screen: a shot about one hero, as I direct it (v4)")]
    public float keyHero = 2f;
    [Tooltip("On-screen height that earns full key-hero credit.")]
    public float keyHeroFullSize = 0.5f;
    [Tooltip("+ a visible hero's opponent (the enemy it is fighting) is visible too, so the shot shows the fight")] public float opponent = 0.5f;
    [Tooltip("- per cut, any length: without it a cut to a slightly better camera is free, and the director cuts every few seconds. 0 = reward v4, the version used (v5–v7 with a cost collapsed to one shot)")]
    public float cut = 0f;
    [Tooltip("- extra, per cut that ends a shot shorter than minShotLength")] public float shortCut = 2f;
    public float minShotLength = 3f;
}

/// <summary>
/// The reward, computed only from the shared observation (plus the cut penalty), so every
/// director is scored the same way. One value per 0.25 s decision step.
/// </summary>
public static class Reward
{
    /// <summary>How good the live shot in this observation is.</summary>
    public static float Frame(float[] obs, RewardWeights w) => Frame(obs, w, LiveCamera(obs));

    /// <summary>How good the shot would be if this camera were live (all cameras are observed every step).</summary>
    public static float Frame(float[] obs, RewardWeights w, int camera)
    {
        float visible = 0f, framing = 0f, occluded = 0f, opponent = 0f, keyHero = 0f, keyImportance = 0f;
        bool anyVisible = false;
        for (int h = 0; h < Observation.HeroCount; h++)
        {
            float importance = obs[h * Observation.PerHero]; // 0..1
            int j = h * Observation.PerHero + 1 + camera * Observation.PerCamera;
            float x = obs[j], y = obs[j + 1], inFrame = obs[j + 2], occl = obs[j + 3], target = obs[j + 5];
            float sizeScore = Mathf.Clamp01(obs[j + 4] / w.fullCreditSize); // far-away shots earn less

            float clear = inFrame * (1f - occl);
            visible += importance * clear * sizeScore;
            occluded += importance * inFrame * occl * sizeScore;
            framing += importance * clear * ThirdsScore(x, y);
            opponent += importance * clear * target;
            if (clear > 0f) anyVisible = true;
            if (importance > keyImportance) // first hero with the highest importance
            {
                keyImportance = importance;
                keyHero = clear * Mathf.Clamp01(obs[j + 4] / w.keyHeroFullSize);
            }
        }

        int g = Observation.GlobalStart;
        float eliteVisible = obs[g + 7] > 0f ? obs[g + 8 + camera] : 0f;

        return w.visibility * visible + w.framing * framing - w.occlusion * occluded
             - (anyVisible ? 0f : w.emptyFrame) + w.elite * eliteVisible + w.opponent * opponent
             + w.keyHero * keyHero;
    }

    public static int LiveCamera(float[] obs)
    {
        int live = 0;
        for (int c = 1; c < Observation.CameraCount; c++)
            if (obs[Observation.GlobalStart + c] > obs[Observation.GlobalStart + live]) live = c;
        return live;
    }

    /// <summary>Penalty for a cut that ended a shot of the given length.</summary>
    public static float Cut(float endedShotLength, RewardWeights w) =>
        -w.cut - (endedShotLength < w.minShotLength ? w.shortCut : 0f);

    /// <summary>1 on a rule-of-thirds intersection, falling to 0 at a third of the screen away.</summary>
    static float ThirdsScore(float x, float y)
    {
        float dx = Mathf.Min(Mathf.Abs(x - 1f / 3f), Mathf.Abs(x - 2f / 3f));
        float dy = Mathf.Min(Mathf.Abs(y - 1f / 3f), Mathf.Abs(y - 2f / 3f));
        return Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 3f);
    }
}
