using System.Collections;
using UnityEngine;
using TMPro;

// Put this on the bank app panel (the object that gets activated when the app opens).
public class BankCoinDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private string prefix = "$";

    [Header("Animation")]
    [SerializeField] private float delayBeforeCount = 0.6f;
    [SerializeField] private float countDuration = 1.2f;
    [SerializeField] private float punchScale = 1.15f;

    private const string LAST_SEEN_KEY = "BankLastSeenCoins";

    private Coroutine routine;
    private Vector3 baseScale;

    void Awake()
    {
        if (coinText != null) baseScale = coinText.transform.localScale;
    }

    void OnEnable()
    {
        int current = MarbeastSave.Coins;

        // First time ever opening the app: no animation, just show the number
        int last = PlayerPrefs.HasKey(LAST_SEEN_KEY)
            ? PlayerPrefs.GetInt(LAST_SEEN_KEY)
            : current;

        SetText(last);

        if (last == current) return;

        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(CountRoutine(last, current));
    }

    void OnDisable()
    {
        // Closed the app (even mid-animation): next time it starts from the real value
        if (routine != null) { StopCoroutine(routine); routine = null; }
        if (coinText != null) coinText.transform.localScale = baseScale;
        SaveSeen(MarbeastSave.Coins);
    }

    private IEnumerator CountRoutine(int from, int to)
    {
        // Unscaled time, because the phone may freeze the game (timeScale = 0)
        yield return new WaitForSecondsRealtime(delayBeforeCount);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, countDuration);
            float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);   // ease out
            SetText(Mathf.RoundToInt(Mathf.Lerp(from, to, eased)));
            yield return null;
        }

        SetText(to);
        SaveSeen(to);

        // Little pop at the end
        float pop = 0f;
        while (pop < 1f)
        {
            pop += Time.unscaledDeltaTime / 0.2f;
            float s = 1f + (punchScale - 1f) * Mathf.Sin(Mathf.Clamp01(pop) * Mathf.PI);
            coinText.transform.localScale = baseScale * s;
            yield return null;
        }
        coinText.transform.localScale = baseScale;

        routine = null;
    }

    private void SetText(int value)
    {
        if (coinText != null) coinText.text = prefix + value;
    }

    private static void SaveSeen(int value)
    {
        PlayerPrefs.SetInt(LAST_SEEN_KEY, value);
        PlayerPrefs.Save();
    }
}