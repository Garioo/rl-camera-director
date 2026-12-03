using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Tabular Q-learning director.
///
/// State (150 discrete states), read from the shared observation:
///   live camera (5) × time since cut: under minShotLength / up to 2.5× it / longer (3)
///   × which camera's shot would score best right now (5) × is the live shot within goodEnoughMargin of it (2).
/// "Score" is Reward.Frame for each camera, so the state summarises what the reward cares about
/// (size, occlusion, framing, elite) in one number per camera. v1 used 960 states built from
/// "which cameras see the most important hero" and could not beat random.
/// Actions: 0 = keep, 1..5 = cut to camera. Reward: CameraDirector.LastReward (see Reward.cs).
///
/// With Train on, it runs trainingEpisodes episodes on seeds 5000+ at trainingTimeScale with
/// epsilon-greedy exploration, writes the learning curve, saves the Q-table and stops Play Mode.
/// With Train off, it loads the saved Q-table and acts greedily.
/// </summary>
public class QLearningPolicy : MonoBehaviour, IDirectorPolicy
{
    public const int TrainingSeedStart = 5000;
    const int Actions = CameraDirector.CameraCount + 1;
    const int States = CameraDirector.CameraCount * 3 * CameraDirector.CameraCount * 2;

    [Header("Training")]
    [SerializeField] bool train;
    [SerializeField] int trainingEpisodes = 300;
    [SerializeField] float trainingTimeScale = 20f;
    [Header("Learning")]
    [SerializeField] float alpha = 0.1f, gamma = 0.9f; // ~2.5 s ahead at 4 Hz; 0.97 (v7) did not change the outcome
    [SerializeField] float epsilonStart = 1f, epsilonEnd = 0.05f;
    [SerializeField] int seed;
    [Tooltip("Starting value of every Q entry. About the average return (≈1.8 reward per step / (1 - gamma) ≈ 18 with reward v4). " +
             "Starting at 0 makes rarely visited states, like long shots, look worse than they are, so the agent learns to cut early.")]
    [SerializeField] float initialQ = 18f;
    [Header("State")]
    [Tooltip("The live shot counts as good enough if its score is at most this much below the best camera's.")]
    [SerializeField] float goodEnoughMargin = 0.1f;

    static string TablePath => Path.Combine(Application.dataPath, "_Project", "Models", "qtable.csv");
    static string CurvePath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Python", "results", "qlearning_curve.csv"));

    readonly float[,] q = new float[States, Actions];
    readonly StringBuilder curve = new("episode,seed,epsilon,reward,cuts\n");
    System.Random rng;
    CameraDirector director;
    int prevState = -1, prevAction, episodesDone;
    float epsilon;

    void Start()
    {
        director = GetComponentInParent<CameraDirector>();
        if (director.Policy != (IDirectorPolicy)this) { train = false; return; } // not directing: stay out of the way
        director.EpisodeFinished += OnEpisodeFinished;
        rng = new System.Random(seed);

        if (train)
        {
            epsilon = epsilonStart;
            for (int s = 0; s < States; s++)
                for (int a = 0; a < Actions; a++) q[s, a] = initialQ;
            Time.timeScale = trainingTimeScale;
            Time.maximumDeltaTime = 1f; // let Unity run more physics steps per frame when sped up
            GetComponentInParent<EpisodeManager>().ResetEpisode(TrainingSeedStart);
        }
        else Load();
    }

    public int ChooseAction(float[] obs)
    {
        int s = State(obs);
        if (train && prevState >= 0)
        {
            // Q(s,a) += alpha * (r + gamma * max_a' Q(s',a') - Q(s,a))
            float target = director.LastReward + gamma * q[s, Greedy(s)];
            q[prevState, prevAction] += alpha * (target - q[prevState, prevAction]);
        }

        int a = train && rng.NextDouble() < epsilon ? rng.Next(Actions) : Greedy(s);
        prevState = s;
        prevAction = a;
        return a;
    }

    void OnEpisodeFinished(int episodeSeed, float reward, int cuts)
    {
        prevState = -1; // never learn across an episode boundary
        if (!train) return;

        curve.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:0.###},{3:0.##},{4}", episodesDone, episodeSeed, epsilon, reward, cuts));
        episodesDone++;
        // Linear decay to epsilonEnd over the first 80% of training, then hold.
        epsilon = Mathf.Max(epsilonEnd, epsilonStart - (epsilonStart - epsilonEnd) * episodesDone / (0.8f * trainingEpisodes));
        if (episodesDone % 25 == 0) Debug.Log($"Q-learning: {episodesDone}/{trainingEpisodes} episodes, last reward {reward:F1}");

        if (episodesDone >= trainingEpisodes)
        {
            Save();
            Directory.CreateDirectory(Path.GetDirectoryName(CurvePath));
            File.WriteAllText(CurvePath, curve.ToString());
            Debug.Log($"Q-learning done. Q-table: {TablePath}  Learning curve: {CurvePath}");
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }

    /// <summary>Discretises the observation into one of 150 states.</summary>
    int State(float[] obs)
    {
        int live = Reward.LiveCamera(obs);

        // Bucket edges follow the reward's minimum shot length, so "a cut now is penalised" is part of the state.
        float sinceCut = obs[Observation.GlobalStart + 5] * 10f, minShot = director.RewardWeights.minShotLength;
        int timeBucket = sinceCut < minShot ? 0 : sinceCut < 2.5f * minShot ? 1 : 2;

        int best = 0;
        float bestScore = float.MinValue;
        for (int c = 0; c < CameraDirector.CameraCount; c++)
        {
            float score = Reward.Frame(obs, director.RewardWeights, c);
            if (score > bestScore) { best = c; bestScore = score; }
        }
        bool liveGoodEnough = Reward.Frame(obs, director.RewardWeights, live) >= bestScore - goodEnoughMargin;

        return ((live * 3 + timeBucket) * CameraDirector.CameraCount + best) * 2 + (liveGoodEnough ? 1 : 0);
    }

    int Greedy(int s)
    {
        int best = 0;
        for (int a = 1; a < Actions; a++)
            if (q[s, a] > q[s, best]) best = a;
        return best;
    }

    void Save()
    {
        var sb = new StringBuilder();
        for (int s = 0; s < States; s++)
        {
            for (int a = 0; a < Actions; a++)
                sb.Append(a == 0 ? "" : ",").Append(q[s, a].ToString("R", CultureInfo.InvariantCulture));
            sb.Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(TablePath));
        File.WriteAllText(TablePath, sb.ToString());
    }

    void Load()
    {
        if (!File.Exists(TablePath)) { Debug.LogError($"No Q-table at {TablePath}. Train first."); return; }
        string[] lines = File.ReadAllLines(TablePath);
        if (lines.Length != States) { Debug.LogError($"Q-table has {lines.Length} states, expected {States}. Retrain."); return; }
        for (int s = 0; s < States; s++)
        {
            string[] values = lines[s].Split(',');
            for (int a = 0; a < Actions; a++) q[s, a] = float.Parse(values[a], CultureInfo.InvariantCulture);
        }
    }
}
