using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class HorizontalScrollSnap : MonoBehaviour, IBeginDragHandler, IEndDragHandler
{
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;
    [SerializeField] private float snapSpeed = 10f;

    private Vector2 homePosition;   // where you placed Content in the editor = page 1
    private int targetPage;
    private bool isDragging;

    void Awake()
    {
        homePosition = content.anchoredPosition;

        // This script does the snapping. Elastic would pull Content away from the home position.
        scrollRect.movementType = ScrollRect.MovementType.Unrestricted;
    }

    void OnEnable()
    {
        // Every time the phone opens, start on page 1 exactly where it was designed
        targetPage = 0;
        isDragging = false;
        scrollRect.velocity = Vector2.zero;
        content.anchoredPosition = homePosition;
    }

    void LateUpdate()
    {
        if (isDragging) return;

        scrollRect.velocity = Vector2.zero;

        // Unscaled, because the phone pauses the game (timeScale = 0)
        Vector2 pos = content.anchoredPosition;
        pos.x = Mathf.Lerp(pos.x, PageX(targetPage), Time.unscaledDeltaTime * snapSpeed);
        content.anchoredPosition = pos;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        isDragging = true;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        isDragging = false;

        float closestDistance = float.MaxValue;

        for (int i = 0; i < content.childCount; i++)
        {
            float distance = Mathf.Abs(content.anchoredPosition.x - PageX(i));
            if (distance < closestDistance)
            {
                closestDistance = distance;
                targetPage = i;
            }
        }
    }

    // Content's x position for a page, measured from the home position
    private float PageX(int page)
    {
        int pageCount = content.childCount;
        if (pageCount <= 1) return homePosition.x;

        RectTransform viewport = (RectTransform)content.parent;
        float scrollable = content.rect.width * content.localScale.x - viewport.rect.width;

        return homePosition.x - Mathf.Max(0f, scrollable) * page / (pageCount - 1);
    }
}