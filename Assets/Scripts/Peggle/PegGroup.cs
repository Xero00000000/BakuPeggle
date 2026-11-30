using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class PegGroup : MonoBehaviour
{
    [Tooltip("Tick = every peg under this object belongs to the player. Untick = enemy.")]
    [SerializeField] private bool arePlayerPegs;
    [SerializeField] private bool includeInactive = true;

    private void Awake()
    {
        Apply();   // safety net at runtime (covers pegs spawned/instantiated under this group)
    }

    [ContextMenu("Apply To Children")]
    public void Apply()
    {
        foreach (var peg in GetComponentsInChildren<FeedbackBalls>(includeInactive))
            peg.PlayerPeg = arePlayerPegs;
    }

#if UNITY_EDITOR
    // Updates the children's serialized values in the editor as soon as you toggle the box
    private void OnValidate()
    {
        EditorApplication.delayCall += ApplyInEditor;
    }

    private void ApplyInEditor()
    {
        if (this == null || Application.isPlaying) return;

        foreach (var peg in GetComponentsInChildren<FeedbackBalls>(includeInactive))
        {
            var so = new SerializedObject(peg);
            var prop = so.FindProperty("playerPeg");
            if (prop != null && prop.boolValue != arePlayerPegs)
            {
                prop.boolValue = arePlayerPegs;
                so.ApplyModifiedProperties();
            }
        }
    }
#endif
}