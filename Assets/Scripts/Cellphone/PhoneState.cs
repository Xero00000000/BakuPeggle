using UnityEngine;
using UnityEngine.EventSystems;

// Put this on PhoneFull2. While it is active (and for a moment after), world clicks are blocked.
public class PhoneState : MonoBehaviour
{
    private static int openCount;
    private static float releaseTime;

    public static bool IsOpen =>
        openCount > 0
        || Time.unscaledTime < releaseTime
        || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

    // Fallback: call these from CellphonePauseSystem if the phone isn't opened by activating PhoneFull2
    public static void ForceOpen() { openCount++; }
    public static void ForceClose() { openCount = Mathf.Max(0, openCount - 1); releaseTime = Time.unscaledTime + 0.3f; }

    void OnEnable()
    {
        openCount++;
    }

    void OnDisable()
    {
        openCount = Mathf.Max(0, openCount - 1);
        releaseTime = Time.unscaledTime + 0.3f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        openCount = 0;
        releaseTime = 0f;
    }
}