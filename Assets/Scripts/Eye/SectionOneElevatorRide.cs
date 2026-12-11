using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SectionOneElevatorRide : MonoBehaviour
{
    [SerializeField] EyeController eye;
    [SerializeField] Transform player;

    [Header("Elevator Ride")]
    [SerializeField] Transform elevatorSpawn;
    [SerializeField, Min(0f)] float bounceDelay = 4f;

    const float FadeDuration = 0.35f;

    Canvas canvas;
    Image elevatorFade;
    Coroutine elevatorDrop;
    CharacterController.FirstPersonController rideController;
    EyeController rideEye;
    bool ridingElevator;
    void Awake() => CreateFadeOverlay();

    void Start()
    {
        if (!player || !elevatorSpawn ||
            !player.TryGetComponent(out rideController) || !player.TryGetComponent(out UnityEngine.CharacterController rideCollider) ||
            !rideController.isActiveAndEnabled || !rideCollider.enabled)
        {
            elevatorFade.gameObject.SetActive(false);
            return;
        }

        ridingElevator = true;
        rideController.SetCaughtControlsLocked(true);
        rideCollider.enabled = false;
        player.SetPositionAndRotation(elevatorSpawn.position, elevatorSpawn.rotation);
        Physics.SyncTransforms();
        rideCollider.enabled = true;
        if (player.TryGetComponent(out PlayerRespawn respawn))
            respawn.SetSpawn(elevatorSpawn);
        if (eye && eye.enabled)
        {
            rideEye = eye;
            rideEye.enabled = false;
        }

        elevatorDrop = StartCoroutine(PlayElevatorRide());
    }

    void OnDisable()
    {
        canvas.enabled = false;
        if (elevatorDrop != null)
        {
            StopCoroutine(elevatorDrop);
            elevatorDrop = null;
        }
        FinishElevatorRide();
        elevatorFade.gameObject.SetActive(false);
    }

    IEnumerator PlayElevatorRide()
    {
        float elapsed = 0f;
        while (elapsed < FadeDuration)
        {
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, elapsed / FadeDuration);
            elevatorFade.color = new Color(0f, 0f, 0f, opacity);
            yield return null;
            if (Time.timeScale > 0f) elapsed += Time.unscaledDeltaTime;
        }
        elevatorFade.gameObject.SetActive(false);

        while (elapsed < bounceDelay)
        {
            yield return null;
            if (Time.timeScale > 0f) elapsed += Time.unscaledDeltaTime;
        }

        ScreenShake shake = rideController.playerCamera ?
            rideController.playerCamera.GetComponentInParent<ScreenShake>() : null;
        if (shake)
        {
            shake.TriggerShake(0.85f, 0.48f, 0.055f, 1.6f, 16f, 1f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0f), Vector3.up);
        }

        FinishElevatorRide();
        elevatorDrop = null;
    }

    void FinishElevatorRide()
    {
        if (!ridingElevator) return;

        ridingElevator = false;
        if (rideController) rideController.SetCaughtControlsLocked(false);
        if (rideEye) rideEye.enabled = true;
        rideEye = null;
    }

    void CreateFadeOverlay()
    {
        var overlay = new GameObject("Elevator Fade Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        overlay.transform.SetParent(transform, false);
        canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var fade = new GameObject("Elevator Fade", typeof(RectTransform), typeof(Image));
        fade.transform.SetParent(overlay.transform, false);
        elevatorFade = fade.GetComponent<Image>();
        elevatorFade.rectTransform.anchorMin = Vector2.zero;
        elevatorFade.rectTransform.anchorMax = Vector2.one;
        elevatorFade.rectTransform.offsetMin = Vector2.zero;
        elevatorFade.rectTransform.offsetMax = Vector2.zero;
        elevatorFade.color = Color.black;
        elevatorFade.raycastTarget = false;
    }
}
