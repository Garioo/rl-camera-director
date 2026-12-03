using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The static arena in the scene. Bots walk around the box colliders under obstacleRoot
/// without using the physics engine, so the simulation stays deterministic; the colliders
/// are also what cameras raycast against for occlusion.
/// </summary>
public class Arena : MonoBehaviour
{
    public const float HalfSize = 20f;

    [Tooltip("Parent of every wall and pillar. Their box colliders are the obstacles bots walk around.")]
    [SerializeField] Transform obstacleRoot;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static MaterialPropertyBlock block; // created on first use: Unity forbids it in static initializers

    readonly List<Bounds> obstacles = new();

    void Awake()
    {
        foreach (var c in obstacleRoot.GetComponentsInChildren<BoxCollider>())
            obstacles.Add(c.bounds);
    }

    /// <summary>Moves a circle of radius r (on the XZ plane) out of every obstacle it overlaps.</summary>
    public Vector3 PushOut(Vector3 p, float r)
    {
        foreach (var b in obstacles)
        {
            float cx = Mathf.Clamp(p.x, b.min.x, b.max.x);
            float cz = Mathf.Clamp(p.z, b.min.z, b.max.z);
            var d = new Vector2(p.x - cx, p.z - cz);
            float dist = d.magnitude;
            if (dist >= r) continue;

            if (dist > 1e-5f)
            {
                p.x = cx + d.x / dist * r;
                p.z = cz + d.y / dist * r;
            }
            else
            {
                // Centre is inside the box: leave through the nearest side.
                float left = p.x - b.min.x, right = b.max.x - p.x, down = p.z - b.min.z, up = b.max.z - p.z;
                float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                if (min == left) p.x = b.min.x - r;
                else if (min == right) p.x = b.max.x + r;
                else if (min == down) p.z = b.min.z - r;
                else p.z = b.max.z + r;
            }
        }
        return p;
    }

    public bool IsBlocked(Vector3 p, float r)
    {
        foreach (var b in obstacles)
        {
            float cx = Mathf.Clamp(p.x, b.min.x, b.max.x);
            float cz = Mathf.Clamp(p.z, b.min.z, b.max.z);
            if (new Vector2(p.x - cx, p.z - cz).sqrMagnitude < r * r) return true;
        }
        return false;
    }

    static readonly RaycastHit[] hits = new RaycastHit[16];

    /// <summary>True if a wall or pillar lies between the two points. Bots never block the view.</summary>
    public bool IsOccluded(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        int n = Physics.RaycastNonAlloc(from, dir.normalized, hits, dir.magnitude);
        for (int i = 0; i < n; i++)
            if (hits[i].collider.transform.IsChildOf(obstacleRoot)) return true;
        return false;
    }

    /// <summary>Per-object colour override without creating a material per object (used for hit flashes).</summary>
    public static void SetColor(Renderer r, Color c)
    {
        block ??= new MaterialPropertyBlock();
        block.SetColor(BaseColorId, c);
        r.SetPropertyBlock(block);
    }
}
