using UnityEngine;

/// <summary>
/// A hero bot. Wanders, attacks the nearest enemy in range, keeps its distance, and goes for
/// a health pickup when low. Ticked by EpisodeManager (never by Unity's Update) for determinism.
/// </summary>
public class Hero : MonoBehaviour
{
    public const float Radius = 0.5f, MaxHealth = 100f, LowHealthThreshold = 30f;
    const float Speed = 4f, AttackRange = 6f, AggroRange = 12f, AttackCooldown = 0.5f, Damage = 25f;
    const float RespawnDelay = 3f, WanderRepick = 4f;

    public int Index { get; private set; }
    public float Health { get; private set; }
    public bool IsDead => Health <= 0f;
    public bool IsLowHealth => !IsDead && Health < LowHealthThreshold;
    public bool IsAttacking => !IsDead && sinceAttack < 0.5f;
    /// <summary>How much the audience should care right now: 0 when dead, higher when fighting or in danger.</summary>
    public float Importance => IsDead ? 0f : 1f + (IsAttacking ? 1f : 0f) + (IsLowHealth ? 2f : 0f);
    /// <summary>The enemy this hero is fighting (nearest within aggro range), or null. The close camera frames both.</summary>
    public Enemy Target { get; private set; }

    Color color;
    Renderer rend;
    float cooldown, sinceAttack, flash, respawnTimer, wanderTimer;
    Vector3 wanderGoal;

    public void Init(int index)
    {
        Index = index;
        rend = GetComponent<Renderer>();
        color = rend.sharedMaterial.color;
    }

    public void Respawn(Vector3 pos)
    {
        transform.position = pos;
        Health = MaxHealth;
        cooldown = 0f;
        sinceAttack = 99f;
        flash = 0f;
        wanderTimer = 0f;
        rend.enabled = true;
    }

    public void Tick(EpisodeManager m, float dt)
    {
        if (IsDead)
        {
            Target = null;
            respawnTimer -= dt;
            if (respawnTimer <= 0f) Respawn(m.RandomFreePoint(Radius));
            return;
        }

        Vector3 p = transform.position;
        cooldown -= dt;
        sinceAttack += dt;
        flash -= dt;

        Enemy target = Target = m.NearestEnemy(p, AggroRange);
        float dist = target ? Flat(target.transform.position - p).magnitude : float.MaxValue;

        if (target && dist <= AttackRange && cooldown <= 0f)
        {
            target.TakeDamage(Damage, m);
            cooldown = AttackCooldown;
            sinceAttack = 0f;
        }

        Vector3 goal;
        if (IsLowHealth && m.NearestPickup(p, out Vector3 pickup)) goal = pickup;
        else if (target && dist < AttackRange * 0.6f) goal = p + (p - target.transform.position); // back off
        else if (target && dist > AttackRange) goal = target.transform.position;                   // close in
        else if (target) goal = p;                                                                 // hold and shoot
        else
        {
            wanderTimer -= dt;
            if (wanderTimer <= 0f || Flat(wanderGoal - p).magnitude < 1f)
            {
                wanderGoal = m.RandomFreePoint(Radius);
                wanderTimer = WanderRepick;
            }
            goal = wanderGoal;
        }

        Vector3 step = Vector3.ClampMagnitude(Flat(goal - p), Speed * dt);
        transform.position = m.Arena.PushOut(p + step, Radius);

        // Feedback: white flash when hit, scale pulse when shooting.
        Arena.SetColor(rend, flash > 0f ? Color.white : color);
        transform.localScale = Vector3.one * (sinceAttack < 0.12f ? 1.15f : 1f);
    }

    public void TakeDamage(float amount, EpisodeManager m)
    {
        if (IsDead) return;
        bool wasLow = IsLowHealth;
        Health -= amount;
        flash = 0.1f;

        if (IsDead)
        {
            respawnTimer = RespawnDelay;
            rend.enabled = false;
            m.Raise(ArenaEventType.HeroKilled, transform.position, Index);
        }
        else if (!wasLow && IsLowHealth)
        {
            m.Raise(ArenaEventType.HeroLowHealth, transform.position, Index);
        }
    }

    public void Heal(float amount) => Health = Mathf.Min(MaxHealth, Health + amount);

    static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
}
