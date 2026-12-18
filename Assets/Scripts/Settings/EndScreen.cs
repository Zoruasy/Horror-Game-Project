using UnityEngine;

public class EndScreen : MonoBehaviour
{
    [SerializeField] string instagramUrl = "https://www.instagram.com/redknotsgames/";
    [SerializeField] string tiktokUrl = "https://www.tiktok.com/@red_knots";

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void OpenInstagram() => Application.OpenURL(instagramUrl);
    public void OpenTikTok() => Application.OpenURL(tiktokUrl);

    public void BackToMenu() => MainMenu.Load(MainMenu.SceneName);
}
