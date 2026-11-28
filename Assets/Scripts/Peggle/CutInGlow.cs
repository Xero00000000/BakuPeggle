using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class CutInGlow : MonoBehaviour
{
    [SerializeField] private Color color = new Color(0.2f, 1f, 0.3f, 1f);
    [SerializeField, Min(0f)] private float outlinePixels = 6f;
    [SerializeField, Min(0f)] private float glowPixels = 28f;
    [SerializeField, Min(0f)] private float glowIntensity = 1.6f;
    [Tooltip("Extra room around the art for the glow, as a fraction of the size. Raise it if the glow looks cut off.")]
    [SerializeField, Range(0.02f, 0.4f)] private float padding = 0.12f;

    [Header("Pulse")]
    [SerializeField, Range(0f, 1f)] private float pulseAmount = 0.25f;
    [SerializeField] private float pulseSpeed = 8f;

    private Image glowImage;
    private Material mat;
    [SerializeField] private Shader glowShader;

    void OnEnable()
    {
        if (glowImage == null) Build();
        Apply(1f);
    }

    void Update()
    {
        if (mat == null) return;
        // unscaled, because the game is frozen (timeScale 0) during abilities
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount;
        Apply(pulse);
    }

    void Build()
    {
        Image src = GetComponent<Image>();

        var go = new GameObject("GlowOutline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(transform, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        Vector2 size = src.rectTransform.rect.size;
        Vector2 pad = new Vector2(size.x * padding, size.y * padding);
        rt.offsetMin = -pad;
        rt.offsetMax = pad;

        glowImage = go.GetComponent<Image>();
        glowImage.sprite = src.sprite;
        glowImage.raycastTarget = false;

        Shader sh = glowShader != null ? glowShader : Shader.Find("AbilityOutline");
        if (sh == null)
        {
            Debug.LogError("CutInGlow: shader UI/CutInGlow not found. Add it to Always Included Shaders if this is a build.");
            return;
        }

        mat = new Material(sh);
        mat.SetFloat("_Pad", padding);
        glowImage.material = mat;
    }

    void Apply(float pulse)
    {
        if (mat == null) return;
        mat.SetColor("_Color", color);
        mat.SetFloat("_OutlinePx", outlinePixels);
        mat.SetFloat("_GlowPx", glowPixels);
        mat.SetFloat("_GlowIntensity", glowIntensity * pulse);
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}