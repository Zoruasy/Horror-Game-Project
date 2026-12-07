using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class HUDPart
{
    public GameObject[] hudParts;
    public float afterFlashDelay = 1;
    public float glitchDuration = 0.25f;
    public float fadeInDuration = 0.25f;
}

public class FlashCooldownUI : MonoBehaviour
{
    [SerializeField] private EyeController eye;
    [SerializeField] private Image flashOverlayImage;

    [Header("Colors")]
    [SerializeField] private Color flashOverlayColor;

    [Header("Animation")]
    [SerializeField] private HUDPart[] hudParts;

    [Header("Glitch")]
    [SerializeField] private float minOffset = -50f;
    [SerializeField] private float maxOffset = 50f;
    [SerializeField] private float minGlitchInterval = 0.03f;
    [SerializeField] private float maxGlitchInterval = 0.12f;

    private const float FadeSharpness = 5f;

    private RectTransform[][] rects;

    private void Awake()
    {
        rects = new RectTransform[hudParts.Length][];
        for (int i = 0; i < hudParts.Length; i++)
        {
            GameObject[] objects = hudParts[i].hudParts;
            rects[i] = new RectTransform[objects.Length];
            for (int j = 0; j < objects.Length; j++)
                rects[i][j] = objects[j].GetComponent<RectTransform>();
        }
    }

    private void OnEnable()
    {
        eye.OnVisionActivate += HandleVisionActivate;
    }

    private void OnDisable()
    {
        eye.OnVisionActivate -= HandleVisionActivate;
    }

    private void HandleVisionActivate(EyeController controller)
    {
        StopAllCoroutines();
        StartCoroutine(HudRoutine());
    }

    private IEnumerator HudRoutine()
    {
        for (int i = 0; i < hudParts.Length; i++)
        {
            foreach (GameObject part in hudParts[i].hudParts)
                part.SetActive(false);
            ResetPositions(i);
        }

        yield return new WaitUntil(() => !eye.VisionActive);

        for (int i = 0; i < hudParts.Length; i++)
            StartCoroutine(PartRoutine(i));
    }

    private IEnumerator PartRoutine(int index)
    {
        HUDPart part = hudParts[index];

        if (part.afterFlashDelay > 0f)
            yield return new WaitForSeconds(part.afterFlashDelay);

        foreach (GameObject obj in part.hudParts)
            obj.SetActive(true);

        float elapsed = 0f;
        while (elapsed < part.glitchDuration || elapsed < part.fadeInDuration)
        {
            if (elapsed < part.glitchDuration)
            {
                foreach (RectTransform rect in rects[index])
                {
                    rect.anchoredPosition = new Vector2(
                        Random.Range(minOffset, maxOffset),
                        Random.Range(minOffset, maxOffset));
                }
            }
            if (elapsed < part.fadeInDuration)
            {
                SetAlpha(part, Mathf.Clamp01(elapsed / part.fadeInDuration));
            }
            float wait = Mathf.Min(
                Random.Range(minGlitchInterval, maxGlitchInterval),
                part.glitchDuration - elapsed);
            yield return new WaitForSeconds(wait);
            elapsed += wait;
        }

        ResetPositions(index);
        SetAlpha(part, 1);
    }

    private void SetAlpha(HUDPart part, float alpha)
    {
        foreach (GameObject hudPart in part.hudParts)
        {
            Image[] imgs = hudPart.GetComponentsInChildren<Image>();
            foreach (Image img in imgs)
                img.color = new Color(img.color.r, img.color.g, img.color.b, alpha);
            TMP_Text[] tmps = hudPart.GetComponentsInChildren<TMP_Text>();
            foreach (TMP_Text tmp in tmps)
                tmp.color = new Color(tmp.color.r, tmp.color.g, tmp.color.b, alpha);
        }
    }

    private void ResetPositions(int index)
    {
        foreach (RectTransform rect in rects[index])
            rect.anchoredPosition = Vector2.zero;
    }

    private void Update()
    {
        float t = eye.VisionActive ? Mathf.Clamp01(eye.VisionTimeLeft / eye.SwitchDuration) : 0f;
        Color c = flashOverlayColor;
        c.a = flashOverlayColor.a * (Mathf.Exp(FadeSharpness * t) - 1f) / (Mathf.Exp(FadeSharpness) - 1f);
        flashOverlayImage.color = c;
    }
}