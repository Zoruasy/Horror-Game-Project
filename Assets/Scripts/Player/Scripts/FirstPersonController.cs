using System;
using Ami.BroAudio;
using TMPro;
using UnityEngine.UI;

namespace CharacterController
{
    using UnityEngine;
    using UnityEngine.InputSystem;
    using System.Collections;
    
    
    
    using UnityEngine.Rendering;

    public partial class FirstPersonController : MonoBehaviour
    {
        [Header("Settings")] public float walkSpeed = 3f;
        public float sprintSpeed = 5f;

        [Header("Stamina Reference")]
        public PlayerStamina staminaSystem;
        public bool CanSprint => staminaSystem != null && staminaSystem.CanSprint;
        public bool IsSprinting => input != null && input.sprint && input.moveInput.y > 0f && CanSprint;
        public float crouchSpeed = 1.5f;
        public float jumpSpeed = 4f;
        public float gravity = 9.81f;
        public float slideDuration = 0.7f;
        public float slideSpeed = 6f;
        public float mouseSensitivity = 2f;
        public float strafeTiltAmount = 2f;

        [Header("Attack Settings")]
        public LayerMask attackMask = ~0;
        public float attackRange = 1f;
        public float attackCooldown = 0.5f;
        private float nextAttackTime;
        public float backstabThreshold = 0.3f;
        [Tooltip("VisionTurningSE turn duration when an enemy attacks. Keep it short: the hit lands ~0.8s after the attack starts.")]
        public float faceAttackerDuration = 0.6f;
        private bool caughtControlsLocked;
        private enemyChase pendingParryAttacker;
        private bool parryQueued;
        private bool parryInputReady;
        private static bool parryTutorialCompleted;
        private float parryTutorialHintUntil;
        private float fleeHintUntil;
        private Inventory inventory;
        private WeaponPickup displayedWeapon;
        private GameObject equippedWeaponView;
        private static readonly Vector3 EquippedWeaponPosition = new Vector3(0.19f, -0.15f, 0.52f);
        private static readonly Quaternion EquippedWeaponRotation = Quaternion.Euler(-35f, -20f, 16f);
        private float parryPoseStartedAt = float.NegativeInfinity;
        public bool HasWeapon => inventory && inventory.Has<WeaponPickup>();

        [Header("Parry Settings")] 
        [SerializeField, Min(0f)] private float parryShakeIntensity = 1f;
        [SerializeField, Min(0.01f)] private float parryShakeDuration = 0.16f;
        [SerializeField, Min(0f)] private float parryShakePositionAmplitude = 0.018f;
        [SerializeField, Min(0f)] private float parryShakeRotationAmplitude = 1.6f;
        [SerializeField, Min(0.01f)] private float parryShakeFrequency = 24f;
        [SerializeField, Range(0f, 1f)] private float parryShakeDirectionInfluence = 0.35f;
        [SerializeField] private AnimationCurve parryShakeFadeOut =
            AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        [Header("Parry Audio")]
        [SerializeField] private SoundID successfulParrySound;
        [SerializeField] private SoundID attackGruntSound;
        [SerializeField] private SoundID clothesRufflingSound;

        [Header("Footstep Audio")]
        [Tooltip("Played every step on floors without a FootstepSurface.")]
        [SerializeField] private SoundID footstepSound;
        [Tooltip("Played when landing after being in the air for a bit.")]
        [SerializeField] private SoundID landingSound;
        [Tooltip("Seconds in the air before touching the ground plays the landing sound (so small bumps stay silent).")]
        [SerializeField, Min(0f)] private float minAirTimeForLanding = 0.25f;
        [Tooltip("Footstep volume per movement mode (1 = volume set in BroAudio).")]
        [SerializeField, Range(0f, 2f)] private float crouchFootstepVolume = 0.35f;
        [SerializeField, Range(0f, 2f)] private float walkFootstepVolume = 1f;
        [SerializeField, Range(0f, 2f)] private float sprintFootstepVolume = 1.5f;
        [Tooltip("Meters per step = base + perSpeed * speed. Crouch 1.5 m/s ~ 1.1 m (1.4 steps/s), walk 3 m/s ~ 1.45 m (2 steps/s), sprint 5 m/s ~ 1.95 m (2.6 steps/s).")]
        [SerializeField, Min(0.1f)] private float baseStepLength = 0.7f;
        [SerializeField, Min(0f)] private float stepLengthPerSpeed = 0.25f;
        private float airTime;
        private float strideProgress;
        private bool leftFoot;
        private SnowFootprints snowFootprints;

        [Header("Movement polish")]
        public float groundAcceleration = 50f;
        public float groundDeceleration = 60f;
        [HideInInspector] public Vector3 currentVelocity;

        [Header("Advanced Mechanics")]
        public bool enableSmoothCrouch = true;
        public float crouchTransitionSpeed = 10f;
        public bool enableSlopeSliding = true;
        public float slideUphillFriction = 3f;
        public float slideSteerControl = 4f;

        [Header("References")]
        public Transform playerCamera;
        public Transform cameraParent;
        [SerializeField] private ScreenShake screenShake;
        public Transform groundCheck;
        public LayerMask groundMask; // ceiling
        public TMP_Text WeaponAvailableUIText;
        [Tooltip("Shown while an enemy attacks and the player has a weapon to parry with.")]
        public TMP_Text parryPromptText;

        [Header("Headbob Settings")]
        public float walkingBobSpeed = 10f;
        public float sprintingBobSpeed = 16f;

        public float walkingBobIntensity = 0.05f;
        public float sprintingBobIntensity = 0.08f;

        [HideInInspector] public CharacterController characterController;
        [HideInInspector] public IInputManager input;
        [HideInInspector] public Vector3 moveDirection;
        [HideInInspector] public bool isGrounded;


        private PlayerBaseState currentState;
        private PlayerStateFactory states;
        private bool hasGroundedState;
        private float xRotation = 0f;
        private float currentTilt;
        private float tiltVelocity;

        public PlayerBaseState CurrentState { get => currentState; set => currentState = value; }

        [Header("Visual Settings")]
        public float normalFov = 60f;
        public float sprintFov = 75f;
        public float slideFovBoost = 5f;
        public float fovChangeSpeed = 8f;
        public float bobAmount = 0.03f;
        public float bobSpeed = 12f;
        public float recoilReturnSpeed = 5f;

        [HideInInspector] public Camera cam;
        [HideInInspector] public float targetFov;
        [HideInInspector] public float currentBobIntensity;
        [HideInInspector] public float currentBobSpeed;
        [HideInInspector] public float targetTilt;

        private float bobTimer;
        private float fovVelocity;
        private float originalCamY;
        private float visionZoomAmount;
        private bool controlsLocked;
        private bool movementLocked;
        private VisionTurningSE visionTurning;
        private PlayerInteractor interactor;

        [Header("Height Settings")]
        public float standingCameraHeight = 1.75f;
        public float crouchingCameraHeight = 1f;
        public float crouchingCharacterControllerHeight = 1f;
        [HideInInspector] public float standingCharacterControllerHeight = 1.8f;
        [HideInInspector] public Vector3 standingCharacterControllerCenter = new Vector3(0, 0.9f, 0);
        [HideInInspector] public float targetCameraY;

        [Header("Detection Points")]
        [Tooltip("Parent object whose children are the body points the enemies look for. Auto-found as a child named 'DetectionPoints' if left empty.")]
        public Transform detectionPoints;
        [Tooltip("The local y of every detection point gets multiplied by this while crouching (or sliding), so the points follow the lower body.")]
        [Range(0f, 1f)] public float crouchDetectionPointsHeightMultiplier = 0.4f;
        private Transform[] detectionPointChildren;
        private float[] detectionPointStandingY;
        private float currentDetectionPointsMultiplier = 1f;

        // cooldown for ledge checks / climbs
        [HideInInspector] public float currentLedgeCooldown;

        [Header("Ledge Settings")]
        public LayerMask ledgeLayer;
        public float ledgeDetectionDistance = 1f;
        public float climbDuration = 0.6f;
        public float climbHeightArc = 0.4f;
        public float climbTiltAmount = -7f;


        [Header("Visual Preferences")]
        public bool useFovKick = true;
        public bool useHeadBob = true;
        public bool useCameraTilt = true;
        public bool useClimbTilt = true;

        [Header("Debug")]
        public bool currentStateDebug = true;

        public enemyChase enemy; 

        void OnGUI()
        {
            if (currentState != null && Application.isEditor && currentStateDebug)
                GUILayout.Label("Current State: " + currentState.GetType().Name);
        }

        private void Awake()
        {
            visionTurning = GetComponent<VisionTurningSE>();
            if (visionTurning == null)
                visionTurning = gameObject.AddComponent<VisionTurningSE>();
            if (parryPromptText) parryPromptText.rectTransform.sizeDelta = new Vector2(560f, 90f);
            ShowParryPrompt(false);
            interactor = GetComponent<PlayerInteractor>();
            cam = playerCamera.GetComponent<Camera>();
            if (screenShake == null)
                screenShake = playerCamera.GetComponentInParent<ScreenShake>();

            targetFov = normalFov;
            targetCameraY = standingCameraHeight;
            originalCamY = standingCameraHeight;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            characterController = GetComponent<CharacterController>();
            inventory = GetComponent<Inventory>();
            standingCharacterControllerHeight = characterController.height;
            standingCharacterControllerCenter = characterController.center;

            snowFootprints = GetComponent<SnowFootprints>();
            if (snowFootprints)
                snowFootprints.useAnimationEvents = true; // steps are timed here, so sound and footprint match

            if (staminaSystem == null)
                staminaSystem = GetComponent<PlayerStamina>();

            CacheDetectionPoints();

            input = GetComponent<IInputManager>();
            if (input == null)
            {
                var fallback = GetComponent<InputManager>();
                if (fallback != null)
                    input = fallback;
            }
            

        
            states = new PlayerStateFactory(this);

            currentState = states.Grounded();
            currentState?.EnterState();
            RefreshEquippedWeapon();

            if ((Application.isEditor || Debug.isDebugBuild) && !TryGetComponent<GodModeHotkeys>(out _))
                gameObject.AddComponent<GodModeHotkeys>();
        }

        private void Update()
        {

            if (caughtControlsLocked) return;

            UpdateDetectionPointsHeight();

            bool pressedParry = TryQueueParry();
            RefreshParryHud();

            if (controlsLocked || HasPendingEnemyAttack || pressedParry)
            {
                UpdateVisuals();
                return;
            }

            if (movementLocked)
            {
                HandleRotation();
                UpdateVisuals();
                return;
            }

            if (input != null && input.climbing)
            {
                Debug.Log("Interact was pressed!");

                if (CheckLedge(out Vector3 climbPos))
                {
                    Debug.Log("Climbable found!");
                }
                else
                {
                    Debug.Log("No climbable ledge found!");
                }
            }
            if (currentLedgeCooldown > 0)
                currentLedgeCooldown -= Time.deltaTime;

            bool wasGrounded = isGrounded;
            isGrounded = characterController.isGrounded || Physics.CheckSphere(groundCheck.position, characterController.radius * 0.9f, groundMask, QueryTriggerInteraction.Ignore);
            bool justLanded = hasGroundedState && !wasGrounded && isGrounded;
            hasGroundedState = true;

            if (staminaSystem != null)
                staminaSystem.Tick(input != null && input.sprint && input.moveInput.y > 0f);

            if (currentState != null)
                currentState.UpdateState();

            PlayFootsteps();


            HandleRotation();
            UpdateVisuals();

            bool primaryClick = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (primaryClick && interactor && interactor.TryConsumePrimaryClick())
                return;

            if (input != null && input.attack)
                Attack();

        }


        private void CacheDetectionPoints() //remembers the standing height of every detection point
        {
            if (detectionPoints == null)
                detectionPoints = transform.Find("DetectionPoints");

            if (detectionPoints == null)
            {
                Debug.LogWarning("No 'DetectionPoints' object found on the player, detection points won't lower while crouching.", this);
                return;
            }

            int count = detectionPoints.childCount;
            detectionPointChildren = new Transform[count];
            detectionPointStandingY = new float[count];
            for (int i = 0; i < count; i++)
            {
                detectionPointChildren[i] = detectionPoints.GetChild(i);
                detectionPointStandingY[i] = detectionPointChildren[i].localPosition.y;
            }
        }

        private void UpdateDetectionPointsHeight() //lowers the detection points while crouching, back to normal when standing
        {
            if (detectionPointChildren == null)
                return;

            bool isLow = currentState is PlayerCrouchingState || currentState is PlayerSlidingState;
            float targetMultiplier = isLow ? crouchDetectionPointsHeightMultiplier : 1f;

            //same smoothing as the camera height, so the points move along with the view
            currentDetectionPointsMultiplier = enableSmoothCrouch
                ? Mathf.Lerp(currentDetectionPointsMultiplier, targetMultiplier, Time.deltaTime * 8f)
                : targetMultiplier;

            for (int i = 0; i < detectionPointChildren.Length; i++)
            {
                Transform point = detectionPointChildren[i];
                if (point == null) continue;

                Vector3 localPosition = point.localPosition;
                localPosition.y = detectionPointStandingY[i] * currentDetectionPointsMultiplier;
                point.localPosition = localPosition;
            }
        }

        private void HandleRotation()
        {
            if (visionTurning != null && visionTurning.IsTurning)
                return;

            if (input == null) return;

            float sensitivity = mouseSensitivity * GameSettings.MouseSensitivity;
            float mouseX = input.lookInput.x * sensitivity;
            float mouseY = input.lookInput.y * sensitivity;

            transform.Rotate(Vector3.up * mouseX);

            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, -90f, 90f);

            float strafeTilt = useCameraTilt ? (-input.moveInput.x * strafeTiltAmount) : 0;
            float combinedTargetTilt = (useCameraTilt ? targetTilt : 0) + strafeTilt;

            currentTilt = Mathf.SmoothDamp(currentTilt, combinedTargetTilt, ref tiltVelocity, 0.1f);
            playerCamera.localRotation = Quaternion.Euler(xRotation, 0, currentTilt);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetParryTutorialForNewSession() => parryTutorialCompleted = false;

        public bool NeedsParryTutorialTime => HasWeapon && !parryTutorialCompleted;

        private bool HasPendingEnemyAttack => pendingParryAttacker && pendingParryAttacker.isActiveAndEnabled;

        public bool TryBeginEnemyAttack(enemyChase attacker)
        {
            if (caughtControlsLocked || HasPendingEnemyAttack)
                return false;

            pendingParryAttacker = attacker;
            fleeHintUntil = 0f;
            parryInputReady = false;
            parryQueued = false;
            RefreshParryHud();
            if (Debug.isDebugBuild)
                Debug.Log($"[Parry] Attack started by {attacker.name}. Dagger equipped: {HasWeapon}. Tutorial: {NeedsParryTutorialTime}.", this);
            return true;
        }

        public void OpenParryInput(enemyChase attacker)
        {
            if (pendingParryAttacker != attacker) return;
            parryInputReady = true;
            RefreshParryHud();
        }

        public bool IsWaitingForTutorialParry(enemyChase attacker) =>
            isActiveAndEnabled && pendingParryAttacker == attacker && CanQueueParry;

        public void FaceAttacker(enemyChase attacker)
        {
            if (pendingParryAttacker == attacker)
                visionTurning.TurnTo(attacker.transform.position, faceAttackerDuration, adjustPitch: false, zoomMultiplier: 0.4f);
        }

        public void SetPitchFromExternal(float pitch)
        {
            xRotation = pitch;
        }

        public void SetVisionZoom(float amount)
        {
            visionZoomAmount = Mathf.Max(0f, amount);
        }

        public void SetCaughtControlsLocked(bool locked)
        {
            caughtControlsLocked = locked;
            if (locked)
            {
                visionTurning.EndTurnNow();
                currentVelocity = Vector3.zero;
                moveDirection = Vector3.zero;
                ShowParryPrompt(false);
            }

            SetControlsLocked(locked);
            if (interactor) interactor.SetControlsLocked(locked);
        }

        public void SetControlsLocked(bool locked)
        {
            controlsLocked = locked;
        }

        private void RefreshParryHud()
        {
            if (!parryPromptText) return;

            string message = null;
            if (HasPendingEnemyAttack && HasWeapon)
            {
                if (!parryTutorialCompleted && !parryInputReady)
                    message = "<color=#57C9FF><b>WAIT</b></color>";
            }
            else if (HasWeapon && Time.time < fleeHintUntil)
            {
                message = "<color=#72FF87><b>Parry successful!</b></color>\nRun away while the enemy is stunned!";
            }
            else if (HasWeapon && !parryTutorialCompleted && Time.unscaledTime < parryTutorialHintUntil)
            {
                message = "Dagger equipped\nPress [LMB] when the signal turns yellow";
            }

            if (message != null && parryPromptText.text != message)
                parryPromptText.text = message;
            ShowParryPrompt(message != null);
        }

        private void ShowParryPrompt(bool show)
        {
            if (parryPromptText && parryPromptText.gameObject.activeSelf != show)
                parryPromptText.gameObject.SetActive(show);
        }

        public void SetMovementLocked(bool locked)
        {
            movementLocked = locked;
        }

        public void UpdateVisuals()
        {
            UpdateParryWeaponPose();

            if (!useFovKick)
            {
                targetFov = normalFov;
            }
            cam.fieldOfView = Mathf.SmoothDamp(
                cam.fieldOfView,
                Mathf.Max(1f, targetFov - visionZoomAmount),
                ref fovVelocity,
                1f / fovChangeSpeed);


            originalCamY = Mathf.Lerp(originalCamY, targetCameraY, Time.deltaTime * 8f);

            float targetBobOffset = 0f;
            if (!controlsLocked && !movementLocked && useHeadBob &&
                characterController.velocity.magnitude > 0.1f && isGrounded)
            {
                bobTimer += Time.deltaTime * currentBobSpeed;
                targetBobOffset = Mathf.Sin(bobTimer) * currentBobIntensity;
            }
            else if (controlsLocked || movementLocked)
            {
                bobTimer = 0f;
            }
            else
            {
                bobTimer = Mathf.Lerp(bobTimer, 0, Time.deltaTime * 10f);
            }


            float desiredY = originalCamY + targetBobOffset;

            
            float smoothedY = Mathf.Lerp(cameraParent.localPosition.y, desiredY, Time.deltaTime * 15f);

            cameraParent.localPosition = new Vector3(cameraParent.localPosition.x, smoothedY, cameraParent.localPosition.z);
        }

        public void TriggerCameraShake(float intensity, float duration, Vector3 direction = default)
        {
            if (screenShake == null)
            {
                Debug.LogWarning("No ScreenShake component is assigned or found on the player camera hierarchy.", this);
                return;
            }

            screenShake.TriggerShake(
                intensity,
                duration,
                parryShakePositionAmplitude,
                parryShakeRotationAmplitude,
                parryShakeFrequency,
                parryShakeDirectionInfluence,
                parryShakeFadeOut,
                direction);
        }

        public bool HasCeiling()
        {
            float radius = characterController.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (characterController.height - radius);
            float checkDistance = standingCharacterControllerHeight - characterController.height + 0.1f;

            return Physics.SphereCast(origin, radius, Vector3.up, out _, checkDistance, groundMask, QueryTriggerInteraction.Ignore);
        }

        public void Attack()
        {
            if (Time.time < nextAttackTime) return;
            nextAttackTime = Time.time + attackCooldown;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            if (Physics.Raycast(ray, out RaycastHit hit, attackRange, attackMask, QueryTriggerInteraction.Ignore))
            {
                enemyChase enemy = hit.collider.GetComponentInParent<enemyChase>();
                if (enemy != null)
                {

                    Vector3 toPlayer = Vector3.ProjectOnPlane(transform.position - enemy.transform.position, Vector3.up);
                    Vector3 enemyForward = Vector3.ProjectOnPlane(enemy.transform.forward, Vector3.up);
                    float dot = Vector3.Dot(toPlayer.normalized, enemyForward.normalized);
                    bool isBehindEnemy = dot < -backstabThreshold;
                    bool canBackstab = isBehindEnemy && (!enemy.IsPlayerDetected || enemy.IsStaggered);
                    if (HasWeapon && canBackstab)
                    {
                        // Bloed eerst spawnen, voordat de enemy eventueel vernietigd wordt
                        BloodSpatterScript blood = hit.collider.GetComponentInParent<BloodSpatterScript>();
                        if (blood != null)
                            blood.SpawnBlood(hit.point, hit.normal);

                        enemy.KillEnemy();
                        // Keep the dagger available until the player completes their first parry.
                        if (parryTutorialCompleted)
                            inventory.Consume(inventory.Get<WeaponPickup>());
                        RefreshParryHud();
                    }
                    else
                    {
                        Debug.Log("No backstab, dot = " + dot);
                    }
                }
            }

            Debug.DrawRay(ray.origin, ray.direction * attackRange, Color.red, 1f);
        }




        private bool CanQueueParry =>
            HasPendingEnemyAttack && parryInputReady && HasWeapon && !parryQueued;

        private bool TryQueueParry()
        {
            if (!CanQueueParry) return false;

            bool pressed = (input != null && input.attack)
                || (Mouse.current?.leftButton.wasPressedThisFrame ?? false)
                || (Keyboard.current?.enterKey.wasPressedThisFrame ?? false);
            if (!pressed) return false;

            parryQueued = true;
            pendingParryAttacker.SetParryReveal(true);
            parryPoseStartedAt = Time.time;
            if (Debug.isDebugBuild)
                Debug.Log($"[Parry] Input accepted for {pendingParryAttacker.name}.", this);
            PlayPlayerSound(attackGruntSound);
            PlayPlayerSound(clothesRufflingSound);
            return true;
        }

        public void HitByEnemyAttack(enemyChase enemyThatHitsPlayer)
        {
            bool isPendingAttack = pendingParryAttacker == enemyThatHitsPlayer;
            if (!isPendingAttack) return;
            TryQueueParry();
            bool parried = HasWeapon && parryQueued;
            if (Debug.isDebugBuild && !parried)
                Debug.Log($"[Parry] Missed against {enemyThatHitsPlayer.name}. Input queued: {parryQueued}. Dagger equipped: {HasWeapon}.", this);
            pendingParryAttacker = null;
            parryQueued = false;
            ShowParryPrompt(false);

            if (parried)
                triggerParry(enemyThatHitsPlayer);
            else if (GodMode.Protects(this))
            {
                if (Debug.isDebugBuild) Debug.Log("[Parry] Missed hit ignored because God Mode is enabled.", this);
                visionTurning.EndTurnNow();
            }
            else
                enemyThatHitsPlayer.PlayerDies();
        }
        

        private void triggerParry(enemyChase enemyThatHitsPlayer)
        {
            PlayPlayerSound(successfulParrySound);
            TriggerCameraShake(parryShakeIntensity, parryShakeDuration);
            enemyThatHitsPlayer.StaggerByPlayerParry();
            if (!parryTutorialCompleted)
            {
                fleeHintUntil = Time.time + enemyThatHitsPlayer.StaggerDuration;
                parryTutorialCompleted = true;
            }
            RefreshParryHud();
            if (Debug.isDebugBuild)
                Debug.Log($"[Parry] Success. {enemyThatHitsPlayer.name} was staggered.", this);
            visionTurning.EndTurnNow();
        }

        private void PlayPlayerSound(SoundID sound) => BroAudio.Play(sound);

        private void PlayFootsteps()
        {
            if (!isGrounded)
            {
                airTime += Time.deltaTime;
                return;
            }

            if (airTime >= minAirTimeForLanding)
            {
                FootstepSurface surface = SurfaceBelow();
                PlayIfValid(surface && surface.landing.IsValid() ? surface.landing : landingSound);
                strideProgress = 0f;
            }
            airTime = 0f;

            if (currentState is PlayerSlidingState)
                return;

            Vector3 velocity = characterController.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            strideProgress += speed * Time.deltaTime;
            if (strideProgress < baseStepLength + stepLengthPerSpeed * speed)
                return;

            strideProgress = 0f;
            leftFoot = !leftFoot;
            PlayFootstep();
            if (snowFootprints)
                snowFootprints.Footstep(leftFoot ? "Left" : "Right");
        }

        private void PlayFootstep()
        {
            FootstepSurface floor = SurfaceBelow();
            SoundID sound = floor && floor.footstep.IsValid() ? floor.footstep : footstepSound;
            if (!sound.IsValid()) return;

            float volume = currentState is PlayerCrouchingState ? crouchFootstepVolume
                : IsSprinting ? sprintFootstepVolume
                : walkFootstepVolume;
            BroAudio.Play(sound).SetVolume(volume);
        }

        private FootstepSurface SurfaceBelow()
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.collider.GetComponentInParent<FootstepSurface>()
                : null;
        }

        private static void PlayIfValid(SoundID sound)
        {
            if (sound.IsValid()) BroAudio.Play(sound);
        }
        
        
        
        public void PickUpWeapon(){}
        private void OnEnable()
        {
            if (inventory) inventory.Changed += RefreshEquippedWeapon;
            RefreshEquippedWeapon();
        }

        private void OnDisable()
        {
            if (inventory) inventory.Changed -= RefreshEquippedWeapon;
            if (equippedWeaponView) equippedWeaponView.SetActive(false);
        }

        private void RefreshEquippedWeapon()
        {
            WeaponPickup weapon = inventory ? inventory.Get<WeaponPickup>() : null;
            if (weapon != displayedWeapon)
            {
                if (equippedWeaponView)
                {
                    equippedWeaponView.SetActive(false);
                    Destroy(equippedWeaponView);
                }

                displayedWeapon = weapon;
                if (weapon && !parryTutorialCompleted)
                    parryTutorialHintUntil = Time.unscaledTime + 6f;
                equippedWeaponView = weapon && playerCamera ? CreateEquippedWeaponView(weapon) : null;
            }

            if (equippedWeaponView) equippedWeaponView.SetActive(isActiveAndEnabled);
            if (WeaponAvailableUIText != null)
            {
                WeaponAvailableUIText.text = HasWeapon ? "Weapon: Equipped" : "Weapon: Not Equipped";
            }
        }

        private void UpdateParryWeaponPose()
        {
            if (!equippedWeaponView || float.IsNegativeInfinity(parryPoseStartedAt)) return;

            const float raiseDuration = 0.08f;
            const float returnDuration = 0.22f;
            float elapsed = Time.time - parryPoseStartedAt;
            float amount = elapsed < raiseDuration
                ? Mathf.SmoothStep(0f, 1f, elapsed / raiseDuration)
                : Mathf.SmoothStep(1f, 0f, (elapsed - raiseDuration) / returnDuration);

            Transform weaponPose = equippedWeaponView.transform;
            weaponPose.localPosition = EquippedWeaponPosition + new Vector3(-0.09f, 0.08f, -0.03f) * amount;
            Quaternion guardRotation = Quaternion.Euler(-62f, -52f, 62f);
            weaponPose.localRotation = Quaternion.Slerp(EquippedWeaponRotation, guardRotation, amount);

            if (elapsed >= raiseDuration + returnDuration)
                parryPoseStartedAt = float.NegativeInfinity;
        }

        private GameObject CreateEquippedWeaponView(WeaponPickup weapon)
        {
            var view = new GameObject("Equipped Dagger");
            view.transform.SetParent(playerCamera, false);
            view.transform.localPosition = EquippedWeaponPosition;
            view.transform.localRotation = EquippedWeaponRotation;
            view.transform.localScale = Vector3.one * 0.12f;

            foreach (MeshRenderer source in weapon.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!source.enabled || !source.TryGetComponent(out MeshFilter mesh) || !mesh.sharedMesh)
                    continue;

                var part = new GameObject(source.name);
                part.layer = playerCamera.gameObject.layer;
                part.transform.SetParent(view.transform, false);

                Matrix4x4 relativePose = weapon.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
                part.transform.localPosition = relativePose.GetColumn(3);
                part.transform.localRotation = relativePose.rotation;
                part.transform.localScale = relativePose.lossyScale;

                part.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            return view;
        }

        public bool CheckLedge(out Vector3 climbPosition)
        {
            climbPosition = Vector3.zero;

            if (currentLedgeCooldown > 0f)
                return false;

            float radius = characterController.radius;

            Vector3 wallOrigin =
                transform.position + Vector3.up * 1.5f;

            if (!Physics.Raycast(
                wallOrigin,
                transform.forward,
                out RaycastHit wallHit,
                ledgeDetectionDistance,
                ~0,
                QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            
            if (!wallHit.collider.CompareTag("Climbable"))
                return false;


            Vector3 topOrigin =
                wallHit.point
                + transform.forward * (radius + 0.15f)
                + Vector3.up * 1.2f;

            if (!Physics.Raycast(
                topOrigin,
                Vector3.down,
                out RaycastHit topHit,
                2f,
                ~0,
                QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            // Only climb on the same collider
            if (topHit.collider != wallHit.collider)
                return false;


            if (Vector3.Angle(topHit.normal, Vector3.up) > 45f)
                return false;

            climbPosition =
                topHit.point
                + transform.forward * (radius + 0.1f);

            return true;

        }




    }
}
