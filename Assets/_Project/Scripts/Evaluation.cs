using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Runs the director's current policy for a fixed range of seeds and writes the reward of every
/// episode to Python/results/eval_{PolicyName}[_{suffix}].csv, then stops Play Mode. The file is
/// named after the policy that actually directed, so results can't end up under the wrong name. Every director
/// is compared on the same seeds. Turn it on by activating the Episode > Evaluation object. Validation seeds (2000+) for tuning, test seeds (10000+) for the report.
/// </summary>
public class Evaluation : MonoBehaviour
{
    [Tooltip("Optional extra name, e.g. 'close' for FixedCameraPolicy on the close camera.")]
    [SerializeField] string suffix = "";
    [SerializeField] int startSeed = 2000;
    [SerializeField] int episodes = 20;
    [SerializeField] float timeScale = 10f;

    readonly StringBuilder rows = new("policy,seed,reward,cuts\n");
    string label;
    int done;

    void Start()
    {
        var director = GetComponentInParent<CameraDirector>();
        label = director.Policy.GetType().Name + (suffix.Length > 0 ? "_" + suffix : "");
        director.EpisodeFinished += OnEpisodeFinished;
        Time.timeScale = timeScale;
        Time.maximumDeltaTime = 1f;
        // Start one seed early: that warm-up episode is ignored, and startSeed then begins inside a physics step like every
        // later episode. Starting it here, before the first physics step, left a trace of Play Mode startup in it.
        GetComponentInParent<EpisodeManager>().ResetEpisode(startSeed - 1);
    }

    void OnEpisodeFinished(int seed, float reward, int cuts)
    {
        if (seed < startSeed || seed >= startSeed + episodes) return; // ignore anything outside the run
        rows.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:0.##},{3}", label, seed, reward, cuts));
        if (++done < episodes) return;

        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Python", "results", $"eval_{label}.csv"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, rows.ToString());
        Debug.Log($"Evaluation '{label}': {episodes} episodes from seed {startSeed} written to {path}");
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
