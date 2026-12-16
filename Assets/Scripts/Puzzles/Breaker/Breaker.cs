using UnityEngine;

public class Breaker : Lever
{
    public bool breakerOn;

    public override bool KeepActiveWhileInteracting => false;

    protected override void Awake()
    {
        base.Awake();
        Changed += UpdateBreaker;
        UpdateBreaker();
    }

    void OnDestroy()
    {
        Changed -= UpdateBreaker;
    }

    void UpdateBreaker()
    {
        breakerOn = CurrentStep == MaxStep;
        SetInteractionLocked(breakerOn);
    }

    public override void Interact(GameObject interactor)
    {
        if (breakerOn) return;
        SetStep(MaxStep);
    }

    public override void StopInteract(GameObject interactor) { }

    public override bool CanInteract(GameObject interactor) => !breakerOn && base.CanInteract(interactor);
}