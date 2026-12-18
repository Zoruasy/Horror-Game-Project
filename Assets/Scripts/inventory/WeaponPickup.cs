using UnityEngine;

public class WeaponPickup : Item
{
    [SerializeField] bool resetOnSceneReload;
    [Tooltip("Scene loaded right after pickup (e.g. EndScreen at the end of the demo). Empty = none.")]
    [SerializeField] string sceneOnPickup;

    public override bool PersistsAcrossSceneLoads => !resetOnSceneReload;

    public override void Interact(GameObject interactor)
    {
        base.Interact(interactor);
        if (IsPickedUp && !string.IsNullOrEmpty(sceneOnPickup)) MainMenu.Load(sceneOnPickup);
    }

    public override string GetPrompt(GameObject interactor) => "Pick up dagger";

    public void Reveal()
    {
        if (!IsPickedUp)
            gameObject.SetActive(true);
    }

    public override bool CanInteract(GameObject interactor)
    {
        Inventory inventory = interactor.GetComponentInParent<Inventory>();
        return inventory && !inventory.Has<WeaponPickup>();
    }
}
