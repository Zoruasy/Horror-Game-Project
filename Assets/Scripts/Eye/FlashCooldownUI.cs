using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FlashCooldownUI : MonoBehaviour
{
    [SerializeField] private EyeController eye;     // Player
    [SerializeField] private Slider slider;         // FlashSlider
    [SerializeField] private Image fillImage;       // Slider -> Fill Area -> Fill
    [SerializeField] private TMP_Text timerText;    // FlashTimerText
    [SerializeField] private Image flashOverlayImage;

    [Header("Colors")]
    [SerializeField] private Color flashColor = Color.cyan;
    [SerializeField] private Color cooldownColor = Color.red;
    [SerializeField] private Color readyColor = Color.green;
    [SerializeField] private Color flashOverlayColor;

    private const float FadeSharpness = 5f; // higher = faster initial drop, longer slow tail

    private void Update()
    {
        if (eye.VisionActive)
        {
            // empty from left to right: 1 -> 0
            slider.value = eye.VisionTimeLeft / eye.SwitchDuration;
            fillImage.color = flashColor;
            timerText.text = Mathf.CeilToInt(eye.VisionTimeLeft).ToString();
        }
        else if (eye.IsOnCooldown)
        {
            // fill from left to right: 0 -> 1
            slider.value = 1f - eye.CooldownTimeLeft / eye.CooldownDuration;
            fillImage.color = cooldownColor;
            timerText.text = Mathf.CeilToInt(eye.CooldownTimeLeft).ToString();
        }
        else
        {
            slider.value = 1f;
            fillImage.color = readyColor;
            timerText.text = "F";
        }

        float t = eye.VisionActive ? Mathf.Clamp01(eye.VisionTimeLeft / eye.SwitchDuration) : 0f;
        Color c = flashOverlayColor;
        c.a = flashOverlayColor.a * (Mathf.Exp(FadeSharpness * t) - 1f) / (Mathf.Exp(FadeSharpness) - 1f);
        flashOverlayImage.color = c;
    }
}