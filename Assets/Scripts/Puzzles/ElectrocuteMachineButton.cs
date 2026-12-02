using UnityEngine;
using UnityEngine.Events;

public class ElectrocuteMachineButton : Interactable
{
    [SerializeField] Color inactiveColor = Color.red;
    [SerializeField] Color readyColor = Color.green;
    [SerializeField] UnityEvent onPressed = new UnityEvent();

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    MaterialPropertyBlock propertyBlock;

    VialPuzzleManager vialPuzzle;
    Breaker breaker;
    OscilloscopeController oscilloscope;
    Renderer buttonRenderer;
    Renderer vialLightRenderer;
    Renderer breakerLightRenderer;
    Renderer oscilloscopeLightRenderer;
    bool hasAppliedColors;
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
    }

    public override bool CanInteract(GameObject interactor)
    {
        ResolveReferences();
        return vialPuzzle && breaker && oscilloscope
            && vialPuzzle.IsSolved && breaker.breakerOn && oscilloscope.Completed;
    }

    public override void Interact(GameObject interactor)
    {
        if (CanInteract(interactor))
            onPressed?.Invoke();
    }

    void ResolveReferences()
    {
        if (!vialPuzzle) vialPuzzle = FindObjectOfType<VialPuzzleManager>();
        if (!breaker) breaker = FindObjectOfType<Breaker>();
        if (!oscilloscope) oscilloscope = FindObjectOfType<OscilloscopeController>();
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

        if (hasAppliedColors && vialLightRenderer && breakerLightRenderer && oscilloscopeLightRenderer
            && vialSolved == lastVialSolved
            && breakerOn == lastBreakerOn && oscilloscopeSolved == lastOscilloscopeSolved)
            return;

        SetRendererColor(vialLightRenderer, vialSolved ? readyColor : inactiveColor);
        SetRendererColor(breakerLightRenderer, breakerOn ? readyColor : inactiveColor);
        SetRendererColor(oscilloscopeLightRenderer, oscilloscopeSolved ? readyColor : inactiveColor);

        lastVialSolved = vialSolved;
        lastBreakerOn = breakerOn;
        lastOscilloscopeSolved = oscilloscopeSolved;
        hasAppliedColors = true;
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
