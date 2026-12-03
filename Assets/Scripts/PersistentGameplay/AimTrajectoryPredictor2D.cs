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
    // One list of points per piece of line. A teleport ends a piece and starts a new one.
    private readonly List<List<Vector3>> segments = new List<List<Vector3>>();
    private readonly List<LineRenderer> extraLines = new List<LineRenderer>();
    private int segmentCount;
    private float drawnLength;
    private float firstHitLength = -1f;

    private readonly RaycastHit2D[] portalResults = new RaycastHit2D[32];
    private readonly Dictionary<TeleportPeg, float> portalReadyAt = new Dictionary<TeleportPeg, float>();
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
        Draw();
    }

    private void OnDisable()
    {
        foreach (var line in extraLines)
            if (line != null) line.enabled = false;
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
        TeleportPeg arrivedAt = null;   // exit portal the preview is still inside

        bouncedOff.Clear();
        portalReadyAt.Clear();
        segmentCount = 0;
        drawnLength = 0f;
        firstHitLength = -1f;
        StartSegment(pos);

        ContactFilter2D portalFilter = filter;
        portalFilter.useTriggers = true;   // portals are triggers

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

            // A portal reached before any solid hit sends the preview to its partner
            float simTime = i * dt;
            float limit = found ? hit.distance : dist;
            if (FindPortal(pos, dir, limit, portalFilter, simTime, ref arrivedAt,
                           out TeleportPeg portal, out RaycastHit2D entry))
            {
                TeleportPeg dest = portal.LinkedPeg;
                travelled += entry.distance;
                AddPoint(entry.centroid);
                AddPoint(portal.transform.position);   // the ball spirals into the center

                portalReadyAt[portal] = portalReadyAt[dest] = simTime + portal.Cooldown;
                arrivedAt = dest;

                pos = dest.transform.position;
                vel = portal.ExitVelocity(vel, dest);
                StartSegment(pos);
                if (travelled >= maxDistance) break;
                continue;
            }

            if (!found)
            {
                pos += delta;
                travelled += dist;
                AddPoint(pos);
                if (travelled >= maxDistance) break;
                continue;
            }

            pos = hit.centroid;
            travelled += hit.distance;
            AddPoint(pos);

            bool isPeg = IsPeg(hit.collider);
            if (isPeg && stopAtPegs) break;

            if (firstHitDist < 0f)
            {
                firstHitDist = travelled;
                firstHitLength = drawnLength;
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
    }

    private bool FindPortal(Vector2 pos, Vector2 dir, float distance, ContactFilter2D portalFilter, float simTime,
                            ref TeleportPeg arrivedAt, out TeleportPeg portal, out RaycastHit2D entry)
    {
        portal = null;
        entry = default;
        bool stillInside = false;

        int count = Physics2D.CircleCast(pos, radius, dir, portalFilter, portalResults, distance);
        for (int h = 0; h < count; h++)   // sorted by distance
        {
            Collider2D c = portalResults[h].collider;
            if (c == null || !c.TryGetComponent(out TeleportPeg candidate)) continue;

            if (candidate == arrivedAt) { stillInside = true; continue; }
            if (portal != null || !candidate.CanTeleport) continue;
            if (portalReadyAt.TryGetValue(candidate, out float readyAt) && simTime < readyAt) continue;

            portal = candidate;
            entry = portalResults[h];
        }

        if (!stillInside) arrivedAt = null;
        return portal != null;
    }

    private void StartSegment(Vector2 start)
    {
        if (segmentCount == segments.Count) segments.Add(new List<Vector3>());

        segments[segmentCount].Clear();
        segments[segmentCount].Add(new Vector3(start.x, start.y, lineZ));
        segmentCount++;
    }

    private void AddPoint(Vector2 p)
    {
        List<Vector3> segment = segments[segmentCount - 1];
        Vector3 next = new Vector3(p.x, p.y, lineZ);
        drawnLength += Vector3.Distance(segment[segment.Count - 1], next);
        segment.Add(next);
    }

    // The first piece uses this object's LineRenderer, the pieces after a teleport use copies of it
    private void Draw()
    {
        while (extraLines.Count < segmentCount - 1) extraLines.Add(CreateExtraLine());

        Color c = GetBallColor();
        float start = 0f;

        for (int s = 0; s <= extraLines.Count; s++)
        {
            LineRenderer line = s == 0 ? lineRenderer : extraLines[s - 1];
            line.enabled = s < segmentCount;
            if (!line.enabled) continue;

            List<Vector3> segment = segments[s];
            line.positionCount = segment.Count;
            for (int i = 0; i < segment.Count; i++) line.SetPosition(i, segment[i]);

            float length = 0f;
            for (int i = 1; i < segment.Count; i++) length += Vector3.Distance(segment[i - 1], segment[i]);

            ApplyGradient(line, c, start, start + length);
            start += length;
        }
    }

    private LineRenderer CreateExtraLine()
    {
        var go = new GameObject("AimSegment");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.sharedMaterial = lineRenderer.sharedMaterial;
        line.widthCurve = lineRenderer.widthCurve;
        line.widthMultiplier = lineRenderer.widthMultiplier;
        line.textureMode = lineRenderer.textureMode;
        line.alignment = lineRenderer.alignment;
        line.numCapVertices = lineRenderer.numCapVertices;
        line.numCornerVertices = lineRenderer.numCornerVertices;
        line.sortingLayerID = lineRenderer.sortingLayerID;
        line.sortingOrder = lineRenderer.sortingOrder;
        line.shadowCastingMode = lineRenderer.shadowCastingMode;
        line.receiveShadows = lineRenderer.receiveShadows;
        return line;
    }

    // One color for the whole line (the equipped ball's); alpha fades after the first hit.
    // from/to are this piece's position along the whole path.
    private void ApplyGradient(LineRenderer line, Color c, float from, float to)
    {
        var colorKeys = new[]
        {
            new GradientColorKey(c, 0f),
            new GradientColorKey(c, 1f)
        };

        bool fade = fadeAfterBounce && firstHitLength > 0f && drawnLength - firstHitLength > drawnLength * 0.01f;
        float AlphaAt(float length) =>
            fade ? 1f - Mathf.Clamp01((length - firstHitLength) / (drawnLength - firstHitLength)) : 1f;

        var alphaKeys = new List<GradientAlphaKey> { new GradientAlphaKey(AlphaAt(from), 0f) };
        if (fade && firstHitLength > from && firstHitLength < to)
            alphaKeys.Add(new GradientAlphaKey(1f, (firstHitLength - from) / (to - from)));
        alphaKeys.Add(new GradientAlphaKey(AlphaAt(to), 1f));

        gradient.SetKeys(colorKeys, alphaKeys.ToArray());
        line.colorGradient = gradient;   // the renderer keeps its own copy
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