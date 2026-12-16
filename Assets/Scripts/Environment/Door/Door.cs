using System.Collections;
using Ami.BroAudio;
using UnityEngine;

public class Door : Interactable, ILockableDoor
{
    [System.Serializable]
    class Leaf
    {
        public Transform hinge;
        public float openAngle = 90f;
        [HideInInspector] public Quaternion closedRotation;
        [HideInInspector] public Quaternion openRotation;
    }

    [SerializeField] Leaf[] leaves;
    [SerializeField] float degreesPerSecond = 180f;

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
    [SerializeField] SoundID lockedSound;
    [SerializeField] float lockedSoundCooldown = 0.5f;
    const float MoveSoundFadeOut = 0.15f;

    bool locked;
    float lastLockedSoundTime = -999f;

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
            leaf.closedRotation = leaf.hinge.localRotation;
            leaf.openRotation = leaf.closedRotation * Quaternion.Euler(0f, leaf.openAngle, 0f);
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

        SetOpen(!isOpen);
    }
    public override void OnInteractFailed(GameObject interactor) => PlayLockedSound();

    public bool TryOpenWithCode(string code)
    {
        if (lockType != LockType.Code || string.IsNullOrEmpty(requiredCode) || code != requiredCode)
            return false;

        Unlock();
        if (!isOpen) SetOpen(true);
        return true;
    }

    void SetOpen(bool open)
    {
        isOpen = open;
        navBlocker?.SetClosed(!isOpen);
        if (animation != null) StopCoroutine(animation);
        animation = StartCoroutine(RotateAll(isOpen));
        PlayMoveSound(isOpen ? openSound : closeSound);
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
            animation = StartCoroutine(RotateAll(false));   // DoorSlide: MoveAll(false)
            PlayMoveSound(closeSound);
        }
        locked = true;
    }

    public void PlayLockedSound()
    {
        if (Time.time - lastLockedSoundTime < lockedSoundCooldown) return;
        lastLockedSoundTime = Time.time;
        PlaySound(lockedSound);
    }

    //stopped when the door stops (RotateAll): the sound lasts as long as the movement
    void PlayMoveSound(SoundID sound)
    {
        moveSound?.Stop(MoveSoundFadeOut);
        moveSound = PlaySound(sound);
    }

    IAudioPlayer PlaySound(SoundID sound) => sound.IsValid() ? BroAudio.Play(sound, transform.position) : null;

    bool HasKey(GameObject interactor)
    {
        Inventory inventory = interactor.GetComponentInParent<Inventory>();
        return inventory && inventory.Has(requiredKey);
    }

    IEnumerator RotateAll(bool open)
    {
        bool moving = true;
        while (moving)
        {
            moving = false;
            foreach (Leaf leaf in leaves)
            {
                Quaternion target = open ? leaf.openRotation : leaf.closedRotation;
                if (Quaternion.Angle(leaf.hinge.localRotation, target) > 0.01f)
                {
                    leaf.hinge.localRotation = Quaternion.RotateTowards(
                        leaf.hinge.localRotation, target, degreesPerSecond * Time.deltaTime);
                    moving = true;
                }
            }
            yield return null;
        }

        foreach (Leaf leaf in leaves)
            leaf.hinge.localRotation = open ? leaf.openRotation : leaf.closedRotation;

        moveSound?.Stop(MoveSoundFadeOut);
        moveSound = null;
        animation = null;
    }

    public override float GetHoldTime() => requireHold ? holdTime : 0f;
}