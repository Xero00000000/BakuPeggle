using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class MainMenuButton : MonoBehaviour
{
    [Tooltip("Exact name of the main menu scene (it must be in File > Build Settings).")]
    [SerializeField] private string mainMenuScene = "MainMenu";

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(GoToMainMenu);
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;   // in case the game was frozen (ability cut-in, pause, game over)
        SceneManager.LoadScene(mainMenuScene);
    }
}