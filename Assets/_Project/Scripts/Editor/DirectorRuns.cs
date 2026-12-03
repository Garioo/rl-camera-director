using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu "Director" for reproducing the results without hand-editing the scene: puts a policy in the director's slot,
/// switches the Recorder off and Evaluation on (or Q-learning training on), and enters Play Mode. "Evaluate all"
/// runs the directors one after another; each run stops Play Mode itself. Afterwards the scene is reopened from
/// disk, so none of these temporary settings get saved.
/// </summary>
[InitializeOnLoad]
public static class DirectorRuns
{
    const string QueueKey = "DirectorRuns.Queue", ActiveKey = "DirectorRuns.Active", TestKey = "DirectorRuns.Test";
    static readonly string[] All = { nameof(RandomPolicy), nameof(ClearShotPolicy), nameof(ImitationPolicy), nameof(QLearningPolicy) };

    static DirectorRuns() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

    [MenuItem("Director/Train Q-learning")]
    static void TrainQ() => Run(nameof(QLearningPolicy), train: true);

    [MenuItem("Director/Evaluate all")]
    static void EvaluateAll()
    {
        SessionState.SetBool(TestKey, false);
        SessionState.SetString(QueueKey, string.Join(",", All.Skip(1)));
        Run(All[0], train: false);
    }

    /// <summary>The held-out test seeds (10000+), run once for the report; results go to eval_*_test.csv.</summary>
    [MenuItem("Director/Evaluate all on test seeds")]
    static void EvaluateAllTest()
    {
        SessionState.SetBool(TestKey, true);
        SessionState.SetString(QueueKey, string.Join(",", All.Skip(1)));
        Run(All[0], train: false);
    }

    [MenuItem("Director/Evaluate Random")] static void EvalRandom() => Run(nameof(RandomPolicy), false);
    [MenuItem("Director/Evaluate ClearShot")] static void EvalClearShot() => Run(nameof(ClearShotPolicy), false);
    [MenuItem("Director/Evaluate Imitation")] static void EvalImitation() => Run(nameof(ImitationPolicy), false);
    [MenuItem("Director/Evaluate Q-learning")] static void EvalQ() => Run(nameof(QLearningPolicy), false);

    static void Run(string policyName, bool train)
    {
        if (EditorApplication.isPlaying) return;
        EditorSceneManager.SaveOpenScenes(); // keep any edits; the scene is reopened from disk after the run
        var director = Object.FindAnyObjectByType<CameraDirector>();
        var policy = director.GetComponentsInChildren<MonoBehaviour>(true).First(m => m.GetType().Name == policyName);

        var so = new SerializedObject(director);
        so.FindProperty("policy").objectReferenceValue = policy;
        so.ApplyModifiedPropertiesWithoutUndo();

        foreach (var q in director.GetComponentsInChildren<QLearningPolicy>(true))
        {
            var qso = new SerializedObject(q);
            qso.FindProperty("train").boolValue = train;
            qso.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (var r in director.GetComponentsInChildren<DemoRecorder>(true)) r.enabled = false;
        // The Evaluation object under Episode (not the disabled spare component on Episode itself).
        var eval = director.GetComponentsInChildren<Evaluation>(true).First(e => e.gameObject != director.gameObject);
        eval.enabled = true;
        bool test = SessionState.GetBool(TestKey, false);
        var eso = new SerializedObject(eval);
        eso.FindProperty("startSeed").intValue = test ? 10000 : 2000;
        eso.FindProperty("suffix").stringValue = test ? "test" : "";
        eso.ApplyModifiedPropertiesWithoutUndo();
        eval.gameObject.SetActive(!train);

        SessionState.SetBool(ActiveKey, true);
        Debug.Log($"DirectorRuns: {(train ? "training" : "evaluating")} {policyName}");
        EditorApplication.isPlaying = true;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(ActiveKey, false)) return;
        SessionState.SetBool(ActiveKey, false);
        string queue = SessionState.GetString(QueueKey, "");
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.OpenScene(scene.path); // drop this run's temporary settings
        if (queue.Length == 0) { SessionState.SetBool(TestKey, false); return; }

        string[] rest = queue.Split(',');
        SessionState.SetString(QueueKey, string.Join(",", rest.Skip(1)));
        EditorApplication.delayCall += () => Run(rest[0], train: false);
    }
}
