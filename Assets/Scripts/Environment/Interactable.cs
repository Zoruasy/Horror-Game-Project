using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    [SerializeField] protected string prompt = "Interact";

    public virtual string GetPrompt(GameObject interactor) => prompt;

    public virtual bool CanInteract(GameObject interactor) => true;

    public virtual bool AcceptsCollider(Collider col) => true;

    public virtual bool ShowHandWhenUnavailable => false;

    public virtual bool KeepActiveWhileInteracting => false;

    public abstract void Interact(GameObject interactor);

    public virtual void StopInteract(GameObject interactor) { }

    public virtual void OnFocus() { }

    public virtual void OnLoseFocus() { }

    public virtual float GetHoldTime() => 0f;

    public virtual void OnInteractFailed(GameObject interactor) { }
}
