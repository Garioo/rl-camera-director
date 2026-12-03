using System;
using System.Collections.Generic;
using UnityEngine;

public enum ArenaEventType { HeroLowHealth, HeroKilled, EliteSpawned, EliteKilled, PickupTaken }

public readonly struct ArenaEvent
{
    public readonly ArenaEventType Type;
    public readonly Vector3 Position;
    public readonly int HeroIndex; // -1 when no hero is involved
    public readonly float Time;

    public ArenaEvent(ArenaEventType type, Vector3 position, int heroIndex, float time)
    {
        Type = type; Position = position; HeroIndex = heroIndex; Time = time;
    }
}

/// <summary>
/// Owns the fight: resets the scene's heroes, spawns enemy waves, elites and pickups from prefabs, and ticks
/// everything in a fixed order from FixedUpdate. All randomness comes from one System.Random
/// seeded per episode, so the same seed replays the same fight (also at a higher Time.timeScale).
/// </summary>
public class EpisodeManager : MonoBehaviour
{
    /// <summary>Seeds from here up are held out as test episodes; never record or train on them.</summary>
    public const int TestSeedStart = 10000;
    const int MaxEnemies = 25, MaxPickups = 2;
    const float WaveInterval = 8f, EliteInterval = 25f, PickupInterval = 12f, PickupHeal = 50f;

    [Header("Scene")]
    [SerializeField] Arena arena;
    [SerializeField] Hero[] heroes;
    [Tooltip("Parent for enemies and pickups spawned during an episode.")]
    [SerializeField] Transform spawnRoot;
    [SerializeField] Enemy enemyPrefab, elitePrefab;
    [SerializeField] GameObject pickupPrefab;

    [Header("Episode")]
    [SerializeField] int seed = 1;
    [SerializeField] float episodeLength = 120f;
    [Tooltip("When an episode ends, start the next one with seed + 1.")]
    [SerializeField] bool autoRestart = true;
    [SerializeField] bool logEvents;

    public event Action<ArenaEvent> EventRaised;
    public event Action EpisodeStarted;

    public int Seed => seed;
    /// <summary>Off when something else (the recorder) decides which seed comes next.</summary>
    public bool AutoRestart { get => autoRestart; set => autoRestart = value; }
    public float EpisodeTime { get; private set; }
    public bool IsFinished => EpisodeTime >= episodeLength;
    public Arena Arena => arena;
    public IReadOnlyList<Hero> Heroes => heroes;
    public List<Enemy> Enemies { get; } = new();

    readonly List<GameObject> pickups = new();
    System.Random rng;
    float waveTimer, eliteTimer, pickupTimer;
    int wave;

    void Awake()
    {
        for (int i = 0; i < heroes.Length; i++) heroes[i].Init(i);
        ResetEpisode(seed);
    }

    void FixedUpdate() => Tick(Time.fixedDeltaTime);

    public void ResetEpisode(int newSeed)
    {
        seed = newSeed;
        rng = new System.Random(seed);
        EpisodeTime = 0f;
        wave = 0;
        waveTimer = 2f;
        eliteTimer = 20f;
        pickupTimer = 10f;

        foreach (var e in Enemies) Destroy(e.gameObject);
        Enemies.Clear();
        foreach (var p in pickups) Destroy(p);
        pickups.Clear();

        for (int i = 0; i < heroes.Length; i++)
            heroes[i].Respawn(new Vector3((i - 1) * 3f, 1f, 0f));
        EpisodeStarted?.Invoke();
    }

    public void Tick(float dt)
    {
        if (IsFinished)
        {
            if (autoRestart) ResetEpisode(seed + 1);
            return;
        }
        EpisodeTime += dt;

        UpdateSpawning(dt);
        foreach (var h in Heroes) h.Tick(this, dt);
        foreach (var e in Enemies) e.Tick(this, dt);

        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            if (!Enemies[i].IsDead) continue;
            Destroy(Enemies[i].gameObject);
            Enemies.RemoveAt(i);
        }

        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            Vector3 p = pickups[i].transform.position;
            foreach (var h in Heroes)
            {
                if (h.IsDead || FlatDistance(h.transform.position, p) > 1.2f) continue;
                h.Heal(PickupHeal);
                Raise(ArenaEventType.PickupTaken, p, h.Index);
                Destroy(pickups[i]);
                pickups.RemoveAt(i);
                break;
            }
        }
    }

    void UpdateSpawning(float dt)
    {
        waveTimer -= dt;
        if (waveTimer <= 0f)
        {
            waveTimer = WaveInterval;
            wave++;
            int count = Mathf.Min(3 + wave / 2, MaxEnemies - Enemies.Count);
            for (int i = 0; i < count; i++) SpawnEnemy(false);
        }

        eliteTimer -= dt;
        if (eliteTimer <= 0f)
        {
            eliteTimer = EliteInterval;
            Raise(ArenaEventType.EliteSpawned, SpawnEnemy(true).transform.position);
        }

        pickupTimer -= dt;
        if (pickupTimer <= 0f)
        {
            pickupTimer = PickupInterval;
            if (pickups.Count < MaxPickups)
            {
                var pos = RandomFreePoint(0.5f);
                pos.y = 0.4f;
                pickups.Add(Instantiate(pickupPrefab, pos, Quaternion.identity, spawnRoot));
            }
        }
    }

    Enemy SpawnEnemy(bool elite)
    {
        // Enemies enter from a random point along one of the four arena edges.
        float edge = Arena.HalfSize - 1.5f;
        float along = Range(-edge, edge);
        Vector3 pos = rng.Next(4) switch
        {
            0 => new Vector3(along, 0f, edge),
            1 => new Vector3(along, 0f, -edge),
            2 => new Vector3(edge, 0f, along),
            _ => new Vector3(-edge, 0f, along),
        };
        var prefab = elite ? elitePrefab : enemyPrefab;
        pos.y = prefab.transform.localScale.y / 2f; // stand on the floor

        var enemy = Instantiate(prefab, pos, Quaternion.identity, spawnRoot);
        enemy.Init();
        Enemies.Add(enemy);
        return enemy;
    }

    public void Raise(ArenaEventType type, Vector3 pos, int heroIndex = -1)
    {
        var e = new ArenaEvent(type, pos, heroIndex, EpisodeTime);
        if (logEvents) Debug.Log($"[{e.Time:F1}s] {e.Type} hero={e.HeroIndex}");
        EventRaised?.Invoke(e);
    }

    // ---- Queries used by the bots (and later the observation builder) ----

    public Vector3 RandomFreePoint(float radius)
    {
        float edge = Arena.HalfSize - 1f;
        Vector3 p = Vector3.zero;
        for (int i = 0; i < 20; i++) // ponytail: rejection sampling, fine for a mostly-open arena
        {
            p = new Vector3(Range(-edge, edge), 1f, Range(-edge, edge));
            if (!Arena.IsBlocked(p, radius)) break;
        }
        return p;
    }

    public Enemy NearestEnemy(Vector3 pos, float maxRange)
    {
        Enemy best = null;
        float bestDist = maxRange;
        foreach (var e in Enemies)
        {
            float d = FlatDistance(pos, e.transform.position);
            if (!e.IsDead && d <= bestDist) { best = e; bestDist = d; }
        }
        return best;
    }

    public Hero NearestHero(Vector3 pos)
    {
        Hero best = null;
        float bestDist = float.MaxValue;
        foreach (var h in Heroes)
        {
            float d = FlatDistance(pos, h.transform.position);
            if (!h.IsDead && d < bestDist) { best = h; bestDist = d; }
        }
        return best;
    }

    public bool NearestPickup(Vector3 pos, out Vector3 pickup)
    {
        pickup = default;
        float bestDist = float.MaxValue;
        foreach (var p in pickups)
        {
            float d = FlatDistance(pos, p.transform.position);
            if (d < bestDist) { pickup = p.transform.position; bestDist = d; }
        }
        return pickups.Count > 0;
    }

    float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

    static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // ---- Determinism check: run the same seed twice, compare a fingerprint of the final state ----

    [ContextMenu("Check determinism (Play Mode)")]
    void CheckDeterminism()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play Mode first."); return; }
        int steps = Mathf.RoundToInt(episodeLength / Time.fixedDeltaTime) - 1;
        double a = Simulate(seed, steps), b = Simulate(seed, steps);
        if (a == b) Debug.Log($"Deterministic: seed {seed}, {steps} steps, fingerprint {a}");
        else Debug.LogError($"NOT deterministic: {a} vs {b}");
        ResetEpisode(seed);
    }

    double Simulate(int s, int steps)
    {
        ResetEpisode(s);
        for (int i = 0; i < steps; i++) Tick(Time.fixedDeltaTime);

        double f = Enemies.Count * 1000.0 + pickups.Count * 100000.0;
        foreach (var h in Heroes) f += h.transform.position.x * 3.1 + h.transform.position.z * 7.3 + h.Health;
        foreach (var e in Enemies) f += e.transform.position.x * 1.7 + e.transform.position.z * 5.9 + e.Health;
        return f;
    }
}
