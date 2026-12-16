using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Camera-only elevator sequence: rise (shake + sink + FOV widen) -> freefall (camera lifts) -> crash (heavy shake).
// Offsets are applied additively in LateUpdate, so it coexists with FirstPersonController.
[DefaultExecutionOrder(-1000)]
public class ElevatorSequence : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Camera to affect. Falls back to Camera.main.")]
    public Camera targetCamera;
    public bool playOnStart = false;

    [Header("Trigger")]
    [Tooltip("Drag a trigger collider here. When the player enters it, the sequence starts after the delay.")]
    public Collider triggerZone;
    public float startDelay = 1f;
    public bool triggerOnce = true;

    [Header("FOV Compensation")]
    [Tooltip("Meters the camera moves forward per degree of extra FOV, so zooming out doesn't feel like moving backwards.")]
    public float forwardPerFovDegree = 0.02f;

    [Header("Phase 1: Start Punch")]
    [Tooltip("Hard jolt at the moment the elevator starts moving.")]
    public float punchDuration = 0.3f;
    public float punchShakePosition = 0.02f;
    public float punchShakeRotation = 0.4f;
    public float punchShakeFrequency = 26f;
    [Tooltip("Extra downward kick (meters) on start, fades out over the punch.")]
    public float punchDip = 0.03f;
    [Tooltip("Extra FOV (degrees) on start, fades out over the punch.")]
    public float punchFov = 2f;
    public AnimationCurve punchCurve = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.25f, 0.5f), new Keyframe(1f, 0f));

    [Header("Phase 1: Rising")]
    public float riseDuration = 4f;
    [Tooltip("Camera moves down (meters) by the end of the rise.")]
    public float riseSinkAmount = 1f;
    [Tooltip("Extra FOV (degrees) at the end of the rise.")]
    public float riseFovIncrease = 16f;
    public AnimationCurve riseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Shake strength over the rise (x = 0..1 of phase time).")]
    public AnimationCurve riseShakeCurve = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.15f, 0.35f), new Keyframe(1f, 0.25f));
    public float riseShakePosition = 0.02f;
    public float riseShakeRotation = 0.4f;
    public float riseShakeFrequency = 14f;

    [Header("Phase 2: Freefall")]
    public float fallDuration = 1.5f;
    [Tooltip("Camera moves up (meters) at the end of the fall, relative to the rest position.")]
    public float fallRiseAmount = 0.35f;
    [Tooltip("Total FOV increase (degrees) at the end of the fall.")]
    public float fallFovIncrease = 32f;
    public AnimationCurve fallCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public AnimationCurve fallShakeCurve = AnimationCurve.Linear(0f, 0.3f, 1f, 0.9f);
    public float fallShakePosition = 0.03f;
    public float fallShakeRotation = 0.8f;
    public float fallShakeFrequency = 22f;

    [Header("Phase 3: Crash")]
    public float crashDuration = 1f;
    public float crashShakePosition = 0.4f;
    public float crashShakeRotation = 10f;
    public float crashShakeFrequency = 38f;
    [Tooltip("Shake strength over the crash (x = 0..1 of phase time).")]
    public AnimationCurve crashShakeCurve = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.2f, 0.5f), new Keyframe(1f, 0f));
    [Tooltip("Camera kick down (meters) on impact, recovers over the crash.")]
    public float crashDipAmount = 0.15f;
    [Tooltip("FOV and dip recovery over the crash.")]
    public AnimationCurve crashRecoverCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Events")]
    public UnityEvent onSequenceStarted;
    public UnityEvent onFallStarted;
    public UnityEvent onCrash;
    public UnityEvent onSequenceFinished;

    Coroutine routine;
    Vector3 appliedPos;
    float appliedFov;
    Quaternion appliedRot = Quaternion.identity;
    Vector3 targetPos;
    float targetFov;
    Quaternion targetRot = Quaternion.identity;
    float noiseSeed;

    public bool IsPlaying => routine != null;

    bool triggered;

    void Awake()
    {
        if (!triggerZone) return;
        triggerZone.isTrigger = true;
        var relay = triggerZone.GetComponent<ElevatorTriggerRelay>();
        if (!relay) relay = triggerZone.gameObject.AddComponent<ElevatorTriggerRelay>();
        relay.sequence = this;
    }

    void Start()
    {
        if (playOnStart) Play();
    }

    internal void OnPlayerEntered()
    {
        if (triggered && triggerOnce) return;
        triggered = true;
        StartCoroutine(PlayDelayed());
    }

    IEnumerator PlayDelayed()
    {
        yield return new WaitForSeconds(startDelay);
        Play();
    }

    [ContextMenu("Play")]
    public void Play()
    {
        if (!targetCamera) targetCamera = Camera.main;
        if (!targetCamera) return;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Run());
    }

    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        ResetTargets();
    }

    void ResetTargets()
    {
        targetPos = Vector3.zero;
        targetFov = 0f;
        targetRot = Quaternion.identity;
    }

    IEnumerator Run()
    {
        noiseSeed = Random.Range(0f, 1000f);
        onSequenceStarted?.Invoke();

        for (float t = 0f; t < riseDuration; t += Time.deltaTime)
        {
            float n = t / riseDuration;
            float k = riseCurve.Evaluate(n);
            Shake(t, riseShakeCurve.Evaluate(n), riseShakePosition, riseShakeRotation, riseShakeFrequency, out var sp, out var sr);
            float p = punchDuration > 0f ? punchCurve.Evaluate(Mathf.Clamp01(t / punchDuration)) : 0f;
            if (t < punchDuration)
            {
                Shake(t + 300f, p, punchShakePosition, punchShakeRotation, punchShakeFrequency, out var pp, out var pr);
                sp += pp;
                sr *= pr;
            }
            targetPos = Vector3.down * (riseSinkAmount * k + punchDip * p) + sp;
            targetFov = riseFovIncrease * k + punchFov * p;
            targetRot = sr;
            yield return null;
        }

        onFallStarted?.Invoke();
        for (float t = 0f; t < fallDuration; t += Time.deltaTime)
        {
            float n = t / fallDuration;
            float k = fallCurve.Evaluate(n);
            Shake(t + 100f, fallShakeCurve.Evaluate(n), fallShakePosition, fallShakeRotation, fallShakeFrequency, out var sp, out var sr);
            targetPos = Vector3.up * Mathf.Lerp(-riseSinkAmount, fallRiseAmount, k) + sp;
            targetFov = Mathf.Lerp(riseFovIncrease, fallFovIncrease, k);
            targetRot = sr;
            yield return null;
        }

        onCrash?.Invoke();
        for (float t = 0f; t < crashDuration; t += Time.deltaTime)
        {
            float n = t / crashDuration;
            float recover = crashRecoverCurve.Evaluate(n);
            Shake(t + 200f, crashShakeCurve.Evaluate(n), crashShakePosition, crashShakeRotation, crashShakeFrequency, out var sp, out var sr);
            float y = Mathf.Lerp(fallRiseAmount, 0f, Mathf.Min(1f, n * 8f)) - crashDipAmount * (1f - recover);
            targetPos = Vector3.up * y + sp;
            targetFov = Mathf.Lerp(fallFovIncrease, 0f, recover);
            targetRot = sr;
            yield return null;
        }

        routine = null;
        ResetTargets();
        onSequenceFinished?.Invoke();
    }

    void Shake(float time, float strength, float posAmp, float rotAmp, float freq, out Vector3 pos, out Quaternion rot)
    {
        float nt = time * freq;
        Vector3 noise = new Vector3(
            Mathf.PerlinNoise(noiseSeed, nt) * 2f - 1f,
            Mathf.PerlinNoise(noiseSeed + 31.7f, nt) * 2f - 1f,
            Mathf.PerlinNoise(noiseSeed + 63.4f, nt) * 2f - 1f);
        pos = noise * (posAmp * strength);
        rot = Quaternion.Euler(noise.y * rotAmp * strength, noise.x * rotAmp * strength, noise.z * rotAmp * strength);
    }

    // Runs before the controller so it never sees (and fights) our offset.
    void Update()
    {
        RemoveApplied();
    }

    void RemoveApplied()
    {
        if (targetCamera)
        {
            targetCamera.transform.localPosition -= appliedPos;
            targetCamera.transform.localRotation *= Quaternion.Inverse(appliedRot);
            targetCamera.fieldOfView -= appliedFov;
        }
        appliedPos = Vector3.zero;
        appliedFov = 0f;
        appliedRot = Quaternion.identity;
    }

    void LateUpdate()
    {
        if (!targetCamera) return;
        Transform t = targetCamera.transform;

        Vector3 pos = targetPos + Vector3.forward * (targetFov * forwardPerFovDegree);
        t.localPosition += pos;
        t.localRotation *= targetRot;
        targetCamera.fieldOfView += targetFov;

        appliedPos = pos;
        appliedRot = targetRot;
        appliedFov = targetFov;
    }

    void OnDisable()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        RemoveApplied();
        ResetTargets();
    }
}

// Forwards trigger enter events from the dragged trigger collider.
public class ElevatorTriggerRelay : MonoBehaviour
{
    [HideInInspector] public ElevatorSequence sequence;

    void OnTriggerEnter(Collider other)
    {
        if (sequence && other.GetComponentInParent<CharacterController.FirstPersonController>())
            sequence.OnPlayerEntered();
    }
}
