using UnityEngine;
using UnityEngine.SceneManagement;

public class SavePoint : MonoBehaviour
{
    [Tooltip("Name of the scene that has to be loaded next")]
    [SerializeField] string nextSceneName;

    [Tooltip("if empty follow scenes in build order")]
    [SerializeField] bool useNextBuildIndex = false;

    bool used;

    bool playerInRange;

    void OnTriggerEnter(Collider other) { if (other.CompareTag("Player")) playerInRange = true; }
    void OnTriggerExit(Collider other) { if (other.CompareTag("Player")) playerInRange = false; }

    void Update()
    {
        if (playerInRange && Input.GetKeyDown(KeyCode.E)) Activate();
    }

    // call via interaction
    public void Activate()
    {
        if (used) return;
        used = true;

        string target = ResolveNextScene();

        // 1. Remembers next level
        SaveSystem.Set("player", "currentLevel", target);

        // 2. save current entities
        SaveSystem.Save();

        // 3. load the next level
        SceneManager.LoadScene(target);
    }

    string ResolveNextScene()
    {
        if (!useNextBuildIndex) return nextSceneName;

        int next = SceneManager.GetActiveScene().buildIndex + 1;
        string path = SceneUtility.GetScenePathByBuildIndex(next);
        return System.IO.Path.GetFileNameWithoutExtension(path);
    }
}