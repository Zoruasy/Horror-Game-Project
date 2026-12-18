using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public const string SceneName = "MainMenu";
    public const string SaveFile = "game";
    public const string SceneKey = "scene";

    [SerializeField] string firstScene = "Section 1";
    [Tooltip("Hidden while the settings are open.")]
    [SerializeField] GameObject panel;
    [Tooltip("Hidden when there is no save.")]
    [SerializeField] GameObject continueButton;

    static string SavedScene => SaveSystem.HasSave() ? SaveSystem.Get<string>(SaveFile, SceneKey) : null;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (continueButton) continueButton.SetActive(!string.IsNullOrEmpty(SavedScene));
    }

    void Update()
    {
        if (panel) panel.SetActive(!(SettingsMenu.Instance && SettingsMenu.Instance.IsOpen));
    }

    public void Continue()
    {
        string scene = SavedScene;
        if (!string.IsNullOrEmpty(scene)) Load(scene);
    }

    public void StartGame()
    {
        SaveSystem.DeleteSave();
        Load(firstScene);
    }

    public static void Load(string scene)
    {
        if (LevelLoading.Instance) LevelLoading.Instance.LoadLevel(scene);
        else
        {
            Debug.LogWarning("MainMenu: no LevelLoading in the scene, loading without loading screen.");
            SceneManager.LoadScene(scene);
        }
    }

    public void OpenSettings()
    {
        if (SettingsMenu.Instance) SettingsMenu.Instance.Open();
    }

    public void Quit()
    {
        if (SettingsMenu.Instance) SettingsMenu.Instance.Quit();
    }
}
