using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public enum Shot { Close, Wide, Overhead, Side, Elite }

/// <summary>
/// Decides which of the scene's five Cinemachine cameras is live. Every DecisionInterval
/// seconds of episode time it asks the policy in its Policy slot for an action:
/// 0 = keep the current shot, 1..CameraCount = cut to camera (action - 1).
/// Cinemachine does the camera mechanics; this class only switches priorities (hard cuts).
/// </summary>
[DefaultExecutionOrder(100)] // decide after EpisodeManager has ticked this physics step
public class CameraDirector : MonoBehaviour
{
    public const int CameraCount = 5;
    public const float DecisionInterval = 0.25f; // 4 decisions per second

    public Shot Live { get; private set; }
    public float TimeSinceCut { get; private set; }
    public int CutCount { get; private set; }
    public IReadOnlyList<CinemachineCamera> Cameras => cameras;
    /// <summary>The state vector from the latest decision step (see Observation for the layout).</summary>
    public float[] CurrentObservation { get; } = new float[Observation.Size];
    /// <summary>Raised after every decision step with the chosen action. CurrentObservation is the state it was chosen from.</summary>
    public event System.Action<int> Decided;
    /// <summary>Raised when an episode ends: (seed, total reward, cut count).</summary>
    public event System.Action<int, float, int> EpisodeFinished;

    /// <summary>Reward earned by the previous action, known when the next decision is asked for.</summary>
    public float LastReward { get; private set; }
    public float EpisodeReward { get; private set; }
    public RewardWeights RewardWeights => rewardWeights;
    /// <summary>The policy that is directing. The other policies under Episode > Policies are ignored.</summary>
    public IDirectorPolicy Policy { get; private set; }

    [Header("Who directs")]
    [Tooltip("Drag one object from Episode > Policies here (Keyboard, Random, Imitation, Q-learning). The others are ignored.")]
    [SerializeField] MonoBehaviour policy;

    [Header("Cameras")]
    [Tooltip("In Shot order: Close, Wide, Overhead, Side, Elite.")]
    [SerializeField] CinemachineCamera[] cameras = new CinemachineCamera[CameraCount];
    [SerializeField] CinemachineTargetGroup heroGroup;
    [Tooltip("Followed by the close camera: the chosen hero plus Opponent point.")]
    [SerializeField] CinemachineTargetGroup closePair;
    [Tooltip("Glides to the enemy the close hero is fighting (to the hero when there is none). Part of Close pair.")]
    [SerializeField] Transform opponentPoint;
    [Tooltip("Glides to the elite being filmed (to the hero group when there is none). Followed by the elite camera.")]
    [SerializeField] Transform elitePoint;
    [Header("Reward")]
    [SerializeField] RewardWeights rewardWeights = new();

    EpisodeManager episode;
    float nextDecision, pendingCutPenalty;
    Hero closeHero;
    Enemy eliteTarget;
    bool snapFocus;
    // Focus points and hero weights glide over this many seconds instead of jumping when a target dies or changes.
    const float FocusSmoothing = 0.3f, HeroFadeTime = 0.5f;
    int episodeSeed, decisions;

    void Awake()
    {
        // Resolved in Awake so policies can check in Start whether they are the one directing.
        Policy = policy as IDirectorPolicy;
        if (Policy == null) Debug.LogError("CameraDirector: drag a policy component into the Policy slot, or the director will never cut.");
        else Debug.Log($"Directing with {policy.GetType().Name}");
    }

    void OnValidate()
    {
        if (policy != null && policy is not IDirectorPolicy)
        {
            Debug.LogWarning($"{policy.GetType().Name} is not a director policy.");
            policy = null;
        }
    }

    void Start()
    {
        episode = GetComponent<EpisodeManager>();

        episode.EpisodeStarted += OnEpisodeStarted;
        OnEpisodeStarted();
    }

    void OnEpisodeStarted()
    {
        if (decisions > 0) EpisodeFinished?.Invoke(episodeSeed, EpisodeReward, CutCount);
        episodeSeed = episode.Seed;
        decisions = 0;
        EpisodeReward = LastReward = pendingCutPenalty = 0f;

        // Every episode opens on the wide shot.
        foreach (var cam in cameras) cam.Priority = 0;
        Live = Shot.Wide;
        cameras[(int)Shot.Wide].Priority = 10;
        foreach (var cam in cameras) cam.PreviousStateIsValid = false; // no damping carried over from before this fight
        nextDecision = 0f;
        TimeSinceCut = 0f;
        CutCount = 0;
        snapFocus = true; // new fight: put the focus points in place without gliding across the arena
    }

    void FixedUpdate()
    {
        TimeSinceCut += Time.fixedDeltaTime;
        bool decide = episode.EpisodeTime + 1e-4f >= nextDecision;
        // Standby close/elite cameras keep following whoever they would film if cut to now,
        // so their part of the observation shows what a cut would actually give.
        if (decide && Live != Shot.Close) Retarget(Shot.Close);
        if (decide && Live != Shot.Elite) Retarget(Shot.Elite);
        MoveFocus();
        // Recompute the groups now. Cinemachine caches a group per rendered frame, not per physics step, so without
        // this the cameras could see a group from an earlier step depending on frame timing (breaks replay).
        heroGroup.DoUpdate();
        closePair.DoUpdate();

        if (!decide) return;
        nextDecision += DecisionInterval;

        Observation.Build(episode, this, CurrentObservation);
        // The shot in this observation is the result of the previous action: score it now.
        LastReward = decisions > 0 ? Reward.Frame(CurrentObservation, rewardWeights) + pendingCutPenalty : 0f;
        EpisodeReward += LastReward;
        decisions++;

        int action = Policy?.ChooseAction(CurrentObservation) ?? 0;
        float shotLength = TimeSinceCut;
        bool cut = action > 0 && (Shot)(action - 1) != Live;
        if (cut) Cut((Shot)(action - 1));
        pendingCutPenalty = cut ? Reward.Cut(shotLength, rewardWeights) : 0f;
        Decided?.Invoke(action);
    }

    public void Cut(Shot shot)
    {
        if (shot == Live) return; // cutting to the live camera is the same as keeping the shot
        Retarget(shot);
        cameras[(int)Live].Priority = 0;
        cameras[(int)shot].Priority = 10;
        cameras[(int)shot].PreviousStateIsValid = false; // snap into place, no damping from an old target
        Live = shot;
        TimeSinceCut = 0f;
        CutCount++;
    }

    /// <summary>Close and elite cameras pick their subject while on standby and when cut to, never mid-shot.</summary>
    void Retarget(Shot shot)
    {
        if (shot == Shot.Close)
        {
            closeHero = MostImportantHero();
            closePair.Targets[0].Object = closeHero.transform; // member 1 is opponentPoint
        }
        else if (shot == Shot.Elite) eliteTarget = NearestElite();
    }

    /// <summary>
    /// Every physics step: glide the focus points towards what they track, and fade dead heroes out of the hero
    /// group (and back in after respawn). Without this the framing jumps when an enemy dies, a hero switches
    /// target, or a hero respawns somewhere else.
    /// </summary>
    void MoveFocus()
    {
        float dt = Time.fixedDeltaTime;
        bool snap = snapFocus;
        snapFocus = false;
        float t = snap ? 1f : 1f - Mathf.Exp(-dt / FocusSmoothing);

        Vector3 group = heroGroup.transform.position;
        Vector3 opponent = closeHero == null ? group
                         : closeHero.Target ? closeHero.Target.transform.position : closeHero.transform.position;
        Vector3 elite = eliteTarget && !eliteTarget.IsDead ? eliteTarget.transform.position : group;
        opponentPoint.position = Vector3.Lerp(opponentPoint.position, opponent, t);
        elitePoint.position = Vector3.Lerp(elitePoint.position, elite, t);

        foreach (var member in heroGroup.Targets)
            if (member.Object.TryGetComponent(out Hero hero))
                member.Weight = Mathf.MoveTowards(member.Weight, hero.IsDead ? 0f : 1f, snap ? 1f : dt / HeroFadeTime);
    }

    Hero MostImportantHero()
    {
        Hero best = episode.Heroes[0];
        foreach (var h in episode.Heroes)
            if (h.Importance > best.Importance) best = h;
        return best;
    }

    public Enemy NearestElite()
    {
        Enemy best = null;
        float bestDist = float.MaxValue;
        foreach (var e in episode.Enemies)
        {
            if (!e.IsElite || e.IsDead) continue;
            float d = Vector3.Distance(e.transform.position, heroGroup.transform.position);
            if (d < bestDist) { best = e; bestDist = d; }
        }
        return best;
    }

    void OnGUI()
    {
        if (episode == null) return;
        GUI.Label(new Rect(10, 10, 800, 25),
            $"{Policy?.GetType().Name}   Seed {episode.Seed}   t = {episode.EpisodeTime:F1}s   Live: {(int)Live + 1} {Live}   Cuts: {CutCount}   Reward: {EpisodeReward:F1}");

        // What the observation says about each hero in the live camera, to compare with the Game view.
        for (int h = 0; h < Observation.HeroCount; h++)
        {
            int j = h * Observation.PerHero + 1 + (int)Live * Observation.PerCamera;
            var o = CurrentObservation;
            GUI.Label(new Rect(10, 30 + 20 * h, 600, 25),
                $"Hero {h}: importance {o[h * Observation.PerHero]:F2}  pos ({o[j]:F2}, {o[j + 1]:F2})  in frame {o[j + 2]:F0}  occluded {o[j + 3]:F1}  size {o[j + 4]:F2}");
        }
    }

    [ContextMenu("Print observation (Play Mode)")]
    void PrintObservation()
    {
        var names = Observation.Names();
        var sb = new System.Text.StringBuilder($"Observation at t = {episode.EpisodeTime:F2}s, {Observation.Size} floats\n");
        for (int i = 0; i < names.Length; i++) sb.AppendLine($"{names[i],-22} {CurrentObservation[i]:F3}");
        Debug.Log(sb.ToString());
    }
}
