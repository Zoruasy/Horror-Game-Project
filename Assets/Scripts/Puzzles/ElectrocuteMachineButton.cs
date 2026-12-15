using UnityEngine;
using UnityEngine.Events;

public class ElectrocuteMachineButton : Interactable
{
    [SerializeField] Color inactiveColor = Color.red;
    [SerializeField] Color readyColor = Color.green;
    [SerializeField] PuzzleCable vialCable = new PuzzleCable();
    [SerializeField] PuzzleCable oscilloscopeCable = new PuzzleCable();
    [SerializeField] PuzzleCable breakerCable = new PuzzleCable();
    [SerializeField] Shader cableGlowShader;
    [SerializeField, ColorUsage(false, true)] Color cableGlowColor = new Color(1f, 0.72f, 0.08f);
    [SerializeField, Min(0f)] float cableGlowWidth = 0.012f;
    [SerializeField] UnityEvent onPressed = new UnityEvent();

    const float PressDepth = 0.075f;
    const float PressDuration = 0.18f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    static readonly int GlowWidthId = Shader.PropertyToID("_GlowWidth");
    static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    MaterialPropertyBlock propertyBlock;

    VialPuzzleManager vialPuzzle;
    Breaker breaker;
    OscilloscopeController oscilloscope;
    Renderer buttonRenderer;
    Renderer vialLightRenderer;
    Renderer breakerLightRenderer;
    Renderer oscilloscopeLightRenderer;
    bool hasAppliedColors;
    Vector3 releasedPosition;
    float releaseTime;
    bool lastVialSolved;
    bool lastBreakerOn;
    bool lastOscilloscopeSolved;

    void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
        ResolveReferences();
        SetRendererColor(buttonRenderer, inactiveColor);
    }

    void Start()
    {
        ResolveReferences();
        ReportMissingReferences();
        UpdateIndicatorLights();
    }

    void Update()
    {
        ResolveReferences();
        UpdateIndicatorLights();

        if (releaseTime > 0f && Time.time >= releaseTime)
            ReleaseButton();
    }

    public override string GetPrompt(GameObject interactor)
    {
        if (!CanInteract(interactor)) return "Requires three green lights";
        return string.IsNullOrWhiteSpace(prompt) ? "Press button" : prompt;
    }

    public override bool CanInteract(GameObject interactor)
    {
        ResolveReferences();
        return vialPuzzle && breaker && oscilloscope
            && vialPuzzle.IsSolved && breaker.breakerOn && oscilloscope.Completed;
    }

    public override void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor) || releaseTime > 0f) return;

        releasedPosition = transform.localPosition;
        transform.localPosition = releasedPosition + transform.localRotation * Vector3.down * PressDepth;
        releaseTime = Time.time + PressDuration;
        onPressed?.Invoke();
    }

    void ResolveReferences()
    {
        if (!vialPuzzle) vialPuzzle = FindFirstObjectByType<VialPuzzleManager>();
        if (!breaker) breaker = FindFirstObjectByType<Breaker>();
        if (!oscilloscope) oscilloscope = FindFirstObjectByType<OscilloscopeController>();
        if (!buttonRenderer) buttonRenderer = GetComponent<Renderer>();
        if (!vialLightRenderer) vialLightRenderer = FindRenderer("VialPuzzleLight");
        if (!breakerLightRenderer) breakerLightRenderer = FindRenderer("BreakerBoxLight");
        if (!oscilloscopeLightRenderer) oscilloscopeLightRenderer = FindRenderer("OsciloscopeLight");
    }

    void UpdateIndicatorLights()
    {
        bool vialSolved = vialPuzzle && vialPuzzle.IsSolved;
        bool breakerOn = breaker && breaker.breakerOn;
        bool oscilloscopeSolved = oscilloscope && oscilloscope.Completed;

        vialCable.SetPowered(vialSolved, cableGlowShader, cableGlowColor, cableGlowWidth);
        breakerCable.SetPowered(breakerOn, cableGlowShader, cableGlowColor, cableGlowWidth);
        oscilloscopeCable.SetPowered(oscilloscopeSolved, cableGlowShader, cableGlowColor, cableGlowWidth);

        if (hasAppliedColors && buttonRenderer && vialLightRenderer && breakerLightRenderer && oscilloscopeLightRenderer
            && vialSolved == lastVialSolved
            && breakerOn == lastBreakerOn && oscilloscopeSolved == lastOscilloscopeSolved)
            return;

        SetRendererColor(buttonRenderer, vialSolved && breakerOn && oscilloscopeSolved ? readyColor : inactiveColor);
        SetRendererColor(vialLightRenderer, vialSolved ? readyColor : inactiveColor);
        SetRendererColor(breakerLightRenderer, breakerOn ? readyColor : inactiveColor);
        SetRendererColor(oscilloscopeLightRenderer, oscilloscopeSolved ? readyColor : inactiveColor);

        lastVialSolved = vialSolved;
        lastBreakerOn = breakerOn;
        lastOscilloscopeSolved = oscilloscopeSolved;
        hasAppliedColors = true;
    }

    void ReleaseButton()
    {
        transform.localPosition = releasedPosition;
        releaseTime = 0f;
    }

    void OnDisable()
    {
        if (releaseTime > 0f) ReleaseButton();
        vialCable.SetPowered(false, cableGlowShader, cableGlowColor, cableGlowWidth);
        breakerCable.SetPowered(false, cableGlowShader, cableGlowColor, cableGlowWidth);
        oscilloscopeCable.SetPowered(false, cableGlowShader, cableGlowColor, cableGlowWidth);
    }

    void OnDestroy()
    {
        vialCable.Dispose();
        breakerCable.Dispose();
        oscilloscopeCable.Dispose();
    }

    [System.Serializable]
    sealed class PuzzleCable
    {
        [SerializeField] Renderer renderer;

        Material[] originalMaterials;
        Material[] poweredMaterials;
        Material glowingMaterial;
        bool isPowered;

        public void SetPowered(bool powered, Shader shader, Color color, float width)
        {
            if (!renderer || powered == isPowered) return;

            if (powered && !glowingMaterial)
            {
                if (!shader || !shader.isSupported) return;

                originalMaterials = renderer.sharedMaterials;
                if (originalMaterials.Length == 0) return;

                glowingMaterial = new Material(shader);
                glowingMaterial.SetColor(GlowColorId, color);
                glowingMaterial.SetFloat(GlowWidthId, width);
                poweredMaterials = new Material[originalMaterials.Length + 1];
                originalMaterials.CopyTo(poweredMaterials, 0);
                poweredMaterials[originalMaterials.Length] = glowingMaterial;
            }

            renderer.sharedMaterials = powered ? poweredMaterials : originalMaterials;
            isPowered = powered;
        }

        public void Dispose()
        {
            if (glowingMaterial) Destroy(glowingMaterial);
        }
    }

    void SetRendererColor(Renderer target, Color color)
    {
        if (!target || !target.sharedMaterial) return;

        target.GetPropertyBlock(propertyBlock);
        int colorProperty = target.sharedMaterial.HasProperty(BaseColorId) ? BaseColorId : ColorId;
        propertyBlock.SetColor(colorProperty, color);
        target.SetPropertyBlock(propertyBlock);
    }

    static Renderer FindRenderer(string objectName)
    {
        GameObject target = GameObject.Find(objectName);
        return target ? target.GetComponent<Renderer>() : null;
    }

    void ReportMissingReferences()
    {
        if (!vialPuzzle) Debug.LogError($"{name}: no VialPuzzleManager found in the scene.", this);
        if (!breaker) Debug.LogError($"{name}: no Breaker found in the scene.", this);
        if (!oscilloscope) Debug.LogError($"{name}: no OscilloscopeController found in the scene.", this);
        if (!buttonRenderer) Debug.LogError($"{name}: the button needs a Renderer.", this);
        if (!vialLightRenderer) Debug.LogError($"{name}: VialPuzzleLight needs a Renderer.", this);
        if (!breakerLightRenderer) Debug.LogError($"{name}: BreakerBoxLight needs a Renderer.", this);
        if (!oscilloscopeLightRenderer) Debug.LogError($"{name}: OsciloscopeLight needs a Renderer.", this);
    }
}
