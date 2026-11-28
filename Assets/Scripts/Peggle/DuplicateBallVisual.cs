using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DuplicateBallVisual : MonoBehaviour
{
    [SerializeField] private Image ballImage;   // the Duplicate item's Image (left untouched)
    [SerializeField, Range(0.2f, 0.9f)] private float splitScale = 0.5f;
    [SerializeField] private int maxVisualBalls = 3;   // 3 = triangle
    [SerializeField] private float spacing = 1f;       // 1 = balls touch, >1 = gap, <1 = overlap

    private RectTransform src;
    private readonly List<Image> halves = new List<Image>();
    private int count = 1;
    private bool isSplit;

    void Awake()
    {
        if (ballImage != null) src = ballImage.rectTransform;
    }

    // Called on every Duplicate use: 1 -> 2 -> 3
    public void Split()
    {
        if (src == null) return;

        count = isSplit ? Mathf.Min(count + 1, maxVisualBalls) : 2;
        isSplit = true;

        while (halves.Count < count)
            halves.Add(CreateHalf("_Half" + halves.Count));

        ballImage.enabled = false;   // hide the original, keep it alive so ResizableItem keeps working
        for (int i = 0; i < halves.Count; i++)
            halves[i].gameObject.SetActive(i < count);

        Follow();
    }

    public void Restore()
    {
        if (!isSplit) return;
        isSplit = false;
        count = 1;

        ballImage.enabled = true;
        foreach (var h in halves)
            if (h != null) h.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (isSplit) Follow();
    }

    Image CreateHalf(string suffix)
    {
        var go = new GameObject(ballImage.name + suffix, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(src.parent, false);
        go.transform.SetSiblingIndex(src.GetSiblingIndex() + 1);
        go.GetComponent<LayoutElement>().ignoreLayout = true;

        var img = go.GetComponent<Image>();
        img.sprite = ballImage.sprite;
        img.color = ballImage.color;
        img.material = ballImage.material;
        img.type = ballImage.type;
        img.preserveAspect = ballImage.preserveAspect;
        img.raycastTarget = false;
        return img;
    }

    // Follows the original's LIVE size/scale/position (selected/normal animation)
    void Follow()
    {
        // Spacing based on height so it stays correct at any Rect aspect ratio
        float x = src.rect.height * src.localScale.x * splitScale * 0.5f * spacing;
        float dy = src.rect.height * src.localScale.y * splitScale * 0.866f * 0.5f * spacing;

        if (count <= 2)
        {
            Place(halves[0], new Vector2(-x, 0));
            Place(halves[1], new Vector2(x, 0));
        }
        else
        {
            Place(halves[0], new Vector2(-x, -dy));
            Place(halves[1], new Vector2(x, -dy));
            Place(halves[2], new Vector2(0, dy));
        }
    }

    void Place(Image img, Vector2 shift)
    {
        RectTransform t = img.rectTransform;
        t.anchorMin = src.anchorMin;
        t.anchorMax = src.anchorMax;
        t.pivot = src.pivot;
        t.sizeDelta = src.sizeDelta;
        t.localRotation = src.localRotation;
        t.localScale = src.localScale * splitScale;
        t.anchoredPosition = src.anchoredPosition + shift;
    }
}