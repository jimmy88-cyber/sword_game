using UnityEngine;

[DisallowMultipleComponent]
public class EnemyArcher : MonoBehaviour
{
    [Header("Archery Combat")]
    [Tooltip("ระยะสูงสุดที่ศัตรูนักธนูเริ่มเล็งและยิงธนูใส่ผู้เล่น (เมตร)")]
    public float shootRange = 28f;
    [Tooltip("ระยะที่ศัตรูนักธนูหยุดเดินเพื่อยืนยิง (เมตร)")]
    public float shootStopDistance = 14f;
    [Tooltip("ระยะใกล้สุดที่นักธนูจะถอยหลังรักษาระยะห่างขณะเล็งยิง (เมตร)")]
    public float backstepDistance = 5.5f;
    [Tooltip("ความเร็วในการก้าวถอยหลังรักษาระยะ (เมตร/วินาที)")]
    public float backstepSpeed = 2.2f;
    [Tooltip("เวลาในการง้างสายธนูก่อนยิงแต่ละนัด (วินาที)")]
    public float drawDuration = 1.0f;
    [Tooltip("เวลาค้างสายธนูที่ระยะง้างสุดก่อนปล่อยลูกธนู (วินาที)")]
    public float fullDrawHoldTime = 0.22f;
    [Tooltip("เวลาคูลดาวน์หลังยิงธนูแต่ละนัด (วินาที)")]
    public float shootCooldown = 1.6f;
    [Tooltip("ความเร็วลูกธนูที่ยิงออกไป (เมตร/วินาที)")]
    public float arrowSpeed = 36f;
    [Tooltip("แรงโน้มถ่วงของลูกธนู")]
    public float arrowGravity = 9.8f;
    [Tooltip("ดาเมจของลูกธนูต่อการยิงโดนผู้เล่น 1 นัด")]
    public int arrowDamage = 12;
    [Tooltip("มุมเอียงคันธนูขณะเล็งยิง (องศา)")]
    public float bowCantAngle = 14f;

    [Header("Bow & Arrow References")]
    public Transform bowHolder;
    public GameObject bowModel;
    public Transform wbStringBone;
    public Transform nockedArrow;
    public GameObject arrowPrefab;
    public AnimationClip bowDrawClip;
    public GameObject hitEffect;
    public AudioClip shootSound;
    public AudioClip arrowHitSound;

    private EnemyChase chase;
    private Ragdoll ragdoll;
    private Animator animator;

    private Transform spine1;
    private Transform spine2;
    private Transform neckBone;
    private Transform headBone;
    private Transform leftShoulder;
    private Transform leftArm;
    private Transform leftForeArm;
    private Transform leftHand;
    private Transform rightShoulder;
    private Transform rightArm;
    private Transform rightForeArm;
    private Transform rightHand;

    private float drawTimer;
    private float holdTimer;
    private float cooldownTimer = 0.5f;
    private float aimBlend;
    private float releaseRecoil;
    private bool isDrawing;
    private bool bowDropped;
    private GameObject spawnedDroppedBow;
    private Material arrowTrailMat;

    void Awake()
    {
        chase = GetComponent<EnemyChase>();
        ragdoll = GetComponent<Ragdoll>();
        animator = GetComponentInChildren<Animator>();

        if (chase != null)
        {
            chase.stopDistance = shootStopDistance;
            chase.attackRange = shootRange;
        }

        CacheBonesAndHideMeleeWeapons();
        SetupBowReferences();
    }

    public void CacheBonesAndHideMeleeWeapons()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            switch (t.name)
            {
                case "mixamorig:Spine1": spine1 = t; break;
                case "mixamorig:Spine2": spine2 = t; break;
                case "mixamorig:Neck": neckBone = t; break;
                case "mixamorig:Head": headBone = t; break;
                case "mixamorig:LeftShoulder": leftShoulder = t; break;
                case "mixamorig:LeftArm": leftArm = t; break;
                case "mixamorig:LeftForeArm": leftForeArm = t; break;
                case "mixamorig:LeftHand": leftHand = t; break;
                case "mixamorig:RightShoulder": rightShoulder = t; break;
                case "mixamorig:RightArm": rightArm = t; break;
                case "mixamorig:RightForeArm": rightForeArm = t; break;
                case "mixamorig:RightHand": rightHand = t; break;
                case "mixamorig:Sword_joint":
                case "mixamorig:Shield_joint":
                    t.localScale = Vector3.zero;
                    break;
            }
        }

        // Hide the melee sword & shield meshes on the Paladin model so the archer only carries a bow
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr == null) continue;
            if (smr.name == "Paladin_J_Nordstrom" || smr.name == "Paladin_J_Nordstrom_Helmet")
            {
                smr.enabled = false;
            }
        }

        WeaponDrop wd = GetComponent<WeaponDrop>();
        if (wd != null)
            wd.enabled = false;
    }

    public void SetupBowReferences()
    {
        PlayerController pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            if (arrowPrefab == null) arrowPrefab = pc.arrowPrefab;
            if (bowDrawClip == null) bowDrawClip = pc.bowDrawClip;
            if (hitEffect == null) hitEffect = pc.hitEffect;
            if (shootSound == null) shootSound = pc.swordSwing;
            if (arrowHitSound == null) arrowHitSound = pc.arrowHitSound;
        }

        if (bowHolder == null && leftHand != null)
        {
            bowHolder = leftHand.Find("ArcherBowHolder");
        }

        if (bowHolder != null)
        {
            // Place bow grip (WB.main) directly inside the closed left palm
            bowHolder.localPosition = new Vector3(0f, 0.075f, -0.028f);
            bowHolder.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);

            if (bowModel == null)
            {
                Transform b = bowHolder.Find("Wooden Bow");
                if (b != null) bowModel = b.gameObject;
            }
            if (nockedArrow == null)
            {
                nockedArrow = bowHolder.Find("NockedArrow");
            }
        }

        if (bowModel != null)
        {
            Animator bowAnim = bowModel.GetComponent<Animator>();
            if (bowAnim != null) bowAnim.enabled = false;

            SkinnedMeshRenderer bowSmr = bowModel.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (bowSmr != null) bowSmr.updateWhenOffscreen = true;

            if (wbStringBone == null)
            {
                wbStringBone = bowModel.transform.Find("Wooden Bow_1/WB.main/WB.string");
            }
        }
    }

    void Update()
    {
        if (ragdoll != null && ragdoll.IsActive)
        {
            if (!bowDropped)
                DropBowOnDeath();
            return;
        }

        Transform target = chase != null ? chase.target : null;
        if (target == null) return;

        PlayerHealth targetHealth = target.GetComponent<PlayerHealth>();
        if (targetHealth != null && targetHealth.IsDead)
        {
            isDrawing = false;
            drawTimer = 0f;
            holdTimer = 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, 0f, Time.deltaTime * 4f);
            return;
        }

        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;

        if (releaseRecoil > 0f)
            releaseRecoil = Mathf.MoveTowards(releaseRecoil, 0f, Time.deltaTime * 4.5f);

        Vector3 toTarget = target.position - transform.position;
        Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
        float horizDist = flatToTarget.magnitude;
        bool inRange = horizDist <= shootRange;
        bool canSee = inRange && HasLineOfSightToTarget(target);

        if (canSee)
        {
            aimBlend = Mathf.MoveTowards(aimBlend, 1f, Time.deltaTime * 5.5f);

            // Backstep smoothly if the player gets very close while the archer is aiming
            if (horizDist < backstepDistance && horizDist > 0.2f)
            {
                Vector3 backDir = -flatToTarget / horizDist;
                Vector3 checkOrigin = transform.position + Vector3.up * 0.8f;
                float step = backstepSpeed * Time.deltaTime;
                bool blockedBehind = Physics.SphereCast(checkOrigin, 0.35f, backDir, out _, step + 0.45f, ~0, QueryTriggerInteraction.Ignore);
                bool hasGroundBehind = Physics.Raycast(transform.position + backDir * (step + 0.35f) + Vector3.up * 0.6f, Vector3.down, 1.4f, ~0, QueryTriggerInteraction.Ignore);
                if (!blockedBehind && hasGroundBehind)
                {
                    transform.position += backDir * step;
                }
            }

            if (cooldownTimer <= 0f)
            {
                if (!isDrawing)
                {
                    isDrawing = true;
                    drawTimer = 0f;
                    holdTimer = 0f;
                    if (nockedArrow != null)
                        nockedArrow.gameObject.SetActive(true);
                }

                float dur = Mathf.Max(0.25f, drawDuration);
                if (drawTimer < dur)
                {
                    drawTimer = Mathf.Min(dur, drawTimer + Time.deltaTime);
                }
                else
                {
                    holdTimer += Time.deltaTime;
                    if (holdTimer >= Mathf.Max(0f, fullDrawHoldTime))
                    {
                        FireArrowAtTarget(target);
                    }
                }
            }
        }
        else
        {
            isDrawing = false;
            drawTimer = 0f;
            holdTimer = 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, 0f, Time.deltaTime * 4f);
            if (bowDrawClip != null && bowModel != null)
                bowDrawClip.SampleAnimation(bowModel, 0f);
        }
    }

    void LateUpdate()
    {
        if (ragdoll != null && ragdoll.IsActive) return;

        Transform target = chase != null ? chase.target : null;
        Vector3 defaultAimPoint = transform.position + Vector3.up * 1.38f + transform.forward * 12f;
        Vector3 aimPoint = target != null ? GetTargetAimPoint(target) : defaultAimPoint;

        float draw01 = isDrawing ? Mathf.Clamp01(drawTimer / Mathf.Max(0.25f, drawDuration)) : 0f;
        // Smooth ease-out curve for realistic bowstring draw tension
        float smoothDraw = 1f - (1f - draw01) * (1f - draw01);

        ApplyArcheryPose(aimPoint, smoothDraw, aimBlend);
    }

    public void ApplyArcheryPose(Vector3 aimPoint, float draw01, float blend)
    {
        if (leftHand == null || rightHand == null)
            CacheBonesAndHideMeleeWeapons();
        if (bowHolder == null || wbStringBone == null)
            SetupBowReferences();

        if (bowDrawClip != null && bowModel != null)
        {
            bowDrawClip.SampleAnimation(bowModel, draw01 * 0.40f);
        }

        if (blend > 0.001f && leftArm != null && leftForeArm != null && leftHand != null &&
            rightArm != null && rightForeArm != null && rightHand != null)
        {
            Vector3 chestPos = spine2 != null ? spine2.position : (transform.position + Vector3.up * 1.35f);
            Vector3 aimDir = (aimPoint - chestPos).normalized;
            if (aimDir.sqrMagnitude < 0.0001f) aimDir = transform.forward;

            Vector3 flatAim = new Vector3(aimDir.x, 0f, aimDir.z);
            if (flatAim.sqrMagnitude < 0.0001f) flatAim = transform.forward;
            flatAim.Normalize();

            // 1. Turn upper torso ~48 degrees sideways (classical archer stance: left shoulder toward target, right shoulder back)
            if (spine1 != null)
            {
                Quaternion spine1Target = Quaternion.AngleAxis(20f, Vector3.up) * spine1.rotation;
                spine1.rotation = Quaternion.Slerp(spine1.rotation, spine1Target, blend);
            }
            if (spine2 != null)
            {
                Quaternion spine2Target = Quaternion.AngleAxis(28f, Vector3.up) * spine2.rotation;
                spine2.rotation = Quaternion.Slerp(spine2.rotation, spine2Target, blend);
            }

            // 2. Keep Head looking directly at the target
            if (headBone != null)
            {
                Quaternion headLook = Quaternion.LookRotation(aimDir, Vector3.up);
                headBone.rotation = Quaternion.Slerp(headBone.rotation, headLook, blend * 0.9f);
            }

            // 3. Pose Left Arm (Bow Arm) extending from left shoulder toward aimDir with slight bow cant angle
            Vector3 leftHandAimDir = (aimPoint - leftArm.position).normalized;
            if (leftHandAimDir.sqrMagnitude < 0.0001f) leftHandAimDir = aimDir;

            Quaternion cantRot = Quaternion.AngleAxis(-bowCantAngle, leftHandAimDir);
            Vector3 bowUpDir = cantRot * Vector3.ProjectOnPlane(Vector3.up, leftHandAimDir).normalized;
            if (bowUpDir.sqrMagnitude < 0.0001f) bowUpDir = Vector3.up;

            // In Mixamo LeftArm/LeftForeArm/LeftHand:
            // +Y (up) points down the arm toward the hand
            // +X (right) points along the thumb (top of fist = bowUpDir)
            // +Z (forward) = Cross(X, Y) = Cross(bowUpDir, leftHandAimDir)
            Vector3 leftArmFwd = Vector3.Cross(bowUpDir, leftHandAimDir).normalized;
            Quaternion targetLeftRot = Quaternion.LookRotation(leftArmFwd, leftHandAimDir);

            leftArm.rotation = Quaternion.Slerp(leftArm.rotation, targetLeftRot, blend);
            leftForeArm.rotation = Quaternion.Slerp(leftForeArm.rotation, targetLeftRot, blend);
            leftHand.rotation = Quaternion.Slerp(leftHand.rotation, targetLeftRot, blend);

            // Position BowHolder & orient Wooden Bow directly along shootDir
            if (bowHolder != null)
            {
                bowHolder.localPosition = new Vector3(0f, 0.075f, -0.028f);
                Vector3 shootDir = (aimPoint - bowHolder.position).normalized;
                if (shootDir.sqrMagnitude < 0.0001f) shootDir = leftHandAimDir;
                bowHolder.rotation = Quaternion.LookRotation(shootDir, bowUpDir);
            }

            //Re-sample bow draw animation so wbStringBone world position reflects the updated bowHolder transform
            if (bowDrawClip != null && bowModel != null)
            {
                bowDrawClip.SampleAnimation(bowModel, draw01 * 0.40f);
            }

            // 4. Solve Two-Bone Analytical IK for Right Arm (Draw Hand) to pull wbStringBone back to the cheek!
            Vector3 stringWorldPos = wbStringBone != null
                ? wbStringBone.position
                : (bowHolder != null ? bowHolder.TransformPoint(new Vector3(0f, 0f, Mathf.Lerp(-0.12f, -0.65f, draw01))) : rightHand.position);

            // Add subtle release recoil kick backward when an arrow is just fired
            if (releaseRecoil > 0.001f && bowHolder != null)
            {
                stringWorldPos = bowHolder.position - bowHolder.forward * Mathf.Lerp(0.45f, 0.68f, releaseRecoil) + Vector3.up * (0.04f * releaseRecoil);
            }

            Vector3 rightSideDir = Vector3.Cross(Vector3.up, flatAim).normalized;
            Vector3 elbowPoleDir = (-flatAim * 0.65f + rightSideDir * 0.72f + Vector3.up * 0.25f).normalized;

            SolveTwoBoneArmIK(rightArm, rightForeArm, rightHand, stringWorldPos, elbowPoleDir, -leftHandAimDir, blend);
        }

        // 5. Lock NockedArrow tail onto wbStringBone and shaft through bowHolder
        if (bowHolder != null && nockedArrow != null && nockedArrow.gameObject.activeSelf)
        {
            Vector3 stringPos = wbStringBone != null
                ? wbStringBone.position
                : bowHolder.TransformPoint(new Vector3(0f, 0f, Mathf.Lerp(-0.10f, -0.67f, draw01)));

            Vector3 arrowRestPos = bowHolder.position + bowHolder.right * -0.015f + bowHolder.up * 0.02f;
            Vector3 arrowDir = (arrowRestPos - stringPos).normalized;
            if (arrowDir.sqrMagnitude < 0.0001f) arrowDir = bowHolder.forward;

            // Arrow.prefab shaft points along +Y, tail is at y = -0.09f
            nockedArrow.rotation = Quaternion.LookRotation(arrowDir, bowHolder.up) * Quaternion.Euler(90f, 0f, 0f);
            nockedArrow.position = stringPos + arrowDir * 0.09f;
        }
    }

    static void SolveTwoBoneArmIK(
        Transform upperArm,
        Transform foreArm,
        Transform hand,
        Vector3 targetFingerPos,
        Vector3 poleDir,
        Vector3 handFingerDir,
        float weight)
    {
        Vector3 p0 = upperArm.position;
        float l1 = Vector3.Distance(upperArm.position, foreArm.position);
        float l2 = Vector3.Distance(foreArm.position, hand.position) + 0.06f; // include wrist-to-fingers offset
        if (l1 < 0.01f) l1 = 0.25f;
        if (l2 < 0.01f) l2 = 0.27f;

        Vector3 toTarget = targetFingerPos - p0;
        float dist = toTarget.magnitude;
        float maxReach = (l1 + l2) * 0.992f;
        float minReach = Mathf.Abs(l1 - l2) + 0.02f;
        float clampedDist = Mathf.Clamp(dist, minReach, maxReach);

        Vector3 dirToTarget = dist > 0.0001f ? toTarget / dist : Vector3.forward;

        // Law of cosines for shoulder angle
        float cosA = Mathf.Clamp((l1 * l1 + clampedDist * clampedDist - l2 * l2) / (2f * l1 * clampedDist), -0.99f, 0.99f);
        float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

        Vector3 bendNormal = Vector3.Cross(dirToTarget, poleDir);
        if (bendNormal.sqrMagnitude < 0.0001f)
            bendNormal = Vector3.Cross(dirToTarget, Vector3.up);
        bendNormal.Normalize();

        Vector3 inPlanePole = Vector3.Cross(bendNormal, dirToTarget).normalized;
        Vector3 upperDir = (dirToTarget * cosA + inPlanePole * sinA).normalized;
        Vector3 elbowPos = p0 + upperDir * l1;
        Vector3 lowerDir = (targetFingerPos - elbowPos).normalized;
        if (lowerDir.sqrMagnitude < 0.0001f) lowerDir = dirToTarget;

        // In Mixamo arm bones, +Y (up) is the bone direction toward the child joint
        Vector3 upperFwd = Vector3.Cross(bendNormal, upperDir).normalized;
        if (upperFwd.sqrMagnitude > 0.0001f)
        {
            Quaternion targetUpperRot = Quaternion.LookRotation(upperFwd, upperDir);
            upperArm.rotation = Quaternion.Slerp(upperArm.rotation, targetUpperRot, weight);
        }

        Vector3 lowerFwd = Vector3.Cross(bendNormal, lowerDir).normalized;
        if (lowerFwd.sqrMagnitude > 0.0001f)
        {
            Quaternion targetLowerRot = Quaternion.LookRotation(lowerFwd, lowerDir);
            foreArm.rotation = Quaternion.Slerp(foreArm.rotation, targetLowerRot, weight);
        }

        Vector3 hDir = (lowerDir * 0.65f + handFingerDir * 0.35f).normalized;
        Vector3 handFwd = Vector3.Cross(Vector3.up, hDir);
        if (handFwd.sqrMagnitude < 0.0001f) handFwd = lowerFwd;
        handFwd.Normalize();
        Quaternion targetHandRot = Quaternion.LookRotation(handFwd, hDir);
        hand.rotation = Quaternion.Slerp(hand.rotation, targetHandRot, weight);
    }

    Vector3 GetTargetAimPoint(Transform target)
    {
        if (target == null) return transform.position + transform.forward * 10f;
        CharacterController cc = target.GetComponent<CharacterController>();
        if (cc != null)
        {
            return target.position + cc.center + Vector3.up * (cc.height * 0.16f);
        }
        return target.position + Vector3.up * 1.18f;
    }

    bool HasLineOfSightToTarget(Transform target)
    {
        Vector3 origin = transform.position + Vector3.up * 1.45f;
        Vector3 aimPoint = GetTargetAimPoint(target);
        Vector3 delta = aimPoint - origin;
        float dist = delta.magnitude;
        if (dist <= 0.1f) return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, delta / dist, dist - 0.1f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (col.transform == target || col.transform.IsChildOf(target)) continue;
            if (col.GetComponentInParent<ArrowProjectile>() != null) continue;
            return false;
        }
        return true;
    }

    void FireArrowAtTarget(Transform target)
    {
        isDrawing = false;
        drawTimer = 0f;
        holdTimer = 0f;
        releaseRecoil = 1f;
        cooldownTimer = Mathf.Max(0.4f, shootCooldown);

        if (nockedArrow != null)
            nockedArrow.gameObject.SetActive(false);

        if (bowDrawClip != null && bowModel != null)
            bowDrawClip.SampleAnimation(bowModel, 0f);

        Vector3 spawnPos = bowHolder != null
            ? bowHolder.position + bowHolder.forward * 0.22f
            : transform.position + Vector3.up * 1.38f + transform.forward * 0.55f;

        if (shootSound != null)
        {
            AudioSource.PlayClipAtPoint(shootSound, spawnPos, 0.9f * BackgroundMusicManager.SfxVolume);
        }

        if (arrowPrefab == null || target == null) return;

        Vector3 targetPoint = GetTargetAimPoint(target);
        // Lead moving player slightly based on horizontal velocity if CharacterController is moving
        CharacterController targetCC = target.GetComponent<CharacterController>();
        if (targetCC != null)
        {
            Vector3 horizVel = new Vector3(targetCC.velocity.x, 0f, targetCC.velocity.z);
            float approxTime = Vector3.Distance(spawnPos, targetPoint) / Mathf.Max(10f, arrowSpeed);
            targetPoint += horizVel * Mathf.Min(0.45f, approxTime * 0.55f);
        }

        Vector3 toTarget = targetPoint - spawnPos;
        float dist = toTarget.magnitude;
        float spd = Mathf.Max(10f, arrowSpeed);
        float flightTime = dist / spd;

        // Ballistic gravity drop compensation: aim higher by 0.5 * g * t^2
        Vector3 compensatedPoint = targetPoint + Vector3.up * (0.5f * arrowGravity * flightTime * flightTime);
        Vector3 launchDir = (compensatedPoint - spawnPos).normalized;

        GameObject arrowGO = Instantiate(arrowPrefab, spawnPos, Quaternion.LookRotation(launchDir) * Quaternion.Euler(90f, 0f, 0f));
        arrowGO.name = "EnemyFiredArrow";
        ArrowProjectile proj = arrowGO.GetComponent<ArrowProjectile>();
        if (proj == null) proj = arrowGO.AddComponent<ArrowProjectile>();
        proj.gravity = arrowGravity;

        // Attach a visible wind streak TrailRenderer so the player can see incoming arrows flying toward them
        AttachArrowFlightTrail(arrowGO);

        proj.Launch(launchDir, spd, arrowDamage, ~0, transform, hitEffect, arrowHitSound);
    }

    void AttachArrowFlightTrail(GameObject arrowGO)
    {
        if (arrowGO == null) return;
        TrailRenderer tr = arrowGO.GetComponent<TrailRenderer>();
        if (tr == null) tr = arrowGO.AddComponent<TrailRenderer>();

        tr.time = 0.22f;
        tr.startWidth = 0.045f;
        tr.endWidth = 0.005f;
        tr.minVertexDistance = 0.05f;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;

        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.92f, 0.72f), 0f),
                new GradientColorKey(new Color(1f, 0.75f, 0.45f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.65f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        tr.colorGradient = grad;

        if (arrowTrailMat == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s != null) arrowTrailMat = new Material(s) { name = "EnemyArrowTrailMat" };
        }
        if (arrowTrailMat != null)
            tr.sharedMaterial = arrowTrailMat;
    }

    void DropBowOnDeath()
    {
        bowDropped = true;

        if (nockedArrow != null)
            nockedArrow.gameObject.SetActive(false);

        if (bowModel == null) return;

        SkinnedMeshRenderer smr = bowModel.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null && smr.sharedMesh != null)
        {
            Mesh baked = new Mesh { name = "WoodenBow_Dropped" };
            smr.BakeMesh(baked, true);
            baked.RecalculateBounds();

            GameObject dropGO = new GameObject("Bow_Dropped");
            dropGO.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            dropGO.transform.localScale = Vector3.one;

            dropGO.AddComponent<MeshFilter>().sharedMesh = baked;
            MeshRenderer mr = dropGO.AddComponent<MeshRenderer>();
            mr.sharedMaterials = smr.sharedMaterials;

            BoxCollider box = dropGO.AddComponent<BoxCollider>();
            box.center = baked.bounds.center;
            Vector3 sz = baked.bounds.size;
            box.size = new Vector3(Mathf.Max(sz.x, 0.08f), Mathf.Max(sz.y, 0.08f), Mathf.Max(sz.z, 0.08f));

            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                if (c != null) Physics.IgnoreCollision(box, c, true);
            }

            Rigidbody rb = dropGO.AddComponent<Rigidbody>();
            rb.mass = 1.0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.AddForce((transform.forward * 0.4f + Vector3.up * 0.6f) * 2.0f, ForceMode.Impulse);

            spawnedDroppedBow = dropGO;
        }

        if (bowHolder != null)
            bowHolder.gameObject.SetActive(false);
    }

    public void OnRevive()
    {
        bowDropped = false;
        isDrawing = false;
        drawTimer = 0f;
        holdTimer = 0f;
        cooldownTimer = 0.6f;
        releaseRecoil = 0f;

        if (spawnedDroppedBow != null)
        {
            Destroy(spawnedDroppedBow);
            spawnedDroppedBow = null;
        }

        CacheBonesAndHideMeleeWeapons();
        SetupBowReferences();

        if (bowHolder != null)
            bowHolder.gameObject.SetActive(true);
        if (nockedArrow != null)
            nockedArrow.gameObject.SetActive(true);
        if (bowDrawClip != null && bowModel != null)
            bowDrawClip.SampleAnimation(bowModel, 0f);
    }
}
