using UnityEngine;

/// <summary>
/// Sliding lever for the vial puzzle: each step adds 'amountPerStep' to each vial.
/// E.g. 7 breakpoints = steps 0 to 6.
/// </summary>
public class PuzzleLever : Lever
{
    [Header("Vials")]
    [Tooltip("Per vial: value change per step (e.g. 1 or 0.5). Same order as the vials in VialPuzzleManager. Can be negative.")]
    public float[] amountPerStep = new float[3];

    [Header("Hendel (met Collider!)")]
    [Tooltip("Het deel dat de speler vastpakt en dat omhoog/omlaag schuift. Zijn positie in de scene = startstand.")]
    public Transform handle;
    [Tooltip("Richting van het schuiven, in lokale ruimte van de parent van de hendel.")]
    public Vector3 slideDirection = Vector3.up;
    [Tooltip("Afstand in units per breakpoint.")]
    public float stepDistance = 0.2f;
    [Tooltip("0 = de hendel springt direct. Hoger = korte vloeiende beweging tussen de standen.")]
    public float slideSpeed = 0f;

    [Header("Slepen")]
    [Tooltip("Hoeveel muisbeweging (in pixels, omhoog/omlaag) nodig is voor één breakpoint.")]
    public float pixelsPerStep = 25f;
    [Tooltip("Hoe ver de speler van de hendel mag staan om hem vast te pakken.")]
    public float maxInteractDistance = 3f;
    public LayerMask interactMask = ~0;

    ElectrocutionPuzzleSequence powerSource;
    VialPuzzleManager puzzleManager;
    bool isLocked;

    [Header("Events")]
    public UnityEvent onGrab;
    public UnityEvent onRelease;
    [Tooltip("Wordt aangeroepen elke keer dat de hendel naar een nieuwe stand springt (bijv. voor een klik-geluid).")]
    public UnityEvent onStepChanged;

    /// <summary>Wordt afgevuurd als de stand van de hendel verandert. De VialPuzzleManager luistert hiernaar.</summary>
    public event System.Action Changed;

    public int CurrentStep { get; private set; }
    public int MaxStep => breakpoints - 1;
    public bool IsDragging { get; private set; }

    Vector3 handleStartPos; // positie bij stand 0
    float dragAccumulator;

    public void SetPowerSource(ElectrocutionPuzzleSequence source)
    {
        powerSource = source;
    }

    public void SetPuzzleManager(VialPuzzleManager manager)
    {
        puzzleManager = manager;
        if (puzzleManager != null && puzzleManager.IsSolved)
            Lock();
    }

    public void Lock()
    {
        isLocked = true;
        if (IsDragging) EndDrag();
    }

    void Awake()
    {
        CurrentStep = Mathf.Clamp(startStep, 0, MaxStep);
        if (handle != null)
            handleStartPos = handle.localPosition - slideDirection.normalized * stepDistance * CurrentStep;
    }

    void OnDisable()
    {
        if (IsDragging) EndDrag();
    }

    void Update()
    {
        HandleInput();
        UpdateHandlePosition();
    }

    // ---------------- Input ----------------

    void HandleInput()
    {
        if (isLocked)
        {
            if (IsDragging) EndDrag();
            return;
        }

        if (!IsDragging)
        {
            if (LeftMouseDown() && TryGrab())
                BeginDrag();
            return;
        }

        if (!LeftMouseHeld())
        {
            EndDrag();
            return;
        }

        // Muis omhoog = hendel omhoog.
        dragAccumulator += MouseDeltaY();

        while (dragAccumulator >= pixelsPerStep)
        {
            dragAccumulator -= pixelsPerStep;
            if (CurrentStep < MaxStep) StepUp();
            else dragAccumulator = 0f; // bovenaan: niet "opsparen"
        }
        while (dragAccumulator <= -pixelsPerStep)
        {
            dragAccumulator += pixelsPerStep;
            if (CurrentStep > 0) StepDown();
            else dragAccumulator = 0f; // onderaan: niet "opsparen"
        }
    }

    bool TryGrab()
    {
        if (handle == null) return false;
        if (isLocked || (puzzleManager != null && puzzleManager.IsSolved)) return false;

        Camera cam = Camera.main;
        if (cam == null) return false;

        // Bij een vergrendelde cursor (first person) gebruiken we het midden van het scherm.
        Vector2 screenPos = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : MouseScreenPosition();

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance, interactMask, QueryTriggerInteraction.Ignore))
        {
            bool hitHandle = hit.collider.transform == handle || hit.collider.transform.IsChildOf(handle);
            if (!hitHandle) return false;

            if (powerSource != null && !powerSource.PowerOn)
            {
                powerSource.LogBlockedPuzzleAttempt("blood vials", this);
                return false;
            }

            return true;
        }

        return false;
    }

    void BeginDrag()
    {
        IsDragging = true;
        IsAnyLeverDragged = true;
        dragAccumulator = 0f;
        onGrab?.Invoke();
    }

    void EndDrag()
    {
        IsDragging = false;
        IsAnyLeverDragged = false;
        onRelease?.Invoke();
    }

    // ---------------- Standen ----------------

    public void StepUp() => SetStep(CurrentStep + 1);
    public void StepDown() => SetStep(CurrentStep - 1);

    public void SetStep(int step)
    {
        if (isLocked || (puzzleManager != null && puzzleManager.IsSolved)) return;

        step = Mathf.Clamp(step, 0, MaxStep);
        if (step == CurrentStep) return;
        CurrentStep = step;
        onStepChanged?.Invoke();
        Changed?.Invoke();
        Debug.Log($"{name} moved to stand {CurrentStep + 1}/{breakpoints} (internal index {CurrentStep}).", this);
    }

    public float GetContribution(int vialIndex)
    {
        if (vialIndex < 0 || vialIndex >= amountPerStep.Length) return 0f;
        return CurrentStep * amountPerStep[vialIndex];
    }
}
