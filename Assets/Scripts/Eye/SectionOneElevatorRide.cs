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
    [SerializeField] ScreenShake elevatorShake;
    [SerializeField] Transform elevatorCabin;
    [SerializeField, Min(0.01f)] float ascentDuration = 0.3f;
    [SerializeField, Min(0f)] float startingHeight = 10f;
    [SerializeField, Min(0f)] float ascentHeight = 0.7f;
    [SerializeField, Min(0.01f)] float dropDuration = 3.2f;

    Canvas canvas;
    Image elevatorFade;
    Coroutine elevatorDrop;
    CharacterController.FirstPersonController rideController;
    UnityEngine.CharacterController rideCollider;
    EyeController rideEye;
    Vector3 cabinLandingPosition;
    Vector3 playerLandingPosition;
    bool ridingElevator;
    void Awake() => CreateFadeOverlay();

    void Start()
    {
        if (!player || !elevatorSpawn || !elevatorCabin ||
            !player.TryGetComponent(out rideController) || !player.TryGetComponent(out rideCollider) ||
            !rideController.isActiveAndEnabled || !rideCollider.enabled)
        {
            Debug.LogWarning("Elevator intro needs a cabin, a spawn point and an active player controller.", this);
            elevatorFade.gameObject.SetActive(false);
            return;
        }

        cabinLandingPosition = elevatorCabin.position;
        playerLandingPosition = elevatorSpawn.position;
        ridingElevator = true;
        rideController.SetCaughtControlsLocked(true);
        rideCollider.enabled = false;
        player.rotation = elevatorSpawn.rotation;
        if (player.TryGetComponent(out PlayerRespawn respawn))
            respawn.SetSpawn(elevatorSpawn);
        if (eye && eye.enabled)
        {
            rideEye = eye;
            rideEye.enabled = false;
        }

        MoveElevator(startingHeight);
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
        ScreenShake shake = elevatorShake;
        if (!shake && rideController.playerCamera)
            shake = rideController.playerCamera.GetComponentInParent<ScreenShake>();

        if (shake && !shake.isActiveAndEnabled) shake = null;
        if (!shake)
            Debug.LogWarning("Elevator bounce needs an active ScreenShake on the player camera rig.", this);

        var shakeFade = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        if (shake)
            shake.TriggerShake(0.55f, ascentDuration, 0.035f, 0f, 10f, 1f, shakeFade, Vector3.up);

        float peakHeight = startingHeight + ascentHeight;
        float elapsed = 0f;
        while (elapsed < ascentDuration)
        {
            float fadeProgress = Mathf.Clamp01(elapsed / Mathf.Min(0.08f, ascentDuration));
            elevatorFade.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, fadeProgress));
            MoveElevator(Mathf.SmoothStep(startingHeight, peakHeight, elapsed / ascentDuration));
            yield return null;
            if (Time.timeScale > 0f) elapsed += Time.unscaledDeltaTime;
        }
        MoveElevator(peakHeight);
        elevatorFade.gameObject.SetActive(false);

        if (shake)
            shake.TriggerShake(0.7f, 0.3f, 0.055f, 0.9f, 16f, 1f, shakeFade, Vector3.down);

        elapsed -= ascentDuration;
        while (elapsed < dropDuration)
        {
            float progress = elapsed / dropDuration;
            float distanceFraction = Mathf.Lerp(progress, progress * progress, 0.65f);
            MoveElevator(peakHeight * (1f - distanceFraction));
            yield return null;
            if (Time.timeScale > 0f) elapsed += Time.unscaledDeltaTime;
        }

        FinishElevatorRide();
        if (shake)
            shake.TriggerShake(0.85f, 0.48f, 0.055f, 1.6f, 16f, 1f, shakeFade, Vector3.up);

        elevatorDrop = null;
    }

    void MoveElevator(float height)
    {
        Vector3 offset = Vector3.up * height;
        if (elevatorCabin) elevatorCabin.position = cabinLandingPosition + offset;
        if (player) player.position = playerLandingPosition + offset;
    }

    void FinishElevatorRide()
    {
        if (!ridingElevator) return;

        ridingElevator = false;
        MoveElevator(0f);
        Physics.SyncTransforms();
        if (rideCollider) rideCollider.enabled = true;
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
