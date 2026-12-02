using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoadManager : MonoBehaviour
{
    internal static bool busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { busy = false; }

    // Called by the SceneChangeEventListener
    public void SceneTransition(Component sender, SceneField[] scenesToLoad, SceneField[] scenesToUnload, object[] transitionEffects)
    {
        if (busy) return;   // also blocks duplicate managers reacting to the same event
        busy = true;

        Debug.Log($"[SceneLoadManager] Transition requested by {sender.name}");

        // Lives in DontDestroyOnLoad, so unloading a level can't kill the routine
        var runner = new GameObject("SceneTransitionRunner");
        DontDestroyOnLoad(runner);
        runner.AddComponent<SceneTransitionRunner>().Begin(scenesToLoad, scenesToUnload);
    }

    // ---------- testing stuff ----------
    [SerializeField] private SceneField _Test1;
    [SerializeField] private SceneField _Test2;
    [SerializeField] private SceneField _Test3;
    [SerializeField] private SceneField[] _scenesToLoadTest;
    [SerializeField] private SceneField[] _scenesToUnloadTest;

    public void TestLoadScenes()
    {
        SceneManager.LoadSceneAsync(_Test1, LoadSceneMode.Additive);
        SceneManager.LoadSceneAsync(_Test2, LoadSceneMode.Additive);
        SceneManager.LoadSceneAsync(_Test3, LoadSceneMode.Additive);

        for (int i = 0; i < _scenesToLoadTest.Length; i++)
        {
            bool isSceneLoaded = false;
            for (int j = 0; j < SceneManager.sceneCount; j++)
            {
                Scene loadedScene = SceneManager.GetSceneAt(j);
                if (loadedScene.name == _scenesToLoadTest[i].SceneName)
                {
                    isSceneLoaded = true;
                    break;
                }
            }

            if (!isSceneLoaded)
            {
                SceneManager.LoadSceneAsync(_scenesToLoadTest[i], LoadSceneMode.Additive);
            }
        }
    }
}

// Temporary object that survives scene unloads and does the actual work
public class SceneTransitionRunner : MonoBehaviour
{
    public void Begin(SceneField[] toLoad, SceneField[] toUnload)
    {
        StartCoroutine(Run(toLoad, toUnload));
    }

    private IEnumerator Run(SceneField[] toLoad, SceneField[] toUnload)
    {
        Time.timeScale = 1f;

        // 1) Remember the scenes to unload NOW, by handle.
        //    (If a scene is in both lists, this is a reload: the old copy is unloaded after the new one loads.)
        var oldScenes = new List<Scene>();
        if (toUnload != null)
        {
            foreach (var s in toUnload)
            {
                if (s == null) continue;
                Scene scene = SceneManager.GetSceneByName(s.SceneName);
                if (scene.isLoaded) oldScenes.Add(scene);
                else Debug.LogWarning($"[SceneLoadManager] '{s.SceneName}' is not loaded, can't unload it.");
            }
        }

        // 2) Load the new scenes first
        Scene firstNew = default;
        if (toLoad != null)
        {
            foreach (var s in toLoad)
            {
                if (s == null) continue;

                bool alreadyLoaded = SceneManager.GetSceneByName(s.SceneName).isLoaded;
                bool isReload = alreadyLoaded && oldScenes.Exists(o => o.name == s.SceneName);
                if (alreadyLoaded && !isReload) continue;

                var op = SceneManager.LoadSceneAsync(s.SceneName, LoadSceneMode.Additive);
                if (op == null) continue;
                yield return op;

                // The scene that just finished loading is the last one in the list
                if (!firstNew.IsValid())
                    firstNew = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            }
        }

        // 3) Make the new scene active so spawned objects go into it
        if (firstNew.IsValid() && firstNew.isLoaded)
            SceneManager.SetActiveScene(firstNew);

        // 4) Now it's safe to unload the old ones
        foreach (var old in oldScenes)
        {
            if (!old.isLoaded) continue;
            var op = SceneManager.UnloadSceneAsync(old);
            if (op != null) yield return op;
        }

        FeedbackBalls.ResetCombos();

        SceneLoadManager.busy = false;
        Destroy(gameObject);
    }
}