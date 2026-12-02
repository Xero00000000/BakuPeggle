using UnityEngine;
using UnityEngine.EventSystems;

public class GrowUp : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Crecimiento")]
    [Tooltip("0.1 = grows 10% of its original size")]
    [SerializeField] private float growAmount = 0.1f;
    [SerializeField] private float speed = 10f;

    private Vector3 initialScale;
    private Vector3 targetScale;

    private void Awake()
    {
        initialScale = transform.localScale;
        targetScale = initialScale;
    }

    private void OnDisable()
    {
        transform.localScale = initialScale;
        targetScale = initialScale;
    }

    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * speed);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        targetScale = initialScale * (1f + growAmount);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        targetScale = initialScale;
    }
}