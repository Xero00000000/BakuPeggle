using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.VFX; // Necesario para usar VisualEffect

// Kept so TurnManager > Respawn Prefabs still compiles.
// The respawn system no longer uses prefabs: it brings back the SAME peg object.
[System.Serializable]
public class PegPrefabEntry
{
    [Tooltip("1 = normal peg, 2 = square peg that breaks on its second hit...")]
    public int hitsToBreak = 1;
    [Tooltip("Not used anymore.")]
    public GameObject prefab;
}

public class FeedbackBalls : MonoBehaviour
{
    [SerializeField] private bool playerPeg;

    // Lets PegGroup change the side of every child peg at once
    public bool PlayerPeg
    {
        get => playerPeg;
        set => playerPeg = value;
    }

    [SerializeField] private Renderer pegRenderer;
    private Collider2D pegCollider;
    [SerializeField] private Image image;

    [Header("Configuración de Tipos / Colores")]
    [SerializeField] private Material[] types;
    [SerializeField] private bool useRandomType = true;
    [SerializeField] private int currentType;

    [SerializeField] private PointsEventChannel _addPoints;

    [Header("Multi-hit Peg")]
    [Tooltip("1 = normal peg. 2 = square peg that breaks on its second hit.")]
    [SerializeField, Min(1)] private int hitsToBreak = 1;
    [Tooltip("Points and charge multiplier for every hit after the first (0.5 = half).")]
    [SerializeField, Range(0f, 1f)] private float laterHitPointsMultiplier = 0.5f;
    [Tooltip("Points on the FIRST hit of a multi-hit (square) peg, relative to a regular peg. 0.5 = half (10 instead of 20). Later hits are multiplied again by Later Hit Points Multiplier.")]
    [SerializeField, Range(0f, 1f)] private float multiHitPointsMultiplier = 0.5f;
    [Tooltip("Ignores repeated contacts from the same bounce, so one touch can't count as two hits.")]
    [SerializeField] private float hitCooldown = 0.1f;

    [Tooltip("Ability charge on the FIRST hit of a multi-hit (square) peg, relative to a regular peg. Later hits are multiplied again by Later Hit Points Multiplier.")]
    [SerializeField, Range(0f, 1f)] private float multiHitChargeMultiplier = 0.5f;

    [Header("Lit (after the first hit of a multi-hit peg)")]
    [Tooltip("Brightness multiplier of the lit color (hue and saturation stay the same).")]
    [SerializeField] private float litBrightness = 1.3f;
    [Tooltip("Emission strength using the peg's own color. 0 = no glow.")]
    [SerializeField] private float litGlow = 1.0f;

    private int hitsTaken = 0;
    private float lastHitTime = -10f;
    private float pointsMultiplier = 1f;
    private float chargeMultiplier = 1f;
    private bool isBreaking = false;

    private static readonly List<FeedbackBalls> pendingSpawn = new List<FeedbackBalls>();
    private Vector3 spawnScale;
    private bool spawnHeld;

    // Pegs brought back by Refresh that haven't finished growing. TurnManager blocks shooting while there are any.
    private static readonly HashSet<FeedbackBalls> respawning = new HashSet<FeedbackBalls>();
    public static bool IsRespawning => respawning.Count > 0;

    private void OnDestroy() => respawning.Remove(this);
    private void OnDisable() => respawning.Remove(this);

    // ---------------- respawn system (Refresh marbeast) ----------------
    // A broken peg is HIDDEN, not destroyed. Refresh shows the same object again
    // at the exact position / rotation / scale it had, so it always looks identical.
    [Header("Respawn (Refresh marbeast)")]
    [Tooltip("Legacy field, not used anymore. You can ignore it.")]
    [SerializeField] private GameObject respawnPrefab;
    [Tooltip("The object that holds the WHOLE peg (the wrapper). Leave empty to find it automatically. A value set here always wins.")]
    [SerializeField] private Transform pegRoot;

    private Transform popTarget;   // what the spawn pop scales (the whole peg, not just this child)
    private Transform PopTarget => popTarget != null ? popTarget : GetRoot();

    private struct PegRecord
    {
        public FeedbackBalls peg;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 rootScale;     // local scale of the root
        public Vector3 selfScale;     // local scale of the object holding this script
        public int type;
        public bool playerPeg;
        public bool peggActive;
        public bool peggBgActive;
        public float radius;
    }

    private static readonly List<PegRecord> destroyedPegs = new List<PegRecord>();
    private static readonly Collider2D[] overlapBuffer = new Collider2D[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        destroyedPegs.Clear();
        pendingSpawn.Clear();
        respawning.Clear();
    }

    public static void ClearDestroyedRecords() => destroyedPegs.Clear();

    public static int DestroyedCount(bool playerSide)
    {
        int n = 0;
        for (int i = 0; i < destroyedPegs.Count; i++)
            if (destroyedPegs[i].peg != null && destroyedPegs[i].playerPeg == playerSide) n++;
        return n;
    }

    // Brings back up to 'count' broken pegs of one side, exactly as they were.
    // They come back at scale 0 and wait for ReleaseSpawnPops (called after the cut-in).
    // fallbackPrefab and entries are ignored now, they only stay so TurnManager doesn't need changes.
    public static int RespawnDestroyed(int count, bool playerSide, GameObject fallbackPrefab, PegPrefabEntry[] entries)
    {
        // Drop records of pegs that no longer exist (scene reloaded, etc.)
        destroyedPegs.RemoveAll(r => r.peg == null);

        var candidates = new List<int>();
        for (int i = 0; i < destroyedPegs.Count; i++)
            if (destroyedPegs[i].playerPeg == playerSide) candidates.Add(i);

        for (int i = candidates.Count - 1; i > 0; i--)   // shuffle, so it isn't always the same ones
        {
            int j = Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        if (count <= 0) count = candidates.Count;   // 0 or less = bring all of them back

        var used = new List<int>();
        int spawned = 0;

        foreach (int idx in candidates)
        {
            if (spawned >= count) break;

            PegRecord r = destroyedPegs[idx];
            if (SpotTaken(r)) continue;

            r.peg.Revive(r);

            used.Add(idx);
            spawned++;
        }

        used.Sort();
        for (int i = used.Count - 1; i >= 0; i--) destroyedPegs.RemoveAt(used[i]);

        Debug.Log($"[Refresh] Respawned {spawned}/{count} pegs ({candidates.Count} were available).");
        return spawned;
    }

    // Don't respawn on top of another peg or a ball
    private static bool SpotTaken(PegRecord r)
    {
        var filter = new ContactFilter2D();
        filter.useTriggers = false;

        int n = Physics2D.OverlapCircle((Vector2)r.position, r.radius * 0.9f, filter, overlapBuffer);
        for (int i = 0; i < n; i++)
        {
            Collider2D c = overlapBuffer[i];
            if (c.GetComponentInParent<FeedbackBalls>() != null || c.GetComponentInParent<BallComboGlow>() != null)
                return true;
        }
        return false;
    }

    // The object that gets hidden and shown again: the peg wrapper, not necessarily this component's object
    private Transform GetRoot()
    {
        if (pegRoot == null) pegRoot = FindPegRoot();
        return pegRoot;
    }

    // Walks up while the parent holds only this peg, so it stops below a PegGroup / level container
    private Transform FindPegRoot()
    {
        Transform root = transform;

        while (root.parent != null &&
               root.parent.GetComponentsInChildren<FeedbackBalls>(true).Length == 1)
        {
            root = root.parent;
        }

        return root;
    }

    // Called on the final hit, BEFORE any pop / shrink animation touches the scale
    private void RememberForRespawn()
    {
        float radius = 0.3f;
        if (pegCollider != null)
        {
            Vector3 e = pegCollider.bounds.extents;
            radius = Mathf.Max(e.x, e.y);
        }

        Transform root = GetRoot();

        destroyedPegs.Add(new PegRecord
        {
            peg = this,
            position = root.position,
            rotation = root.rotation,
            rootScale = root.localScale,
            selfScale = transform.localScale,
            type = currentType,
            playerPeg = playerPeg,
            peggActive = pegg != null && pegg.activeSelf,
            peggBgActive = peggBg != null && peggBg.activeSelf,
            radius = radius
        });
    }

    // Puts this same peg back in the level, hidden at scale 0, ready to pop in
    private void Revive(PegRecord r)
    {
        Transform root = GetRoot();

        // Exact original pose
        root.position = r.position;
        root.rotation = r.rotation;
        root.localScale = r.rootScale;
        transform.localScale = r.selfScale;

        var rb = root.GetComponentInChildren<Rigidbody2D>(true);
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        // Fresh state
        hitsTaken = 0;
        isBreaking = false;
        lastHitTime = -10f;
        pointsMultiplier = 1f;
        chargeMultiplier = 1f;

        playerPeg = r.playerPeg;
        currentType = r.type;      // same color it had before
        ApplyType();               // also undoes the "lit" material

        if (pegRenderer != null) pegRenderer.enabled = true;

        root.gameObject.SetActive(true);
        if (pegg != null && r.peggActive) pegg.SetActive(true);
        if (peggBg != null && r.peggBgActive) peggBg.SetActive(true);

        popTarget = root;          // pop the whole peg
        HoldForSpawnPop();
        respawning.Add(this);
    }
    // ---------------- end of respawn system ----------------

    // Read by the managers when the points event is raised
    public float PointsMultiplier => pointsMultiplier;
    // Read by the ability manager (TurnManager) for ability charge
    public float ChargeMultiplier => chargeMultiplier;

    [Header("Efecto de VFX")]
    [Tooltip("Asigna aquí un Prefab que contenga un componente VisualEffect.")]
    [SerializeField] private VisualEffect impactVFXPrefab;
    [Tooltip("Nombre del parámetro Exposed Color definido en el VFX Graph.")]
    [SerializeField] private string vfxColorPropertyName = "Color";

    [Header("Combo → VFX")]
    [Tooltip("Streak at which the effect reaches its maximum. You can set it equal to Hits To Max Brightness to keep them in sync.")]
    [SerializeField, Min(2)] private int vfxMaxCombo = 10;
    [SerializeField] private AnimationCurve vfxComboCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [Tooltip("Value at combo 1 (x) and at max combo (y).")]
    [SerializeField] private Vector2 vfxSizeMultiplier = new Vector2(1f, 2.5f);
    [SerializeField] private Vector2 vfxLifetimeMultiplier = new Vector2(1f, 3f);
    [SerializeField] private Vector2 vfxFloatStrength = new Vector2(0f, 6f);
    [Tooltip("Longest lifetime in the graph at multiplier 1, in seconds. Used to know when to destroy the instance.")]
    [SerializeField] private float vfxBaseLifetime = 1f;
    [SerializeField] private float vfxExtraLinger = 0.5f;

    private static readonly int ComboSizeId = Shader.PropertyToID("ComboSize");
    private static readonly int ComboLifetimeId = Shader.PropertyToID("ComboLifetime");
    private static readonly int ComboFloatId = Shader.PropertyToID("ComboFloat");

    [Header("Configuración de Sonido & Combo Pitch")]
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private float basePitch = 1.0f;
    [SerializeField] private float pitchStep = 0.05f;
    [SerializeField] private float maxPitch = 2.0f;
    [SerializeField] private float comboResetTime = 2.0f;
    [SerializeField] private bool resetByTime = false;

    [Header("Post Processing Feedback (Global Volume)")]
    [Tooltip("Referencia al Global Volume de la escena (si se deja vacío, se buscará en Awake).")]
    [SerializeField] private Volume globalVolume;
    [Tooltip("Incremento de Aberración Cromática por golpe.")]
    [SerializeField] private float chromaticStep = 0.15f;
    [Tooltip("Límite máximo de Aberración Cromática.")]
    [SerializeField] private float maxChromaticAberration = 0.8f;

    [Header("Hit")]
    [SerializeField] private GameObject pegg;
    [SerializeField] private GameObject peggBg;

    [Header("Pop Destroy")]
    [SerializeField] private float popScaleFactor = 1.35f;
    [SerializeField] private float popDuration = 0.06f;
    [SerializeField] private float shrinkDuration = 0.12f;

    [Header("Hit Flash")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 1f, 1f, 0.8f);
    [SerializeField] private float flashDuration = 0.05f;

    [Header("Ghost Outline Effect")]
    [SerializeField] private bool enableGhostOutline = true;
    [SerializeField] private float ghostMaxScaleFactor = 1.8f;
    [SerializeField] private float ghostFadeDuration = 0.15f;
    [SerializeField] private Color ghostColor = new Color(1f, 1f, 1f, 0.6f);

    [Header("Camera Shake")]
    [SerializeField] private bool enableCameraShake = true;
    [SerializeField] private float shakeIntensity = 0.08f;
    [SerializeField] private float shakeDuration = 0.08f;

    [Header("Texto Flotante")]
    [SerializeField] private FloatingText floatingTextPrefab;
    [SerializeField] private int basePoints = 100;
    public Color TextColor => GetComboTextColor();
    public int HitStreak => hitStreak;

    [Tooltip("Same order as 'types'. Swapped in on the first hit. Each one should be a copy of its type's material with Emission ticked in the asset.")]
    [SerializeField] private Material[] litTypes;

    [Tooltip("Color del texto para cada tipo (mismo orden que 'types'). Si está vacío, se usa el color del material.")]
    [SerializeField] private Color[] typeTextColors;
    public int PegType => currentType;

    [Tooltip("Brillo (Value en HSV) del primer golpe del combo. 1 = brillo máximo.")]
    [SerializeField, Range(0.1f, 1f)] private float startBrightness = 0.55f;
    [Tooltip("Cantidad de golpes de combo para llegar al brillo máximo.")]
    [SerializeField] private int hitsToMaxBrightness = 8;
    [Tooltip("Mezcla máxima de blanco en el combo más alto (0 = nunca se vuelve blanco).")]
    [SerializeField, Range(0f, 0.5f)] private float maxWhiteMix = 0.1f;

    private static int playerStreak = 0;
    private static int enemyStreak = 0;
    private static float playerLastHitTime = 0f;
    private static float enemyLastHitTime = 0f;

    public static int PlayerStreak => playerStreak;
    public static int EnemyStreak => enemyStreak;

    // Streak of this peg's own side
    private int hitStreak => playerPeg ? playerStreak : enemyStreak;

    private static ChromaticAberration chromaticComponent;

    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;

        // Peg root: use the one assigned by hand, otherwise find the wrapper automatically
        respawnPrefab = null;   // legacy field, not used anymore
        if (pegRoot == null) pegRoot = FindPegRoot();

        SetupVolumeReference();

        if (pegRenderer == null) pegRenderer = GetComponent<Renderer>();
        pegCollider = GetComponent<Collider2D>();

        if (types != null && types.Length > 0)
        {
            if (useRandomType)
                currentType = Random.Range(0, types.Length);

            ApplyType();
        }
    }

    private void ApplyType()
    {
        if (pegRenderer == null || types == null || currentType < 0 || currentType >= types.Length || types[currentType] == null)
            return;

        pegRenderer.material = new Material(types[currentType]);

        switch (currentType)
        {
            case 0: if (image != null) image.color = Color.red; break;
            case 1: if (image != null) image.color = Color.green; break;
            case 2: if (image != null) image.color = Color.blue; break;
        }
    }

    private void SetupVolumeReference()
    {
        if (globalVolume == null)
        {
            globalVolume = FindFirstObjectByType<Volume>();
        }

        if (globalVolume != null && globalVolume.profile != null)
        {
            if (chromaticComponent == null)
            {
                globalVolume.profile.TryGet(out chromaticComponent);
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isBreaking) return;
        if (hitsToBreak > 1 && Time.time - lastHitTime < hitCooldown) return;
        lastHitTime = Time.time;

        hitsTaken++;
        bool finalHit = hitsTaken >= hitsToBreak;
        float firstHitPoints = hitsToBreak > 1 ? multiHitPointsMultiplier : 1f;
        pointsMultiplier = hitsTaken == 1 ? firstHitPoints : firstHitPoints * laterHitPointsMultiplier;

        // Ability charge: square pegs give less on the first hit, and less again on later hits
        float baseCharge = hitsToBreak > 1 ? multiHitChargeMultiplier : 1f;
        chargeMultiplier = hitsTaken == 1 ? baseCharge : baseCharge * laterHitPointsMultiplier;

        UpdateComboState();   // before the event, so the UI reads the current streak

        if (_addPoints != null)
        {
            _addPoints.Raise(this, playerPeg, currentType);
        }

        PlayEscalatingHitSound();
        VolumeApllications();

        if (!finalHit)
        {
            // First hit: light up and stay solid. The explosion waits for the final hit.
            if (hitsTaken == 1) LightUp();
            return;
        }

        isBreaking = true;
        RememberForRespawn();   // pose is saved now, before the pop animation changes the scale

        StartParticles(collision, hitStreak);

        if (pegCollider != null) pegCollider.enabled = false;

        if (enableGhostOutline)
        {
            StartCoroutine(CreateGhostOutline());
        }

        if (enableCameraShake)
        {
            StartCoroutine(ApplyCameraShake());
        }

        StartCoroutine(AnimatePopAndDestroy());
    }

    private void LightUp()
    {
        if (pegRenderer == null) return;

        // Build-safe path: swap to a material that already has emission set in the asset
        if (litTypes != null && currentType < litTypes.Length && litTypes[currentType] != null)
        {
            pegRenderer.material = new Material(litTypes[currentType]);
            return;
        }

        // Fallback: runtime tweak (can be stripped in builds)
        Material m = pegRenderer.material;   // instance, so other pegs aren't affected

        Color baseColor = Color.white;
        if (m.HasProperty("_BaseColor")) baseColor = m.GetColor("_BaseColor");
        else if (m.HasProperty("_Color")) baseColor = m.GetColor("_Color");

        // Same hue and saturation, only brighter
        Color.RGBToHSV(baseColor, out float h, out float s, out float v);
        Color lit = Color.HSVToRGB(h, s, Mathf.Clamp01(v * litBrightness));
        lit.a = baseColor.a;

        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", lit);
        if (m.HasProperty("_Color")) m.SetColor("_Color", lit);

        if (litGlow > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", baseColor * litGlow);
        }
    }

    private IEnumerator CreateGhostOutline()
    {
        if (pegRenderer == null) yield break;

        GameObject ghostObj = new GameObject("PegGhostOutline");
        ghostObj.transform.position = transform.position;
        ghostObj.transform.rotation = transform.rotation;
        ghostObj.transform.localScale = transform.localScale;

        if (pegRenderer is SpriteRenderer originalSprite)
        {
            SpriteRenderer ghostSprite = ghostObj.AddComponent<SpriteRenderer>();
            ghostSprite.sprite = originalSprite.sprite;
            ghostSprite.color = ghostColor;
            ghostSprite.sortingLayerID = originalSprite.sortingLayerID;
            ghostSprite.sortingOrder = originalSprite.sortingOrder - 1;
        }
        else
        {
            MeshFilter originalFilter = GetComponent<MeshFilter>();
            if (originalFilter != null)
            {
                MeshFilter ghostFilter = ghostObj.AddComponent<MeshFilter>();
                ghostFilter.mesh = originalFilter.mesh;

                MeshRenderer ghostMeshRenderer = ghostObj.AddComponent<MeshRenderer>();
                ghostMeshRenderer.material = new Material(pegRenderer.material);
                if (ghostMeshRenderer.material.HasProperty("_Color"))
                {
                    ghostMeshRenderer.material.color = ghostColor;
                }
            }
        }

        Vector3 startScale = transform.localScale;
        Vector3 targetScale = startScale * ghostMaxScaleFactor;

        float elapsed = 0f;
        Renderer ghostRen = ghostObj.GetComponent<Renderer>();

        while (elapsed < ghostFadeDuration)
        {
            float t = elapsed / ghostFadeDuration;

            ghostObj.transform.localScale = Vector3.Lerp(startScale, targetScale, t);

            if (ghostRen != null && ghostRen.material.HasProperty("_Color"))
            {
                Color c = ghostRen.material.color;
                c.a = Mathf.Lerp(ghostColor.a, 0f, t);
                ghostRen.material.color = c;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(ghostObj);
    }

    private IEnumerator AnimatePopAndDestroy()
    {
        Color originalColor = Color.white;
        bool hasColorProp = pegRenderer != null && pegRenderer.material.HasProperty("_Color");

        if (hasColorProp)
        {
            originalColor = pegRenderer.material.color;
            pegRenderer.material.color = hitFlashColor;
        }

        Vector3 originalScale = transform.localScale;
        Vector3 targetPopScale = originalScale * popScaleFactor;

        float elapsed = 0f;
        while (elapsed < popDuration)
        {
            transform.localScale = Vector3.Lerp(originalScale, targetPopScale, elapsed / popDuration);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (hasColorProp)
        {
            pegRenderer.material.color = originalColor;
        }

        elapsed = 0f;
        while (elapsed < shrinkDuration)
        {
            transform.localScale = Vector3.Lerp(targetPopScale, Vector3.zero, elapsed / shrinkDuration);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (pegRenderer != null) pegRenderer.enabled = false;

        // HIDE instead of Destroy, so Refresh can bring back this exact object
        if (pegg != null) pegg.SetActive(false);
        if (peggBg != null) peggBg.SetActive(false);
        GetRoot().gameObject.SetActive(false);
    }

    private IEnumerator ApplyCameraShake()
    {
        if (mainCamera == null) yield break;

        Vector3 originalPos = mainCamera.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < shakeDuration)
        {
            Vector2 randomOffset = Random.insideUnitCircle * shakeIntensity;
            mainCamera.transform.localPosition = originalPos + new Vector3(randomOffset.x, randomOffset.y, 0f);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        mainCamera.transform.localPosition = originalPos;
    }

    private Color GetBaseTypeColor()
    {
        // 1) Color explícito por tipo
        if (typeTextColors != null && currentType < typeTextColors.Length)
            return typeTextColors[currentType];

        // 2) Color del material del tipo
        if (types != null && currentType < types.Length && types[currentType] != null
            && types[currentType].HasProperty("_Color"))
            return types[currentType].color;

        // 3) Fallback al mismo esquema que usas para la imagen
        switch (currentType)
        {
            case 0: return Color.red;
            case 1: return Color.green;
            case 2: return Color.blue;
            default: return Color.white;
        }
    }

    private Color GetComboTextColor()
    {
        Color baseColor = GetBaseTypeColor();

        // 0 en el primer golpe, 1 al llegar a hitsToMaxBrightness
        float comboSteps = Mathf.Max(0, hitStreak - 1);
        float t = Mathf.Clamp01(comboSteps / Mathf.Max(1, hitsToMaxBrightness - 1));

        // Mantener hue y saturación; solo subir el brillo (Value)
        Color.RGBToHSV(baseColor, out float h, out float s, out float v);
        float newV = Mathf.Lerp(v * startBrightness, v, t);

        Color result = Color.HSVToRGB(h, s, newV);

        // Un toque mínimo de blanco al final para dar sensación de "incandescente"
        result = Color.Lerp(result, Color.white, t * maxWhiteMix);

        result.a = baseColor.a;
        return result;
    }

    public static void ResetCombos()
    {
        playerStreak = 0;
        enemyStreak = 0;
        playerLastHitTime = 0f;
        enemyLastHitTime = 0f;
        if (chromaticComponent != null) chromaticComponent.intensity.value = 0f;
    }

    private void UpdateComboState()
    {
        ref int streak = ref (playerPeg ? ref playerStreak : ref enemyStreak);
        ref float lastTime = ref (playerPeg ? ref playerLastHitTime : ref enemyLastHitTime);

        if (resetByTime && Time.time - lastTime > comboResetTime)
        {
            streak = 0;
            if (playerPeg && chromaticComponent != null)
            {
                chromaticComponent.intensity.value = 0f;
            }
        }

        lastTime = Time.time;
        streak++;
    }

    private void PlayEscalatingHitSound()
    {
        if (hitSound == null) return;

        float calculatedPitch = basePitch + ((hitStreak - 1) * pitchStep);
        calculatedPitch = Mathf.Min(calculatedPitch, maxPitch);

        GameObject soundObj = new GameObject("TempHitAudio");
        soundObj.transform.position = transform.position;

        AudioSource audioSource = soundObj.AddComponent<AudioSource>();
        audioSource.clip = hitSound;
        audioSource.pitch = calculatedPitch;
        audioSource.Play();

        Destroy(soundObj, hitSound.length / calculatedPitch);
    }

    private void VolumeApllications()
    {
        if (chromaticComponent == null) return;

        chromaticComponent.intensity.overrideState = true;
        float currentIntensity = chromaticComponent.intensity.value;
        float newIntensity = Mathf.Min(currentIntensity + chromaticStep, maxChromaticAberration);

        chromaticComponent.intensity.value = newIntensity;
    }

    private void StartParticles(Collision2D collision, int streak)
    {
        if (impactVFXPrefab == null) return;

        Vector3 spawnPosition;
        if (collision != null && collision.contactCount > 0)
        {
            Vector2 contactPoint = collision.GetContact(0).point;
            spawnPosition = new Vector3(contactPoint.x, contactPoint.y, transform.position.z);
        }
        else
        {
            spawnPosition = transform.position;
        }

        VisualEffect vfxInstance = Instantiate(impactVFXPrefab, spawnPosition, Quaternion.identity);

        Color targetColor = Color.white;
        if (types != null && types.Length > currentType && types[currentType] != null && types[currentType].HasProperty("_Color"))
        {
            targetColor = types[currentType].color;
        }

        vfxInstance.SetVector4(vfxColorPropertyName, targetColor);

        // Combo scaling: on hits, the streak is already updated by UpdateComboState()
        float k = vfxComboCurve.Evaluate(Mathf.InverseLerp(1, vfxMaxCombo, streak));
        float sizeMult = Mathf.Lerp(vfxSizeMultiplier.x, vfxSizeMultiplier.y, k);
        float lifetimeMult = Mathf.Lerp(vfxLifetimeMultiplier.x, vfxLifetimeMultiplier.y, k);
        float floatForce = Mathf.Lerp(vfxFloatStrength.x, vfxFloatStrength.y, k);

        if (vfxInstance.HasFloat(ComboSizeId)) vfxInstance.SetFloat(ComboSizeId, sizeMult);
        if (vfxInstance.HasFloat(ComboLifetimeId)) vfxInstance.SetFloat(ComboLifetimeId, lifetimeMult);
        if (vfxInstance.HasFloat(ComboFloatId)) vfxInstance.SetFloat(ComboFloatId, floatForce);

        vfxInstance.Play();

        // Longer combos live longer, so the destroy delay has to grow with them
        Destroy(vfxInstance.gameObject, vfxBaseLifetime * lifetimeMult + vfxExtraLinger);
    }

    // Hides the whole peg (scale 0) until ReleaseSpawnPops is called
    public void HoldForSpawnPop()
    {
        spawnScale = PopTarget.localScale;
        PopTarget.localScale = Vector3.zero;
        if (pegCollider != null) pegCollider.enabled = false;   // can't be hit while hidden or growing
        spawnHeld = true;
        pendingSpawn.Add(this);
        StartCoroutine(SpawnSafetyRelease());
    }

    private IEnumerator SpawnSafetyRelease()   // never leave a peg invisible
    {
        yield return new WaitForSecondsRealtime(6f);
        if (spawnHeld)
        {
            pendingSpawn.Remove(this);
            StartCoroutine(SpawnPopRoutine(0f));
        }
    }

    public static void ReleaseSpawnPops(float stagger)
    {
        for (int i = 0; i < pendingSpawn.Count; i++)
        {
            FeedbackBalls peg = pendingSpawn[i];
            if (peg != null && peg.spawnHeld && peg.isActiveAndEnabled)
                peg.StartCoroutine(peg.SpawnPopRoutine(i * stagger));
        }
        pendingSpawn.Clear();
    }

    private IEnumerator SpawnPopRoutine(float delay)
    {
        spawnHeld = false;
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);

        const float dur = 0.18f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur) - 1f;
            float s = 1f + 2.70158f * k * k * k + 1.70158f * k * k;   // ease-out-back (overshoot)
            PopTarget.localScale = spawnScale * s;
            yield return null;
        }
        PopTarget.localScale = spawnScale;

        if (pegCollider != null) pegCollider.enabled = true;
        StartParticles(null, 1);   // explosion once fully grown, at base (no combo) size
        respawning.Remove(this);
    }
}