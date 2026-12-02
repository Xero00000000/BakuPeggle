using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LvlSelector : MonoBehaviour
{
    [Serializable]
    public class LevelEntry
    {
        public string label = "Level 1";
        public Button button;
        [Tooltip("Nombre exacto de la escena (debe estar en Build Settings)")]
        public string sceneName;
        [Tooltip("Opcional: si usas índice en vez de nombre, déjalo >= 0")]
        public int sceneBuildIndex = -1;
    }

    [Header("Niveles configurables desde el Inspector")]
    [SerializeField] private List<LevelEntry> levels = new List<LevelEntry>();

    private void OnEnable()
    {
        RegisterListeners();
    }

    private void OnDisable()
    {
        UnregisterListeners();
    }

    private void RegisterListeners()
    {
        foreach (var entry in levels)
        {
            if (entry == null || entry.button == null) continue;

            LevelEntry captured = entry;
            entry.button.onClick.RemoveAllListeners();
            entry.button.onClick.AddListener(() => LoadLevel(captured));
        }
    }

    private void UnregisterListeners()
    {
        foreach (var entry in levels)
        {
            if (entry == null || entry.button == null) continue;
            entry.button.onClick.RemoveAllListeners();
        }
    }

    private void LoadLevel(LevelEntry entry)
    {
        Time.timeScale = 1f;

        if (entry.sceneBuildIndex >= 0)
        {
            SceneManager.LoadScene(entry.sceneBuildIndex);
        }
        else if (!string.IsNullOrWhiteSpace(entry.sceneName))
        {
            SceneManager.LoadScene(entry.sceneName);
        }
        else
        {
            Debug.LogWarning($"[SimpleLevelSelector] El nivel '{entry.label}' no tiene escena asignada.");
        }
    }
}