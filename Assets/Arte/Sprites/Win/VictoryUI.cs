using System.Collections;
using UnityEngine;

public class VictorySequenceUI : MonoBehaviour
{
    [Header("Elementos en orden de aparición (5)")]
    [SerializeField] private RectTransform youWinElement;
    [SerializeField] private RectTransform shadowElement;
    [SerializeField] private RectTransform characterElement;
    [SerializeField] private RectTransform coinsElement;
    [SerializeField] private RectTransform buttonsElement;

    [Header("Tiempos de secuencia")]
    [Tooltip("Segundos de espera entre cada elemento")]
    [SerializeField] private float delayBetweenElements = 0.3f;

    [Tooltip("Duración de la animación de entrada")]
    [SerializeField] private float animDuration = 0.4f;

    [Header("Efecto GrowUp (Pop + Overshoot)")]
    [Tooltip("Escala desde la que nace el elemento (ej. 0.4 para que crezca bastante)")]
    [SerializeField] private float startScale = 0.4f;

    [Tooltip("Intensidad del rebote al crecer (ej. 1.7 es estándar, 2.5 es muy marcado)")]
    [SerializeField] private float overshootIntensity = 2.0f;

    [Tooltip("Desplazamiento leve en píxeles al entrar")]
    [SerializeField] private Vector2 slideOffset = new Vector2(0f, -20f);

    private RectTransform[] _orderedElements;
    private Vector2[] _originalPositions;

    private void Awake()
    {
        _orderedElements = new RectTransform[]
        {
            youWinElement,
            shadowElement,
            characterElement,
            coinsElement,
            buttonsElement
        };

        // Guardamos las posiciones originales una sola vez para evitar desajustes si se reactiva
        _originalPositions = new Vector2[_orderedElements.Length];
        for (int i = 0; i < _orderedElements.Length; i++)
        {
            if (_orderedElements[i] != null)
            {
                _originalPositions[i] = _orderedElements[i].anchoredPosition;
            }
        }

        PrepareElements();
    }

    private void OnEnable()
    {
        StopAllCoroutines();
        PrepareElements();
        StartCoroutine(PlayVictorySequence());
    }

    private void PrepareElements()
    {
        for (int i = 0; i < _orderedElements.Length; i++)
        {
            RectTransform element = _orderedElements[i];
            if (element == null) continue;

            CanvasGroup cg = GetOrAddCanvasGroup(element.gameObject);
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            element.anchoredPosition = _originalPositions[i] + slideOffset;
            element.localScale = Vector3.one * startScale;
        }
    }

    private IEnumerator PlayVictorySequence()
    {
        for (int i = 0; i < _orderedElements.Length; i++)
        {
            RectTransform current = _orderedElements[i];
            if (current == null) continue;

            yield return StartCoroutine(AnimateGrowUpElement(current, _originalPositions[i]));

            if (i < _orderedElements.Length - 1)
            {
                yield return new WaitForSecondsRealtime(delayBetweenElements);
            }
        }
    }

    private IEnumerator AnimateGrowUpElement(RectTransform target, Vector2 finalPos)
    {
        CanvasGroup cg = GetOrAddCanvasGroup(target.gameObject);
        Vector2 startPos = finalPos + slideOffset;
        Vector3 initialScale = Vector3.one * startScale;
        Vector3 finalScale = Vector3.one;

        float elapsed = 0f;
        while (elapsed < animDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / animDuration);

            // Alpha rápido para que el crecimiento sea bien visible desde el inicio
            cg.alpha = Mathf.Clamp01(t * 2.5f);

            // Movimiento suave hacia su posición
            float moveEase = 1f - Mathf.Pow(1f - t, 3f);
            target.anchoredPosition = Vector2.LerpUnclamped(startPos, finalPos, moveEase);

            // Curva EaseOutBack: crece pasando de 1.0 y regresa suavemente
            float growEase = EaseOutBack(t, overshootIntensity);
            target.localScale = Vector3.LerpUnclamped(initialScale, finalScale, growEase);

            yield return null;
        }

        cg.alpha = 1f;
        target.anchoredPosition = finalPos;
        target.localScale = finalScale;

        cg.interactable = true;
        cg.blocksRaycasts = true;
    }

    private float EaseOutBack(float t, float s)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((s + 1f) * t1 + s);
    }

    private CanvasGroup GetOrAddCanvasGroup(GameObject obj)
    {
        CanvasGroup cg = obj.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = obj.AddComponent<CanvasGroup>();
        }
        return cg;
    }
}