using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class AimTrajectoryPredictor2D : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PegLauncher launcher;
    [SerializeField] private TurnManager turnManager;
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

    [Header("Color por Marbeast")]
    [Tooltip("Color the line with the equipped ball's color.")]
    [SerializeField] private bool colorByBall = true;
    [Tooltip("Index = ability: 0 Damage, 1 Heal, 2 Duplicate, 3 Bomb")]
    [SerializeField]
    private Color[] ballColors = new Color[]
    {
        new Color(0.85f, 0.15f, 0.15f),   // 0 damage
        new Color(0.15f, 0.7f, 0.2f),     // 1 heal
        new Color(0.2f, 0.6f, 0.9f),      // 2 duplicate
        new Color(0.9f, 0.6f, 0.1f)       // 3 bomb
    };
    [SerializeField] private Color fallbackColor = Color.red;
    [Tooltip("Mix with white so dark colors stay visible. 0 = exact color.")]
    [Range(0f, 1f)][SerializeField] private float brighten = 0.2f;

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
    }

    void LateUpdate()
    {
        if (launcher == null) launcher = GetComponentInParent<PegLauncher>();
        if (launcher == null) launcher = FindFirstObjectByType<PegLauncher>();
        if (turnManager == null) turnManager = FindFirstObjectByType<TurnManager>();
        if (launcher == null || spawnPoint == null) return;

        lineRenderer.enabled = true;

        ReadBallData(launcher.CurrentBall);

        filter = new ContactFilter2D();
        filter.SetLayerMask(collisionMask);
        filter.useTriggers = false;

        Simulate();
        ApplyGradient();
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
        firstHitPointIndex = -1;

        for (int i = 0; i < maxSteps; i++)
        {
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

            if (firstHitDist < 0f)
            {
                firstHitDist = travelled;
                firstHitPointIndex = points.Count - 1;
            }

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

        lineRenderer.positionCount = points.Count;
        lineRenderer.SetPositions(points.ToArray());
    }

    private int firstHitPointIndex = -1;

    // One color for the whole line (the equipped ball's); alpha fades after the first hit
    private void ApplyGradient()
    {
        Color c = GetBallColor();

        var colorKeys = new[]
        {
            new GradientColorKey(c, 0f),
            new GradientColorKey(c, 1f)
        };

        GradientAlphaKey[] alphaKeys;
        float firstT = 1f;

        if (firstHitPointIndex > 0 && points.Count > 1)
        {
            float total = 0f, toHit = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                total += Vector3.Distance(points[i - 1], points[i]);
                if (i == firstHitPointIndex) toHit = total;
            }
            if (total > 0.0001f) firstT = toHit / total;
        }

        if (!fadeAfterBounce || firstT >= 0.99f)
        {
            alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
        }
        else
        {
            firstT = Mathf.Clamp(firstT, 0.01f, 0.98f);
            alphaKeys = new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, firstT),
                new GradientAlphaKey(0f, 1f)
            };
        }

        gradient.SetKeys(colorKeys, alphaKeys);
        lineRenderer.colorGradient = gradient;
    }

    private Color GetBallColor()
    {
        Color c = fallbackColor;

        if (colorByBall && turnManager != null)
        {
            int idx = turnManager.CurrentAbility;
            if (ballColors != null && idx >= 0 && idx < ballColors.Length)
                c = ballColors[idx];
        }

        c = Color.Lerp(c, Color.white, brighten);
        c.a = 1f;
        return c;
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