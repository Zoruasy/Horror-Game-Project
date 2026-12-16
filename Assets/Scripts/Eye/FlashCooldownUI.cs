using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class HUDPart
{
    public GameObject[] hudParts;
    public bool keepVisible;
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
    private Vector2[][] originalPositions;

    private void Awake()
    {
        rects = new RectTransform[hudParts.Length][];
        originalPositions = new Vector2[hudParts.Length][];
        for (int i = 0; i < hudParts.Length; i++)
        {
            GameObject[] objects = hudParts[i].hudParts;
            rects[i] = new RectTransform[objects.Length];
            originalPositions[i] = new Vector2[objects.Length];
            for (int j = 0; j < objects.Length; j++)
            {
                if (objects[j] && objects[j].TryGetComponent(out RectTransform rect))
                {
                    rects[i][j] = rect;
                    originalPositions[i][j] = rect.anchoredPosition;
                }
            }
        }
    }

    private void OnEnable()
    {
        if (!eye)
            eye = FindFirstObjectByType<EyeController>();
        if (eye)
            eye.OnVisionActivate += HandleVisionActivate;
    }

    private void OnDisable()
    {
        if (eye)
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
            HUDPart group = hudParts[i];
            if (!group.keepVisible)
            {
                foreach (GameObject part in group.hudParts)
                    if (part)
                        part.SetActive(false);
            }
            ResetPositions(i);
        }

        yield return new WaitUntil(() => !eye || !eye.VisionActive);

        for (int i = 0; i < hudParts.Length; i++)
            StartCoroutine(PartRoutine(i));
    }

    private IEnumerator PartRoutine(int index)
    {
        HUDPart part = hudParts[index];

        if (part.afterFlashDelay > 0f)
            yield return new WaitForSeconds(part.afterFlashDelay);

        foreach (GameObject obj in part.hudParts)
            if (obj)
                obj.SetActive(true);

        float fadeDuration = part.keepVisible ? 0f : part.fadeInDuration;
        float elapsed = 0f;
        while (elapsed < part.glitchDuration || elapsed < fadeDuration)
        {
            if (elapsed < part.glitchDuration)
            {
                for (int i = 0; i < rects[index].Length; i++)
                {
                    RectTransform rect = rects[index][i];
                    if (rect)
                        rect.anchoredPosition = originalPositions[index][i] + new Vector2(
                            Random.Range(minOffset, maxOffset),
                            Random.Range(minOffset, maxOffset));
                }
            }
            if (elapsed < fadeDuration)
            {
                SetAlpha(part, Mathf.Clamp01(elapsed / fadeDuration));
            }
            float wait = Mathf.Min(
                Random.Range(minGlitchInterval, maxGlitchInterval),
                Mathf.Max(part.glitchDuration, fadeDuration) - elapsed);
            wait = Mathf.Max(0.001f, wait);
            yield return new WaitForSeconds(wait);
            elapsed += wait;
        }

        ResetPositions(index);
        if (!part.keepVisible)
            SetAlpha(part, 1);
    }

    private void SetAlpha(HUDPart part, float alpha)
    {
        foreach (GameObject hudPart in part.hudParts)
        {
            if (!hudPart)
                continue;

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
        for (int i = 0; i < rects[index].Length; i++)
        {
            RectTransform rect = rects[index][i];
            if (rect)
                rect.anchoredPosition = originalPositions[index][i];
        }
    }

    private void Update()
    {
        if (!flashOverlayImage)
            return;

        float t = eye && eye.VisionActive && eye.SwitchDuration > 0f
            ? Mathf.Clamp01(eye.VisionTimeLeft / eye.SwitchDuration)
            : 0f;
        Color c = flashOverlayColor;
        c.a = flashOverlayColor.a * (Mathf.Exp(FadeSharpness * t) - 1f) / (Mathf.Exp(FadeSharpness) - 1f);
        flashOverlayImage.color = c;
    }
}