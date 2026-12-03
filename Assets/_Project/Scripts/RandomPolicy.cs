using UnityEngine;

/// <summary>Baseline: at each decision step, cut to a random camera with a small probability.</summary>
public class RandomPolicy : MonoBehaviour, IDirectorPolicy
{
    [SerializeField] int seed;
    [Tooltip("Chance to cut per decision. 0.08 at 4 Hz is roughly one cut every 3 seconds.")]
    [SerializeField, Range(0f, 1f)] float cutChance = 0.08f;

    System.Random rng;

    void Awake() => rng = new System.Random(seed);

    public int ChooseAction(float[] observation) =>
        rng.NextDouble() < cutChance ? 1 + rng.Next(CameraDirector.CameraCount) : 0;
}
