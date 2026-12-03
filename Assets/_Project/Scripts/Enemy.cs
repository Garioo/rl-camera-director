using UnityEngine;

/// <summary>
/// An enemy cube. Chases the nearest living hero and deals contact damage.
/// Elites are bigger, slower, tougher and hit harder. Ticked by EpisodeManager.
/// </summary>
public class Enemy : MonoBehaviour
{
    [SerializeField] bool isElite;
    [SerializeField] float maxHealth = 50f, speed = 3f, dps = 10f, radius = 0.4f;

    public bool IsElite => isElite;
    public float Health { get; private set; }
    public bool IsDead => Health <= 0f;

    float flash;
    Color color;
    Renderer rend;

    public void Init()
    {
        Health = maxHealth;
        rend = GetComponent<Renderer>();
        color = rend.sharedMaterial.color;
    }

    public void Tick(EpisodeManager m, float dt)
    {
        if (IsDead) return; // killed earlier this tick, removed after the tick
        Vector3 p = transform.position;
        flash -= dt;

        Hero target = m.NearestHero(p);
        if (target)
        {
            Vector3 to = target.transform.position - p;
            to.y = 0f;
            if (to.magnitude < radius + Hero.Radius + 0.1f) target.TakeDamage(dps * dt, m);
            else p += to.normalized * (speed * dt);
        }

        // Keep enemies from stacking into one blob.
        foreach (var other in m.Enemies)
        {
            if (other == this) continue;
            Vector3 d = p - other.transform.position;
            d.y = 0f;
            float min = radius + other.radius;
            if (d.sqrMagnitude < min * min && d.sqrMagnitude > 1e-6f)
                p += d.normalized * ((min - d.magnitude) * 0.5f);
        }

        transform.position = m.Arena.PushOut(p, radius);
        Arena.SetColor(rend, flash > 0f ? Color.white : color);
    }

    public void TakeDamage(float amount, EpisodeManager m)
    {
        if (IsDead) return;
        Health -= amount;
        flash = 0.1f;
        if (IsDead && IsElite) m.Raise(ArenaEventType.EliteKilled, transform.position);
    }
}
