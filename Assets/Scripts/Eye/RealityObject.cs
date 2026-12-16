using System.Collections;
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
    const float glitchRadius = 10f;
    [SerializeField] private Renderer[] glitchOverRealObjects; // shimmer shown over invisible enemies
    [SerializeField] private bool rotateGlitchRandomly;
    [SerializeField] private float moveGlitchRandomlyDistance;
    private List<Vector3> glitchStartPositions = new List<Vector3>();

    private bool revealedWithoutGlitch;
    private bool revealedByParry;
    private Coroutine glitchRoutine;

    public bool TriggersGlitch => triggersUIGlitch && !revealedWithoutGlitch && !revealedByParry;
    public float GlitchRadius => glitchRadius;

    private void Reset() => realObjectRenderers = GetComponentsInChildren<Renderer>();

    private void OnEnable() { All.Add(this); Apply(FlashActive); }
    private void OnDisable() { All.Remove(this); glitchRoutine = null; }

    void Start()
    {
        foreach (Renderer ren in glitchOverRealObjects)
        {
            glitchStartPositions.Add(ren.transform.position);
        }
    }

    public void Apply(bool flash)
    {
        bool visible = revealedWithoutGlitch || revealedByParry || (mode == RevealMode.VisibleOnlyInFlash ? flash : !flash);

        foreach (var r in realObjectRenderers) if (r) r.enabled = visible;
        foreach (var r in realLights) if (r) r.enabled = visible;
        if (flash || revealedWithoutGlitch || revealedByParry) SetGlitch(0f);
    }

    public void SetRevealedWithoutGlitch(bool reveal)
    {
        revealedWithoutGlitch = reveal;
        Apply(FlashActive);
    }

    public void SetParryReveal(bool active)
    {
        if (revealedByParry == active) return;
        revealedByParry = active;
        Apply(FlashActive);
    }

    // 0 = no glitch, 1 = strongest
    public void SetGlitch(float intensity)
    {
        if (revealedWithoutGlitch || revealedByParry) intensity = 0f;

        foreach (var g in glitchOverRealObjects)
        {
            if (!g) continue;
            g.enabled = intensity > 0.01f;
            g.material.SetFloat("_Intensity", intensity);
        }

        if (intensity > 0.01f)
        {
            if (glitchRoutine == null && rotateGlitchRandomly || moveGlitchRandomlyDistance != 0) glitchRoutine = StartCoroutine(GlitchRoutine());
        }
        else if (glitchRoutine != null)
        {
            StopCoroutine(glitchRoutine);
            glitchRoutine = null;
        }
    }

    private IEnumerator GlitchRoutine()
    {
        while (true)
        {
            if (rotateGlitchRandomly)
                foreach (Renderer r in glitchOverRealObjects)
                    if (r) r.transform.localRotation = Quaternion.Euler(-90, r.transform.localRotation.y, Random.Range(0, 360));
            if (moveGlitchRandomlyDistance != 0)
                for (int i = 0; i < glitchOverRealObjects.Length; i++)
                {
                    Renderer r = glitchOverRealObjects[i];
                    if (r) r.transform.position = glitchStartPositions[i] + new Vector3(
                        Random.Range(-moveGlitchRandomlyDistance, moveGlitchRandomlyDistance),
                        Random.Range(-moveGlitchRandomlyDistance, moveGlitchRandomlyDistance),
                        Random.Range(-moveGlitchRandomlyDistance, moveGlitchRandomlyDistance));
                }

            yield return new WaitForSeconds(0.5f);
        }
    }
}