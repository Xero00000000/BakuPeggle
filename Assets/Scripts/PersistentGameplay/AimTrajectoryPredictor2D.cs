using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class AimTrajectoryPredictor2D : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PegLauncher launcher;
    [SerializeField] private Transform spawnPoint;

    [Header("Configuración")]
    [SerializeField] private float maxDistance = 20f;
    [Tooltip("Hits to show. 1 = line ends at the first hit. 2 = shows one bounce, 3 = two bounces...")]
    [Range(1, 10)][SerializeField] private int maxBounces = 2;
    [Tooltip("ON = the line ends at the first peg. OFF = pegs bounce the preview like walls (matches the real ball).")]
    [SerializeField] private bool stopAtPegs = false;
    [Tooltip("Layers the ball collides with (walls and pegs). Exclude balls and the launcher.")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField] private int maxSteps = 400;

    [Header("Estabilidad del rebote")]
    [Tooltip("How far the line continues after the first hit. Small = less wobble.")]
    [SerializeField] private float postBounceDistance = 3f;
    [Tooltip("Fade the line out after the first hit so the shaky part is barely visible.")]
    [SerializeField] private bool fadeAfterBounce = true;
    [SerializeField] private Color lineColor = Color.red;

    [Header("Dibujo")]
    [Tooltip("Z where the pegs live (your logs show 15). Only matters with a perspective camera.")]
    [SerializeField] private float lineZ = 15f;

    private LineRenderer lineRenderer;
    private readonly List<Vector3> points = new List<Vector3>();
    private readonly RaycastHit2D[] results = new RaycastHit2D[8];
    private readonly HashSet<Collider2D> bouncedOff = new HashSet<Collider2D>();
    private ContactFilter2D filter;
    private Gradient gradient;

    private GameObject cachedPrefab;
    private float radius = 0.35f;
    private float gravityScale = 1f;
    private float damping;
    private float ballBounce;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;

        if (lineRenderer.sharedMaterial == null || lineRenderer.sharedMaterial.name == "Default-Material")
            lineRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));

        lineRenderer.startWidth = 0.2f;
        lineRenderer.endWidth = 0.2f;
        lineRenderer.sortingOrder = 32767;
        gradient = new Gradient();
        ApplyGradient(-1f, 1f);
    }

    void LateUpdate()
    {
        if (launcher == null) launcher = GetComponentInParent<PegLauncher>();
        if (launcher == null) launcher = FindFirstObjectByType<PegLauncher>();
        if (launcher == null || spawnPoint == null) return;

        lineRenderer.enabled = true;

        ReadBallData(launcher.CurrentBall);

        filter = new ContactFilter2D();
        filter.SetLayerMask(collisionMask);
        filter.useTriggers = false;

        Simulate();
    }

    private void ReadBallData(GameObject prefab)
    {
        if (prefab == null || prefab == cachedPrefab) return;
        cachedPrefab = prefab;

        var col = prefab.GetComponentInChildren<CircleCollider2D>();
        if (col != null)
        {
            Vector3 s = col.transform.lossyScale;
            radius = col.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
            ballBounce = col.sharedMaterial != null ? col.sharedMaterial.bounciness : 0f;
        }

        var rb = prefab.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            gravityScale = rb.gravityScale;
            damping = rb.linearDamping;
            if (ballBounce == 0f && rb.sharedMaterial != null) ballBounce = rb.sharedMaterial.bounciness;
        }
    }

    private void Simulate()
    {
        Vector2 pos = spawnPoint.position;
        Vector2 vel = launcher.AimDirection * launcher.LaunchSpeed;
        float dt = Time.fixedDeltaTime;
        float travelled = 0f;
        float firstHitDist = -1f;
        int bounces = 0;

        bouncedOff.Clear();
        points.Clear();
        points.Add(new Vector3(pos.x, pos.y, lineZ));

        for (int i = 0; i < maxSteps; i++)
        {
            // Stop the shaky part early: only a short stub after the first hit
            if (firstHitDist >= 0f && travelled - firstHitDist >= postBounceDistance) break;

            vel += Physics2D.gravity * gravityScale * dt;
            vel *= Mathf.Clamp01(1f - damping * dt);

            Vector2 delta = vel * dt;
            float dist = delta.magnitude;
            if (dist < 0.00001f) break;
            Vector2 dir = delta / dist;

            RaycastHit2D hit = default;
            bool found = false;
            int count = Physics2D.CircleCast(pos, radius, dir, filter, results, dist);
            for (int h = 0; h < count; h++)
            {
                if (IsIgnored(results[h].collider)) continue;
                hit = results[h];
                found = true;
                break;
            }

            if (!found)
            {
                pos += delta;
                travelled += dist;
                points.Add(new Vector3(pos.x, pos.y, lineZ));
                if (travelled >= maxDistance) break;
                continue;
            }

            pos = hit.centroid;
            travelled += hit.distance;
            points.Add(new Vector3(pos.x, pos.y, lineZ));

            bool isPeg = IsPeg(hit.collider);
            if (isPeg && stopAtPegs) break;

            if (firstHitDist < 0f) firstHitDist = travelled;

            bounces++;
            if (bounces >= maxBounces || travelled >= maxDistance) break;

            if (isPeg) bouncedOff.Add(hit.collider);

            float otherBounce = hit.collider.sharedMaterial != null ? hit.collider.sharedMaterial.bounciness : 0f;
            float bounce = Mathf.Max(ballBounce, otherBounce);
            float vn = Vector2.Dot(vel, hit.normal);
            Vector2 vt = vel - vn * hit.normal;
            vel = vt - vn * bounce * hit.normal;
            pos += hit.normal * 0.01f;
        }

        ApplyGradient(firstHitDist, travelled);

        lineRenderer.positionCount = points.Count;
        lineRenderer.SetPositions(points.ToArray());
    }

    // Solid up to the first hit, then fades to transparent
    private void ApplyGradient(float firstHitDist, float total)
    {
        var colorKeys = new[]
        {
            new GradientColorKey(lineColor, 0f),
            new GradientColorKey(lineColor, 1f)
        };

        GradientAlphaKey[] alphaKeys;
        if (!fadeAfterBounce || firstHitDist <= 0f || total <= firstHitDist + 0.01f)
        {
            alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
        }
        else
        {
            float t = Mathf.Clamp(firstHitDist / total, 0.01f, 0.98f);
            alphaKeys = new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, t),
                new GradientAlphaKey(0f, 1f)
            };
        }

        gradient.SetKeys(colorKeys, alphaKeys);
        lineRenderer.colorGradient = gradient;
    }

    private bool IsIgnored(Collider2D c)
    {
        if (c == null) return true;
        if (bouncedOff.Contains(c)) return true;
        if (c.transform.IsChildOf(launcher.transform)) return true;
        return c.GetComponentInParent<BallComboGlow>() != null;
    }

    private bool IsPeg(Collider2D c)
    {
        return c.GetComponentInParent<FeedbackBalls>() != null
            || c.GetComponentInParent<DestroyOnColision>() != null;
    }
}