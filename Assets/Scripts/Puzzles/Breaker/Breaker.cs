using UnityEngine;

public class Breaker : Lever
{
    public bool breakerOn;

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

    public override bool CanInteract(GameObject interactor) => !breakerOn && base.CanInteract(interactor);
}