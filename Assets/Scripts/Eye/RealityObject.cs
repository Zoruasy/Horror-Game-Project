using System.Collections.Generic;
using UnityEngine;

public enum RevealMode
{
    VisibleNormally, // propaganda, fake walls, hidden passage walls (hidden during flash)
    VisibleOnlyInFlash // enemies, weapons, keycards (shown during flash)
}

public class RealityObject : MonoBehaviour
{
    public static readonly List<RealityObject> All = new();
    public static bool FlashActive;   // set by VisibilityController

    [SerializeField] private RevealMode mode;
    [SerializeField] private Renderer[] realObjectRenderers; // the real visuals
    [SerializeField] private Light[] realLights; // the real lights (enemy lights)

    [Header("Glitch (when NOT in flash)")]
    [SerializeField] private bool triggersUIGlitch;
    [SerializeField] private float glitchRadius = 6f;
    [SerializeField] private Renderer[] glitchOverRealObjects; // shimmer shown over invisible enemies

    private bool revealedWithoutGlitch;
    private bool parryGlitchActive;

    public bool TriggersGlitch => triggersUIGlitch && !revealedWithoutGlitch;
    public float GlitchRadius => glitchRadius;

    private void Reset() => realObjectRenderers = GetComponentsInChildren<Renderer>();

    private void OnEnable() { All.Add(this); Apply(FlashActive); }
    private void OnDisable() { All.Remove(this); }

    public void Apply(bool flash)
    {
        bool visible = revealedWithoutGlitch || (mode == RevealMode.VisibleOnlyInFlash ? flash : !flash);

        foreach (var r in realObjectRenderers) if (r) r.enabled = visible && !parryGlitchActive;
        foreach (var r in realLights) if (r) r.enabled = visible;
        if (flash || revealedWithoutGlitch || parryGlitchActive) SetGlitch(0f);
    }

    public void SetRevealedWithoutGlitch(bool reveal)
    {
        revealedWithoutGlitch = reveal;
        Apply(FlashActive);
    }

    public void SetParryGlitch(bool active)
    {
        if (parryGlitchActive == active) return;
        parryGlitchActive = active;
        Apply(FlashActive);
    }

    // 0 = no glitch, 1 = strongest
    public void SetGlitch(float intensity)
    {
        if (parryGlitchActive) intensity = 1f;
        else if (revealedWithoutGlitch) intensity = 0f;

        foreach (var g in glitchOverRealObjects)
        {
            if (!g) continue;
            g.enabled = intensity > 0.01f;
            g.material.SetFloat("_Intensity", intensity);
        }
    }
}