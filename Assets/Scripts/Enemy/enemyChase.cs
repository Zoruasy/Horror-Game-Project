using System;
using System.Collections;
using System.Threading;
using Ami.BroAudio;
using CharacterController;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.AI;


public class enemyChase : MonoBehaviour
{
    [Header("Target")]
    public Transform player;
    public Transform eyePoint;
    public FirstPersonController firstPersonController;

    [Header("Vision Light")]
    [SerializeField] private Light visionLight;
    [SerializeField] private Color normalVisionColor = Color.white;
    [SerializeField] private Color spottedVisionColor = Color.yellow;
    [SerializeField] private Color aggroVisionColor = Color.red;

    [Header("Sound Effects")]
    [Tooltip("Loops while the enemy is suspicious (and keeps looping while it is aggro). Slowly fades out when the enemy loses its suspicion. Tick Loop on the entity in the BroAudio Library.")]
    [SerializeField] private SoundID suspiciousLoopSound;
    [Tooltip("Seconds the suspicious loop takes to fade in.")]
    [SerializeField] private float suspiciousLoopFadeInTime = 0.5f;
    [Tooltip("Seconds the suspicious loop takes to fade out after the enemy loses its suspicion.")]
    [SerializeField] private float suspiciousLoopFadeOutTime = 3f;
    [Tooltip("Played once when the enemy becomes aggro, on top of the suspicious loop.")]
    [SerializeField] private SoundID aggroSound;
    [Tooltip("Played once when the enemy loses all aggro/suspicion and goes back to patrolling.")]
    [SerializeField] private SoundID lostSuspicionSound;
    [Tooltip("Played every stride while the enemy walks.")]
    [SerializeField] private SoundID footstepSound;
    [Tooltip("Meters walked between two footsteps.")]
    [SerializeField, Min(0.1f)] private float footstepStride = 1.2f;
    private float footstepProgress;
    [Tooltip("HUD voice line when the player gets caught (optional).")]
    [SerializeField] private SoundID caughtVoiceLine;
    private IAudioPlayer suspiciousLoopPlayer;
    private bool wasAggro = false;
    private bool wasSuspicious = false;

    [Header("Vision Settings")]
    public float viewDistance = 10f;
    [Range(0f, 180f)]
    public float viewAngle = 90f;

    [Header("Detection")]
    public LayerMask playerDetectMask;
    [SerializeField] private float keepSuspicionTimerInit = 2f;
    [Tooltip("Seconds the enemy has to see the whole player (enough detection points) before becoming aggro, when the player is right in front of it (range 0).")]
    [SerializeField] private float timeToAggroAtZeroRange = 0.5f;
    [Tooltip("Seconds the enemy has to see the whole player (enough detection points) before becoming aggro, when the player is at the max view distance.")]
    [SerializeField] private float timeToAggroAtMaxRange = 3f;
    [SerializeField] private float aggroTimerInit = 5f;
    [SerializeField] private float passiveMoveSpeed = 1f;
    [SerializeField] private float alertedMoveSpeed = 3f;

    [Header("Parry")]
    [SerializeField] private float staggerTime = 3f;
    public float StaggerDuration => staggerTime;
    private bool isStaggered;
    private Coroutine staggerCoroutine;

    [Header("Enemy Attack")]
    [SerializeField] private float stoppingDistance = 5f; //so it doesn't get too close to the player OR the patrol points.
    [Tooltip("When not chasing, the enemy still never walks closer to the player than this (so it can't push the player).")]
    [SerializeField] private float personalSpaceDistance = 1.5f;
    [Tooltip("Extra reach on top of the distance where the enemy stops near the player, for the attack cast towards the player's center (used when the player crouches).")]
    [SerializeField] private float attackReachMargin = 0.3f;
    private bool isHoldingNearPlayer = false;
    private Coroutine attackVisualCoroutine;
    private float? timeScaleBeforeParryTutorial;
    [SerializeField] private GameObject enemyAttackVisual;
    [SerializeField] private Transform attackBody;
    [SerializeField] private Transform attackGlitchBody;
    private Pose attackBodyRestPose;
    private Pose attackGlitchRestPose;
    private bool attackBodyPosed;
    private bool isAttacking = false;

    [Header("Ping")]
    [Tooltip("Seconds that the enemy stays at the ping point while suspicious. 0 = immediately back to patrouilleren/post.")]
    [SerializeField] private float suspiciousTimeAfterPing = 3f;
    private bool pingRequested = false;
    private Vector3 pingPosition;
    private bool isPinged = false;
    private float pingSearchTimer = 0f;

    private void StopEnemyMovementForStagger()
    {
        if (navMeshAgent == null)
            return;

        navMeshAgent.ResetPath();
        navMeshAgent.velocity = Vector3.zero;
        navMeshAgent.isStopped = true;
        navMeshAgent.updateRotation = false;
    }

    private void ResumeEnemyMovementAfterStagger()
    {
        if (navMeshAgent == null)
            return;

        navMeshAgent.isStopped = false;
        navMeshAgent.updateRotation = true;
    }
    [Header("Detection Points")]
    [Tooltip("Parent object on the player whose children are the body points. Auto-found as a child of the player named 'DetectionPoints' if left empty.")]
    [SerializeField] private Transform detectionPoints;
    [Tooltip("The enemy has to see at least this many detection points in its view cone to get suspicious or aggro at all. Fewer = it doesn't notice the player. Exception: the player in the vision box is always instant aggro, as long as at least 1 point is in clear line of sight (so not through walls). Once aggro, any visible point keeps the chase going.")]
    [SerializeField] private int pointsNeededForAggro = 4;
    private Transform detectionPointsOwner; //the player the detection points were looked up for


    [Header("Navigation")]
    private NavMeshAgent navMeshAgent;
    [SerializeField] private Transform patrolPoints;
    [SerializeField] private BoxCollider visionBox;

    [Header("Keep Watch")]
    [Tooltip("Instead of patrolling, the enemy stays where it starts, looks in its original direction and slowly turns around 180 degrees every few seconds. It still investigates and chases like normal, and walks back to its post afterwards.")]
    [SerializeField] private bool keepWatch = false;
    [Tooltip("Degrees per second the enemy turns while keeping watch.")]
    [SerializeField] private float watchRotationSpeed = 45f;
    [Tooltip("Seconds the enemy looks in one direction before turning around.")]
    [SerializeField] private float watchTurnInterval = 4f;
    private Vector3 watchPostPosition; //where the enemy started, it returns here after investigating
    private float watchPostYaw; //the direction it looked in at the start
    private bool isKeepingWatch = false; //keep watch logic is running (walking back to the post or standing at it)
    private bool isAtWatchPost = false;
    private float watchCurrentYaw;
    private float watchTargetYaw;
    private float watchTimer;

    private Transform[] patrolPointsArray; //will be filled in start
    private Transform cachedPlayer;
    private Collider[] playerColliders;
    private bool keepsSuspiciousForABit = false;
    float keepSuspicionTimer = 2f;
    float aggroBuildUp = 0f; //0 = not aggro at all, 1 = aggro now
    float aggroTimer = 5f;

    bool isAggro = false;

    private bool heardPlayer = false;
    private Vector3 lastHeardPlayerPosition;

    [Header("Hearing")]
    [Tooltip("Sound only reaches the enemy if there's a walkable route on the navmesh, so it can't hear through closed doors.")]
    [SerializeField] private bool blockHearingThroughClosedDoors = true;
    [Tooltip("How far the player/noise may be from the navmesh for the door check. Further away (e.g. mid-jump) = heard as usual.")]
    [SerializeField] private float hearingNavMeshSearchRadius = 1f;





    //when detected form the sphere, this function is called by the sphere
    public void isHearingPlayer(Transform playerTransform)
    {
        
        Debug.Log("HEARING HEARING HEARING");
        player = playerTransform;

        if (isPinged && CanHear(playerTransform.position))
        {
            isPinged = false; //normal aggro logic takes over
            heardPlayer = true;
            lastHeardPlayerPosition = playerTransform.position;
            return;
        }

        //already investigating (suspicious or aggro)? then ignore new sounds, so it walks to where it
        //first heard/last saw the player instead of tracking the player's live position through walls.
        //once it reaches that spot and calms down, it can hear the player again.
        if (keepsSuspiciousForABit || isAggro)
            return;

        if (!CanHear(playerTransform.position))
            return;

        heardPlayer = true;
        lastHeardPlayerPosition = playerTransform.position;



    }

    //called by the player's ping: the enemy goes aggro towards that position
    public void PingAt(Vector3 position)
    {
        if (isStaggered)
            return;

        pingRequested = true;
        pingPosition = position;
    }

    //called by a noise in the world (e.g. glass shards): the enemy gets suspicious and walks to that spot.
    //unlike isHearingPlayer this also redirects a suspicious enemy, because it's a clear, loud noise.
    //an aggro enemy is already chasing, so it ignores it.
    public void HearNoiseAt(Vector3 noisePosition)
    {
        if (isAggro)
            return;

        if (!CanHear(noisePosition))
            return;

        heardPlayer = true;
        lastHeardPlayerPosition = noisePosition;
    }

    //sound travels along the navmesh,
    //so it goes around walls but not through a closed door. noisePosition should be at floor height.
    private bool CanHear(Vector3 noisePosition)
    {
        if (!blockHearingThroughClosedDoors)
            return true;

        return SoundPropagation.Check(transform.position, noisePosition, hearingNavMeshSearchRadius) != SoundRoute.Blocked;
    }



    void Update()
    {
        TryKillPlayerAtCloseRange();
        PlayAlertSounds();
        PlayFootsteps();

        if (visionLight == null)
            return;

        if (isAggro)
            visionLight.color = aggroVisionColor;
        else if (keepsSuspiciousForABit)
            visionLight.color = spottedVisionColor;
        else
            visionLight.color = normalVisionColor;
    }

    private void StartAttackVisual()
    {
        if (isAttacking || !firstPersonController || !firstPersonController.TryBeginEnemyAttack(this))
            return;

        if (!firstPersonController.HasWeapon)
        {
            firstPersonController.HitByEnemyAttack(this);
            return;
        }

        attackVisualCoroutine = StartCoroutine(AttackVisualSequence());
    }

    private IEnumerator AttackVisualSequence()
    {
        isAttacking = true;
        if (firstPersonController.HasWeapon) SetParryReveal(true);
        bool tutorial = firstPersonController.NeedsParryTutorialTime;
        yield return new WaitForSeconds(0.35f);
        if (tutorial)
        {
            timeScaleBeforeParryTutorial = Time.timeScale;
            Time.timeScale *= 0.35f;
        }
        firstPersonController?.FaceAttacker(this);
        Renderer attackRenderer = enemyAttackVisual ? enemyAttackVisual.GetComponent<Renderer>() : null;
        if (enemyAttackVisual) enemyAttackVisual.SetActive(true);
        if (attackRenderer) attackRenderer.material.color = new Color(0.1f, 0.65f, 1f);
        yield return AnimateAttackWindup(0.55f);
        if (tutorial) yield return new WaitForSeconds(0.55f);

        if (attackRenderer) attackRenderer.material.color = new Color(1f, 0.72f, 0.05f);
        if (firstPersonController) firstPersonController.OpenParryInput(this);

        if (tutorial && firstPersonController)
        {
            Time.timeScale = 0f;
            yield return new WaitUntil(() => !isActiveAndEnabled || !firstPersonController
                || !firstPersonController.IsWaitingForTutorialParry(this));
        }
        else
        {
            yield return new WaitForSeconds(2.2f);
        }
        RestoreParryTutorialTime();
        if (!isActiveAndEnabled) yield break;

        yield return new WaitForSeconds(0.02f);
        firstPersonController?.HitByEnemyAttack(this);
        if (attackRenderer) attackRenderer.material.color = isStaggered ? new Color(0.2f, 1f, 0.25f) : new Color(1f, 0.12f, 0.12f);
        yield return new WaitForSeconds(0.02f);

        if (caughtSequence != null)
        {
            yield return caughtSequence;
        }
        else
        {
            yield return new WaitForSeconds(1.5f);
        }
        if (enemyAttackVisual) enemyAttackVisual.SetActive(false);

        attackVisualCoroutine = null;
        isAttacking = false;
        if (!isStaggered) SetParryReveal(false);




    }

    //suspicious (or aggro) = the suspicious loop plays, becoming aggro = the aggro sting plays once on top of it,
    //calming down completely = the loop slowly fades out and the lost suspicion sound plays once
    private void PlayAlertSounds()
    {
        bool suspiciousNow = keepsSuspiciousForABit && !isAggro;
        bool alertNow = isAggro || keepsSuspiciousForABit;
        bool wasAlert = wasAggro || wasSuspicious;

        if (isAggro && !wasAggro)
        {
            PlayAlertSoundOnce(aggroSound);
        }
        else if (!alertNow && wasAlert) //lost all aggro/suspicion, back to patrolling
        {
            PlayAlertSoundOnce(lostSuspicionSound);
        }

        UpdateSuspiciousLoop(alertNow);

        wasAggro = isAggro;
        wasSuspicious = suspiciousNow;
    }

    //one shot, 3D and following the enemy (BroAudio picks the random clip / pitch set in the Library)
    private void PlayFootsteps()
    {
        if (navMeshAgent == null)
            return;

        footstepProgress += navMeshAgent.velocity.magnitude * Time.deltaTime;
        if (footstepProgress < footstepStride)
            return;

        footstepProgress = 0f;
        if (footstepSound.IsValid())
            BroAudio.Play(footstepSound, transform.position);
    }

    //one shot, played 2D (not in 3D space, like it's at the player) (BroAudio picks the random clip / pitch set in the Library)
    private void PlayAlertSoundOnce(SoundID sound)
    {
        BroAudio.Play(sound);
    }

    //fades the suspicious loop in while the enemy is suspicious/aggro, and slowly out when it calms down
    private void UpdateSuspiciousLoop(bool shouldPlay)
    {
        bool playing = suspiciousLoopPlayer != null && suspiciousLoopPlayer.IsActive;

        if (shouldPlay && !playing)
        {
            suspiciousLoopPlayer = BroAudio.Play(suspiciousLoopSound, suspiciousLoopFadeInTime); //2D, like the alert sounds
        }
        else if (!shouldPlay && playing)
        {
            suspiciousLoopPlayer.Stop(suspiciousLoopFadeOutTime);
            suspiciousLoopPlayer = null;
        }
    }

    private IEnumerator AnimateAttackWindup(float phaseDuration)
    {
        if (!attackBody && !attackGlitchBody)
        {
            yield return new WaitForSeconds(phaseDuration);
            yield break;
        }

        if (attackBody) attackBodyRestPose = new Pose(attackBody.localPosition, attackBody.localRotation);
        if (attackGlitchBody) attackGlitchRestPose = new Pose(attackGlitchBody.localPosition, attackGlitchBody.localRotation);
        attackBodyPosed = true;

        for (float elapsed = 0f; elapsed < phaseDuration && isActiveAndEnabled; elapsed += Time.deltaTime)
        {
            float progress = Mathf.Clamp01(elapsed / phaseDuration);
            float lean = Mathf.Sin(progress * Mathf.PI);
            ApplyAttackWindupPose(attackBody, attackBodyRestPose, lean);
            ApplyAttackWindupPose(attackGlitchBody, attackGlitchRestPose, lean);
            yield return null;
        }

        ResetAttackWindupPose();
    }

    private void ResetAttackWindupPose()
    {
        if (!attackBodyPosed) return;
        attackBodyPosed = false;
        ApplyAttackWindupPose(attackBody, attackBodyRestPose, 0f);
        ApplyAttackWindupPose(attackGlitchBody, attackGlitchRestPose, 0f);
    }

    private static void ApplyAttackWindupPose(Transform body, Pose restPose, float lean)
    {
        if (!body) return;

        body.localPosition = restPose.position + new Vector3(0f, -0.035f, -0.06f) * lean;
        body.localRotation = Quaternion.Euler(-8f * lean, 0f, 0f) * restPose.rotation;
    }

    private void RestoreParryTutorialTime()
    {
        if (timeScaleBeforeParryTutorial is not float previousTimeScale) return;
        Time.timeScale = previousTimeScale;
        timeScaleBeforeParryTutorial = null;
    }

    //the loop follows this enemy, so it must not outlive it
    private void OnDisable()
    {
        ResetAttackWindupPose();
        RestoreParryTutorialTime();
        SetAttackReveal(false);
        SetParryReveal(false);

        if (timeScaleBeforeCaught is float previousTimeScale)
        {
            Time.timeScale = previousTimeScale;
            if (firstPersonController) firstPersonController.SetCaughtControlsLocked(false);
            timeScaleBeforeCaught = null;
        }

        if (suspiciousLoopPlayer != null && suspiciousLoopPlayer.IsActive)
            suspiciousLoopPlayer.Stop();
        suspiciousLoopPlayer = null;
    }

    private void TryKillPlayerAtCloseRange()
    {
        if (player == null || eyePoint == null || isStaggered)
            return;

        const float killRange = 0.5f;
        const float killRayRadius = 0.2f; //thickness of the ray (20 cm)
        int sightMask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer);
        bool didHit = Physics.SphereCast(
            eyePoint.position,
            killRayRadius,
            eyePoint.forward,
            out RaycastHit hit,
            killRange,
            sightMask,
            QueryTriggerInteraction.Ignore);

        DebugRay.DrawSphereCastResult(eyePoint.position, eyePoint.forward, killRayRadius, killRange, didHit, hit);

        //the straight-forward cast goes over the head of a crouched (smaller) player,
        //so also cast towards the center of the player's (shrunken) controller when the player is close and in front
        bool playerInReach = (didHit && isPlayerHit(hit)) || TryAttackCastTowardsPlayer(killRayRadius, sightMask);

        //the thick sphere casts can slip around a corner or past a thin object, so only attack when
        //a plain ray can reach at least 1 detection point (no wall or object in between)
        if (playerInReach && hasClearRayToAnyDetectionPoint())
            StartAttackVisual();
    }

    private bool TryAttackCastTowardsPlayer(float killRayRadius, int sightMask)
    {
        Vector3 toTarget = getPlayerTarget() - eyePoint.position;
        Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
        Vector3 flatForward = new Vector3(eyePoint.forward.x, 0f, eyePoint.forward.z);

        //measured the same way as HoldPositionNearPlayer (enemy pivot -> player pivot, flat), so the enemy
        //can always attack from the spot where it stops walking towards the player
        Vector3 flatToPlayer = player.position - transform.position;
        flatToPlayer.y = 0f;
        float attackReach = Mathf.Max(stoppingDistance, personalSpaceDistance) + attackReachMargin;
        if (flatToPlayer.magnitude > attackReach)
            return false;

        //only when the player is roughly in front of the enemy
        const float maxAttackAngle = 45f;
        if (flatToTarget.sqrMagnitude > 0.0001f && flatForward.sqrMagnitude > 0.0001f &&
            Vector3.Angle(flatForward, flatToTarget) > maxAttackAngle)
            return false;

        float castDistance = toTarget.magnitude;
        bool didHit = Physics.SphereCast(
            eyePoint.position,
            killRayRadius,
            toTarget.normalized,
            out RaycastHit hit,
            castDistance,
            sightMask,
            QueryTriggerInteraction.Ignore);

        DebugRay.DrawSphereCastResult(eyePoint.position, toTarget.normalized, killRayRadius, castDistance, didHit, hit);

        return didHit && isPlayerHit(hit);
    }

    private bool isPlayerHit(RaycastHit hit)
    {
        return (hit.transform == player || hit.transform.IsChildOf(player)) &&
               (playerDetectMask.value & (1 << hit.transform.gameObject.layer)) != 0;
    }

    private Coroutine caughtSequence;
    private float? timeScaleBeforeCaught;

    public void SetParryReveal(bool active)
    {
        if (TryGetComponent(out RealityObject reality))
            reality.SetParryReveal(active);
    }

    private void SetAttackReveal(bool reveal)
    {
        if (TryGetComponent(out RealityObject reality))
            reality.SetRevealedWithoutGlitch(reveal);
    }

    public void PlayerDies()
    {
        if (caughtSequence != null) return;

        if (firstPersonController) firstPersonController.SetCaughtControlsLocked(true);
        timeScaleBeforeCaught = Time.timeScale;
        SetAttackReveal(true);
        if (caughtVoiceLine.IsValid()) NarrativeTrigger.Say(new[] { caughtVoiceLine }, interrupt: true);
        caughtSequence = StartCoroutine(ShowCaughtThenReset());
    }

    private IEnumerator ShowCaughtThenReset() // overlay of getting caught
    {
        yield return new WaitForSecondsRealtime(0.35f);

        var overlay = new GameObject("Caught Overlay", typeof(RectTransform), typeof(Canvas));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        var message = new GameObject("Caught Message", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        message.transform.SetParent(overlay.transform, false);
        var label = message.GetComponent<TMPro.TextMeshProUGUI>();
        label.text = "You got caught.."; // text when you get caught with the enemy
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.fontSize = 42f;
        label.color = Color.white;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(420f, 90f);

        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(2f);

        Time.timeScale = 1f;
        timeScaleBeforeCaught = null;
        SaveSystem.ResetLevel();
        Destroy(overlay);
        caughtSequence = null;
    }

    private void Start()
    {
        findScenePlayer();

        navMeshAgent = GetComponent<NavMeshAgent>();
        navMeshAgent.stoppingDistance = stoppingDistance; //set the stopping distance to the serialized value




        if (visionBox == null)
        {
            BoxCollider[] childBoxColliders = GetComponentsInChildren<BoxCollider>(true);
            foreach (BoxCollider childBoxCollider in childBoxColliders)
            {
                if (childBoxCollider.name == "VisionCube")
                {
                    visionBox = childBoxCollider;
                    break;
                }
            }

            foreach (BoxCollider childBoxCollider in childBoxColliders)
            {
                if (visionBox == null && childBoxCollider.isTrigger)
                {
                    visionBox = childBoxCollider;
                    break;
                }
            }
        }

       

        // CANNOT use GetComponentsInChildren, because that also contains the parent.
        //a keep watch enemy doesn't need patrol points
        patrolPointsArray = patrolPoints != null ? new Transform[patrolPoints.childCount] : new Transform[0];

        watchPostPosition = transform.position;
        watchPostYaw = transform.eulerAngles.y;

        StartCoroutine(enemyMovement());
        keepSuspicionTimer = keepSuspicionTimerInit;
        aggroBuildUp = 0f;
        aggroTimer = aggroTimerInit;
    }



    IEnumerator enemyMovement()
    {
        Vector3 lastSeenPlayerPosition = default;
        bool hasLastSeenPlayerPosition = false;

        int i = 0;
        while (true)
        {
            if (isStaggered)
            {
                yield return null;
                continue;
            }

            yield return null; //run once per frame, so Time.deltaTime matches the time since the last run and the timers stay accurate

            bool hasPatrolPoint = i < patrolPointsArray.Length;
            if (hasPatrolPoint)
                patrolPointsArray[i] = patrolPoints.GetChild(i); //fill the array with the children

            // walk fast when aggro
            if (isAggro)
                navMeshAgent.speed = alertedMoveSpeed;
            else
                navMeshAgent.speed = passiveMoveSpeed;

            int pointsNeeded = getPointsNeededForAggro();
            int visiblePoints = countVisibleDetectionPoints();
            //player in the vision box + at least 1 point in clear line of sight = always instant aggro
            bool seenInVisionBox = isSeenInVisionBox();

            //in the view cone it has to see at least pointsNeededForAggro points to get suspicious or aggro at all
            bool seesEnoughInCone = visiblePoints >= pointsNeeded;
            bool seesPlayer = seesEnoughInCone || seenInVisionBox;

            //already chasing: any visible point is enough to keep tracking the player (it can't lose them just by them half hiding)
            if (isAggro && !seesPlayer)
                seesPlayer = visiblePoints > 0;

            if (seesPlayer)
            {
                isPinged = false;
                pingSearchTimer = 0f;
                aggroTimer = aggroTimerInit;
                lastSeenPlayerPosition = player.position;
                hasLastSeenPlayerPosition = true;
            }


            if (heardPlayer)
            {
                lastSeenPlayerPosition = lastHeardPlayerPosition;
                hasLastSeenPlayerPosition = true;
                heardPlayer = false; //needs this to disable it again
                keepsSuspiciousForABit = true;
                keepSuspicionTimer = keepSuspicionTimerInit;
            }

            if (pingRequested)
            {
                pingRequested = false;
                isPinged = true;
                pingSearchTimer = 0f;
                lastSeenPlayerPosition = pingPosition;
                hasLastSeenPlayerPosition = true;
                isAggro = true;
                aggroBuildUp = 1f;
                aggroTimer = aggroTimerInit;
                keepsSuspiciousForABit = true;
                keepSuspicionTimer = keepSuspicionTimerInit;
                navMeshAgent.speed = alertedMoveSpeed;
            }

            if (keepWatch || (hasPatrolPoint && patrolPointsArray[i] != null)) //just a check
            {
                if ((seesPlayer || keepsSuspiciousForABit) && hasLastSeenPlayerPosition) //sees a player, is suspicious
                {
                    StopKeepingWatch();
                    keepsSuspiciousForABit = true;
                    navMeshAgent.SetDestination(lastSeenPlayerPosition); // walk to the last seen/heard player location

                    if (seesPlayer)//if still spotting the player for a period of time
                    {
                        aggroTimer = aggroTimerInit;

                        //slowly becomes aggro while seeing enough of the player: faster up close, slower far away
                        if (seesEnoughInCone)
                            aggroBuildUp += Time.deltaTime / getTimeToAggro();

                        //player in the vision box with a clear line of sight = INSTANTLY aggro
                        if (seenInVisionBox)
                            aggroBuildUp = 1f;

                        if (aggroBuildUp >= 1f) // IS AGGRO NOW.
                        {
                            isAggro = true;
                            navMeshAgent.speed = alertedMoveSpeed;
                            keepSuspicionTimer = keepSuspicionTimerInit;
                        }
                    }
                    else
                    {
                        //lose suspicion when it has reached the location of the spotted player
                        if (isAggro && isPinged)
                        {
                            //pinged: stay aggro until the spot is reached (the aggro timer doesn't run out on the way)
                            bool arrivedAtPing = !navMeshAgent.pathPending &&
                                                 navMeshAgent.remainingDistance <= navMeshAgent.stoppingDistance;
                            if (arrivedAtPing)
                            {
                                //nobody found: aggro ends, stays suspicious for a bit, then back to normal
                                isPinged = false;
                                isAggro = false;
                                aggroBuildUp = 0f;
                                navMeshAgent.speed = passiveMoveSpeed;
                                pingSearchTimer = suspiciousTimeAfterPing;
                            }
                            keepsSuspiciousForABit = true;
                            keepSuspicionTimer = keepSuspicionTimerInit;
                        }
                        else if (isAggro)
                        {
                            aggroTimer = Mathf.Max(0f, aggroTimer - Time.deltaTime);
                            if (aggroTimer <= 0f)
                            {
                                isAggro = false;
                                navMeshAgent.speed = passiveMoveSpeed;
                            }
                            keepsSuspiciousForABit = true;
                            keepSuspicionTimer = keepSuspicionTimerInit; //reset the sus timer so it stays sus when ending aggro


                        }
                        else if (pingSearchTimer > 0f)
                        {
                            pingSearchTimer -= Time.deltaTime; //looking around at the pinged spot
                            keepsSuspiciousForABit = true;
                        }
                        else if ((navMeshAgent.remainingDistance <= navMeshAgent.stoppingDistance && !navMeshAgent.pathPending) || keepSuspicionTimer <= 0)
                        {
                            keepsSuspiciousForABit = false;
                        }
                        else
                        {
                            keepsSuspiciousForABit = true;
                            keepSuspicionTimer -= Time.deltaTime; //slowly lose suspicion
                        }
                    }
                }
                else
                {
                    isAggro = false;
                    keepSuspicionTimer = keepSuspicionTimerInit;
                    aggroBuildUp = 0f;

                    if (keepWatch)
                    {
                        KeepWatch();
                    }
                    else
                    {
                        StopKeepingWatch(); //in case keep watch was turned off while playing
                        navMeshAgent.SetDestination(patrolPointsArray[i].position);
                    }

                    if (!keepWatch && navMeshAgent.remainingDistance <= navMeshAgent.stoppingDistance && !navMeshAgent.pathPending)
                    {
                        const float patrolPauseDuration = 2f;
                        bool wasUpdatingRotation = navMeshAgent.updateRotation;
                        navMeshAgent.isStopped = true;
                        navMeshAgent.updateRotation = false;

                        Quaternion startRotation = transform.rotation;
                        Quaternion targetRotation = patrolPointsArray[i].rotation;
                        float elapsed = 0f;
                        while (elapsed < patrolPauseDuration)
                        {
                            if (isStaggered)
                            {
                                navMeshAgent.updateRotation = wasUpdatingRotation;
                                navMeshAgent.isStopped = false;
                                yield return null;
                                continue;
                            }

                            elapsed += Time.deltaTime;
                            transform.rotation = Quaternion.Slerp(
                                startRotation,
                                targetRotation,
                                Mathf.Clamp01(elapsed / patrolPauseDuration));
                            yield return null;
                        }

                        transform.rotation = targetRotation;
                        navMeshAgent.updateRotation = wasUpdatingRotation;
                        navMeshAgent.isStopped = false;
                        i++;
                        if (i >= patrolPointsArray.Length)
                        {
                            i = 0; //loop back to the first point
                        }
                    }
                }
            }

            //the NavMeshAgent ignores the player's collider, so check the real distance to the player ourselves
            HoldPositionNearPlayer(isAggro || seesPlayer);
        }
    }

    //keep watch: walk back to the post if needed, then face the original direction and turn 180 degrees every watchTurnInterval seconds.
    //runs once per frame (no waiting inside), so the enemy keeps looking for the player the whole time.
    private void KeepWatch()
    {
        if (!isKeepingWatch)
        {
            isKeepingWatch = true;
            isAtWatchPost = false;
        }

        if (!isAtWatchPost)
        {
            const float arriveDistance = 0.5f;
            navMeshAgent.stoppingDistance = 0.1f; //the normal stopping distance is too far to get back onto the post
            navMeshAgent.updateRotation = true;
            navMeshAgent.SetDestination(watchPostPosition);

            Vector3 toPost = watchPostPosition - transform.position;
            toPost.y = 0f;
            bool arrived = toPost.sqrMagnitude <= arriveDistance * arriveDistance ||
                           (!navMeshAgent.pathPending && navMeshAgent.remainingDistance <= navMeshAgent.stoppingDistance);
            if (!arrived)
                return;

            //at the post: first turn (the short way) back to the original direction
            isAtWatchPost = true;
            navMeshAgent.ResetPath();
            watchCurrentYaw = transform.eulerAngles.y;
            watchTargetYaw = watchCurrentYaw + Mathf.DeltaAngle(watchCurrentYaw, watchPostYaw);
            watchTimer = watchTurnInterval;
        }

        navMeshAgent.updateRotation = false; //we rotate the enemy ourselves while standing at the post

        if (!Mathf.Approximately(watchCurrentYaw, watchTargetYaw))
        {
            //turning
            watchCurrentYaw = Mathf.MoveTowards(watchCurrentYaw, watchTargetYaw, watchRotationSpeed * Time.deltaTime);
            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(euler.x, watchCurrentYaw, euler.z);
            return;
        }

        //looking: wait, then turn around (always the same way, so it doesn't look like it hesitates)
        watchTimer -= Time.deltaTime;
        if (watchTimer <= 0f)
        {
            watchTargetYaw += 180f;
            watchTimer = watchTurnInterval;
        }
    }

    //gives the NavMeshAgent its normal settings back when the enemy leaves its post (to investigate, chase or patrol)
    private void StopKeepingWatch()
    {
        if (!isKeepingWatch)
            return;

        isKeepingWatch = false;
        isAtWatchPost = false;
        navMeshAgent.stoppingDistance = stoppingDistance;
        navMeshAgent.updateRotation = true;
    }

    //how many seconds of seeing the whole player it takes to become aggro: timeToAggroAtZeroRange up close, timeToAggroAtMaxRange at the view distance
    private float getTimeToAggro()
    {
        float distance = Vector3.Distance(eyePoint.position, getPlayerTarget());
        float t = viewDistance > 0f ? Mathf.Clamp01(distance / viewDistance) : 1f;
        return Mathf.Max(0.01f, Mathf.Lerp(timeToAggroAtZeroRange, timeToAggroAtMaxRange, t)); //never 0, to avoid dividing by 0
    }

    //stops the enemy when it's close enough to the player, so it never walks into (and pushes) the player
    private void HoldPositionNearPlayer(bool isChasing)
    {
        if (player == null)
            return;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distanceToPlayer = toPlayer.magnitude;

        //while chasing: stop at the stopping distance. otherwise (patrolling/searching): only stop when it would bump into the player
        float holdDistance = isChasing ? stoppingDistance : personalSpaceDistance;
        bool shouldHold = distanceToPlayer <= holdDistance;

        if (shouldHold)
        {
            navMeshAgent.isStopped = true;
            navMeshAgent.velocity = Vector3.zero; //stop instantly instead of sliding into the player
            isHoldingNearPlayer = true;

            //the agent doesn't rotate while stopped, so keep facing the player manually
            if (isChasing && toPlayer.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(toPlayer),
                    navMeshAgent.angularSpeed * Time.deltaTime);
            }
        }
        else if (isHoldingNearPlayer) //only release the stop we set ourselves
        {
            navMeshAgent.isStopped = false;
            isHoldingNearPlayer = false;
        }
    }


    public void KillEnemy()
    {
        Destroy(gameObject);
        Debug.Log("Enemy killed");
    }

    public bool IsPlayerDetected => isSeeingPlayer();
    public bool IsStaggered => isStaggered;


    private bool isPlayerInVisionBox() //detects if the player is in the (side) vision box
    {
        if (visionBox == null || !visionBox.enabled || player == null)
            return false;

        if (cachedPlayer != player)
        {
            cachedPlayer = player;
            playerColliders = player.GetComponentsInChildren<Collider>(true);
        }

        Bounds visionBoxBounds = visionBox.bounds;
        foreach (Collider playerCollider in playerColliders)
        {
            if (playerCollider != null &&
                playerCollider.enabled &&
                playerCollider.gameObject.activeInHierarchy &&
                visionBoxBounds.Intersects(playerCollider.bounds))
            {
                return true;
            }
        }

        return false;
    }

    bool isSeeingPlayer() //same rule as the enemy uses to get suspicious: enough points in the view cone, or in the vision box
    {
        if (countVisibleDetectionPoints() >= getPointsNeededForAggro())
            return true;

        return isSeenInVisionBox();
    }

    //the player is in the vision box AND the enemy has a clear line of sight to at least 1 detection point,
    //so it can't spot the player through a wall. the box sits next to/around the enemy, outside its view cone,
    //so the view cone is ignored here, only the line of sight counts
    private bool isSeenInVisionBox()
    {
        if (!isPlayerInVisionBox())
            return false;

        return hasClearRayToAnyDetectionPoint();
    }

    //true if a ray from the eye point reaches at least 1 of the player's detection points without hitting a wall or object
    //(the view cone is ignored, only the line of sight counts)
    private bool hasClearRayToAnyDetectionPoint()
    {
        if (player == null || eyePoint == null)
            return false;

        Transform points = getDetectionPoints();
        if (points == null || points.childCount == 0)
            return hasLineOfSightToPlayer(); //fallback: only the center

        foreach (Transform point in points)
        {
            if (point.gameObject.activeInHierarchy && hasClearRayTo(point.position))
                return true;
        }

        return false;
    }

    //never more than the player actually has, otherwise the enemy could never see the player
    private int getPointsNeededForAggro()
    {
        Transform points = getDetectionPoints();
        int pointCount = points != null && points.childCount > 0 ? points.childCount : 1; //fallback = only the center
        return Mathf.Clamp(pointsNeededForAggro, 1, pointCount);
    }

    //the references can be empty or point to the player prefab asset instead of the player in the scene
    //(a prefab asset has no valid scene), so look up the real player in the scene in that case
    private void findScenePlayer()
    {
        bool playerValid = player != null && player.gameObject.scene.IsValid();
        bool controllerValid = firstPersonController != null && firstPersonController.gameObject.scene.IsValid();
        if (playerValid && controllerValid)
            return;

        FirstPersonController scenePlayer = FindFirstObjectByType<FirstPersonController>();
        if (scenePlayer == null)
        {
            Debug.LogWarning("No FirstPersonController found in the scene for the enemy to target.", this);
            return;
        }

        if (!playerValid)
            player = scenePlayer.transform;
        if (!controllerValid)
            firstPersonController = scenePlayer;
    }

    private Transform getDetectionPoints() //finds the DetectionPoints object on the current player
    {
        if (player == null)
            return null;

        //the player can change (e.g. through hearing), so look the points up again for a new player
        if (detectionPointsOwner != player)
        {
            detectionPointsOwner = player;

            if (detectionPoints == null || !detectionPoints.IsChildOf(player))
            {
                detectionPoints = null;
                foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "DetectionPoints")
                    {
                        detectionPoints = child;
                        break;
                    }
                }

                if (detectionPoints == null)
                    Debug.LogWarning("No 'DetectionPoints' object found on the player, falling back to the center line of sight check.", this);
            }
        }

        return detectionPoints;
    }

    private int countVisibleDetectionPoints() //how many body points the enemy can see inside its vision cone
    {
        if (player == null || eyePoint == null)
            return 0;

        Transform points = getDetectionPoints();
        if (points == null || points.childCount == 0)
            return isPointInViewCone(getPlayerTarget()) && hasLineOfSightToPlayer() ? 1 : 0; //fallback: only the center

        int visibleCount = 0;
        foreach (Transform point in points)
        {
            if (!point.gameObject.activeInHierarchy)
                continue;

            if (isPointInViewCone(point.position) && hasClearRayTo(point.position))
                visibleCount++;
        }

        return visibleCount;
    }

    private bool isPointInViewCone(Vector3 point)
    {
        Vector3 directionToPoint = point - eyePoint.position;

        if (directionToPoint.sqrMagnitude > math.square(viewDistance)) //too far away? stop.
            return false;

        float angle = Vector3.Angle(eyePoint.forward, directionToPoint); //angle between eyepoint and the point

        return angle <= viewAngle / 2f; //outside the view angle? not visible.
    }

    private readonly RaycastHit[] sightHits = new RaycastHit[32];

    //true if no level geometry is between the eye point and the point.
    //casts both ways: one-sided mesh colliders (planes, quads, single-sided walls) are only hit from their front side
    //(Physics.queriesHitBackfaces is off in this project), so a single ray could slip through them from behind
    private bool hasClearRayTo(Vector3 point)
    {
        Vector3 eye = eyePoint.position;
        return !isSightBlocked(eye, point) && !isSightBlocked(point, eye);
    }

    //checks EVERY hit along the line, not only the first one: anything that is not the player or this enemy blocks the view
    private bool isSightBlocked(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.0001f)
            return false;

        int sightMask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer);
        int hitCount = Physics.RaycastNonAlloc(
            from,
            direction / distance,
            sightHits,
            distance,
            sightMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Transform hitTransform = sightHits[i].transform;
            if (player != null && (hitTransform == player || hitTransform.IsChildOf(player)))
                continue; //the player's own body doesn't block its own points
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
                continue; //neither does the enemy's own body

            return true;
        }

        return false;
    }

    private void OnDrawGizmosSelected() //green = visible point, red = blocked/outside the cone
    {
        if (!Application.isPlaying || player == null || eyePoint == null)
            return;

        Transform points = getDetectionPoints();
        if (points == null)
            return;

        foreach (Transform point in points)
        {
            bool visible = isPointInViewCone(point.position) && hasClearRayTo(point.position);
            Gizmos.color = visible ? Color.green : Color.red;
            Gizmos.DrawLine(eyePoint.position, point.position);
        }
    }

    private Vector3 getPlayerTarget() //use the center of the player if there is a controller
    {
        var controller = player.GetComponent<UnityEngine.CharacterController>();
        return controller != null ? controller.bounds.center : player.position;
    }

    private bool hasLineOfSightToPlayer() //true if nothing blocks the ray from the eye point to the player
    {
        if (player == null || eyePoint == null)
            return false;

        return hasClearRayTo(getPlayerTarget());
    }


    public void StaggerByPlayerParry()
    {
        if (isStaggered)
            return;

        isStaggered = true;

        if (staggerCoroutine != null)
            StopCoroutine(staggerCoroutine);

        StopEnemyMovementForStagger();
        staggerCoroutine = StartCoroutine(RecoverFromStagger());
    }

    private IEnumerator RecoverFromStagger()
    {
        yield return new WaitForSeconds(staggerTime);

        isStaggered = false;
        SetParryReveal(false);
        ResumeEnemyMovementAfterStagger();
        staggerCoroutine = null;
    }

}