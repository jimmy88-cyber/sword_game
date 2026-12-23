using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class EnemyChase : MonoBehaviour
{
    sealed class StairRoute
    {
        public readonly List<Transform> steps;
        public readonly float bottomHeight;
        public readonly float topHeight;
        public readonly float halfWidth;
        public readonly Vector3 climbAxis;

        public StairRoute(List<Transform> steps)
        {
            this.steps = steps;
            Collider bottomCollider = steps[0].GetComponent<Collider>();
            bottomHeight = bottomCollider != null
                ? bottomCollider.bounds.min.y
                : Mathf.Max(0f, steps[0].position.y - 0.35f);

            Collider topCollider = steps[steps.Count - 1].GetComponent<Collider>();
            topHeight = topCollider != null
                ? topCollider.bounds.max.y
                : steps[steps.Count - 1].position.y;

            Vector3 axis = steps[steps.Count - 1].position - steps[0].position;
            axis.y = 0f;
            climbAxis = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.forward;

            Vector3 sideAxis = Vector3.Cross(Vector3.up, climbAxis).normalized;
            if (bottomCollider != null)
            {
                Vector3 ext = bottomCollider.bounds.extents;
                halfWidth = Mathf.Max(0.75f, Mathf.Abs(ext.x * sideAxis.x) + Mathf.Abs(ext.z * sideAxis.z));
            }
            else
            {
                halfWidth = Mathf.Max(0.75f, steps[0].localScale.x * 0.5f);
            }
        }
    }

    static readonly List<EnemyChase> All = new List<EnemyChase>();

    readonly List<StairRoute> stairRoutes = new List<StairRoute>();

    [Header("Target")]
    public Transform target;

    [Header("Movement")]
    public float speed = 4f;
    public float stopDistance = 1.7f;
    public float turnSpeed = 8f;
    public float acceleration = 10f;

    [Header("Separation")]
    public float separationRadius = 2.5f;
    public float separationWeight = 2.4f;
    public float separationSpeed = 3.8f;
    [Tooltip("ระยะห่างขั้นต่ำระหว่างตัว Enemy ไม่ให้เดินเบียดหรือยืนซ้อนทับกัน (เมตร)")]
    public float minEnemySpacing = 1.65f;

    [Header("Ground")]
    public float stepHeight = 0.5f;
    public float groundDrop = 0.8f;

    [Header("Stairs")]
    [Tooltip("How far above the enemy the target must be before the enemy heads for a stair route. Kept above jump height so a jumping or freshly spawned target never triggers it.")]
    public float stairTriggerHeight = 2.5f;
    [Tooltip("Seconds the target must stay above the trigger height before the enemy commits to the stairs.")]
    public float stairConfirmTime = 0.2f;
    [Tooltip("When the target is at least this far below the enemy, the enemy walks down a stair route instead of stepping off the edge.")]
    public float stairDownTriggerHeight = 2.5f;

    [Header("Fall Damage")]
    [Tooltip("Falls shorter than this cause no damage (metres).")]
    public float safeFallHeight = 2.5f;
    [Tooltip("Damage per metre fallen beyond the safe height.")]
    public float fallDamagePerMeter = 1f;
    [Tooltip("Maximum damage a single fall can deal.")]
    public int maxFallDamage = 10;
    [Tooltip("The enemy refuses to step down more than this (metres) and walks around the ledge instead.")]
    public float maxStepDown = 2.4f;

    [Header("Wall Avoidance")]
    [Tooltip("Walking into an object whose name starts with one of these entries makes the enemy turn left.")]
    public string[] turnLeftBlockers = { "WallStair_Landing (3)" };
    [Tooltip("Seconds the enemy keeps walking in the new left direction after turning.")]
    public float turnLeftDuration = 0.6f;

    [Header("Attack")]
    public float attackRange = 2.2f;
    public float attackCooldown = 2.5f;
    public float attackStagger = 0.75f;
    public int attackDamage = 1;
    public string attackTrigger = "Attack";

    [Header("Hit Reaction")]
    public string impactTrigger = "Impact";
    public float staggerTime = 0.35f;

    [Header("Tactical AI Brain")]
    [Tooltip("เปิดระบบ AI คิดตัดสินใจเอง (ตั้งโล่กัน, กลิ้งหลบถอยหลัง, พุ่งเข้าชาร์จ, เตะเจาะเกราะ, เดินวนขนาบข้าง)")]
    public bool enableTacticalAI = true;
    [Tooltip("ความเร็วในการเดินวนซ้าย-ขวารอบตัวผู้เล่นระหว่างรอจังหวะโจมตี")]
    public float strafeSpeed = 2.35f;
    [Tooltip("ระยะกระโดดถอยหลังหลบเมื่อเห็นผู้เล่นชาร์จฟันหนัก")]
    public float dodgeDistance = 2.1f;
    [Tooltip("คูลดาวน์การกระโดดหลบถอยหลัง (วินาที)")]
    public float dodgeCooldown = 3.2f;
    [Tooltip("ระยะต่ำสุดที่จะตัดสินใจพุ่งเข้าหาผู้เล่น (Roll / Dive Forward)")]
    public float lungeMinDistance = 3.2f;
    [Tooltip("ระยะสูงสุดที่จะตัดสินใจพุ่งเข้าหาผู้เล่น")]
    public float lungeMaxDistance = 5.8f;
    [Tooltip("คูลดาวน์การพุ่งเข้าชาร์จ (วินาที)")]
    public float lungeCooldown = 4.5f;
    [Tooltip("โอกาสยกโล่ตั้งรับเมื่อเห็นผู้เล่นง้างดาบหรือเล็งธนูมาทางนี้")]
    [Range(0f, 1f)]
    public float blockChance = 0.68f;
    [Tooltip("ระยะเวลาตั้งโล่สูงสุดต่อครั้ง (วินาที)")]
    public float maxBlockDuration = 1.6f;
    [Tooltip("มุมกระจายตัวออกด้านข้างเพื่อโอบล้อมผู้เล่นเมื่อเข้าตีพร้อมกันหลายตัว (องศา)")]
    public float flankAngleSpread = 48f;

    Animator animator;
    Ragdoll ragdoll;
    EnemyArcher archer;
    Actor selfActor;
    PlayerController targetController;
    CharacterController targetCC;

    float currentSpeed;
    float fallSpeed;
    float staggerUntil;
    float nextAttackTime;
    int avoidanceSide;
    int activeStairRoute = -1;
    int activeStairStep;
    bool stairRouteCompleted;
    Vector3 stairRouteTargetPosition;
    float stairHeightSince;
    bool settled;
    float fallPeakY;
    bool airborne;
    float turnLeftUntil;
    Vector3 turnLeftDirection;
    int descendRoute = -1;
    int descendStep;
    Vector3 descendEntryPoint;
    bool atDescendEntry;
    float descendCooldownUntil;
    bool targetIsBelow;

    bool isBlockingShield;
    float blockUntil;
    float nextBlockDecisionTime;
    float dodgeActiveUntil;
    Vector3 dodgeDirection;
    float nextDodgeTime;
    float lungeActiveUntil;
    Vector3 lungeDirection;
    float nextLungeTime;
    int strafeSign = 1;
    float nextStrafeFlipTime;
    float alertedUntil;
    bool nextAttackIsKick;
    bool nextAttackIsCombo;
    float waveSpeedMultiplier = 1f;
    bool waveModifiersApplied;

    public bool IsBlockingShield => isBlockingShield;

    public void ApplyWaveModifiers(float scaleMultiplier, float speedMultiplier)
    {
        if (waveModifiersApplied) return;
        waveModifiersApplied = true;
        waveSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.2f, 1f);

        speed *= waveSpeedMultiplier;
        strafeSpeed *= waveSpeedMultiplier;
        separationSpeed *= waveSpeedMultiplier;
    }

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
    }

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        ragdoll = GetComponent<Ragdoll>();
        archer = GetComponent<EnemyArcher>();
        selfActor = GetComponent<Actor>();
        nextAttackTime = Time.time + Random.Range(0.5f, 2f);
        strafeSign = Random.value < 0.5f ? -1 : 1;
        nextStrafeFlipTime = Time.time + Random.Range(1.8f, 3.6f);
        CacheStairRoutes();

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) player = GameObject.Find("Player");
            if (player != null) target = player.transform;
        }

        CacheTargetComponents();
    }

    void CacheTargetComponents()
    {
        if (target == null) return;
        if (targetController == null) targetController = target.GetComponent<PlayerController>();
        if (targetCC == null) targetCC = target.GetComponent<CharacterController>();
    }

    public bool TryInterceptIncomingDamage(ref int amount, Vector3 hitPoint, Vector3 hitDirection, bool headshot)
    {
        if (!enableTacticalAI || (ragdoll != null && ragdoll.IsActive)) return false;

        if (Time.time < dodgeActiveUntil && !headshot && amount <= 2)
        {
            return true;
        }

        if (isBlockingShield && !headshot)
        {
            Vector3 flatHit = new Vector3(hitDirection.x, 0f, hitDirection.z);
            Vector3 flatFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            bool fromFront = flatHit.sqrMagnitude < 0.0001f ||
                             Vector3.Dot(flatFwd.normalized, -flatHit.normalized) > 0.15f;

            if (fromFront)
            {
                if (amount >= 3)
                {
                    BreakGuard();
                    amount = Mathf.Max(1, amount - 1);
                    return false;
                }

                StopBlockingShield();
                nextAttackTime = Mathf.Min(nextAttackTime, Time.time + 0.18f);
                staggerUntil = Time.time + 0.12f;
                AlertSquad();
                return true;
            }
        }

        return false;
    }

    public void BreakGuard()
    {
        StopBlockingShield();
        if (animator != null && animator.isActiveAndEnabled)
            animator.SetTrigger(impactTrigger);
        staggerUntil = Time.time + staggerTime * 1.35f;
    }

    void StartBlockingShield(float duration)
    {
        if (archer != null && archer.isActiveAndEnabled) return;
        isBlockingShield = true;
        blockUntil = Time.time + duration;
        if (animator != null && animator.isActiveAndEnabled)
            animator.SetBool("Block", true);
    }

    void StopBlockingShield()
    {
        if (!isBlockingShield) return;
        isBlockingShield = false;
        if (animator != null && animator.isActiveAndEnabled)
            animator.SetBool("Block", false);
    }

    public void AlertSquad()
    {
        alertedUntil = Time.time + 6f;
        for (int i = 0; i < All.Count; i++)
        {
            EnemyChase ally = All[i];
            if (ally == null || ally == this) continue;
            if ((ally.transform.position - transform.position).sqrMagnitude <= 16f * 16f)
            {
                ally.alertedUntil = Mathf.Max(ally.alertedUntil, Time.time + 5f);
            }
        }
    }

    public void OnHit()
    {
        if (ragdoll != null && ragdoll.IsActive) return;

        StopBlockingShield();
        AlertSquad();

        if (animator != null && animator.isActiveAndEnabled)
            animator.SetTrigger(impactTrigger);

        staggerUntil = Time.time + staggerTime;

        // Smart reactive counter-decision after recovering from a hit:
        // Never dodge backward if standing on a staircase (FindStandingRoute() >= 0)
        if (enableTacticalAI && (archer == null || !archer.isActiveAndEnabled) && target != null && FindStandingRoute() < 0)
        {
            bool lowHp = selfActor != null && selfActor.CurrentHealth <= 1;
            if (lowHp && Time.time >= nextDodgeTime && Random.value < 0.65f)
            {
                Vector3 away = transform.position - target.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                    StartDodgeBack(away.normalized);
            }
            else if (Random.value < blockChance)
            {
                StartBlockingShield(Random.Range(0.75f, maxBlockDuration));
            }
        }
    }

    public void OnRevive()
    {
        StopBlockingShield();
        currentSpeed = 0f;
        fallSpeed = 0f;
        staggerUntil = Time.time + 0.2f;
        nextAttackTime = Time.time + 0.8f;
        activeStairRoute = -1;
        descendRoute = -1;
        atDescendEntry = false;
        stairRouteCompleted = false;
        settled = false;
        airborne = false;
        fallPeakY = transform.position.y;
        enabled = true;
    }

    public void DealDamage()
    {
        if (target == null) return;
        if (ragdoll != null && ragdoll.IsActive) return;

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.magnitude > attackRange + 0.65f) return;

        if (!HasLineOfSight(transform.position + Vector3.up * 1.1f, target.position + Vector3.up * 1.1f, target)) return;

        int dmg = nextAttackIsCombo ? Mathf.Max(1, Mathf.RoundToInt(attackDamage * 1.5f)) : attackDamage;

        if (nextAttackIsKick && targetCC != null && targetCC.enabled)
        {
            Vector3 pushDir = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward;
            targetCC.Move(pushDir * 1.15f);
        }

        Actor actor = target.GetComponent<Actor>();
        if (actor != null)
        {
            actor.TakeDamage(dmg, target.position + Vector3.up, transform.forward);
            return;
        }

        PlayerHealth playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            Vector3 hitDir = nextAttackIsKick ? -transform.forward : transform.forward;
            playerHealth.TakeDamage(dmg, target.position + Vector3.up, hitDir);
        }
    }

    void StartDodgeBack(Vector3 awayDir)
    {
        StopBlockingShield();
        dodgeDirection = awayDir;
        dodgeActiveUntil = Time.time + 0.42f;
        nextDodgeTime = Time.time + dodgeCooldown;
        staggerUntil = Time.time + 0.45f;
        if (animator != null && animator.isActiveAndEnabled)
            animator.SetTrigger("DodgeBack");
    }

    void StartLungeForward(Vector3 forwardDir)
    {
        StopBlockingShield();
        lungeDirection = forwardDir;
        lungeActiveUntil = Time.time + 0.48f;
        nextLungeTime = Time.time + lungeCooldown;
        nextAttackTime = Mathf.Min(nextAttackTime, Time.time + 0.35f);
        if (animator != null && animator.isActiveAndEnabled)
            animator.SetTrigger("Roll");
    }

    void UpdateTacticalBrain(float distance, Vector3 toTarget, bool hasDirectSight, bool followingStairs, bool isRangedArcher)
    {
        if (!enableTacticalAI || isRangedArcher || followingStairs || !hasDirectSight || FindStandingRoute() >= 0)
        {
            if (isBlockingShield) StopBlockingShield();
            return;
        }

        CacheTargetComponents();

        if (isBlockingShield && Time.time >= blockUntil)
        {
            StopBlockingShield();
        }

        if (Time.time >= nextStrafeFlipTime)
        {
            nextStrafeFlipTime = Time.time + Random.Range(2.0f, 4.2f);
            if (Random.value < 0.5f) strafeSign = -strafeSign;
        }

        if (targetController == null || distance > 9.5f || Time.time < staggerUntil) return;

        Vector3 dirToPlayer = distance > 0.001f ? toTarget / distance : transform.forward;
        Transform playerCam = targetController.cam != null ? targetController.cam.transform : target;
        Vector3 playerLook = playerCam.forward;
        playerLook.y = 0f;
        if (playerLook.sqrMagnitude > 0.001f) playerLook.Normalize();
        bool playerAimingAtMe = Vector3.Dot(playerLook, -dirToPlayer) > 0.45f;

        bool playerChargingHeavy = targetController.SwordChargeProgress > 0.32f;
        bool playerStartingSwing = targetController.SwordChargeProgress > 0.08f;
        bool playerDrawingBow = targetController.IsDrawingBow && targetController.BowDrawProgress > 0.2f;

        if (playerAimingAtMe && playerChargingHeavy && distance <= 3.2f && Time.time >= nextDodgeTime)
        {
            if (Random.value < 0.55f)
            {
                StartDodgeBack(-dirToPlayer);
                return;
            }
        }

        if (playerAimingAtMe && (playerStartingSwing || playerDrawingBow) && distance <= 8.5f && Time.time >= nextBlockDecisionTime)
        {
            nextBlockDecisionTime = Time.time + 0.9f;
            if (!isBlockingShield && Random.value < blockChance)
            {
                StartBlockingShield(Random.Range(0.8f, maxBlockDuration));
            }
        }

        if (!isBlockingShield && distance >= lungeMinDistance && distance <= lungeMaxDistance && Time.time >= nextLungeTime)
        {
            bool playerRetreating = targetCC != null && Vector3.Dot(new Vector3(targetCC.velocity.x, 0f, targetCC.velocity.z), dirToPlayer) > 1.2f;
            if (playerDrawingBow || playerRetreating)
            {
                StartLungeForward(dirToPlayer);
            }
        }
    }

    void Update()
    {
        if (target == null) return;

        if (ragdoll != null && ragdoll.IsActive)
        {
            StopBlockingShield();
            SetAnimSpeed(0f);
            return;
        }

        PlayerHealth targetHealth = target.GetComponent<PlayerHealth>();
        if (targetHealth != null && targetHealth.IsDead)
        {
            StopBlockingShield();
            SetAnimSpeed(0f);
            return;
        }

        Vector3 targetPosition = target.position;
        Vector3 toTarget = targetPosition - transform.position;
        toTarget.y = 0f;

        float distance = toTarget.magnitude;
        targetIsBelow = targetPosition.y <= transform.position.y + 0.25f;

        Vector3 movementTarget = GetMovementTarget(targetPosition, out bool followingStairs);
        Vector3 toMovementTarget = movementTarget - transform.position;
        toMovementTarget.y = 0f;
        float movementDistance = toMovementTarget.magnitude;
        bool staggered = Time.time < staggerUntil;

        bool hasDirectSight = HasLineOfSight(
            transform.position + Vector3.up * 1.5f,
            target.position + Vector3.up * 1.0f,
            target);

        bool isRangedArcher = archer != null && archer.isActiveAndEnabled;
        UpdateTacticalBrain(distance, toTarget, hasDirectSight, followingStairs, isRangedArcher);

        if (isRangedArcher && hasDirectSight && distance <= stopDistance + 0.5f)
        {
            followingStairs = false;
            settled = true;
        }
        else if (distance <= stopDistance + 0.15f && Mathf.Abs(targetPosition.y - transform.position.y) <= stepHeight + 0.65f)
        {
            followingStairs = false;
            settled = true;
        }
        else if (followingStairs || targetPosition.y - transform.position.y > stepHeight + 0.5f)
            settled = false;
        else if (distance > stopDistance + 0.5f) settled = false;

        // Enemies always know the Player's coordinates and pursue the Player everywhere
        bool canSeeTarget = true;

        bool moving = (!settled || followingStairs) && !staggered && canSeeTarget;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Vector3 startPosition = transform.position;

        // Handle active backward dodge leap or forward lunge roll (always facing the player head-on)
        if (Time.time < dodgeActiveUntil)
        {
            Vector3 lookToPlayer = distance > 0.0001f ? toTarget / distance : transform.forward;
            FaceTarget(lookToPlayer);
            MoveWithCollision(dodgeDirection * (dodgeDistance / 0.42f * dt));
            UpdateVertical();
            return;
        }

        if (Time.time < lungeActiveUntil)
        {
            Vector3 lookToPlayer = distance > 0.0001f ? toTarget / distance : lungeDirection;
            FaceTarget(lookToPlayer);
            if (distance > stopDistance * 0.85f)
                MoveWithCollision(lookToPlayer * (speed * 1.65f * dt));
            UpdateVertical();
            return;
        }

        float effectiveSpeed = isBlockingShield ? speed * 0.45f : speed;
        float desired = moving ? effectiveSpeed : 0f;
        currentSpeed = Mathf.MoveTowards(currentSpeed, desired, acceleration * dt);

        bool turningLeft = Time.time < turnLeftUntil;
        Vector3 direction = turningLeft
            ? turnLeftDirection
            : movementDistance > 0.0001f
                ? toMovementTarget / movementDistance
                : distance > 0.0001f ? toTarget / distance : transform.forward;

        Vector3 separation = ComputeSeparation();
        if (distance > 0.001f && !followingStairs)
        {
            // Never let separation from other enemies push this enemy past or behind the player
            Vector3 dirToPlayer = toTarget / distance;
            float towardPlayer = Vector3.Dot(separation, dirToPlayer);
            if (towardPlayer > 0f && distance <= stopDistance + 1.4f)
            {
                separation -= dirToPlayer * towardPlayer;
            }
        }

        if (moving)
        {
            float sepWeight = (!followingStairs && distance <= attackRange + 1.0f) ? separationWeight * 0.65f : separationWeight;
            Vector3 moveDir = (turningLeft || followingStairs) ? direction : direction + separation * sepWeight;
            moveDir.y = 0f;

            if (moveDir.sqrMagnitude > 0.0001f) moveDir.Normalize();
            else moveDir = direction;

            Vector3 faceDir = (!turningLeft && !followingStairs && distance > 0.001f)
                ? (toTarget / distance)
                : direction;
            Quaternion look = Quaternion.LookRotation(faceDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * dt);

            float movementStopDistance = followingStairs ? 0.1f : stopDistance;
            float step = turningLeft
                ? currentSpeed * dt
                : Mathf.Min(currentSpeed * dt, movementDistance - movementStopDistance);

            // Prevent walking into an ally directly ahead (queues neatly on stairs/walls and spreads out on open ground)
            step = LimitStepForAllyAhead(moveDir, Mathf.Max(0f, step), followingStairs);
            MoveWithCollision(moveDir * step);
        }
        else if (!staggered && separation.sqrMagnitude > 0.0001f)
        {
            float push = Mathf.Clamp01(separation.magnitude);
            MoveWithCollision(separation.normalized * (separationSpeed * push * dt));
        }

        if (settled && !staggered)
        {
            Vector3 lookToTarget = distance > 0.0001f ? toTarget / distance : direction;
            FaceTarget(lookToTarget);

            // Keep a comfortable face-to-face fighting distance if too close inside stopDistance
            if (!isRangedArcher && !followingStairs && distance < stopDistance * 0.65f && distance > 0.001f)
            {
                MoveWithCollision(-lookToTarget * (speed * 0.6f * dt));
            }

            if (!isRangedArcher
                && distance <= attackRange
                && Mathf.Abs(targetPosition.y - transform.position.y) <= attackRange
                && Time.time >= nextAttackTime)
                Attack();
        }

        // Enforce strict minimum personal space between all living enemies every frame so they never overlap
        ResolveEnemyOverlap(dt, toTarget, distance, followingStairs, direction);

        UpdateVertical();

        float moved = HorizontalDistance(startPosition, transform.position);
        float actualSpeed = dt > 0.0001f ? moved / dt : 0f;
        SetAnimSpeed(actualSpeed > 0.05f ? Mathf.Clamp01(actualSpeed / speed) : 0f);
    }

    void Attack()
    {
        StopBlockingShield();
        nextAttackIsKick = false;
        nextAttackIsCombo = false;

        if (animator != null && animator.isActiveAndEnabled)
        {
            // Smart tactical attack choice:
            // 1. If Player is holding Block (RMB), use Kick to break the player's guard!
            // 2. Else 35% chance to use heavy Combo attack when player is open
            // 3. Else standard Sword And Shield Slash
            if (enableTacticalAI && targetController != null && targetController.IsBlocking)
            {
                nextAttackIsKick = true;
                animator.SetTrigger("Kick");
            }
            else if (enableTacticalAI && Random.value < 0.35f)
            {
                nextAttackIsCombo = true;
                animator.SetTrigger("Combo");
            }
            else
            {
                animator.SetTrigger(attackTrigger);
            }
        }

        nextAttackTime = Time.time + attackCooldown + Random.Range(0f, 1.1f);
        staggerUntil = Time.time + attackStagger;
    }

    void FaceTarget(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        Quaternion look = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
    }

    static List<StairRoute> sharedStairRoutes;
    static bool sharedStairRoutesReady;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStairRouteCache()
    {
        sharedStairRoutes = null;
        sharedStairRoutesReady = false;
    }

    public static void InvalidateStairRouteCache()
    {
        sharedStairRoutes = null;
        sharedStairRoutesReady = false;
    }

    // Every enemy used to scan the whole scene for stair steps in Awake.
    // The routes are identical for all enemies, so build them once and share them.
    void CacheStairRoutes()
    {
        if (sharedStairRoutesReady && SharedRoutesBecameStale())
        {
            sharedStairRoutes = null;
            sharedStairRoutesReady = false;
        }

        if (!sharedStairRoutesReady)
        {
            sharedStairRoutes = BuildStairRoutes();
            sharedStairRoutesReady = true;
        }

        stairRoutes.Clear();
        if (sharedStairRoutes != null) stairRoutes.AddRange(sharedStairRoutes);
    }

    static bool SharedRoutesBecameStale()
    {
        if (sharedStairRoutes == null) return false;
        for (int i = 0; i < sharedStairRoutes.Count; i++)
        {
            List<Transform> steps = sharedStairRoutes[i].steps;
            if (steps == null || steps.Count == 0 || steps[0] == null) return true;
        }
        return false;
    }

    static List<StairRoute> BuildStairRoutes()
    {
        List<StairRoute> routes = new List<StairRoute>();
        Transform[] sceneTransforms = FindObjectsOfType<Transform>();
        AddStairRoute(routes, sceneTransforms, "KeepStair_", false);
        AddStairRoute(routes, sceneTransforms, "WallStair_", true);
        AddStairRoute(routes, sceneTransforms, "CastleKeepStair_", true);
        AddStairRoute(routes, sceneTransforms, "WallToKeepStair_", true);
        AddStairRoute(routes, sceneTransforms, "KeepTopStair_", true);
        return routes;
    }

    static void AddStairRoute(List<StairRoute> routes, Transform[] sceneTransforms, string prefix, bool includeLanding)
    {
        List<Transform> steps = new List<Transform>();
        string landingName = prefix + "Landing";

        for (int i = 0; i < sceneTransforms.Length; i++)
        {
            Transform candidate = sceneTransforms[i];
            if (candidate == null) continue;

            if (candidate.name.StartsWith(prefix)
                && int.TryParse(candidate.name.Substring(prefix.Length), out _))
            {
                steps.Add(candidate);
            }
            else if (includeLanding && candidate.name == landingName)
            {
                steps.Add(candidate);
            }
        }

        steps.Sort((a, b) => GetStairStepOrder(a, prefix).CompareTo(GetStairStepOrder(b, prefix)));
        if (steps.Count > 1)
            routes.Add(new StairRoute(steps));
    }

    static int GetStairStepOrder(Transform step, string prefix)
    {
        if (step.name.StartsWith(prefix)
            && int.TryParse(step.name.Substring(prefix.Length), out int index))
            return index;

        return int.MaxValue;
    }

    static float GetStepTopHeight(Transform step)
    {
        Collider c = step != null ? step.GetComponent<Collider>() : null;
        return c != null ? c.bounds.max.y : (step != null ? step.position.y : 0f);
    }

    bool IsEnemyOnKeepRoofOrUpperCrown(out bool onUpperCrown)
    {
        onUpperCrown = false;
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);

        Collider bestCollider = null;
        float bestY = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<EnemyChase>() != null) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (Vector3.Dot(hits[i].normal, Vector3.up) < 0.35f) continue;

            if (hits[i].point.y > bestY)
            {
                bestY = hits[i].point.y;
                bestCollider = c;
            }
        }

        if (bestCollider != null)
        {
            string cname = bestCollider.name;
            if (cname.IndexOf("Keep_UpperCrown", System.StringComparison.OrdinalIgnoreCase) >= 0
                || cname.StartsWith("KeepTopStair_Landing", System.StringComparison.OrdinalIgnoreCase))
            {
                onUpperCrown = true;
                return true;
            }
            if (cname.IndexOf("Keep_Roof", System.StringComparison.OrdinalIgnoreCase) >= 0
                || cname.StartsWith("WallToKeepStair_Landing", System.StringComparison.OrdinalIgnoreCase)
                || cname.StartsWith("CastleKeepStair_Landing", System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        Vector3 p = transform.position;
        if (p.y >= 26.5f && p.x >= -12f && p.x <= 13f && p.z >= 49.5f && p.z <= 65.5f)
        {
            onUpperCrown = true;
            return true;
        }
        if (p.y >= 20.5f && p.y < 26.5f && p.x >= -21f && p.x <= 24.5f && p.z >= 46f && p.z <= 69f)
        {
            return true;
        }

        return false;
    }

    int FindStairRouteByPrefix(string prefix)
    {
        for (int i = 0; i < stairRoutes.Count; i++)
        {
            List<Transform> steps = stairRoutes[i].steps;
            if (steps != null && steps.Count > 0 && steps[0] != null
                && steps[0].name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    Vector3 GetMovementTarget(Vector3 targetPosition, out bool followingStairs)
    {
        followingStairs = false;
        float targetGroundY = GetTargetGroundHeight(targetPosition, out bool targetOnRock, out int targetStairRoute, out bool targetOnLedge);
        float heightDifference = targetPosition.y - transform.position.y;
        float groundedHeightDifference = targetGroundY - transform.position.y;
        float stairThreshold = Mathf.Max(stepHeight + 0.5f, stairTriggerHeight);

        // If the Player is actively standing on or climbing a staircase (such as WallStair) above the enemy,
        // immediately commit to following the Player up that staircase without waiting for 2.5m height.
        bool targetOnStairsAbove = !targetOnRock
            && targetStairRoute >= 0
            && (groundedHeightDifference > 0.15f || heightDifference > 0.25f);

        // Only commit to a stair route when the grounded surface beneath the target stays high
        // (and is not a standalone Rock), OR when the target is actively climbing a stair route.
        if (targetOnStairsAbove || (!targetOnRock && groundedHeightDifference > stairThreshold))
        {
            if (stairHeightSince <= 0f) stairHeightSince = Time.time;
        }
        else
        {
            stairHeightSince = 0f;
        }

        bool targetIsHigh = targetOnStairsAbove
            || (!targetOnRock
                && groundedHeightDifference > stairThreshold
                && Time.time - stairHeightSince >= stairConfirmTime);

        bool enemyOnKeepRoofOrCrown = IsEnemyOnKeepRoofOrUpperCrown(out _);
        bool forceKeepToLedgeDescend = enemyOnKeepRoofOrCrown && targetOnLedge;

        // Target far below: take the stairs down instead of walking off the ledge. Once the
        // enemy has committed to a route it finishes the descent, even as the gap shrinks.
        bool wantsDescend = forceKeepToLedgeDescend
            || (Time.time >= descendCooldownUntil
                && (heightDifference < -stairDownTriggerHeight
                    || (heightDifference < -0.4f && FindStandingRoute() >= 0)));

        if (wantsDescend || descendRoute >= 0)
        {
            // If we reversed and the player is now above us on the stairs, cancel descent and climb up instead
            if (heightDifference > 0.6f && !forceKeepToLedgeDescend)
            {
                descendRoute = -1;
                atDescendEntry = false;
            }
            else
            {
                activeStairRoute = -1;
                stairRouteCompleted = false;
                return GetDescendTarget(targetPosition, targetOnLedge, out followingStairs);
            }
        }

        descendRoute = -1;
        atDescendEntry = false;

        if (heightDifference < -0.5f
            || targetOnRock
            || (activeStairRoute >= 0 && !targetIsHigh && activeStairStep <= 1 && transform.position.y < 0.6f)
            || (activeStairRoute >= 0 && activeStairStep <= 3
                && Mathf.Abs(stairRoutes[activeStairRoute].topHeight - targetGroundY) > 3.5f))
        {
            activeStairRoute = -1;
            stairRouteCompleted = false;
        }

        // If the player explicitly stepped onto a reachable stair route (e.g. WallStair) and we were not on it yet, switch to it
        if (targetOnStairsAbove && activeStairRoute != targetStairRoute)
        {
            StairRoute desiredRoute = stairRoutes[targetStairRoute];
            if (Mathf.Abs(transform.position.y - desiredRoute.bottomHeight) <= 2.2f || FindStandingRoute() == targetStairRoute)
            {
                activeStairRoute = targetStairRoute;
                stairRouteCompleted = false;
                stairRouteTargetPosition = targetPosition;
                activeStairStep = FindNearestStairStep(desiredRoute);
            }
        }

        // If the player changed floor levels (e.g. moved from Keep_Roof 22m to Ledge 11m) before we climbed our current stair route,
        // re-evaluate so ground enemies switch from CastleKeepStair (22m) to WallStair (11m) immediately!
        if (activeStairRoute >= 0 && activeStairStep <= 3
            && Mathf.Abs(stairRoutes[activeStairRoute].topHeight - targetGroundY) > 3.0f)
        {
            int betterRoute = FindStairRoute(targetPosition, targetGroundY, targetStairRoute);
            if (betterRoute >= 0 && betterRoute != activeStairRoute)
            {
                activeStairRoute = betterRoute;
                stairRouteCompleted = false;
                stairRouteTargetPosition = targetPosition;
                activeStairStep = FindNearestStairStep(stairRoutes[activeStairRoute]);
            }
        }

        if (!targetIsHigh && activeStairRoute < 0)
        {
            stairRouteCompleted = false;
            return RouteAlongCastleWall(targetPosition, ref followingStairs);
        }

        if (stairRouteCompleted)
        {
            if (targetIsHigh || HorizontalDistance(targetPosition, stairRouteTargetPosition) > 8f)
                stairRouteCompleted = false;
            else
                return RouteAlongCastleWall(targetPosition, ref followingStairs);
        }

        if (activeStairRoute < 0)
        {
            activeStairRoute = FindStairRoute(targetPosition, targetGroundY, targetStairRoute);
            if (activeStairRoute < 0)
                return targetPosition;

            stairRouteTargetPosition = targetPosition;
            activeStairStep = FindNearestStairStep(stairRoutes[activeStairRoute]);
        }

        // If we already caught up to the player on the stairs within melee range, stop to fight on the stairs
        if (HorizontalDistance(transform.position, targetPosition) <= stopDistance + 0.1f
            && Mathf.Abs(targetPosition.y - transform.position.y) <= 1.2f)
        {
            followingStairs = false;
            return targetPosition;
        }

        StairRoute route = stairRoutes[activeStairRoute];
        List<Transform> steps = route.steps;
        Vector3 climbAxis = route.climbAxis;
        float corridorWidth = Mathf.Max(0.65f, route.halfWidth - 0.12f);

        // Advance activeStairStep only when the enemy is at the step's vertical height AND inside the staircase corridor
        while (activeStairStep < steps.Count - 1)
        {
            float stepTopY = GetStepTopHeight(steps[activeStairStep]);
            bool atStepHeight = transform.position.y >= stepTopY - (stepHeight + 0.25f)
                                && transform.position.y <= stepTopY + 1.6f;

            Vector3 toStep = steps[activeStairStep].position - transform.position;
            toStep.y = 0f;
            float alongClimb = Vector3.Dot(toStep, climbAxis);
            Vector3 lateral = toStep - climbAxis * alongClimb;
            bool onStairCorridor = atStepHeight && lateral.magnitude <= corridorWidth;
            bool closeToStep = atStepHeight && HorizontalDistance(transform.position, steps[activeStairStep].position) <= 0.65f;

            if ((onStairCorridor && alongClimb <= 0.45f) || closeToStep)
            {
                activeStairStep++;
            }
            else
            {
                break;
            }
        }

        Transform nextStep = steps[activeStairStep];
        float nextStepTopY = GetStepTopHeight(nextStep);
        bool atFinalStepHeight = Mathf.Abs(transform.position.y - nextStepTopY) <= stepHeight + 0.45f;
        Vector3 toFinalStep = nextStep.position - transform.position;
        toFinalStep.y = 0f;
        float finalAlong = Vector3.Dot(toFinalStep, climbAxis);

        if (activeStairStep == steps.Count - 1
            && atFinalStepHeight
            && (HorizontalDistance(transform.position, nextStep.position) <= 0.8f || (finalAlong <= 0.35f && (toFinalStep - climbAxis * finalAlong).magnitude <= route.halfWidth + 0.35f)))
        {
            activeStairRoute = -1;
            stairRouteCompleted = true;
            stairRouteTargetPosition = targetPosition;
            return RouteAlongCastleWall(targetPosition, ref followingStairs);
        }

        // When approaching the bottom of the staircase (activeStairStep == 0), walk around the side wall
        // to the front entrance of steps[0] first so the enemy never gets stuck against the side of the stairs!
        if (activeStairStep == 0)
        {
            Vector3 fromStep0 = transform.position - steps[0].position;
            fromStep0.y = 0f;
            float alongFromStep0 = Vector3.Dot(fromStep0, climbAxis);
            Vector3 lateralFromStep0 = fromStep0 - climbAxis * alongFromStep0;
            float lateralDist0 = lateralFromStep0.magnitude;

            followingStairs = true;
            Vector3 rawApproach = steps[0].position;
            if (alongFromStep0 > -0.15f && lateralDist0 > route.halfWidth * 0.75f)
            {
                Vector3 sideDir = lateralFromStep0 / lateralDist0;
                rawApproach = steps[0].position - climbAxis * 0.8f + sideDir * (route.halfWidth + 0.6f);
            }

            return RouteAlongCastleWall(rawApproach, ref followingStairs);
        }

        // Once on the stairs (activeStairStep >= 1), look 2 steps ahead along the staircase centerline
        // so the movement vector always points strictly UP the stairs (never backward!)
        int lookAheadIdx = Mathf.Min(steps.Count - 1, activeStairStep + 2);
        Vector3 stepTargetPos = steps[lookAheadIdx].position;
        Vector3 toLookAhead = stepTargetPos - transform.position;
        toLookAhead.y = 0f;
        if (Vector3.Dot(toLookAhead, climbAxis) < 0.35f)
        {
            stepTargetPos = transform.position + climbAxis * 0.9f;
        }

        followingStairs = true;
        return stepTargetPos;
    }

    Vector3 GetDescendTarget(Vector3 targetPosition, bool targetOnLedge, out bool followingStairs)
    {
        followingStairs = false;

        // If the enemy is on Keep_Roof (22m) and the Player is on any Ledge (11m), always ensure we use WallToKeepStair
        if (targetOnLedge && IsEnemyOnKeepRoofOrUpperCrown(out bool onUpperCrown) && !onUpperCrown)
        {
            int wallToKeepIdx = FindStairRouteByPrefix("WallToKeepStair_");
            if (wallToKeepIdx >= 0 && descendRoute != wallToKeepIdx)
            {
                descendRoute = -1;
                atDescendEntry = false;
            }
        }

        // A remembered route remains valid while the enemy is on its top level or on its steps.
        if (descendRoute >= 0 && !atDescendEntry)
        {
            float routeTop = stairRoutes[descendRoute].topHeight;
            if (Mathf.Abs(routeTop - transform.position.y) > 1.5f && FindStandingRoute() != descendRoute)
                descendRoute = -1;
        }

        if (descendRoute < 0)
        {
            descendRoute = FindDescendRoute(targetPosition, targetOnLedge);
            if (descendRoute < 0)
            {
                descendCooldownUntil = Time.time + 1f;
                return targetPosition;
            }

            StairRoute route = stairRoutes[descendRoute];
            List<Transform> routeSteps = route.steps;
            int nearestStep = FindNearestStairStep(route);
            Transform topStep = routeSteps[routeSteps.Count - 1];

            // If standing at the top level height (not already on a lower stair tread), walk to the top entry first.
            bool onTopLevel = Mathf.Abs(transform.position.y - route.topHeight) <= 0.6f
                && (nearestStep == routeSteps.Count - 1
                    || HorizontalDistance(transform.position, routeSteps[nearestStep].position) > 1.1f);

            if (onTopLevel)
            {
                descendStep = routeSteps.Count - 1;
                descendEntryPoint = GetDescendEntryPoint(routeSteps, route.topHeight);
                atDescendEntry = HorizontalDistance(transform.position, topStep.position) <= 0.9f;
            }
            else
            {
                descendStep = nearestStep;
                descendEntryPoint = GetDescendEntryPoint(routeSteps, route.topHeight);
                atDescendEntry = true;
            }
        }

        StairRoute activeDescendRoute = stairRoutes[descendRoute];
        List<Transform> steps = activeDescendRoute.steps;
        Vector3 climbDir = activeDescendRoute.climbAxis;
        Vector3 descendDir = -climbDir;
        float corridorWidth = Mathf.Max(0.65f, activeDescendRoute.halfWidth - 0.12f);

        if (!atDescendEntry)
        {
            followingStairs = true;
            descendEntryPoint = GetDescendEntryPoint(steps, activeDescendRoute.topHeight);

            if (HorizontalDistance(transform.position, descendEntryPoint) <= 0.85f)
            {
                atDescendEntry = true;
            }
            else
            {
                return RouteAlongCastleWall(descendEntryPoint, ref followingStairs);
            }
        }

        // If we already reached the player on the stairs within melee range, stop to fight
        if (HorizontalDistance(transform.position, targetPosition) <= stopDistance + 0.1f
            && Mathf.Abs(targetPosition.y - transform.position.y) <= 1.2f)
        {
            followingStairs = false;
            return targetPosition;
        }

        while (descendStep > 0)
        {
            float stepTopY = GetStepTopHeight(steps[descendStep]);
            bool atStepHeight = Mathf.Abs(transform.position.y - stepTopY) <= stepHeight + 0.55f;

            Vector3 toStep = steps[descendStep].position - transform.position;
            toStep.y = 0f;
            float alongDescend = Vector3.Dot(toStep, descendDir);
            Vector3 lateral = toStep - descendDir * alongDescend;
            bool onStairCorridor = atStepHeight && lateral.magnitude <= corridorWidth;
            bool closeToStep = atStepHeight && HorizontalDistance(transform.position, steps[descendStep].position) <= 0.65f;

            if ((onStairCorridor && alongDescend <= 0.45f) || closeToStep)
            {
                descendStep--;
            }
            else
            {
                break;
            }
        }

        Transform nextStep = steps[descendStep];
        if (descendStep == 0)
        {
            Vector3 groundExit = nextStep.position - climbDir * 1.3f;
            if (HorizontalDistance(transform.position, groundExit) <= 0.5f || Vector3.Dot(groundExit - transform.position, descendDir) <= 0.25f)
            {
                descendRoute = -1;
                atDescendEntry = false;
                // If the player is still another floor below (e.g. finished KeepTopStair from Keep_UpperCrown to Keep_Roof,
                // and now need to immediately descend WallToKeepStair to Ledge), do not pause with a cooldown!
                descendCooldownUntil = (targetPosition.y < transform.position.y - 1.5f) ? 0f : (Time.time + 1.5f);
                return RouteAlongCastleWall(targetPosition, ref followingStairs);
            }

            followingStairs = true;
            return groundExit;
        }

        int lookAheadDescend = Mathf.Max(0, descendStep - 2);
        Vector3 descendTargetPos = steps[lookAheadDescend].position;
        Vector3 toDescendLook = descendTargetPos - transform.position;
        toDescendLook.y = 0f;
        if (Vector3.Dot(toDescendLook, descendDir) < 0.35f)
        {
            descendTargetPos = transform.position + descendDir * 0.9f;
        }

        followingStairs = true;
        return descendTargetPos;
    }

    int FindDescendRoute(Vector3 targetPosition, bool targetOnLedge)
    {
        // Explicit rule: if the Enemy is on Keep_Roof or Keep_UpperCrown and the Player is on any Ledge:
        // - From Keep_UpperCrown (28.2m), take KeepTopStair down to Keep_Roof (22m) first
        // - From Keep_Roof (22m), take WallToKeepStair down to the Ledge (11m)
        if (targetOnLedge && IsEnemyOnKeepRoofOrUpperCrown(out bool onUpperCrown))
        {
            if (onUpperCrown)
            {
                int keepTopIdx = FindStairRouteByPrefix("KeepTopStair_");
                if (keepTopIdx >= 0) return keepTopIdx;
            }
            else
            {
                int wallToKeepIdx = FindStairRouteByPrefix("WallToKeepStair_");
                if (wallToKeepIdx >= 0) return wallToKeepIdx;
            }
        }

        int bestRoute = -1;
        float bestCost = float.PositiveInfinity;

        for (int i = 0; i < stairRoutes.Count; i++)
        {
            StairRoute route = stairRoutes[i];

            // The enemy must already be standing on this route's top level.
            if (Mathf.Abs(route.topHeight - transform.position.y) > 1.2f) continue;

            float bottomHeight = route.bottomHeight;
            if (bottomHeight >= transform.position.y - 0.4f) continue;

            Vector3 top = route.steps[route.steps.Count - 1].position;
            float targetHeightGap = Mathf.Abs(bottomHeight - targetPosition.y);
            float cost = HorizontalDistance(transform.position, top)
                + Mathf.Abs(route.topHeight - transform.position.y) * 2f
                + targetHeightGap * 8f;

            if (cost < bestCost)
            {
                bestCost = cost;
                bestRoute = i;
            }
        }

        // Standing on the stairs (between levels): that route is always the right one.
        int standingRoute = FindStandingRoute();
        if (standingRoute >= 0 && (bestRoute < 0 || bestCost > 3f))
        {
            bestRoute = standingRoute;
        }

        return bestRoute;
    }

    int FindStandingRoute()
    {
        int bestRoute = -1;
        float bestDistance = 2.5f;

        for (int i = 0; i < stairRoutes.Count; i++)
        {
            List<Transform> steps = stairRoutes[i].steps;
            for (int s = 0; s < steps.Count; s++)
            {
                Transform step = steps[s];
                Collider stepCollider = step.GetComponent<Collider>();
                float stepTop = stepCollider != null ? stepCollider.bounds.max.y : step.position.y;

                if (Mathf.Abs(transform.position.y - stepTop) > 1.5f) continue;

                float d = HorizontalDistance(transform.position, step.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    bestRoute = i;
                }
            }
        }

        return bestRoute;
    }

    Vector3 GetDescendEntryPoint(List<Transform> steps, float topHeight)
    {
        Transform topStep = steps[steps.Count - 1];
        Vector3 topPos = topStep.position;

        Vector3 climb = topPos - steps[0].position;
        climb.y = 0f;
        if (climb.sqrMagnitude < 0.0001f) climb = Vector3.forward;
        climb.Normalize();

        // For WallStair, when the enemy is on SideWall_L_Ledge south or north of the landing,
        // guide it along the wall walkway to the landing Z first before stepping onto the stairs.
        if (topStep.name.StartsWith("WallStair", System.StringComparison.OrdinalIgnoreCase))
        {
            float landingZ = topPos.z + 0.6f;
            if (transform.position.x < topPos.x - 1.1f && Mathf.Abs(transform.position.z - landingZ) > 1.2f)
            {
                return new Vector3(-41.5f, topHeight, landingZ);
            }
            return new Vector3(topPos.x, topHeight, landingZ);
        }

        // For KeepTopStair (Keep_UpperCrown -> Keep_Roof), the bridge between Keep_UpperCrown (x <= 8.5)
        // and KeepTopStair_Landing (x = 9.65, z = 62.0) is at z = 61..63. Guide the enemy to (7.2, 28.2, 62.0)
        // on Keep_UpperCrown first so it never walks into the east stairwell drop at z < 60.5.
        if (topStep.name.StartsWith("KeepTopStair", System.StringComparison.OrdinalIgnoreCase))
        {
            if (transform.position.x < 8.2f && transform.position.z < 60.6f)
            {
                return new Vector3(7.2f, topHeight, 62.0f);
            }
            return new Vector3(9.8f, topHeight, 61.4f);
        }

        // For WallToKeepStair (Keep_Roof -> SideWall_L_Ledge), enter at the center of WallToKeepStair_Landing
        if (topStep.name.StartsWith("WallToKeepStair", System.StringComparison.OrdinalIgnoreCase))
        {
            return new Vector3(-18.6f, topHeight, 57.1f);
        }

        // For KeepStair, the top platform (Keep_Base) is just beyond the top step (+climb).
        Vector3 frontEntry = new Vector3(topPos.x, topHeight, topPos.z) + climb * 0.5f;
        if (HasGroundAt(frontEntry + Vector3.up * 0.05f))
            return frontEntry;

        Vector3 side = Vector3.Cross(Vector3.up, climb).normalized;
        Vector3 back = topPos - climb * 0.6f;

        Vector3 best = new Vector3(topPos.x, topHeight, topPos.z);
        float bestScore = float.PositiveInfinity;

        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 candidate = new Vector3(
                back.x + side.x * 1.2f * s,
                topHeight + 0.05f,
                back.z + side.z * 1.2f * s);

            if (!HasGroundAt(candidate)) continue;

            float score = HorizontalDistance(transform.position, candidate);
            if (score < bestScore)
            {
                bestScore = score;
                best = new Vector3(candidate.x, topHeight, candidate.z);
            }
        }

        return best;
    }

    int FindStairRoute(Vector3 targetPosition, float targetGroundY, int targetStairRoute)
    {
        float maxStepUp = stepHeight + 1.0f;

        // If the Player is directly climbing a specific staircase (e.g. WallStair), follow that exact staircase!
        if (targetStairRoute >= 0 && targetStairRoute < stairRoutes.Count)
        {
            StairRoute directRoute = stairRoutes[targetStairRoute];
            if (Mathf.Abs(transform.position.y - directRoute.bottomHeight) <= 2.2f || FindStandingRoute() == targetStairRoute)
            {
                return targetStairRoute;
            }
        }

        int bestRoute = -1;
        float bestCost = float.PositiveInfinity;

        for (int i = 0; i < stairRoutes.Count; i++)
        {
            StairRoute route = stairRoutes[i];
            if (route.topHeight < transform.position.y + 0.5f) continue;

            // Ensure the bottom of this staircase is reachable from the enemy's current floor level
            if (route.bottomHeight > transform.position.y + maxStepUp) continue;

            float heightShortfall = targetGroundY - route.topHeight;
            if (heightShortfall > maxStepUp) continue;

            Vector3 bottom = route.steps[0].position;
            Vector3 top = route.steps[route.steps.Count - 1].position;
            if (HorizontalDistance(targetPosition, top) > 95f) continue;

            float cost = HorizontalDistance(transform.position, bottom)
                + HorizontalDistance(targetPosition, top)
                + Mathf.Abs(heightShortfall) * 12f;

            if (cost < bestCost)
            {
                bestCost = cost;
                bestRoute = i;
            }
        }

        // Multi-stage climb fallback (e.g. Ground 0m -> Keep Roof 22m -> Upper Tower 29m):
        // If no single staircase reaches targetGroundY in one hop, pick the reachable staircase
        // that climbs highest toward targetGroundY.
        if (bestRoute < 0)
        {
            for (int i = 0; i < stairRoutes.Count; i++)
            {
                StairRoute route = stairRoutes[i];
                if (route.topHeight <= transform.position.y + 0.5f) continue;
                if (route.bottomHeight > transform.position.y + maxStepUp) continue;

                Vector3 bottom = route.steps[0].position;
                Vector3 top = route.steps[route.steps.Count - 1].position;
                float heightShortfall = Mathf.Max(0f, targetGroundY - route.topHeight);

                float cost = HorizontalDistance(transform.position, bottom)
                    + HorizontalDistance(targetPosition, top) * 0.5f
                    + heightShortfall * 15f;

                if (cost < bestCost)
                {
                    bestCost = cost;
                    bestRoute = i;
                }
            }
        }

        return bestRoute;
    }

    int IdentifyStairRouteFromCollider(Collider c, Vector3 targetPosition)
    {
        if (c != null)
        {
            Transform ct = c.transform;
            string cname = c.name;
            for (int i = 0; i < stairRoutes.Count; i++)
            {
                List<Transform> steps = stairRoutes[i].steps;
                if (steps.Contains(ct)) return i;

                string firstStepName = steps[0].name;
                int underscore = firstStepName.IndexOf('_');
                if (underscore > 0)
                {
                    string prefix = firstStepName.Substring(0, underscore + 1);
                    if (cname.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
        }

        // Fallback geometric check in case the player is between treads or mid-step on a staircase
        for (int i = 0; i < stairRoutes.Count; i++)
        {
            StairRoute route = stairRoutes[i];
            if (targetPosition.y < route.bottomHeight + 0.1f || targetPosition.y > route.topHeight + 2.2f)
                continue;

            Vector3 startPos = route.steps[0].position;
            Vector3 endPos = route.steps[route.steps.Count - 1].position;
            float routeLen = HorizontalDistance(startPos, endPos);

            Vector3 fromStart = targetPosition - startPos;
            fromStart.y = 0f;
            float along = Vector3.Dot(fromStart, route.climbAxis);
            if (along < -0.45f || along > routeLen + 1.8f) continue;

            Vector3 lateral = fromStart - route.climbAxis * along;
            if (lateral.magnitude <= route.halfWidth + 0.35f)
                return i;
        }

        return -1;
    }

    float GetTargetGroundHeight(Vector3 targetPosition, out bool onRock, out int targetStairRoute, out bool onLedge)
    {
        onRock = false;
        onLedge = false;
        targetStairRoute = -1;
        Vector3 origin = targetPosition + Vector3.up * 0.5f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 15f, ~0, QueryTriggerInteraction.Ignore);

        float bestY = float.NegativeInfinity;
        Collider bestCollider = null;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (target != null && (c.transform == target || c.transform.IsChildOf(target))) continue;
            if (c.GetComponentInParent<EnemyChase>() != null) continue;
            if (Vector3.Dot(hits[i].normal, Vector3.up) < 0.35f) continue;

            if (hits[i].point.y > bestY)
            {
                bestY = hits[i].point.y;
                bestCollider = c;
            }
        }

        targetStairRoute = IdentifyStairRouteFromCollider(bestCollider, targetPosition);

        if (bestCollider != null)
        {
            Transform t = bestCollider.transform;
            while (t != null)
            {
                if (t.name.StartsWith("Rock", System.StringComparison.OrdinalIgnoreCase))
                {
                    onRock = true;
                }
                if (t.name.IndexOf("Ledge", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    onLedge = true;
                }
                t = t.parent;
            }

            if (!onLedge && Mathf.Abs(bestY - 11f) <= 1.6f
                && (Mathf.Abs(targetPosition.x) >= 37.5f || targetPosition.z <= 28.5f || targetPosition.z >= 71.5f))
            {
                onLedge = true;
            }

            return bestY;
        }

        if (Mathf.Abs(targetPosition.y - 11f) <= 1.8f
            && (Mathf.Abs(targetPosition.x) >= 37.5f || targetPosition.z <= 28.5f || targetPosition.z >= 71.5f))
        {
            onLedge = true;
        }

        return targetPosition.y;
    }

    int FindNearestStairStep(StairRoute route)
    {
        // If the enemy is on the ground outside the staircase corridor, always start from step 0 (the bottom entry)
        Vector3 fromStep0 = transform.position - route.steps[0].position;
        fromStep0.y = 0f;
        float along0 = Vector3.Dot(fromStep0, route.climbAxis);
        float lateral0 = (fromStep0 - route.climbAxis * along0).magnitude;
        float step0Top = GetStepTopHeight(route.steps[0]);

        if (lateral0 > route.halfWidth - 0.1f || transform.position.y < step0Top - 0.1f)
            return 0;

        int nearestStep = 0;
        float nearestCost = float.PositiveInfinity;

        for (int i = 0; i < route.steps.Count; i++)
        {
            Transform step = route.steps[i];
            float stepTopHeight = GetStepTopHeight(step);
            float cost = HorizontalDistance(transform.position, step.position)
                + Mathf.Abs(transform.position.y - stepTopHeight) * 4f;

            if (cost < nearestCost)
            {
                nearestCost = cost;
                nearestStep = i;
            }
        }

        return nearestStep;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    static bool IsInsideCastleCourtyard(Vector3 p)
    {
        return p.x > -42.5f && p.x < 42.5f && p.z > 25.0f && p.z < 75.5f;
    }

    Vector3 RouteGroundCourtyardAndGate(Vector3 destination, ref bool followingStairs)
    {
        Vector3 pos = transform.position;
        bool enemyInside = IsInsideCastleCourtyard(pos);
        bool destInside = IsInsideCastleCourtyard(destination);

        // 1. Inside Castle Courtyard -> Outside Castle (exit via Main Castle Gate at x=0, z=25)
        if (enemyInside && !destInside)
        {
            followingStairs = true;

            // If in the East Alley beside CastleKeepStair/Keep_Base, walk south to the Front Courtyard first
            if (pos.x > 21.5f && pos.z > 35.0f)
                return new Vector3(28.5f, 0f, 33.2f);

            // If behind Keep_Base or in the West Alley, walk south to the Front Courtyard first
            if (pos.z > 45.2f)
                return new Vector3(pos.x < 0f ? -24.0f : 28.5f, 0f, 33.2f);

            // In Front Courtyard: line up with the Inner Gate entrance before walking through the gate
            if (pos.z > 29.2f && Mathf.Abs(pos.x) > 2.3f)
                return new Vector3(0f, 0f, 30.5f);

            if (pos.z > 19.0f)
                return new Vector3(0f, 0f, 18.0f);

            return destination;
        }

        // 2. Outside Castle -> Inside Castle Courtyard (enter via Main Castle Gate at x=0, z=25)
        if (!enemyInside && destInside)
        {
            followingStairs = true;

            // If outside along the left/right side walls (z > 22), walk south to the front of the castle first
            if (pos.z > 22.0f && Mathf.Abs(pos.x) >= 42.0f)
                return new Vector3(pos.x < 0f ? -46.0f : 46.0f, 0f, 18.0f);

            // Line up with the Outer Gate entrance before walking north through the gate
            if (pos.z < 21.5f && Mathf.Abs(pos.x) > 2.3f)
                return new Vector3(0f, 0f, 18.0f);

            if (pos.z < 29.5f)
                return new Vector3(0f, 0f, 30.5f);

            return destination;
        }

        // 3. Both Enemy and Destination are INSIDE the Castle Courtyard: route around Keep_Base & CastleKeepStair
        if (enemyInside && destInside)
        {
            // East Alley is strictly east of CastleKeepStair (x > 25.0) and north of CastleKeepStair_0 (z > 36.5)
            bool enemyInEastAlley = pos.x > 24.8f && pos.z > 36.5f;
            bool destInEastAlley = destination.x > 25.2f && destination.z > 37.5f;

            if (enemyInEastAlley && !destInEastAlley && destination.x < 24.5f)
            {
                followingStairs = true;
                return new Vector3(28.0f, 0f, 34.0f);
            }

            if (!enemyInEastAlley && destInEastAlley && pos.x < 22.0f)
            {
                followingStairs = true;
                if (pos.x < -18.5f && pos.z > 36.0f)
                    return new Vector3(-24.0f, 0f, 33.5f);
                return new Vector3(28.0f, 0f, 34.0f);
            }

            bool enemyInWestAlley = pos.x < -18.5f && pos.z > 45.5f;
            bool destInWestAlley = destination.x < -18.5f && destination.z > 46.5f;

            if (enemyInWestAlley && !destInWestAlley && destination.z < 44.5f && destination.x > -18.0f)
            {
                followingStairs = true;
                return new Vector3(-24.0f, 0f, 33.5f);
            }

            if (!enemyInWestAlley && destInWestAlley && pos.z < 44.5f && pos.x > -18.0f)
            {
                followingStairs = true;
                return new Vector3(-24.0f, 0f, 33.5f);
            }
        }

        return destination;
    }

    Vector3 RouteKeepRoof(Vector3 destination, ref bool followingStairs)
    {
        Vector3 pos = transform.position;

        // Safe walkway corners around Keep_UpperTier + KeepTopStair (x: -8.0..11.3, z: 51.5..63.5)
        // and inside the 4 corner turrets (KeepTurret_FL/FR/BL/BR at |x| >= 14.6, z <= 50.4 / z >= 64.6)
        Vector3 sw = new Vector3(-12.0f, 22f, 49.2f);
        Vector3 nw = new Vector3(-12.0f, 22f, 65.6f);
        Vector3 ne = new Vector3(13.2f, 22f, 65.6f);
        Vector3 se = new Vector3(13.2f, 22f, 49.2f);

        // 1. Heading to the West walkway / WallToKeepStair_Landing (destination.x < -8.5f)
        if (destination.x < -8.5f)
        {
            // Already on the West walkway: walk straight to WallToKeepStair_Landing
            if (pos.x <= -8.8f && pos.z >= 48.5f && pos.z <= 66.2f)
                return destination;

            followingStairs = true;

            // On the East walkway (pos.x > 10.5f and middle Z): go to NE or SE corner first
            if (pos.x > 10.5f && pos.z >= 50.2f && pos.z <= 64.6f)
                return pos.z >= 57.5f ? ne : se;

            // On the North walkway (pos.z > 63.6f): walk west to NW corner
            if (pos.z >= 57.5f)
                return nw;

            // On the South walkway (pos.z < 57.5f, e.g. at bottom of KeepTopStair_0): walk west to SW corner
            return sw;
        }

        // 2. Heading to the East walkway / CastleKeepStair_Landing (destination.x > 11.2f) from the West side
        if (destination.x > 11.2f && pos.x < -8.2f)
        {
            followingStairs = true;
            if (pos.z >= 50.2f && pos.z <= 64.6f)
                return pos.z >= 57.5f ? nw : sw;
            return pos.z >= 57.5f ? ne : se;
        }

        // 3. Crossing North <-> South around Keep_UpperTier
        if (pos.z > 50.5f && destination.z < 49.5f && Mathf.Abs(destination.x) < 10f && pos.x > -8f)
        {
            followingStairs = true;
            return se;
        }
        if (pos.z < 49.5f && destination.z > 50.5f && Mathf.Abs(pos.x) < 10f && destination.x > -8f)
        {
            followingStairs = true;
            return se;
        }

        return destination;
    }

    Vector3 RouteAlongCastleWall(Vector3 destination, ref bool followingStairs)
    {
        // Ground-level routing through the Castle Gate and around Keep_Base / CastleKeepStair
        if (transform.position.y < 3.0f && destination.y < 3.5f)
            return RouteGroundCourtyardAndGate(destination, ref followingStairs);

        // 22m Keep Roof routing around Keep_UpperTier
        if (Mathf.Abs(transform.position.y - 22f) <= 1.8f && Mathf.Abs(destination.y - 22f) <= 1.8f)
            return RouteKeepRoof(destination, ref followingStairs);

        // Only apply 11m wall perimeter routing when both the enemy and destination are on the ~11m castle walls.
        if (Mathf.Abs(transform.position.y - 11f) > 1.2f || Mathf.Abs(destination.y - 11f) > 1.5f)
            return destination;

        Vector3 pos = transform.position;

        // 1. If standing on the WallStair top landing (x > -40.5, z = 45..49), step onto SideWall_L_Ledge (x = -41.8)
        // before walking elsewhere on the wall so the enemy never steps back down into the WallStair trench.
        if (pos.x > -40.4f && pos.x < -37.5f && pos.z > 44.5f && pos.z < 49.2f
            && (destination.z < 45.5f || destination.z > 48.6f || destination.x <= -40.4f))
        {
            followingStairs = true;
            if (pos.z < 46.2f)
                return new Vector3(-39.27f, 11f, 46.8f);
            return new Vector3(-41.8f, 11f, 46.8f);
        }

        // 2. Only when the enemy is NORTH of the WallStair trench (z > 45.5) and destination is on the WallStair
        // trench side (destination.x > -40.2 and z < 45.0), keep the enemy on SideWall_L_Ledge (x = -41.8).
        if (pos.x < -37.5f && pos.z > 45.5f && destination.x < -37.0f && destination.x > -40.2f && destination.z < 45.0f)
        {
            followingStairs = true;
            return new Vector3(-41.8f, 11f, 45.0f);
        }

        bool sameLeftWall = pos.x < -37.5f && destination.x < -37.5f;
        bool sameRightWall = pos.x > 37.5f && destination.x > 37.5f;
        bool sameFrontWall = pos.z < 27.5f && destination.z < 27.5f;
        bool sameBackWall = pos.z > 72.5f && destination.z > 72.5f;

        if (sameLeftWall || sameRightWall || sameFrontWall || sameBackWall)
        {
            // When walking along FrontWall or BackWall across x = ±37.92 (where Bastion_*_Merlon_0/5 sits at z = 25/75),
            // steer along the clear inner lane (z = 26.15 on FrontWall, z = 73.85 on BackWall) to avoid the merlon!
            if (sameFrontWall && ((pos.x < -36.5f && destination.x > -39.0f) || (pos.x > -39.0f && destination.x < -36.5f)
                || (pos.x > 36.5f && destination.x < 39.0f) || (pos.x < 39.0f && destination.x > 36.5f)))
            {
                return new Vector3(destination.x, destination.y, 26.15f);
            }
            if (sameBackWall && ((pos.x < -36.5f && destination.x > -39.0f) || (pos.x > -39.0f && destination.x < -36.5f)
                || (pos.x > 36.5f && destination.x < 39.0f) || (pos.x < 39.0f && destination.x > 36.5f)))
            {
                return new Vector3(destination.x, destination.y, 73.85f);
            }
            return destination;
        }

        // Safe inner pivot points on the 4 Bastion_*_Crown platforms that align with the open Ledge doorways
        // (avoiding the circular cliff edges and Bastion_*_Merlon_0..9)
        Vector3[] corners =
        {
            new Vector3(-41.8f, 11f, 26.15f), // 0: Front-Left (Bastion_FrontL_Crown safe pivot)
            new Vector3(-41.8f, 11f, 73.85f), // 1: Back-Left  (Bastion_BackL_Crown safe pivot)
            new Vector3(41.8f, 11f, 73.85f),  // 2: Back-Right (Bastion_BackR_Crown safe pivot)
            new Vector3(41.8f, 11f, 26.15f)   // 3: Front-Right(Bastion_FrontR_Crown safe pivot)
        };

        // Pick the corner on our current wall that leads shortest around the perimeter to destination.
        int bestCorner = -1;
        int bestDir = 1;
        float bestTotal = float.PositiveInfinity;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int startCorner = FindInitialWallCorner(pos, corners, dir);
            if (startCorner < 0) continue;

            float dist = HorizontalDistance(pos, corners[startCorner]);
            int curr = startCorner;
            for (int step = 0; step < 4; step++)
            {
                if (IsOnSameWallSegment(corners[curr], destination))
                {
                    dist += HorizontalDistance(corners[curr], destination);
                    break;
                }
                int next = (curr + dir + 4) % 4;
                dist += HorizontalDistance(corners[curr], corners[next]);
                curr = next;
            }

            if (dist < bestTotal)
            {
                bestTotal = dist;
                bestCorner = startCorner;
                bestDir = dir;
            }
        }

        if (bestCorner >= 0 && HorizontalDistance(pos, corners[bestCorner]) <= 1.2f)
        {
            int nextCorner = (bestCorner + bestDir + 4) % 4;
            if (IsOnSameWallSegment(corners[bestCorner], destination))
                return destination;
            followingStairs = true;
            return corners[nextCorner];
        }

        if (bestCorner >= 0)
        {
            followingStairs = true;
            return corners[bestCorner];
        }

        return destination;
    }

    static int FindInitialWallCorner(Vector3 pos, Vector3[] corners, int dir)
    {
        if (pos.x < -37.5f) return dir > 0 ? 1 : 0; // Left wall: +dir -> Back-Left (1), -dir -> Front-Left (0)
        if (pos.z > 72.5f) return dir > 0 ? 2 : 1;  // Back wall: +dir -> Back-Right (2), -dir -> Back-Left (1)
        if (pos.x > 37.5f) return dir > 0 ? 3 : 2;  // Right wall: +dir -> Front-Right (3), -dir -> Back-Right (2)
        if (pos.z < 27.5f) return dir > 0 ? 0 : 3;  // Front wall: +dir -> Front-Left (0), -dir -> Front-Right (3)
        return 0;
    }

    static bool IsOnSameWallSegment(Vector3 a, Vector3 b)
    {
        return (a.x < -37.5f && b.x < -37.5f)
            || (a.x > 37.5f && b.x > 37.5f)
            || (a.z < 27.5f && b.z < 27.5f)
            || (a.z > 72.5f && b.z > 72.5f);
    }

    Vector3 ComputeSeparation()
    {
        Vector3 push = Vector3.zero;
        Vector3 myPos = transform.position;
        float minGap = Mathf.Max(1.35f, minEnemySpacing);
        float radius = Mathf.Max(separationRadius, minGap + 0.7f);

        for (int i = 0; i < All.Count; i++)
        {
            EnemyChase other = All[i];
            if (other == null || other == this) continue;
            if (other.ragdoll != null && other.ragdoll.IsActive) continue;
            if (Mathf.Abs(myPos.y - other.transform.position.y) > 2.2f) continue;

            Vector3 offset = myPos - other.transform.position;
            offset.y = 0f;
            float dist = offset.magnitude;

            if (dist < 0.0001f)
            {
                float angle = (GetInstanceID() % 360) * Mathf.Deg2Rad;
                offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                dist = 0.0001f;
            }

            if (dist >= radius) continue;

            float t = 1f - dist / radius;
            float strength = dist < minGap ? (1.2f + (1f - dist / minGap) * 1.8f) : (t * t);
            push += (offset / dist) * strength;
        }

        return push;
    }

    float LimitStepForAllyAhead(Vector3 moveDir, float step, bool followingStairs)
    {
        if (step <= 0.0001f || moveDir.sqrMagnitude < 0.0001f) return 0f;

        Vector3 myPos = transform.position;
        float desiredGap = followingStairs ? Mathf.Max(1.35f, minEnemySpacing * 0.9f) : Mathf.Max(1.45f, minEnemySpacing);
        float corridorHalfWidth = followingStairs ? 0.95f : (desiredGap * 0.72f);
        float allowedStep = step;

        for (int i = 0; i < All.Count; i++)
        {
            EnemyChase other = All[i];
            if (other == null || other == this) continue;
            if (other.ragdoll != null && other.ragdoll.IsActive) continue;
            if (Mathf.Abs(myPos.y - other.transform.position.y) > 2.2f) continue;

            Vector3 toOther = other.transform.position - myPos;
            toOther.y = 0f;
            float ahead = Vector3.Dot(toOther, moveDir);
            if (ahead <= 0.02f || ahead > desiredGap + step + 0.35f) continue;

            Vector3 lateral = toOther - moveDir * ahead;
            if (lateral.magnitude <= corridorHalfWidth)
            {
                float maxAdvance = Mathf.Max(0f, ahead - desiredGap);
                if (maxAdvance < allowedStep)
                    allowedStep = maxAdvance;
            }
        }

        return allowedStep;
    }

    void ResolveEnemyOverlap(float dt, Vector3 toTarget, float distance, bool followingStairs, Vector3 currentMoveDir)
    {
        Vector3 myPos = transform.position;
        float desiredGap = followingStairs ? Mathf.Max(1.35f, minEnemySpacing * 0.88f) : Mathf.Max(1.45f, minEnemySpacing);
        Vector3 totalPush = Vector3.zero;

        for (int i = 0; i < All.Count; i++)
        {
            EnemyChase other = All[i];
            if (other == null || other == this) continue;
            if (other.ragdoll != null && other.ragdoll.IsActive) continue;
            if (Mathf.Abs(myPos.y - other.transform.position.y) > 2.2f) continue;

            Vector3 diff = myPos - other.transform.position;
            diff.y = 0f;
            float dist = diff.magnitude;

            if (dist >= desiredGap) continue;

            Vector3 awayDir;
            if (dist < 0.001f)
            {
                float angle = ((GetInstanceID() * 73) % 360) * Mathf.Deg2Rad;
                awayDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }
            else
            {
                awayDir = diff / dist;
            }

            float overlap = desiredGap - dist;

            // On stairs or narrow wall paths, keep the trailing enemy spaced back along the path
            // so separation never pushes an enemy sideways into a railing or off the stair edge
            if (followingStairs && currentMoveDir.sqrMagnitude > 0.001f)
            {
                float alongPath = Vector3.Dot(awayDir, currentMoveDir);
                if (alongPath < 0.1f)
                {
                    awayDir = -currentMoveDir.normalized;
                }
            }

            totalPush += awayDir * overlap;
        }

        if (totalPush.sqrMagnitude < 0.00001f) return;

        // Near the player, never let overlap resolution push an enemy past or behind the player;
        // instead spread enemies out side-by-side in front of the player
        if (!followingStairs && distance > 0.001f && distance <= stopDistance + 1.0f)
        {
            Vector3 dirToPlayer = toTarget / distance;
            float towardPlayer = Vector3.Dot(totalPush, dirToPlayer);
            if (towardPlayer > 0f)
            {
                totalPush -= dirToPlayer * towardPlayer;
                if (totalPush.sqrMagnitude < 0.0001f)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dirToPlayer).normalized;
                    totalPush = side * ((GetInstanceID() & 1) == 0 ? 0.5f : -0.5f);
                }
            }
        }

        float pushMag = totalPush.magnitude;
        if (pushMag < 0.0001f) return;

        float maxPushThisFrame = Mathf.Max(separationSpeed, 4.2f) * dt;
        float pushStep = Mathf.Min(pushMag * 0.55f, maxPushThisFrame);
        MoveWithCollision((totalPush / pushMag) * pushStep);
    }

    void MoveWithCollision(Vector3 delta)
    {
        float distance = delta.magnitude;
        if (distance < 0.0001f) return;

        Vector3 direction = delta / distance;

        // Never walk off a ledge: probe the ground just ahead of the feet and walk around
        // the edge instead of stepping into a drop.
        // Probe at least one body radius ahead, otherwise the capsule's centre walks past the
        // edge before the probe notices and the enemy drops anyway.
        float probeDistance = Mathf.Clamp(distance + 0.25f, 0.7f, 0.9f);
        if (!CanStepTo(transform.position + direction * probeDistance))
        {
            Vector3 edgeSide = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 slideDir = avoidanceSide < 0 ? -edgeSide : edgeSide;

            // The remembered avoidance side may be stale: always confirm the slide keeps ground
            // under the feet, otherwise flip (or stand still if both sides are a drop).
            if (!CanStepTo(transform.position + slideDir * probeDistance))
            {
                slideDir = -slideDir;
                avoidanceSide = avoidanceSide == 0 ? -1 : -avoidanceSide;
            }

            if (!CanStepTo(transform.position + slideDir * probeDistance))
                return;

            TryMove(slideDir, distance);
            return;
        }

        // A designated obstacle ahead: stop pushing into it and commit to a real left turn.
        if (Time.time >= turnLeftUntil && IsTurnLeftObstacleAhead(direction, distance))
        {
            Vector3 leftDir = Vector3.Cross(direction, Vector3.up).normalized;
            if (CanStepTo(transform.position + leftDir * probeDistance))
            {
                turnLeftUntil = Time.time + turnLeftDuration;
                turnLeftDirection = leftDir;
                return;
            }
        }

        Vector3 origin = transform.position + Vector3.up * 0.95f;

        RaycastHit hit;
        bool blocked = Physics.SphereCast(origin, 0.3f, direction, out hit, distance + 0.4f, ~0, QueryTriggerInteraction.Ignore);

        float allowed = GetAvailableDistance(direction, distance);
        if (allowed > 0.0001f)
            transform.position += direction * Mathf.Min(allowed, distance);

        if (allowed >= distance - 0.0001f)
        {
            avoidanceSide = 0;
            return;
        }

        float remaining = distance - Mathf.Max(0f, allowed);
        if (remaining <= 0.0001f) return;

        // Slide along whatever we ran into, so the enemy walks around the wall instead of
        // pushing straight into it and playing the run animation on the spot.
        if (blocked && hit.collider != null)
        {
            Collider blocker = hit.collider;
            bool isSelf = blocker.transform == transform || blocker.transform.IsChildOf(transform);
            bool isEnemy = blocker.GetComponentInParent<EnemyChase>() != null;
            bool isPlayer = blocker.GetComponentInParent<PlayerController>() != null;

            if (!isSelf && !isEnemy && !isPlayer)
            {
                Vector3 normal = hit.normal;
                normal.y = 0f;
                if (normal.sqrMagnitude > 0.0001f)
                {
                    normal.Normalize();
                    Vector3 slide = Vector3.ProjectOnPlane(direction, normal);
                    if (slide.sqrMagnitude > 0.0001f)
                    {
                        slide.Normalize();

                        float slideAllowed = GetAvailableDistance(slide, remaining);
                        if (slideAllowed > 0.001f
                            && CanStepTo(transform.position + slide * probeDistance))
                        {
                            transform.position += slide * Mathf.Min(slideAllowed, remaining);
                            return;
                        }

                        // Inner corner: slide the other way along the same wall
                        float backAllowed = GetAvailableDistance(-slide, remaining);
                        if (backAllowed > 0.001f
                            && CanStepTo(transform.position - slide * probeDistance))
                        {
                            transform.position += -slide * Mathf.Min(backAllowed, remaining);
                            return;
                        }
                    }
                }
            }
            else if (isEnemy || isPlayer)
            {
                return;
            }
        }

        // Last resort: step sideways to slip around the obstacle
        Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
        Vector3 left = side;
        Vector3 right = -side;

        if (avoidanceSide == 0)
        {
            float leftClearance = GetAvailableDistance(left, distance * 0.85f);
            float rightClearance = GetAvailableDistance(right, distance * 0.85f);
            if (Mathf.Abs(leftClearance - rightClearance) > 0.01f)
                avoidanceSide = leftClearance > rightClearance ? 1 : -1;
            else
                avoidanceSide = (GetInstanceID() & 1) == 0 ? 1 : -1;
        }

        TryMove(avoidanceSide > 0 ? left : right, distance * 0.85f);
    }

    bool IsTurnLeftBlocker(Collider blocker)
    {
        if (blocker == null || turnLeftBlockers == null) return false;

        for (int i = 0; i < turnLeftBlockers.Length; i++)
        {
            string entry = turnLeftBlockers[i];
            if (!string.IsNullOrEmpty(entry)
                && blocker.name.StartsWith(entry, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    bool IsTurnLeftObstacleAhead(Vector3 direction, float distance)
    {
        if (turnLeftBlockers == null || turnLeftBlockers.Length == 0) return false;

        Vector3 origin = transform.position + Vector3.up * 0.95f;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance + 0.45f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (IsTurnLeftBlocker(c)) return true;
        }

        return false;
    }

    bool TryMove(Vector3 direction, float distance)
    {
        float probeDistance = Mathf.Clamp(distance + 0.25f, 0.7f, 0.9f);
        if (!CanStepTo(transform.position + direction * probeDistance))
            return false;

        float allowed = GetAvailableDistance(direction, distance);
        if (allowed > 0.0001f)
            transform.position += direction * allowed;

        return allowed >= distance - 0.0001f;
    }

    float GetAvailableDistance(Vector3 direction, float distance)
    {
        Vector3 origin = transform.position + Vector3.up * 0.95f;
        const float radius = 0.3f;

        RaycastHit[] hits = Physics.SphereCastAll(origin, radius, direction, distance + 0.02f, ~0, QueryTriggerInteraction.Ignore);
        float allowed = distance;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i].collider;
            if (hit == null) continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.GetComponentInParent<EnemyChase>() != null) continue;
            // Already overlapping something: let it slide out instead of freezing in place
            if (hits[i].distance <= 0.0001f) continue;
            if (hits[i].distance < allowed)
                allowed = Mathf.Max(0f, hits[i].distance - 0.03f);
        }

        return allowed;
    }

    void ClampAwayFromBastionCrownEdges()
    {
        if (Mathf.Abs(transform.position.y - 11f) > 1.4f) return;

        Vector3 pos = transform.position;
        Vector2[] bastionCenters =
        {
            new Vector2(-42f, 25f),
            new Vector2(-42f, 75f),
            new Vector2(42f, 75f),
            new Vector2(42f, 25f)
        };

        for (int i = 0; i < 4; i++)
        {
            Vector2 c = bastionCenters[i];
            Vector2 p2 = new Vector2(pos.x, pos.z);
            float dist = Vector2.Distance(p2, c);
            if (dist > 4.8f || dist <= 3.7f) continue;

            float signX = c.x < 0f ? -1f : 1f;
            float signZ = c.y < 50f ? -1f : 1f;

            // Only clamp if outside the 3.7m-wide SideWall and Front/BackWall Ledge corridors
            bool onSideLedge = Mathf.Abs(pos.x - c.x) <= 1.8f && (pos.z - c.y) * (-signZ) > 0f;
            bool onFrontBackLedge = Mathf.Abs(pos.z - c.y) <= 1.8f && (pos.x - c.x) * (-signX) > 0f;

            if (!onSideLedge && !onFrontBackLedge)
            {
                Vector2 clamped = c + (p2 - c).normalized * 3.7f;
                transform.position = new Vector3(clamped.x, pos.y, clamped.y);
            }
        }
    }

    void UpdateVertical()
    {
        float groundY = SampleGround(transform.position);

        if (groundY > float.NegativeInfinity)
        {
            float above = groundY - transform.position.y;

            // Feet on or inside the surface: step up / depenetrate (never sink into stairs)
            if (above >= 0f && above <= stepHeight + 1f)
            {
                transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
                Land(groundY);
                return;
            }

            // Ground just below: follow it down
            if (above < 0f && -above <= groundDrop)
            {
                transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
                Land(groundY);
                return;
            }
        }

        // Nothing under our feet: fall
        if (!airborne)
        {
            airborne = true;
            fallPeakY = transform.position.y;
        }
        fallPeakY = Mathf.Max(fallPeakY, transform.position.y);

        fallSpeed += 25f * Time.deltaTime;
        float nextY = transform.position.y - fallSpeed * Time.deltaTime;
        bool landed = false;
        if (groundY > float.NegativeInfinity && nextY <= groundY)
        {
            nextY = groundY;
            landed = true;
        }

        transform.position = new Vector3(transform.position.x, nextY, transform.position.z);

        if (landed)
            Land(groundY);
    }

    float SampleGround(Vector3 position)
    {
        Vector3 origin = position + Vector3.up * 1.2f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);

        float groundY = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<EnemyChase>() != null) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (Vector3.Dot(hits[i].normal, Vector3.up) < 0.5f) continue;

            float y = hits[i].point.y;
            if (y > groundY)
                groundY = y;
        }

        return groundY;
    }

    bool HasGroundAt(Vector3 position)
    {
        float groundY = SampleGround(position);
        if (groundY <= float.NegativeInfinity) return false;
        return position.y - groundY <= maxStepDown;
    }

    bool CanStepTo(Vector3 position)
    {
        float groundY = SampleGround(position);
        if (groundY <= float.NegativeInfinity) return false;
        if (position.y - groundY > maxStepDown) return false;

        // When on an upper level chasing a target at or above our height (not descending stairs),
        // never step down onto descending stair treads.
        if (descendRoute < 0 && target != null
            && target.position.y >= transform.position.y - 0.5f
            && transform.position.y - groundY > 0.28f)
        {
            return false;
        }

        // With the target not above us, do not climb steps: walk around them instead
        // (unless actively climbing a stair route or navigating on the top platform toward a descend entry).
        if (targetIsBelow && activeStairRoute < 0 && (descendRoute < 0 || atDescendEntry) && groundY > transform.position.y + 0.15f) return false;

        return true;
    }

    void Land(float groundY)
    {
        fallSpeed = 0f;

        if (!airborne) return;
        airborne = false;

        float drop = fallPeakY - groundY;
        if (drop <= safeFallHeight) return;

        int damage = Mathf.Clamp(
            Mathf.CeilToInt((drop - safeFallHeight) * fallDamagePerMeter),
            1, Mathf.Max(1, maxFallDamage));

        Actor actor = GetComponent<Actor>();
        if (actor == null) return;

        Vector3 impactPoint = new Vector3(transform.position.x, groundY, transform.position.z);
        actor.TakeDamage(damage, impactPoint, Vector3.down);
    }

    bool HasLineOfSight(Vector3 origin, Vector3 point, Transform lookTarget)
    {
        Vector3 delta = point - origin;
        float distance = delta.magnitude;
        if (distance <= 0.05f) return true;

        RaycastHit[] blockers = Physics.RaycastAll(origin, delta / distance, distance - 0.02f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < blockers.Length; i++)
        {
            Collider blocker = blockers[i].collider;
            if (blocker == null) continue;
            if (blocker.transform == transform || blocker.transform.IsChildOf(transform)) continue;
            if (lookTarget != null && (blocker.transform == lookTarget || blocker.transform.IsChildOf(lookTarget))) continue;
            // Stair steps are walkable, not a sight blocker: otherwise an enemy standing on the
            // stairs (or at their foot) cannot see a target on the other side of a step and idles.
            if (blocker.name.StartsWith("WallStair", System.StringComparison.OrdinalIgnoreCase)
                || blocker.name.StartsWith("KeepStair", System.StringComparison.OrdinalIgnoreCase)) continue;
            return false;
        }

        return true;
    }

    void SetAnimSpeed(float value)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetFloat("Speed", value * waveSpeedMultiplier);
            animator.speed = (value > 0.05f && Time.time >= staggerUntil)
                ? Mathf.Lerp(1f, waveSpeedMultiplier, 0.7f)
                : 1f;
        }
    }
}
