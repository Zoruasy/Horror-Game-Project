using UnityEngine;

public class WeaponPickup : Item
{
    [SerializeField] bool resetOnSceneReload;

    public override bool PersistsAcrossSceneLoads => !resetOnSceneReload;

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
