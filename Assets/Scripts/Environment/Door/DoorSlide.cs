using System.Collections;
using Ami.BroAudio;
using UnityEngine;

public class DoorSlide : Interactable, ILockableDoor
{
    [System.Serializable]
    class Leaf
    {
        public Transform hinge;
        public Vector3 openMove = new(1.2f, 0, 0);
        [HideInInspector] public Vector3 closedPosition;
        [HideInInspector] public Vector3 openPosition;
    }

    [SerializeField] Leaf[] leaves;
    [SerializeField] float metersPerSecond = 10f;

    [Header("Hold")]
    [SerializeField] bool requireHold;
    [SerializeField] float holdTime = 3.0f;

    [Header("Lock")]
    [SerializeField] LockType lockType = LockType.None;
    [SerializeField] string requiredCode = "1234"; //only for codelocks
    [SerializeField] Key requiredKey; //only for item locks
    [SerializeField] string lockedPrompt = "locked";

    [Header("Audio")]
    [SerializeField] SoundID openSound;
    [SerializeField] SoundID closeSound;
    const float MoveSoundFadeOut = 0.15f;

    bool locked;

    public string RequiredCode => requiredCode;
    public bool IsLocked => locked;

    bool isOpen;
    new Coroutine animation;
    IAudioPlayer moveSound;
    DoorNavBlocker navBlocker;

    void Awake()
    {
        locked = lockType != LockType.None;

        if (leaves == null || leaves.Length == 0)
            leaves = new[] { new Leaf { hinge = transform } };

        foreach (Leaf leaf in leaves)
        {
            if (!leaf.hinge) leaf.hinge = transform;
            leaf.closedPosition = leaf.hinge.localPosition;
            leaf.openPosition = leaf.closedPosition + leaf.openMove;
        }
    }

    void Start()
    {
        // in Start so ProBuilder has built the leaf meshes
        navBlocker = new DoorNavBlocker(System.Array.ConvertAll(leaves, l => l.hinge));
        navBlocker.SetClosed(!isOpen);
    }

    public override string GetPrompt(GameObject interactor)
    {
        if (locked)
        {
            return lockType == LockType.Item && HasKey(interactor) ? "unlock" : lockedPrompt;
        }
        return isOpen ? "close" : "open";
    }

    public override bool CanInteract(GameObject interactor) => !locked || (lockType == LockType.Item && HasKey(interactor));

    public override bool AcceptsCollider(Collider col) => System.Array.Exists(leaves, l => col.transform.IsChildOf(l.hinge));

    public override void Interact(GameObject interactor)
    {
        if (locked)
        {
            // Codelocked doors can only be opened via code lock
            if (lockType != LockType.Item || !HasKey(interactor)) return;
            interactor.GetComponentInParent<Inventory>().Consume(requiredKey);
            locked = false;
        }

        isOpen = !isOpen;
        navBlocker?.SetClosed(!isOpen);
        if (animation != null) StopCoroutine(animation);
        animation = StartCoroutine(MoveAll(isOpen));
        PlaySound(isOpen ? openSound : closeSound);
    }

    public void Unlock() => locked = false;
    public void Lock() => locked = true;

    public void CloseAndLock()
    {
        if (isOpen)
        {
            isOpen = false;
            navBlocker?.SetClosed(true);
            if (animation != null) StopCoroutine(animation);
            animation = StartCoroutine(MoveAll(false));
            PlaySound(closeSound);
        }
        locked = true;
    }

    //stopped when the door stops (MoveAll): the sound lasts as long as the movement
    void PlaySound(SoundID sound)
    {
        moveSound?.Stop(MoveSoundFadeOut);
        moveSound = sound.IsValid() ? BroAudio.Play(sound, transform.position) : null;
    }

    bool HasKey(GameObject interactor)
    {
        Inventory inventory = interactor.GetComponentInParent<Inventory>();
        return inventory && inventory.Has(requiredKey);
    }

    IEnumerator MoveAll(bool open)
    {
        bool moving = true;
        while (moving)
        {
            moving = false;
            foreach (Leaf leaf in leaves)
            {
                Vector3 target = open ? leaf.openPosition : leaf.closedPosition;
                if (Vector3.Distance(leaf.hinge.localPosition, target) > 0.001f)
                {
                    leaf.hinge.localPosition = Vector3.MoveTowards(
                        leaf.hinge.localPosition, target, metersPerSecond * Time.deltaTime);
                    moving = true;
                }
            }
            yield return null;
        }

        foreach (Leaf leaf in leaves)
            leaf.hinge.localPosition = open ? leaf.openPosition : leaf.closedPosition;

        moveSound?.Stop(MoveSoundFadeOut);
        moveSound = null;
        animation = null;
    }

    public override float GetHoldTime() => requireHold ? holdTime : 0f;
}