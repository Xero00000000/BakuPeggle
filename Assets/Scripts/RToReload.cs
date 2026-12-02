using UnityEngine;

public class RToReload : MonoBehaviour
{
    [Header("Scene to reload")]
    [SerializeField] private SceneField peggle;
    [SerializeField] private KeyCode reloadKey = KeyCode.R;

    void Update()
    {
        if (Input.GetKeyDown(reloadKey)) Restart();
    }

    // Hook this to the Restart button's OnClick
    public void Restart()
    {
        if (SceneLoadManager.busy) return;   // ignore spam or a transition already running
        SceneLoadManager.busy = true;

        Debug.Log($"[RToReload] Reloading {peggle.SceneName}");

        // Same runner as the Continue button: loads the new copy first, then unloads the old one
        var scenes = new[] { peggle };
        var runner = new GameObject("SceneTransitionRunner");
        DontDestroyOnLoad(runner);
        runner.AddComponent<SceneTransitionRunner>().Begin(scenes, scenes);
    }
}