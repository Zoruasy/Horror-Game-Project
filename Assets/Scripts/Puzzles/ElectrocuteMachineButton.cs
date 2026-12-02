using UnityEngine;
using UnityEngine.Events;

public class ElectrocuteMachineButton : Interactable
{
    [SerializeField] Color inactiveColor = Color.red;
    [SerializeField] Color readyColor = Color.green;
    [SerializeField] Renderer[] cableRenderers = System.Array.Empty<Renderer>();
    [SerializeField, ColorUsage(false, true)] Color cableEmission = new Color(3f, 2.4f, 0f);
    [SerializeField] UnityEvent onPressed = new UnityEvent();

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    MaterialPropertyBlock propertyBlock;
    Material[] originalCableMaterials;
    Material[] glowingCableMaterials;
    bool cablesPowered;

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
        originalCableMaterials = new Material[cableRenderers.Length];
        glowingCableMaterials = new Material[cableRenderers.Length];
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

        SetCablesPowered(vialSolved && breakerOn && oscilloscopeSolved);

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

    void SetCablesPowered(bool powered)
    {
        if (cablesPowered == powered) return;
        cablesPowered = powered;

        for (int i = 0; i < cableRenderers.Length; i++)
        {
            Renderer cable = cableRenderers[i];
            if (!cable) continue;

            if (!powered)
            {
                if (glowingCableMaterials[i] && cable.sharedMaterial == glowingCableMaterials[i])
                    cable.sharedMaterial = originalCableMaterials[i];
                continue;
            }

            if (!glowingCableMaterials[i])
            {
                Material original = cable.sharedMaterial;
                if (!original || !original.HasProperty(EmissionColorId)) continue;

                originalCableMaterials[i] = original;
                var glowing = new Material(original);
                glowing.EnableKeyword("_EMISSION");
                glowing.SetColor(EmissionColorId, cableEmission);
                glowingCableMaterials[i] = glowing;
            }

            cable.sharedMaterial = glowingCableMaterials[i];
        }
    }

    void OnDisable()
    {
        SetCablesPowered(false);
    }

    void OnDestroy()
    {
        if (glowingCableMaterials == null) return;
        foreach (Material material in glowingCableMaterials)
            if (material) Destroy(material);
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
