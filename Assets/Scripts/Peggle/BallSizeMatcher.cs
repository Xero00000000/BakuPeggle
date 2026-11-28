using UnityEngine;
using UnityEngine.UI;

public class BallSizeMatcher : MonoBehaviour
{
    [Tooltip("The item to copy the ball size from (e.g. Damage)")]
    [SerializeField] private Image reference;
    [SerializeField] private float alphaThreshold = 0.1f;

    [ContextMenu("Match To Reference")]
    void Match()
    {
        Image me = GetComponent<Image>();
        if (!GetBallFraction(reference, out Vector2 refFrac)) return;
        if (!GetBallFraction(me, out Vector2 myFrac)) return;

        // Visible ball size of the reference, in Rect units
        Vector2 refRect = reference.rectTransform.sizeDelta;
        Vector2 refVisible = new Vector2(refRect.x * refFrac.x, refRect.y * refFrac.y);

        // Rect size that makes MY visible ball the same size
        Vector2 newSize = new Vector2(refVisible.x / myFrac.x, refVisible.y / myFrac.y);

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(me.rectTransform, "Match ball size");
#endif
        me.rectTransform.sizeDelta = newSize;
        Debug.Log($"[BallSizeMatcher] {name}: ball fills {myFrac.x:P0} x {myFrac.y:P0} of its sprite -> Rect set to {newSize.x:F1} x {newSize.y:F1}");
    }

    // Fraction of the sprite (width, height) that is actually visible ball
    bool GetBallFraction(Image img, out Vector2 frac)
    {
        frac = Vector2.one;
        if (img == null || img.sprite == null) { Debug.LogError("[BallSizeMatcher] Missing Image or sprite."); return false; }

        Sprite s = img.sprite;
        if (!s.texture.isReadable)
        {
            Debug.LogError($"[BallSizeMatcher] Enable Read/Write on texture '{s.texture.name}'.");
            return false;
        }

        Rect r = s.textureRect;
        int w = (int)r.width, h = (int)r.height;
        Color[] px = s.texture.GetPixels((int)r.x, (int)r.y, w, h);

        int minX = w, maxX = -1, minY = h, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > alphaThreshold)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

        if (maxX < 0) { Debug.LogError("[BallSizeMatcher] Sprite looks fully transparent."); return false; }

        frac = new Vector2((maxX - minX + 1) / (float)w, (maxY - minY + 1) / (float)h);
        return true;
    }
}