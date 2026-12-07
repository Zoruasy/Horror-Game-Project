using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class EyeController : MonoBehaviour
{
    [Header("Eye always in")]
    [SerializeField] private bool defaultEyeIn = true;

    [Header("Vision duration")]
    [SerializeField] private float switchDuration = 3f;

    [Header("Vision Cooldown")]
    [SerializeField] private float cooldownMultiplier = 2f;

    private bool visionActive;
    public event Action<EyeController> OnVisionActivate;

    public bool EyeIn => visionActive ? !defaultEyeIn : defaultEyeIn;
    public bool VisionActive => visionActive;
    public bool IsOnCooldown { get; private set; }
    public bool CanActivate => switchRoutine == null && !IsOnCooldown;

    public float SwitchDuration => switchDuration;
    public float CooldownDuration => switchDuration * cooldownMultiplier;
    public float VisionTimeLeft { get; private set; }
    public float CooldownTimeLeft { get; private set; }

    public event Action<bool> OnEyeToggled;

    private Coroutine switchRoutine;
    private InputAction eyeAction;

    private void Update()
    {
        eyeAction ??= InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Eye") : null;
        if (CanActivate && eyeAction != null && eyeAction.WasPressedThisFrame())
        {
            switchRoutine = StartCoroutine(TemporarySwitch());
        }
    }

    private IEnumerator TemporarySwitch()
    {
        SetVision(true);
        VisionTimeLeft = SwitchDuration;
        while (VisionTimeLeft > 0f)
        {
            VisionTimeLeft -= Time.deltaTime;
            yield return null;
        }
        VisionTimeLeft = 0f;

        SetVision(false);
        IsOnCooldown = true;
        switchRoutine = null;

        CooldownTimeLeft = CooldownDuration;
        while (CooldownTimeLeft > 0f)
        {
            CooldownTimeLeft -= Time.deltaTime;
            yield return null;
        }
        CooldownTimeLeft = 0f;
        IsOnCooldown = false;
    }

    private void SetVision(bool active)
    {
        visionActive = active;
        if (active)
            OnVisionActivate?.Invoke(this);
        Debug.Log("Eye is in: " + EyeIn);
        OnEyeToggled?.Invoke(EyeIn);
    }
}