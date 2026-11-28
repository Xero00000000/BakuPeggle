using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class CutInGlow : MonoBehaviour
{
    [SerializeField] private Shader glowShader;   // set it in the script's Default References

    [SerializeField] private Color color = new Color(0.2f, 1f, 0.3f, 1f);
    [Tooltip("Sizes below are in pixels at this screen height, and scale with the real screen height.")]
    [SerializeField] private float referenceHeight = 580f;
    [SerializeField, Min(0f)] private float outlinePixels = 6f;
    [SerializeField, Min(0f)] private float glowPixels = 28f;
    [SerializeField, Min(0f)] private float glowIntensity = 1.6f;

    [Header("Pulse")]
    [SerializeField, Range(0f, 1f)] private float pulseAmount = 0.25f;
    [SerializeField] private float pulseSpeed = 8f;

    private Image glowImage;
    private Material mat;
    private RectTransform glowRect;
    private float resScale = 1f;

    void OnEnable()
    {
        if (glowImage == null) Build();
        Layout();
        Apply(1f);
    }

    void Update()
    {
        if (mat == null) return;
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount;
        Apply(pulse);
    }

    void Build()
    {
        Image src = GetComponent<Image>();

        var go = new GameObject("GlowOutline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(transform, false);

        glowRect = go.GetComponent<RectTransform>();
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;

        glowImage = go.GetComponent<Image>();
        glowImage.sprite = src.sprite;
        glowImage.raycastTarget = false;

        Shader sh = glowShader != null ? glowShader : Shader.Find("UI/CutInGlow");
        if (sh == null)
        {
            Debug.LogError("CutInGlow: shader UI/CutInGlow not found.");
            return;
        }

        mat = new Material(sh);
        glowImage.material = mat;
    }

    // Padding is worked out per axis from how far the glow reaches, so it never gets clipped
    void Layout()
    {
        if (mat == null || glowRect == null) return;

        Image src = GetComponent<Image>();
        RectTransform srt = src.rectTransform;
        Canvas root = src.canvas != null ? src.canvas.rootCanvas : null;

        resScale = Screen.height / Mathf.Max(1f, referenceHeight);

        Vector2 size = srt.rect.size;
        Vector3 ls = srt.lossyScale;
        Vector3 cs = root != null ? root.transform.lossyScale : Vector3.one;
        float factor = root != null ? root.scaleFactor : 1f;

        // size of the cut-in on screen, in real pixels
        Vector2 screenPx = new Vector2(
            size.x * Mathf.Abs(ls.x / Mathf.Max(0.0001f, cs.x)) * factor,
            size.y * Mathf.Abs(ls.y / Mathf.Max(0.0001f, cs.y)) * factor);

        float reach = (outlinePixels + glowPixels) * resScale * 1.15f + 2f;
        Vector2 frac = new Vector2(
            Mathf.Min(0.6f, reach / Mathf.Max(1f, screenPx.x)),
            Mathf.Min(0.6f, reach / Mathf.Max(1f, screenPx.y)));

        Vector2 padLocal = Vector2.Scale(frac, size);
        glowRect.offsetMin = -padLocal;
        glowRect.offsetMax = padLocal;

        mat.SetVector("_Pad", new Vector4(frac.x, frac.y, 0f, 0f));
    }

    void Apply(float pulse)
    {
        if (mat == null) return;
        mat.SetColor("_Color", color);
        mat.SetFloat("_OutlinePx", outlinePixels * resScale);
        mat.SetFloat("_GlowPx", glowPixels * resScale);
        mat.SetFloat("_GlowIntensity", glowIntensity * pulse);
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}