using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    PlayerInput playerInput;
    PlayerInput.MainActions input;

    CharacterController controller;
    Animator animator;
    AudioSource audioSource;
    PlayerHealth playerHealth;

    [Header("Controller")]
    public float moveSpeed = 5;
    public float gravity = -9.8f;
    public float jumpHeight = 1.2f;
    public float sprintMultiplier = 1.6f;
    public float sprintAnimationMultiplier = 1.35f;

    [Header("Fall Damage")]
    [Tooltip("Falls shorter than this height (meters) deal no damage.")]
    public float safeFallHeight = 3.2f;
    [Tooltip("HP damage dealt per meter fallen beyond safeFallHeight.")]
    public float fallDamagePerMeter = 8f;
    [Tooltip("Maximum HP damage a single fall can deal.")]
    public int maxFallDamage = 100;

    Vector3 _PlayerVelocity;

    bool isGrounded;
    bool isSprinting;
    bool isAirborne;
    float fallPeakY;

    [Header("Camera")]
    public Camera cam;
    public float sensitivity;

    float xRotation = 0f;

    [Header("Weapons & Bow")]
    public int currentWeapon = 0; // 0 = Sword, 1 = Wooden Bow, 2 = Katana, 3 = Axe_ds(1)_low, 4 = DargonSlayersword
    public GameObject swordWeapon;
    public GameObject katanaWeapon;
    public GameObject axeWeapon;
    public GameObject dragonSlayerWeapon;

    [Header("Axe (heavy, two-handed)")]
    [Tooltip("Damage multiplier applied while the axe is equipped.")]
    public float axeDamageMultiplier = 2f;
    [Tooltip("Attack cooldown multiplier while the axe is equipped.")]
    public float axeCooldownMultiplier = 1.6f;
    [Tooltip("Animator playback speed for axe attack clips.")]
    [Range(0.3f, 1f)]
    public float axeSwingSpeed = 0.65f;
    [Tooltip("Whoosh pitch for axe swings.")]
    public float axeSwingPitch = 0.85f;

    public Transform bowHolder;
    public GameObject bowModel;
    public Transform wbStringBone;
    public Transform nockedArrow;
    public GameObject arrowPrefab;
    public AnimationClip bowDrawClip;
    public float bowDrawDuration = 0.65f;
    public float minArrowSpeed = 7f;
    public float arrowSpeed = 48f;
    public int arrowDamage = 1;
    public AudioClip arrowHitSound;

    [Header("Kick (F Key)")]
    public Transform kickHolder;
    public GameObject kickModel;
    public AnimationClip kickClip;
    public float kickDuration = 1.0f;
    public float kickRange = 2.8f;
    public int kickDamage = 1;
    public float kickKnockback = 4.5f;

    [Header("Weapon Switch Animation & Shadow")]
    public float weaponSwitchDuration = 0.42f;
    public Transform playerShadowBody;

    private Animator shadowAnimator;
    private Renderer shadowSwordRenderer;
    private bool isSwitchingWeapon = false;
    private float weaponSwitchTimer = 0f;

    private Transform armsTransform;
    private Transform kickSpineBone;
    private Transform kickLeftLegBone;
    private bool isKicking = false;
    private float kickTimer = 0f;
    private bool kickHitDealt = false;
    private Transform shoulderL;
    private Transform upperL;
    private Transform lowerL;
    private Transform wristL;
    private Transform upperR;
    private Transform lowerR;
    private Transform wristR;
    private Transform thumb1R, thumb2R, thumb3R, thumbEndR;
    private Transform index1R, index2R, index3R, index4R, indexEndR;
    private Transform middle1R, middle2R, middle3R, middle4R;
    private Transform ring1R, ring2R, ring3R, ring4R;
    private Transform pinky1R, pinky2R, pinky3R, pinky4R;

    private Vector3 defaultArmsLocalPos;
    private Vector3 defaultCamLocalPos;
    private float baseCamFov = 60f;
    private Vector3 defaultUpperLLocalPos;
    private Vector3 defaultLowerLLocalPos;
    private Vector3 defaultWristLLocalPos;
    private Quaternion defaultShoulderLLocalRot;
    private Quaternion defaultUpperLLocalRot;
    private Quaternion defaultLowerLLocalRot;
    private Quaternion defaultWristLLocalRot;
    private Quaternion defaultUpperRLocalRot;
    private Quaternion defaultLowerRLocalRot;
    private Quaternion defaultWristRLocalRot;
    private readonly List<Quaternion> defaultFingerLocalRotsL = new List<Quaternion>();

    private TrailRenderer shortSwordTrail;
    private TrailRenderer katanaTrail;
    private TrailRenderer axeTrail;
    private TrailRenderer dragonSlayerTrail;
    private Material generatedTrailMaterial;

    private readonly List<Transform> fingerBonesR = new List<Transform>();
    private readonly List<Transform> fingerBonesL = new List<Transform>();

    private bool isDrawingBow = false;
    private float bowDrawTimer = 0f;
    private float bowReloadTimer = 0f;
    private float bowAimBlend = 0f;

    [Header("Axe Two-Hand Grip")]
    [Tooltip("Grip point on the axe, in the axe's local space (haft runs along local Z).")]
    public Vector3 axeGripLocalPos = new Vector3(0f, 0f, 0.02f);
    [Tooltip("Left wrist rotation offset from the right hand, degrees.")]
    public Vector3 axeGripLocalEuler = new Vector3(0f, 180f, 0f);
    [Tooltip("Maximum distance the left hand may be pulled from the left elbow (m).")]
    public float axeGripMaxStretch = 0.2353f;
    [Tooltip("How far the right arm is swung toward the body centre while gripping the axe (degrees).")]
    public float axeHoldYaw = 28f;
    [Tooltip("How far the right arm is pitched up while gripping the axe (degrees).")]
    public float axeHoldPitch = 10f;
    [Tooltip("How far the axe is leaned forward at the wrist so the head stays in frame (degrees).")]
    public float axeHoldLean = 18f;
    [Tooltip("Screen-space roll of the axe at the wrist, tilting the head toward the left (degrees).")]
    public float axeHoldRoll = 14f;
    private float axeGripBlend;
    private float axeHoldBlend;
    private float axeSwingTimer;
    private float axeSwingDuration = 0.58f;
    private float scrollCooldown = 0f;
    private bool forceBowHold = false;
    private bool isChargingSword;
    private float swordChargeTimer;

    public bool IsDrawingBow => isDrawingBow;
    public float BowDrawProgress => Mathf.Clamp01(bowDrawTimer / Mathf.Max(0.01f, bowDrawDuration));
    public float SwordChargeProgress => Mathf.Clamp01(swordChargeTimer / Mathf.Max(0.01f, swordChargeDuration));

    void Awake()
    { 
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        audioSource = GetComponent<AudioSource>();
        playerHealth = GetComponent<PlayerHealth>();

        if (cam == null)
            cam = GetComponentInChildren<Camera>();
        if (cam != null)
        {
            baseCamFov = cam.fieldOfView;
            defaultCamLocalPos = cam.transform.localPosition;
        }

        SetupWeaponReferences();
        SetupSwordAnimationEvents();
        SetupBladeTrails();

        playerInput = new PlayerInput();
        input = playerInput.Main;
        AssignInputs();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        fallPeakY = transform.position.y;
        EquipWeapon(currentWeapon);
    }

    void SetupWeaponReferences()
    {
        if (animator != null)
        {
            armsTransform = animator.transform;
            defaultArmsLocalPos = armsTransform.localPosition;

            shoulderL = armsTransform.Find("CharacterArmature/Chest/Shoulder.L");
            if (shoulderL != null)
            {
                defaultShoulderLLocalRot = shoulderL.localRotation;
                upperL = shoulderL.Find("UpperArm.L");
            }
            if (upperL != null)
            {
                lowerL = upperL.Find("LowerArm.L");
                if (lowerL != null) wristL = lowerL.Find("Wrist.L");
            }

            upperR = armsTransform.Find("CharacterArmature/Chest/Shoulder.R/UpperArm.R");
            if (upperR != null)
            {
                defaultUpperRLocalRot = upperR.localRotation;
                lowerR = upperR.Find("LowerArm.R");
                if (lowerR != null)
                {
                    defaultLowerRLocalRot = lowerR.localRotation;
                    wristR = lowerR.Find("Wrist.R");
                    if (wristR != null) defaultWristRLocalRot = wristR.localRotation;
                }
            }

            if (upperL != null)
            {
                defaultUpperLLocalPos = upperR != null ? upperR.localPosition : new Vector3(0f, 0.0630f, 0f);
                upperL.localPosition = defaultUpperLLocalPos;
                defaultUpperLLocalRot = upperL.localRotation;
            }
            if (lowerL != null)
            {
                defaultLowerLLocalPos = lowerR != null ? lowerR.localPosition : new Vector3(0f, 0.1818f, 0f);
                lowerL.localPosition = defaultLowerLLocalPos;
                defaultLowerLLocalRot = lowerL.localRotation;
            }
            if (wristL != null)
            {
                defaultWristLLocalPos = wristR != null ? wristR.localPosition : new Vector3(0f, 0.2353f, 0f);
                wristL.localPosition = defaultWristLLocalPos;
                defaultWristLLocalRot = wristL.localRotation;
            }

            // Disable legacy static PaladinHand meshes that do not follow finger bones
            if (wristL != null)
            {
                Transform handL = wristL.Find("PaladinHand_L");
                if (handL != null) handL.gameObject.SetActive(false);
            }
            if (wristR != null)
            {
                Transform handR = wristR.Find("PaladinHand_R");
                if (handR != null) handR.gameObject.SetActive(false);

                thumb1R = wristR.Find("Thumb1.R");
                thumb2R = wristR.Find("Thumb1.R/Thumb2.R");
                thumb3R = wristR.Find("Thumb1.R/Thumb2.R/Thumb3.R");
                thumbEndR = wristR.Find("Thumb1.R/Thumb2.R/Thumb3.R/Thumb3.R_end");

                index1R = wristR.Find("Index1.R");
                index2R = wristR.Find("Index1.R/Index2.R");
                index3R = wristR.Find("Index1.R/Index2.R/Index3.R");
                index4R = wristR.Find("Index1.R/Index2.R/Index3.R/Index4.R");
                indexEndR = wristR.Find("Index1.R/Index2.R/Index3.R/Index4.R/Index4.R_end");

                middle1R = wristR.Find("Middle1.R");
                middle2R = wristR.Find("Middle1.R/Middle2.R");
                middle3R = wristR.Find("Middle1.R/Middle2.R/Middle3.R");
                middle4R = wristR.Find("Middle1.R/Middle2.R/Middle3.R/Middle4.R");

                ring1R = wristR.Find("Ring1.R");
                ring2R = wristR.Find("Ring1.R/Ring2.R");
                ring3R = wristR.Find("Ring1.R/Ring2.R/Ring3.R");
                ring4R = wristR.Find("Ring1.R/Ring2.R/Ring3.R/Ring4.R");

                pinky1R = wristR.Find("Pinky1.R");
                pinky2R = wristR.Find("Pinky1.R/Pinky2.R");
                pinky3R = wristR.Find("Pinky1.R/Pinky2.R/Pinky3.R");
                pinky4R = wristR.Find("Pinky1.R/Pinky2.R/Pinky3.R/Pinky4.R");
            }

            CacheFingerPairs();
        }

        if (wristR != null && swordWeapon == null)
        {
            Transform w = wristR.Find("Weapon");
            if (w != null) swordWeapon = w.gameObject;
        }

        if (wristR != null && katanaWeapon == null)
        {
            Transform k = wristR.Find("Katana");
            if (k == null) k = wristR.Find("katana");
            if (k != null) katanaWeapon = k.gameObject;
        }

        if (wristR != null && axeWeapon == null)
        {
            Transform a = wristR.Find("Axe_ds(1)_low");
            if (a == null) a = wristR.Find("Axe_DS");
            if (a == null) a = wristR.Find("Axe");
            if (a != null) axeWeapon = a.gameObject;
        }

        if (wristR != null && dragonSlayerWeapon == null)
        {
            Transform ds = wristR.Find("DargonSlayersword");
            if (ds == null) ds = wristR.Find("DragonSlayersword");
            if (ds == null) ds = wristR.Find("Dargonslayer_sword");
            if (ds != null) dragonSlayerWeapon = ds.gameObject;
        }

        if (bowHolder == null)
        {
            if (wristL != null) bowHolder = wristL.Find("BowHolder");
            if (bowHolder == null && wristR != null) bowHolder = wristR.Find("BowHolder");
        }

        if (bowHolder != null)
        {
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

            SkinnedMeshRenderer bowSmr = bowModel.GetComponentInChildren<SkinnedMeshRenderer>();
            if (bowSmr != null) bowSmr.updateWhenOffscreen = true;

            if (wbStringBone == null)
            {
                wbStringBone = bowModel.transform.Find("Wooden Bow_1/WB.main/WB.string");
            }
        }

        if (kickHolder == null && cam != null)
        {
            kickHolder = cam.transform.Find("KickHolder");
        }

        if (kickHolder != null)
        {
            if (kickModel == null)
            {
                Transform km = kickHolder.Find("KickModel");
                if (km != null) kickModel = km.gameObject;
            }
            if (kickModel != null)
            {
                Animator kickAnim = kickModel.GetComponent<Animator>();
                if (kickAnim != null) kickAnim.enabled = false;
                kickSpineBone = kickModel.transform.Find("mixamorig:Hips/mixamorig:Spine");
                kickLeftLegBone = kickModel.transform.Find("mixamorig:Hips/mixamorig:LeftUpLeg");
            }
            kickHolder.gameObject.SetActive(false);
        }

        if (playerShadowBody == null)
        {
            playerShadowBody = transform.Find("PlayerShadowBody");
        }
        if (playerShadowBody != null)
        {
            foreach (Renderer r in playerShadowBody.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.enabled = false;
            }
            playerShadowBody.gameObject.SetActive(false);
        }

        // Disable shadow casting on all Player renderers (first-person arms, weapons, bow, kick) so Player has no shadow
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    void CacheFingerPairs()
    {
        fingerBonesR.Clear();
        fingerBonesL.Clear();
        defaultFingerLocalRotsL.Clear();
        if (wristR == null || wristL == null) return;

        Transform[] allR = wristR.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allR.Length; i++)
        {
            Transform bR = allR[i];
            if (bR == wristR || !bR.name.EndsWith(".R") || bR.name.StartsWith("Plate_")) continue;

            // Build relative path from wristR and map .R -> .L
            string relPath = bR.name.Substring(0, bR.name.Length - 2) + ".L";
            Transform p = bR.parent;
            while (p != null && p != wristR)
            {
                string pNameL = p.name.EndsWith(".R") ? p.name.Substring(0, p.name.Length - 2) + ".L" : p.name;
                relPath = pNameL + "/" + relPath;
                p = p.parent;
            }

            Transform bL = wristL.Find(relPath);
            if (bL != null)
            {
                fingerBonesR.Add(bR);
                fingerBonesL.Add(bL);
                defaultFingerLocalRotsL.Add(bL.localRotation);
            }
        }
    }

    void ResetLeftArmToDefault()
    {
        if (shoulderL != null)
            shoulderL.localRotation = defaultShoulderLLocalRot;
        if (upperL != null)
        {
            upperL.localPosition = defaultUpperLLocalPos;
            upperL.localRotation = defaultUpperLLocalRot;
        }
        if (lowerL != null)
        {
            lowerL.localPosition = defaultLowerLLocalPos;
            lowerL.localRotation = defaultLowerLLocalRot;
        }
        if (wristL != null)
        {
            wristL.localPosition = defaultWristLLocalPos;
            wristL.localRotation = defaultWristLLocalRot;
        }
        for (int i = 0; i < fingerBonesL.Count && i < defaultFingerLocalRotsL.Count; i++)
        {
            if (fingerBonesL[i] != null)
                fingerBonesL[i].localRotation = defaultFingerLocalRotsL[i];
        }
    }

    private static Quaternion MirrorQuaternionX(Quaternion q)
    {
        return new Quaternion(q.x, -q.y, -q.z, q.w);
    }

    private float GetWeaponRaiseOffset()
    {
        if (!isSwitchingWeapon) return 0f;
        float t = Mathf.Clamp01(weaponSwitchTimer / Mathf.Max(0.05f, weaponSwitchDuration));
        float ease = 1f - Mathf.Pow(1f - t, 3f);
        return 1f - ease;
    }

    void Update()
    {
        if (GameUIStateManager.InputBlocked) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        isGrounded = controller.isGrounded;
        UpdateBlockInput();
        UpdateChainWindow();
        MoveInput(input.Movement.ReadValue<Vector2>());

        if (isSwitchingWeapon)
        {
            weaponSwitchTimer += Time.deltaTime;
            if (weaponSwitchTimer >= Mathf.Max(0.05f, weaponSwitchDuration))
            {
                weaponSwitchTimer = weaponSwitchDuration;
                isSwitchingWeapon = false;
                if (armsTransform != null && !isKicking)
                {
                    armsTransform.localPosition = defaultArmsLocalPos;
                }
            }
        }

        HandleWeaponSwitchInput();
        HandleKickInput();

        if (!isKicking && (!isSwitchingWeapon || weaponSwitchTimer >= weaponSwitchDuration * 0.65f))
        {
            if (IsMeleeWeapon)
            {
                UpdateSwordCharge();
            }
            else if (currentWeapon == 1)
            {
                HandleBowAttack();
            }
        }

        SetAnimations();
    }

    bool IsMeleeWeapon => currentWeapon == 0 || currentWeapon == 2 || currentWeapon == 3 || currentWeapon == 4;
    bool IsHeavyTwoHandedWeapon => currentWeapon == 3 || currentWeapon == 4;

    void LateUpdate() 
    {
        if (playerHealth != null && playerHealth.IsDead) return;

        if (!GameUIStateManager.InputBlocked)
        {
            LookInput(input.Look.ReadValue<Vector2>());
        }

        if (IsMeleeWeapon)
        {
            UpdateSwordEquipPose();
            UpdateSwordChargePose();
            if (currentWeapon == 3 || currentWeapon == 4)
            {
                UpdateTwoHandedSwordRightArm();
            }
        }
        else if (currentWeapon == 1)
        {
            UpdateBowPose();
        }

        UpdateBlockPose();

        if ((currentWeapon == 3 || currentWeapon == 4) && !isKicking)
        {
            UpdateTwoHandedSwordLeftHand();
        }

        if (isKicking)
        {
            UpdateKickPose();
        }
    }

    void UpdateAxeHoldBlend()
    {
        bool active = currentWeapon == 3 && !isKicking && !isSwitchingWeapon && !IsBlocking;
        axeGripBlend = Mathf.MoveTowards(axeGripBlend, active ? 1f : 0f, Time.deltaTime / 0.12f);
        axeHoldBlend = active ? Mathf.MoveTowards(axeHoldBlend, 1f, Time.deltaTime / 0.12f) : 0f;
    }

    void UpdateAxeSwingPose()
    {
        if (currentWeapon != 3 || !attacking || isKicking || IsBlocking) return;
        if (cam == null || upperR == null || wristR == null) return;

        axeSwingTimer += Time.deltaTime;
        float t = Mathf.Clamp01(axeSwingTimer / Mathf.Max(0.1f, axeSwingDuration));

        float pitch;
        float yaw;
        float roll;
        float wristLean;
        float fwdPush = 0f;

        if (t < 0.24f)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / 0.24f);
            pitch = Mathf.Lerp(0f, -18f, p);
            yaw = Mathf.Lerp(0f, -12f * swingDir, p);
            roll = Mathf.Lerp(0f, 38f * swingDir, p);
            wristLean = Mathf.Lerp(0f, -16f, p);
            fwdPush = p * 0.03f;
        }
        else if (t < 0.56f)
        {
            float p = Mathf.SmoothStep(0f, 1f, (t - 0.24f) / 0.32f);
            pitch = Mathf.Lerp(-18f, 4f, p);
            yaw = Mathf.Lerp(-12f * swingDir, 26f * swingDir, p);
            roll = Mathf.Lerp(38f * swingDir, -68f * swingDir, p);
            wristLean = Mathf.Lerp(-16f, 14f, p);
            fwdPush = Mathf.Sin(p * Mathf.PI) * 0.06f;
        }
        else
        {
            float p = Mathf.SmoothStep(0f, 1f, (t - 0.56f) / 0.44f);
            pitch = Mathf.Lerp(4f, 0f, p);
            yaw = Mathf.Lerp(26f * swingDir, 0f, p);
            roll = Mathf.Lerp(-68f * swingDir, 0f, p);
            wristLean = Mathf.Lerp(14f, 0f, p);
        }

        if (armsTransform != null)
        {
            armsTransform.localPosition += new Vector3(0f, -0.01f, fwdPush);
        }

        upperR.rotation = Quaternion.AngleAxis(yaw, cam.transform.up) *
                          Quaternion.AngleAxis(pitch, cam.transform.right) *
                          upperR.rotation;
        wristR.rotation = Quaternion.AngleAxis(wristLean, cam.transform.right) *
                          Quaternion.AngleAxis(roll, cam.transform.forward) *
                          wristR.rotation;
    }

    void UpdateAxeRightArmPose()
    {
        if (isKicking || cam == null || upperR == null || wristR == null) return;

        float weight = Mathf.Min(1f - Mathf.Clamp01(blockAmount), axeHoldBlend);
        if (weight <= 0.001f) return;

        if (armsTransform != null && !isChargingSword)
        {
            armsTransform.localPosition += new Vector3(0.01f, 0.05f, 0.06f) * weight;
        }

        upperR.rotation = Quaternion.AngleAxis(-axeHoldYaw * weight, cam.transform.up) *
                          Quaternion.AngleAxis(-axeHoldPitch * weight, cam.transform.right) *
                          upperR.rotation;
        wristR.rotation = Quaternion.AngleAxis(16f * weight, cam.transform.up) *
                          Quaternion.AngleAxis(axeHoldLean * weight, cam.transform.right) *
                          Quaternion.AngleAxis((6f + axeHoldRoll) * weight, cam.transform.forward) *
                          wristR.rotation;
    }

    void UpdateTwoHandedSwordRightArm()
    {
        if (isKicking || cam == null || upperR == null || wristR == null) return;

        float nonBlock = 1f - Mathf.Clamp01(blockAmount);
        if (nonBlock > 0.001f)
        {
            if (currentWeapon == 4 && armsTransform != null)
            {
                armsTransform.localPosition += new Vector3(0f, -0.08f * nonBlock, 0f);
            }
            upperR.rotation = Quaternion.AngleAxis(-25f * nonBlock, cam.transform.up) *
                              Quaternion.AngleAxis(-8f * nonBlock, cam.transform.right) *
                              upperR.rotation;
            wristR.rotation = Quaternion.AngleAxis(18f * nonBlock, cam.transform.up) *
                              Quaternion.AngleAxis(6f * nonBlock, cam.transform.forward) *
                              wristR.rotation;
        }
    }

    void UpdateTwoHandedSwordLeftHand()
    {
        if (wristR == null) return;

        Transform weaponTransform = currentWeapon == 3
            ? (axeWeapon != null ? axeWeapon.transform : null)
            : (dragonSlayerWeapon != null ? dragonSlayerWeapon.transform : null);
        if (weaponTransform == null) return;

        Quaternion baseMirrorWrist = wristR.rotation * Quaternion.Euler(0f, 180f, 0f);
        Quaternion targetWristLRot = Quaternion.AngleAxis(36f, wristR.right) * baseMirrorWrist;
        Vector3 lowerGripWorld = currentWeapon == 3
            ? weaponTransform.TransformPoint(new Vector3(0f, 0f, -0.21f))
            : weaponTransform.TransformPoint(new Vector3(0f, -0.66f, 0f));
        Vector3 poleDir = (-cam.transform.right * 0.45f - cam.transform.up * 0.85f - cam.transform.forward * 0.25f).normalized;
        ApplyTwoHandedLeftArmIK(lowerGripWorld, targetWristLRot, new Vector3(-0.015f, 0.125f, -0.056f), poleDir, false, 1f);
    }

    void UpdateAxeTwoHandPose()
    {
        if (axeGripBlend <= 0.001f) return;
        if (axeWeapon == null || wristR == null || cam == null) return;

        Vector3 shaftAxis = axeWeapon.transform.forward;
        Vector3 outLeft = (-cam.transform.right * 0.85f - cam.transform.forward * 0.20f - cam.transform.up * 0.45f).normalized;
        Vector3 wristLRight = -shaftAxis;
        Vector3 wristLFwd = Vector3.ProjectOnPlane(outLeft, wristLRight).normalized;
        if (wristLFwd.sqrMagnitude < 0.001f)
            wristLFwd = Vector3.Cross(cam.transform.forward, wristLRight).normalized;
        Vector3 wristLUp = Vector3.Cross(wristLFwd, wristLRight).normalized;

        Quaternion targetWristLRot = Quaternion.LookRotation(wristLFwd, wristLUp);
        Vector3 gripWorld = axeWeapon.transform.TransformPoint(axeGripLocalPos);
        Vector3 poleDir = (-cam.transform.up * 0.92f - cam.transform.right * 0.35f - cam.transform.forward * 0.15f).normalized;
        ApplyTwoHandedLeftArmIK(gripWorld, targetWristLRot, new Vector3(-0.015f, 0.125f, -0.056f), poleDir, true, axeGripBlend);
    }

    void ApplyTwoHandedLeftArmIK(Vector3 gripWorld, Quaternion targetWristLRot, Vector3 leftPalmLocal, Vector3 poleDir, bool protractShoulder, float blend)
    {
        if (wristL == null || wristR == null || upperL == null || lowerL == null) SetupWeaponReferences();
        if (wristL == null || wristR == null || upperL == null || lowerL == null || cam == null) return;

        float t = Mathf.Clamp01(blend);
        Quaternion fromShoulder = shoulderL != null ? shoulderL.rotation : Quaternion.identity;
        Quaternion fromUpper = upperL.rotation;
        Quaternion fromLower = lowerL.rotation;
        Quaternion fromWrist = wristL.rotation;

        upperL.localPosition = defaultUpperLLocalPos;
        lowerL.localPosition = defaultLowerLLocalPos;
        wristL.localPosition = defaultWristLLocalPos;

        if (protractShoulder && shoulderL != null)
        {
            shoulderL.rotation = Quaternion.AngleAxis(20f, cam.transform.up) *
                                 Quaternion.AngleAxis(-4f, cam.transform.right) *
                                 shoulderL.rotation;
        }

        upperL.localRotation = MirrorQuaternionX(upperR.localRotation);
        lowerL.localRotation = MirrorQuaternionX(lowerR.localRotation);
        wristL.localRotation = MirrorQuaternionX(wristR.localRotation);

        for (int i = 0; i < fingerBonesR.Count && i < fingerBonesL.Count; i++)
        {
            if (fingerBonesL[i] == null || fingerBonesR[i] == null) continue;
            Quaternion mirrored = MirrorQuaternionX(fingerBonesR[i].localRotation);
            fingerBonesL[i].localRotation = t >= 0.999f
                ? mirrored
                : Quaternion.Slerp(fingerBonesL[i].localRotation, mirrored, t);
        }

        Vector3 targetWristLPos = gripWorld - (targetWristLRot * Vector3.Scale(leftPalmLocal, wristL.lossyScale));

        Vector3 p0 = upperL.position;
        float l1 = Vector3.Distance(upperL.position, lowerL.position);
        float l2 = Vector3.Distance(lowerL.position, wristL.position);
        if (l1 < 0.01f) l1 = 0.1818f;
        if (l2 < 0.01f) l2 = 0.2353f;

        Vector3 toT = targetWristLPos - p0;
        float dist = toT.magnitude;
        float maxReach = (l1 + l2) * 0.995f;
        float minReach = Mathf.Abs(l1 - l2) + 0.01f;
        float clampedDist = Mathf.Clamp(dist, minReach, maxReach);
        Vector3 dir = dist > 0.0001f ? toT / dist : cam.transform.forward;

        float cosA = Mathf.Clamp((l1 * l1 + clampedDist * clampedDist - l2 * l2) / (2f * l1 * clampedDist), -0.99f, 0.99f);
        float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

        Vector3 bendNormal = Vector3.Cross(dir, poleDir);
        if (bendNormal.sqrMagnitude < 0.0001f)
            bendNormal = cam.transform.forward;
        bendNormal.Normalize();

        Vector3 inPlanePole = Vector3.Cross(bendNormal, dir).normalized;
        Vector3 uDir = (dir * cosA + inPlanePole * sinA).normalized;

        upperL.rotation = Quaternion.FromToRotation(upperL.up, uDir) * upperL.rotation;

        Vector3 lDir = targetWristLPos - lowerL.position;
        if (lDir.sqrMagnitude > 0.0001f)
            lowerL.rotation = Quaternion.FromToRotation(lowerL.up, lDir.normalized) * lowerL.rotation;

        wristL.rotation = targetWristLRot;

        if (t < 0.999f)
        {
            if (protractShoulder && shoulderL != null)
                shoulderL.rotation = Quaternion.Slerp(fromShoulder, shoulderL.rotation, t);
            upperL.rotation = Quaternion.Slerp(fromUpper, upperL.rotation, t);
            lowerL.rotation = Quaternion.Slerp(fromLower, lowerL.rotation, t);
            wristL.rotation = Quaternion.Slerp(fromWrist, wristL.rotation, t);
        }
    }

    void UpdateBlockInput()
    {
        bool wantsBlock = CanBlockNow(Input.GetMouseButton(1));

        blockInputHeld = wantsBlock;
        IsBlocking = wantsBlock;
    }

    public bool CanBlockNow(bool blockHeld)
    {
        return blockEnabled
            && IsMeleeWeapon
            && !isKicking
            && !isSwitchingWeapon
            && !attacking
            && !isChargingSword
            && blockHeld;
    }

    void UpdateBlockPose()
    {
        float target = IsBlocking ? 1f : 0f;
        blockAmount = Mathf.MoveTowards(blockAmount, target, Time.deltaTime / 0.12f);

        if (blockAmount <= 0.001f || armsTransform == null || cam == null) return;
        if (isChargingSword || isSwitchingWeapon || isKicking) return;

        float amount = blockAmount;
        armsTransform.localPosition = defaultArmsLocalPos + new Vector3(-0.06f * amount, -0.02f * amount, -0.02f * amount);

        if (upperR != null)
        {
            upperR.rotation = Quaternion.AngleAxis(-4f * amount, cam.transform.right) *
                              Quaternion.AngleAxis(20f * amount, cam.transform.forward) *
                              upperR.rotation;
        }
        if (wristR != null)
        {
            wristR.rotation = Quaternion.AngleAxis(4f * amount, cam.transform.right) *
                              wristR.rotation;

            float wristTiltDeg = 23.2f * amount;
            Vector3 bladeDirWorld = Vector3.zero;
            if (currentWeapon == 0 && swordWeapon != null)
                bladeDirWorld = swordWeapon.transform.right;
            else if (currentWeapon == 2 && katanaWeapon != null)
                bladeDirWorld = katanaWeapon.transform.forward;
            else if (currentWeapon == 3 && axeWeapon != null)
                bladeDirWorld = axeWeapon.transform.forward;
            else if (currentWeapon == 4 && dragonSlayerWeapon != null)
                bladeDirWorld = dragonSlayerWeapon.transform.up;

            if (bladeDirWorld.sqrMagnitude > 0.001f)
            {
                Vector3 bladeDirCam = cam.transform.InverseTransformDirection(bladeDirWorld);
                float currentAngleDeg = Mathf.Atan2(bladeDirCam.y, bladeDirCam.x) * Mathf.Rad2Deg;
                float deltaTo135 = Mathf.DeltaAngle(currentAngleDeg, 135f);
                wristTiltDeg = deltaTo135 * amount;
            }

            wristR.rotation = Quaternion.AngleAxis(wristTiltDeg, cam.transform.forward) *
                              wristR.rotation;
        }
    }

    void UpdateChainWindow()
    {
        if (attacking) return;
        if (chainStep > 0 && Time.time > chainWindowUntil) chainStep = 0;
    }

    void UpdateSwordEquipPose()
    {
        if (!isSwitchingWeapon || isKicking) return;

        float raiseOffset = GetWeaponRaiseOffset();
        if (armsTransform != null)
        {
            armsTransform.localPosition = defaultArmsLocalPos + new Vector3(0.06f * raiseOffset, -0.44f * raiseOffset, -0.10f * raiseOffset);
        }

        if (cam != null)
        {
            if (upperR != null)
            {
                upperR.rotation = Quaternion.AngleAxis(34f * raiseOffset, cam.transform.right) *
                                  Quaternion.AngleAxis(-16f * raiseOffset, cam.transform.forward) *
                                  upperR.rotation;
            }
            if (wristR != null)
            {
                wristR.rotation = Quaternion.AngleAxis(28f * raiseOffset, cam.transform.right) *
                                  wristR.rotation;
            }
        }
    }

    void UpdateSwordChargePose()
    {
        if (cam == null) return;

        if (isSwitchingWeapon || isKicking)
        {
            swordRaiseAmount = 0f;
            swordRaiseTimer = 0f;
            return;
        }

        if (isChargingSword)
        {
            swordRaiseTimer = Mathf.Min(swordRaiseTimer + Time.deltaTime, Mathf.Max(0.01f, swordRaiseDuration));
            swordRaiseAmount = Mathf.SmoothStep(0f, 1f, swordRaiseTimer / Mathf.Max(0.01f, swordRaiseDuration));
        }
        else
        {
            swordRaiseTimer = 0f;
            swordRaiseAmount = Mathf.MoveTowards(swordRaiseAmount, 0f, Time.deltaTime / Mathf.Max(0.01f, swordRaiseReleaseDuration));
        }

        if (swordRaiseAmount <= 0.001f)
        {
            swordRaiseAmount = 0f;
            if (armsTransform != null) armsTransform.localPosition = defaultArmsLocalPos;
            return;
        }

        float amount = swordRaiseAmount;

        if (armsTransform != null)
        {
            armsTransform.localPosition = defaultArmsLocalPos + new Vector3(0.02f * amount, -0.05f * amount, -0.04f * amount);
        }

        if (upperR != null)
        {
            upperR.rotation = Quaternion.AngleAxis(swordRaiseUpperAngle * amount, cam.transform.right) *
                              Quaternion.AngleAxis(swordRaiseTwistAngle * amount, cam.transform.forward) *
                              upperR.rotation;
        }
        if (wristR != null)
        {
            wristR.rotation = Quaternion.AngleAxis(swordRaiseWristAngle * amount, cam.transform.right) *
                              wristR.rotation;
        }
    }

    void HandleWeaponSwitchInput()
    {
        if (scrollCooldown > 0f)
            scrollCooldown -= Time.deltaTime;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame)
            {
                if (currentWeapon != 0) EquipWeapon(0);
                return;
            }
            if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame)
            {
                if (currentWeapon != 1) EquipWeapon(1);
                return;
            }
            if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame)
            {
                if (currentWeapon != 2 && WeaponUnlockManager.IsWeaponUnlocked(2)) EquipWeapon(2);
                return;
            }
            if (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame)
            {
                if (currentWeapon != 3 && WeaponUnlockManager.IsWeaponUnlocked(3)) EquipWeapon(3);
                return;
            }
            if (Keyboard.current.digit5Key.wasPressedThisFrame || Keyboard.current.numpad5Key.wasPressedThisFrame)
            {
                if (currentWeapon != 4 && WeaponUnlockManager.IsWeaponUnlocked(4)) EquipWeapon(4);
                return;
            }
        }

        if (Mouse.current != null && scrollCooldown <= 0f)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                scrollCooldown = 0.12f;
                int step = scrollY > 0f ? 1 : 4;
                int candidate = currentWeapon;
                for (int tries = 0; tries < 5; tries++)
                {
                    candidate = (candidate + step) % 5;
                    if (WeaponUnlockManager.IsWeaponUnlocked(candidate))
                    {
                        if (candidate != currentWeapon) EquipWeapon(candidate);
                        break;
                    }
                }
            }
        }
    }

    public void EquipWeapon(int weaponIndex)
    {
        int clamped = Mathf.Clamp(weaponIndex, 0, 4);
        bool playRaiseAnim = Application.isPlaying && Time.timeSinceLevelLoad > 0.05f;
        CancelSwordCharge();
        currentWeapon = clamped;

        if (playRaiseAnim)
        {
            isSwitchingWeapon = true;
            weaponSwitchTimer = 0f;
            if (audioSource != null && swordSwing != null)
            {
                audioSource.pitch = currentWeapon == 0 ? 0.85f : (currentWeapon == 2 ? 1.18f : (currentWeapon == 3 ? 0.76f : (currentWeapon == 4 ? 0.68f : 1.08f)));
                audioSource.PlayOneShot(swordSwing, 0.5f);
            }
        }
        else
        {
            isSwitchingWeapon = false;
            weaponSwitchTimer = weaponSwitchDuration;
        }

        if (IsMeleeWeapon)
        {
            isDrawingBow = false;
            forceBowHold = false;
            bowDrawTimer = 0f;
            bowReloadTimer = 0f;
            bowAimBlend = 0f;

            if (armsTransform != null && !isSwitchingWeapon)
                armsTransform.localPosition = defaultArmsLocalPos;

            ResetLeftArmToDefault();
            if (upperR != null) upperR.localScale = Vector3.one;

            if (swordWeapon != null) swordWeapon.SetActive(currentWeapon == 0);
            if (katanaWeapon != null) katanaWeapon.SetActive(currentWeapon == 2);
            if (axeWeapon != null) axeWeapon.SetActive(currentWeapon == 3);
            if (dragonSlayerWeapon != null) dragonSlayerWeapon.SetActive(currentWeapon == 4);
            if (bowHolder != null) bowHolder.gameObject.SetActive(false);
            if (shadowSwordRenderer != null) shadowSwordRenderer.enabled = false;

            SetSwordTrailEmitting(false, true);
        }
        else
        {
            CancelInvoke(nameof(ResetAttack));
            CancelInvoke(nameof(DealSwordDamage));
            CancelInvoke(nameof(AttackRaycast));
            attacking = false;
            readyToAttack = true;
            swingActive = false;
            ResetSwingCameraState();
            SetSwordTrailEmitting(false, true);

            isDrawingBow = false;
            bowDrawTimer = 0f;
            bowReloadTimer = 0f;
            bowAimBlend = 0f;

            if (swordWeapon != null) swordWeapon.SetActive(false);
            if (katanaWeapon != null) katanaWeapon.SetActive(false);
            if (axeWeapon != null) axeWeapon.SetActive(false);
            if (dragonSlayerWeapon != null) dragonSlayerWeapon.SetActive(false);
            if (bowHolder != null) bowHolder.gameObject.SetActive(true);
            if (nockedArrow != null) nockedArrow.gameObject.SetActive(true);
            if (shadowSwordRenderer != null) shadowSwordRenderer.enabled = false;

            if (bowDrawClip != null && bowModel != null)
                bowDrawClip.SampleAnimation(bowModel, 0f);
        }
    }

    public void SetBowHoldInput(bool hold)
    {
        forceBowHold = hold;
    }

    void HandleBowAttack()
    {
        if (bowReloadTimer > 0f)
        {
            bowReloadTimer -= Time.deltaTime;
            if (bowReloadTimer <= 0f && nockedArrow != null)
            {
                nockedArrow.gameObject.SetActive(true);
            }
        }

        bool holdAttack = input.Attack.IsPressed() || forceBowHold;

        if (holdAttack && bowReloadTimer <= 0f)
        {
            if (!isDrawingBow)
            {
                isDrawingBow = true;
                bowDrawTimer = 0f;
                if (nockedArrow != null)
                    nockedArrow.gameObject.SetActive(true);
            }

            bowDrawTimer = Mathf.Min(bowDrawTimer + Time.deltaTime, bowDrawDuration);
        }
        else if (!holdAttack && isDrawingBow)
        {
            float draw01 = Mathf.Clamp01(bowDrawTimer / Mathf.Max(0.01f, bowDrawDuration));
            FireBowArrow(draw01);
        }
    }

    void UpdateBowPose()
    {
        if (wristL == null || wristR == null) SetupWeaponReferences();
        if (bowHolder == null || wristL == null || wristR == null || cam == null) return;

        float targetBlend = isDrawingBow ? 1f : 0f;
        bowAimBlend = Mathf.MoveTowards(bowAimBlend, targetBlend, Time.deltaTime * 8f);
        float draw01 = isDrawingBow ? Mathf.Clamp01(bowDrawTimer / Mathf.Max(0.01f, bowDrawDuration)) : 0f;

        if (upperL != null) upperL.localPosition = defaultUpperLLocalPos;
        if (lowerL != null) lowerL.localPosition = defaultLowerLLocalPos;
        wristL.localPosition = new Vector3(0f, 0.2353f, 0f);
        wristR.localPosition = new Vector3(0f, 0.2353f, 0f);

        // 1. Mirror Right Arm base pose onto Left Arm so Left Hand grips the bow in the lower-center of the screen
        upperL.localRotation = MirrorQuaternionX(upperR.localRotation);
        lowerL.localRotation = MirrorQuaternionX(lowerR.localRotation);
        wristL.localRotation = MirrorQuaternionX(wristR.localRotation);

        for (int i = 0; i < fingerBonesR.Count; i++)
        {
            fingerBonesL[i].localRotation = MirrorQuaternionX(fingerBonesR[i].localRotation);
        }

        float raiseOffset = GetWeaponRaiseOffset();
        if (armsTransform != null && !isKicking)
        {
            armsTransform.localPosition = defaultArmsLocalPos + new Vector3(-0.08f * raiseOffset, -0.44f * raiseOffset, -0.10f * raiseOffset);
        }

        float lYaw = Mathf.Lerp(23f, 25f, draw01) - 10f * raiseOffset;
        float lPitch = Mathf.Lerp(-5f, -8f, draw01) + 32f * raiseOffset;
        upperL.rotation = Quaternion.AngleAxis(lYaw, cam.transform.up) *
                          Quaternion.AngleAxis(lPitch, cam.transform.right) *
                          upperL.rotation;

        // Tilt Left Wrist so Wooden Bow is canted ~28 deg clockwise ('/' diagonal from bottom-left to top-right)
        float lRoll = Mathf.Lerp(-28f, -30f, draw01) - 24f * raiseOffset;
        wristL.rotation = Quaternion.AngleAxis(lRoll, cam.transform.forward) *
                          Quaternion.AngleAxis(10f, cam.transform.up) *
                          wristL.rotation;

        bowHolder.localPosition = new Vector3(-0.035f, 0.122f, -0.045f);
        Vector3 gripAxisWorld = wristL.TransformDirection(MirrorQuaternionX(Quaternion.Euler(318.97f, 358.44f, 5.92f)) * Vector3.right);
        if (cam.transform.InverseTransformDirection(gripAxisWorld).y < 0f)
            gripAxisWorld = -gripAxisWorld;

        Vector3 targetPoint = cam.transform.position + cam.transform.forward * 40f;
        Vector3 shootDirWorld = (targetPoint - bowHolder.position).normalized;
        Vector3 bowUpWorld = Vector3.ProjectOnPlane(gripAxisWorld, shootDirWorld).normalized;
        bowHolder.rotation = Quaternion.LookRotation(shootDirWorld, bowUpWorld);

        // 2. Sample bow draw animation up to t = 0.40s (full draw) and align NockedArrow 100% straight and flush against the bow body
        if (bowDrawClip != null && bowModel != null)
        {
            bowDrawClip.SampleAnimation(bowModel, draw01 * 0.40f);
        }

        Vector3 knuckleRestWorld = bowHolder.TransformPoint(new Vector3(-0.016f, 0.058f, -0.025f));
        Vector3 knuckleInCam = cam.transform.InverseTransformPoint(knuckleRestWorld);
        Vector3 arrowDirInCam = new Vector3(-knuckleInCam.x / Mathf.Max(0.1f, knuckleInCam.z) * 0.05f, 0.24f, 0.97f).normalized;
        Vector3 arrowDirWorld = cam.transform.TransformDirection(arrowDirInCam);

        if (nockedArrow != null)
        {
            nockedArrow.rotation = Quaternion.LookRotation(arrowDirWorld, cam.transform.up) * Quaternion.Euler(90f, 0f, 0f);
            float tipProtrusion = Mathf.Lerp(0.18f, 0.06f, draw01);
            nockedArrow.position = knuckleRestWorld + arrowDirWorld * tipProtrusion - nockedArrow.up * 0.603f;
        }

        // 3. Hide Right Arm & Hand when using the bow (after mirroring its base pose onto Left Arm)
        if (upperR != null)
        {
            upperR.localScale = Vector3.zero;
        }
    }

    void HandleKickInput()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && !isKicking)
        {
            StartKick();
        }

        if (!isKicking) return;

        kickTimer += Time.deltaTime;
        float clipLen = kickClip != null ? kickClip.length : 1.2f;
        float duration = Mathf.Max(0.2f, kickDuration);
        float norm = kickTimer / duration;

        if (!kickHitDealt && norm >= 0.42f)
        {
            kickHitDealt = true;
            PerformKickHit();
        }

        if (norm >= 1f)
        {
            EndKick();
        }
    }

    public void StartKick()
    {
        if (kickHolder == null || kickModel == null) SetupWeaponReferences();
        if (kickHolder == null || kickModel == null) return;

        CancelSwordCharge();
        isKicking = true;
        kickTimer = 0f;
        kickHitDealt = false;

        CancelInvoke(nameof(ResetAttack));
        CancelInvoke(nameof(DealSwordDamage));
        CancelInvoke(nameof(AttackRaycast));
        attacking = false;
        readyToAttack = true;
        swingActive = false;
        ResetSwingCameraState();
        SetSwordTrailEmitting(false, true);

        if (isDrawingBow)
        {
            isDrawingBow = false;
            bowDrawTimer = 0f;
            if (bowDrawClip != null && bowModel != null)
                bowDrawClip.SampleAnimation(bowModel, 0f);
        }

        kickHolder.gameObject.SetActive(true);

        if (shadowAnimator != null && shadowAnimator.isActiveAndEnabled)
        {
            shadowAnimator.Play("Sword And Shield Kick", 0, 0f);
        }

        if (audioSource != null && swordSwing != null)
        {
            audioSource.pitch = Random.Range(0.75f, 0.9f);
            audioSource.PlayOneShot(swordSwing);
        }
    }

    void UpdateKickPose()
    {
        if (kickHolder == null || kickModel == null) return;

        float duration = Mathf.Max(0.2f, kickDuration);
        float norm = Mathf.Clamp01(kickTimer / duration);

        kickModel.transform.localPosition = Vector3.zero;
        kickModel.transform.localRotation = Quaternion.identity;

        Animator kickAnim = kickModel.GetComponent<Animator>();
        if (kickAnim != null && kickAnim.runtimeAnimatorController != null)
        {
            kickAnim.enabled = true;
            kickAnim.Play("Sword And Shield Kick", 0, norm);
            kickAnim.Update(0f);
        }
        else if (kickClip != null)
        {
            kickClip.SampleAnimation(kickModel, norm * kickClip.length);
            kickModel.transform.localPosition = Vector3.zero;
            kickModel.transform.localRotation = Quaternion.identity;
        }

        if (kickSpineBone != null) kickSpineBone.localScale = Vector3.zero;
        if (kickLeftLegBone != null) kickLeftLegBone.localScale = Vector3.zero;

        // Dip first-person arms slightly during the kick peak so the kicking boot and armored leg are clearly visible
        if (armsTransform != null)
        {
            float dip = Mathf.Sin(norm * Mathf.PI);
            armsTransform.localPosition = defaultArmsLocalPos + new Vector3(0f, -0.32f * dip, -0.10f * dip);
        }
    }

    void PerformKickHit()
    {
        if (cam == null) return;

        Vector3 origin = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        flatForward.Normalize();

        Collider[] hits = Physics.OverlapSphere(origin, kickRange, attackLayer, QueryTriggerInteraction.Ignore);
        HashSet<Actor> damaged = new HashSet<Actor>();

        foreach (Collider hit in hits)
        {
            if (hit == null) continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

            Vector3 to = hit.bounds.center - origin;
            Vector3 flat = new Vector3(to.x, 0f, to.z);

            if (flat.sqrMagnitude > kickRange * kickRange) continue;
            if (flat.sqrMagnitude > 0.0001f && Vector3.Angle(flatForward, flat) > 95f * 0.5f) continue;

            MeshCollider meshCol = hit as MeshCollider;
            Vector3 point = (meshCol != null && !meshCol.convex)
                ? hit.bounds.ClosestPoint(origin)
                : hit.ClosestPoint(origin);

            if (!HasLineOfSight(origin, point, hit.transform)) continue;

            HitTarget(point);

            Actor target = hit.GetComponentInParent<Actor>();
            if (target != null && damaged.Add(target))
            {
                EnemyChase chase = target.GetComponent<EnemyChase>();
                if (chase != null) chase.BreakGuard();

                target.TakeDamage(kickDamage, point, flatForward);
                Ragdoll rag = target.GetComponent<Ragdoll>();
                if (rag == null || !rag.IsActive)
                {
                    float pushDist = 0.65f;
                    Vector3 chestPos = target.transform.position + Vector3.up * 0.9f;
                    if (Physics.SphereCast(chestPos, 0.35f, flatForward, out RaycastHit blockHit, pushDist + 0.35f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (blockHit.collider.transform != target.transform && !blockHit.collider.transform.IsChildOf(target.transform))
                        {
                            pushDist = Mathf.Max(0f, blockHit.distance - 0.35f);
                        }
                    }
                    target.transform.position += flatForward * pushDist;
                }
            }
            else if (hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic)
            {
                hit.attachedRigidbody.AddForce((flatForward + Vector3.up * 0.2f).normalized * kickKnockback, ForceMode.Impulse);
            }
        }
    }

    void EndKick()
    {
        isKicking = false;
        kickTimer = 0f;
        kickHitDealt = false;

        if (kickHolder != null)
            kickHolder.gameObject.SetActive(false);

        if (armsTransform != null)
            armsTransform.localPosition = defaultArmsLocalPos;
    }

    void FireBowArrow(float draw01)
    {
        isDrawingBow = false;
        bowDrawTimer = 0f;
        bowReloadTimer = 0.25f;

        if (nockedArrow != null)
            nockedArrow.gameObject.SetActive(false);

        if (bowDrawClip != null && bowModel != null)
            bowDrawClip.SampleAnimation(bowModel, 0f);

        if (audioSource != null && swordSwing != null)
        {
            audioSource.pitch = Random.Range(1.15f, 1.3f);
            audioSource.PlayOneShot(swordSwing);
        }

        if (arrowPrefab == null || cam == null) return;

        Vector3 spawnPos = nockedArrow != null
            ? nockedArrow.position
            : cam.transform.position + cam.transform.forward * 0.4f - cam.transform.up * 0.1f;

        // Aim toward camera center crosshair hit point so arrows land accurately where the player is looking
        Vector3 aimPoint = cam.transform.position + cam.transform.forward * 60f;
        RaycastHit[] camHits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, 100f, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        for (int i = 0; i < camHits.Length; i++)
        {
            Collider col = camHits[i].collider;
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (col.GetComponentInParent<ArrowProjectile>() != null) continue;
            if (camHits[i].distance > 0.5f && camHits[i].distance < closestDist)
            {
                closestDist = camHits[i].distance;
                aimPoint = camHits[i].point;
            }
        }

        Vector3 launchDir = (aimPoint - spawnPos).normalized;
        // Scale launch speed nonlinearly by draw progress: quick tap shoots weak/short, holding full draw shoots fast and far
        float powerCurve = draw01 * draw01;
        float launchSpeed = Mathf.Lerp(minArrowSpeed, arrowSpeed, powerCurve);

        GameObject arrowGO = Instantiate(arrowPrefab, spawnPos, Quaternion.LookRotation(launchDir) * Quaternion.Euler(90f, 0f, 0f));
        arrowGO.name = "FiredArrow";
        ArrowProjectile proj = arrowGO.GetComponent<ArrowProjectile>();
        if (proj == null) proj = arrowGO.AddComponent<ArrowProjectile>();
        proj.gravity = Mathf.Lerp(18f, 9.8f, draw01);

        proj.Launch(launchDir, launchSpeed, arrowDamage, ~0, transform, hitEffect, arrowHitSound);
    }

    void MoveInput(Vector2 moveInput)
    {
        Vector3 moveDirection = new Vector3(moveInput.x, 0f, moveInput.y);
        Vector3 worldMove = transform.TransformDirection(moveDirection);
        bool sprintHeld = Keyboard.current != null &&
                          (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        isSprinting = sprintHeld && moveInput.sqrMagnitude > 0.01f;
        float currentMoveSpeed = moveSpeed * (isSprinting ? Mathf.Max(1f, sprintMultiplier) : 1f);
        if (IsBlocking) currentMoveSpeed *= Mathf.Clamp(blockMoveMultiplier, 0.1f, 1f);

        controller.Move(worldMove * currentMoveSpeed * Time.deltaTime);

        _PlayerVelocity.x = worldMove.x * currentMoveSpeed;
        _PlayerVelocity.z = worldMove.z * currentMoveSpeed;

        _PlayerVelocity.y += gravity * Time.deltaTime;
        if(isGrounded && _PlayerVelocity.y < 0)
            _PlayerVelocity.y = -2f;

        controller.Move(new Vector3(0f, _PlayerVelocity.y, 0f) * Time.deltaTime);
        isGrounded = controller.isGrounded;
        UpdateFallDamage();
    }

    void UpdateFallDamage()
    {
        if (isGrounded)
        {
            if (isAirborne)
            {
                isAirborne = false;
                float drop = fallPeakY - transform.position.y;
                if (drop > safeFallHeight && playerHealth != null && !playerHealth.IsDead)
                {
                    int dmg = Mathf.Clamp(
                        Mathf.CeilToInt((drop - safeFallHeight) * fallDamagePerMeter),
                        1,
                        Mathf.Max(1, maxFallDamage));
                    playerHealth.TakeDamage(dmg, transform.position, Vector3.down);
                }
            }
            fallPeakY = transform.position.y;
        }
        else
        {
            if (!isAirborne)
            {
                isAirborne = true;
                fallPeakY = transform.position.y;
            }
            else if (transform.position.y > fallPeakY)
            {
                fallPeakY = transform.position.y;
            }
        }
    }

    public void ResetFallState()
    {
        isAirborne = false;
        fallPeakY = transform.position.y;
        _PlayerVelocity = Vector3.zero;
    }

    void LookInput(Vector3 input)
    {
        float mouseX = input.x;
        float mouseY = input.y;

        // Mouse delta is per-frame displacement; sensitivity is degrees of rotation per pixel
        xRotation -= (mouseY * sensitivity);
        xRotation = Mathf.Clamp(xRotation, -80, 80);

        Vector3 swingRotOffset = Vector3.zero;
        float fovOffset = 0f;
        float dipOffset = 0f;

        if (swingActive)
        {
            swingTimer += Time.deltaTime;
            float duration = Mathf.Max(0.01f, swingDuration);
            float t = Mathf.Clamp01(swingTimer / duration);
            float ease = EvaluateSwingCurve(t);

            swingRotOffset = GetSwingOffset();
            fovOffset = swingFovKick * ease * currentSwingMultiplier;
            dipOffset = -swingDip * ease * currentSwingMultiplier;

            if (t >= 1f)
            {
                swingActive = false;
                swingRotOffset = Vector3.zero;
                fovOffset = 0f;
                dipOffset = 0f;
                SetSwordTrailEmitting(false, false);
            }
        }

        if (cam != null)
        {
            cam.transform.localRotation = Quaternion.Euler(
                xRotation + swingRotOffset.x,
                swingRotOffset.y,
                swingRotOffset.z);
            cam.transform.localPosition = defaultCamLocalPos + new Vector3(0f, dipOffset, 0f);
            cam.fieldOfView = baseCamFov + fovOffset;
        }

        transform.Rotate(Vector3.up * (mouseX * sensitivity));
    }

    float EvaluateSwingCurve(float t)
    {
        if (swingCurve != null && swingCurve.length > 0)
            return swingCurve.Evaluate(t);
        return Mathf.Sin(t * Mathf.PI);
    }

    public Vector3 GetSwingOffset()
    {
        if (!swingActive) return Vector3.zero;

        float duration = Mathf.Max(0.01f, swingDuration);
        float t = Mathf.Clamp01(swingTimer / duration);
        float ease = EvaluateSwingCurve(t);

        float yaw = swingYaw * ease * swingDir * currentSwingMultiplier;
        float pitch = -swingPitch * ease * currentSwingMultiplier;
        float roll = Mathf.Clamp(-swingRoll * ease * swingDir * currentSwingMultiplier, -4f, 4f);

        return new Vector3(pitch, yaw, roll);
    }

    void ResetSwingCameraState()
    {
        if (cam != null)
        {
            cam.fieldOfView = baseCamFov;
            cam.transform.localPosition = defaultCamLocalPos;
            cam.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }
    }

    void OnEnable() 
    { input.Enable(); }

    void OnDisable()
    {
        CancelSwordCharge();
        ResetSwingCameraState();
        SetSwordTrailEmitting(false, true);
        input.Disable();
    }

    void Jump()
    {
        if (GameUIStateManager.InputBlocked) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        // Adds force to the player rigidbody to jump
        if (isGrounded)
            _PlayerVelocity.y = Mathf.Sqrt(jumpHeight * -3.0f * gravity);
    }

    void AssignInputs()
    {
        input.Jump.performed += ctx => Jump();
        input.Attack.started += OnAttackStarted;
        input.Attack.canceled += OnAttackCanceled;
    }

    void OnAttackStarted(InputAction.CallbackContext context)
    {
        if (GameUIStateManager.InputBlocked) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        if (IsBlocking)
        {
            BlockBash();
            return;
        }

        if (IsMeleeWeapon)
            BeginSwordCharge();
    }

    void OnAttackCanceled(InputAction.CallbackContext context)
    {
        if (GameUIStateManager.InputBlocked) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        if (IsMeleeWeapon)
            ReleaseSwordCharge();
    }

    // ---------- //
    // ANIMATIONS //
    // ---------- //

    public const string IDLE = "Idle";
    public const string WALK = "Walk";
    public const string ATTACK1 = "Attack 1";
    public const string ATTACK2 = "Attack 2";

    string currentAnimationState;

    public void ChangeAnimationState(string newState) 
    {
        // STOP THE SAME ANIMATION FROM INTERRUPTING WITH ITSELF //
        if (currentAnimationState == newState) return;

        // PLAY THE ANIMATION //
        currentAnimationState = newState;
        animator.CrossFadeInFixedTime(currentAnimationState, 0.2f);
    }

    void SetAnimations()
    {
        Vector2 horizontalVel = new Vector2(_PlayerVelocity.x, _PlayerVelocity.z);
        float animationSpeed = isSprinting ? Mathf.Max(1f, sprintAnimationMultiplier) : 1f;
        if (attacking && IsHeavyTwoHandedWeapon)
            animationSpeed = Mathf.Clamp(axeSwingSpeed, 0.3f, 1f);
        if (animator != null)
            animator.speed = animationSpeed;

        if (shadowAnimator != null && shadowAnimator.isActiveAndEnabled)
        {
            shadowAnimator.speed = animationSpeed;
            float speed01 = horizontalVel.sqrMagnitude > 0.01f ? Mathf.Clamp01(horizontalVel.magnitude / Mathf.Max(0.1f, moveSpeed)) : 0f;
            shadowAnimator.SetFloat("Speed", speed01);
        }

        if (currentWeapon == 1 && isDrawingBow)
        {
            ChangeAnimationState(IDLE);
            return;
        }

        // If player is not attacking
        if(!attacking)
        {
            if(horizontalVel.sqrMagnitude < 0.01f)
            { ChangeAnimationState(IDLE); }
            else
            { ChangeAnimationState(WALK); }
        }
    }

    // ------------------- //
    // ATTACKING BEHAVIOUR //
    // ------------------- //

    [Header("Attacking")]
    [Tooltip("รัศมีโจมตีดาบ (เมตร)")]
    public float attackDistance = 3f;
    [Tooltip("มุมกวาดโจมตีดาบด้านหน้า (องศา)")]
    public float attackAngle = 110f;
    [Tooltip("เวลาหน่วง fallback ก่อนสร้างดาเมจ (ใช้เมื่อเปิด useInvokeFallback เท่านั้น)")]
    public float attackDelay = 0.25f;
    [Tooltip("เวลาคูลดาวน์ระหว่างการฟันแต่ละครั้ง (วินาที)")]
    public float attackSpeed = 1f;
    [Tooltip("ดาเมจพื้นฐานของการฟันปกติ")]
    public int attackDamage = 1;
    [Tooltip("เวลาชาร์จฟันสูงสุด (วินาที)")]
    public float swordChargeDuration = 1.2f;
    [Tooltip("ตัวคูณดาเมจเมื่อชาร์จฟันเต็มที่")]
    public float chargedAttackDamageMultiplier = 3f;
    [Tooltip("สัดส่วนดาเมจต่ำสุดที่ขอบระยะโจมตี (1 = ไม่ลด, 0.5 = ลดเหลือ 50% ที่ขอบรัศมี)")]
    [Range(0.1f, 1f)]
    public float damageFalloff = 0.5f;
    [Tooltip("แรงผลักศัตรูตามทิศทางการฟันดาบ")]
    public float swordKnockback = 4.2f;
    [Tooltip("แรงยกศัตรูขึ้นด้านบนขณะถูกฟันกระเด็น")]
    public float swordKnockbackUp = 1.2f;
    [Tooltip("เปิดใช้ Invoke(attackDelay) เป็น fallback (ค่าเริ่มต้นปิดไว้เพื่อใช้ Animation Event 'DealSwordDamage')")]
    public bool useInvokeFallback = false;
    [Tooltip("ผูก Animation Event 'DealSwordDamage' เข้ากับคลิปโจมตีอัตโนมัติในหน่วยความจำหากคลิปยังไม่มี Event")]
    public bool autoBindAttackAnimationEvents = true;
    [Tooltip("สัดส่วนเวลา (0-1) บนคลิป Attack 1 / Attack 2 ที่ดาบกวาดผ่านหน้าจอเพื่อสร้างดาเมจ")]
    [Range(0.05f, 0.95f)]
    public float attackHitNormalizedTime = 0.32f;
    public LayerMask attackLayer;

    [Header("Swing Camera")]
    [Tooltip("ระยะเวลาที่กล้องเหวี่ยงต่อการฟัน 1 ครั้ง (วินาที)")]
    public float swingDuration = 0.35f;
    [Tooltip("มุมเหวี่ยงกล้องแนวราบ Yaw (องศา)")]
    public float swingYaw = 7f;
    [Tooltip("มุมเหวี่ยงกล้องแนวดิ่ง Pitch (องศา)")]
    public float swingPitch = 3f;
    [Tooltip("มุมเอียงกล้องแกน Z Roll ตามทิศการฟัน (องศา, จำกัดสูงสุดไม่เกิน ~4° เพื่อไม่ให้เวียนหัว)")]
    [Range(0f, 4f)]
    public float swingRoll = 2.5f;
    [Tooltip("ค่า FOV ที่ขยาย/หดชั่วคราวจังหวะฟันดาบ (FOV punch)")]
    public float swingFovKick = 3.5f;
    [Tooltip("ระยะกดกล้องลงแนวดิ่งจังหวะฟันดาบ (เมตร)")]
    public float swingDip = 0.06f;
    [Tooltip("กราฟควบคุมจังหวะการเหวี่ยงกล้อง (0 ถึง 1) แทนการใช้ Mathf.Sin")]
    public AnimationCurve swingCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 3.14f),
        new Keyframe(0.42f, 1f, 0f, 0f),
        new Keyframe(1f, 0f, -3.14f, 0f));
    [Tooltip("Camera swing is scaled up to this multiplier on a fully charged (held) attack.")]
    public float chargedSwingMultiplier = 2.4f;

    [Header("Blade Trail & Audio")]
    [Tooltip("TrailRenderer บนใบดาบ (หากเว้นว่างจะค้นหาจาก wristR/Weapon หรือสร้างให้อัตโนมัติ)")]
    public TrailRenderer swordTrail;
    [Tooltip("ระยะเวลาที่เส้น Trail ค้างอยู่ (วินาที)")]
    public float trailTime = 0.18f;
    [Tooltip("ความกว้างต้นเส้น Trail ของใบดาบ")]
    public float trailStartWidth = 0.16f;
    [Tooltip("ความกว้างปลายเส้น Trail ของใบดาบ")]
    public float trailEndWidth = 0.02f;
    [Tooltip("สีต้นเส้น Trail ของใบดาบ")]
    public Color trailStartColor = new Color(0.92f, 0.96f, 1f, 0.78f);
    [Tooltip("สีปลายเส้น Trail ของใบดาบ")]
    public Color trailEndColor = new Color(0.65f, 0.85f, 1f, 0f);
    [Tooltip("ความดังเสียงเหวี่ยงดาบ (whoosh) ตอนเริ่มฟัน")]
    [Range(0.1f, 1f)]
    public float swingWhooshVolume = 0.9f;

    [Header("Sword Raise (hold to charge)")]
    public float swordRaiseDuration = 0.35f;
    public float swordRaiseReleaseDuration = 0.14f;
    public float swordRaiseUpperAngle = -24f;
    public float swordRaiseTwistAngle = 16f;
    public float swordRaiseWristAngle = 10f;

    public GameObject hitEffect;
    public AudioClip swordSwing;
    public AudioClip hitSound;

    bool attacking = false;
    bool readyToAttack = true;
    int attackCount;

    [Header("Chain Attack")]
    [Tooltip("Maximum swings in one chained combo.")]
    public int maxChain = 3;
    [Tooltip("Extra damage per chained swing (0.35 = +35% on the third).")]
    public float chainDamageStep = 0.35f;
    [Tooltip("How long a new click keeps the combo alive after a swing ends.")]
    public float chainInputWindow = 0.6f;
    int chainStep;
    float chainWindowUntil;
    bool attackBuffered;

    [Header("Block / Bash")]
    [Tooltip("Hold the right mouse button to guard with the sword or katana.")]
    public bool blockEnabled = true;
    [Tooltip("Damage multiplier taken from the front while blocking.")]
    public float blockDamageMultiplier = 0.2f;
    [Tooltip("Movement speed multiplier while guarding.")]
    public float blockMoveMultiplier = 0.55f;
    public float bashRadius = 2.4f;
    public float bashCooldown = 0.8f;
    public float bashStaggerSeconds = 1.1f;

    [Header("Hit Stop")]
    public bool hitStopEnabled = true;
    public float hitStopDuration = 0.045f;
    public float hitStopScale = 0.08f;

    public bool IsBlocking { get; private set; }
    bool blockInputHeld;
    float blockAmount;
    float bashReadyAt;
    Coroutine hitStopRoutine;

    float swordRaiseAmount;
    float swordRaiseTimer;
    float currentSwingMultiplier = 1f;
    float lastAttackCharge = 0f;
    bool swordDamageDealtThisSwing = false;

    bool swingActive;
    float swingTimer;
    float swingDir = 1f;
    int currentAttackDamage;

    void SetupSwordAnimationEvents()
    {
        if (animator == null) return;

        // Ensure the Animator GameObject (Arms) has AnimationEventReceiver to forward DealSwordDamage() to PlayerController
        if (animator.gameObject != gameObject)
        {
            AnimationEventReceiver receiver = animator.GetComponent<AnimationEventReceiver>();
            if (receiver == null)
                animator.gameObject.AddComponent<AnimationEventReceiver>();
        }

        if (!autoBindAttackAnimationEvents || animator.runtimeAnimatorController == null) return;

        float normTime = Mathf.Clamp(attackHitNormalizedTime, 0.05f, 0.95f);
        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        if (clips == null) return;

        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip == null) continue;

            string clipName = clip.name;
            if (!clipName.Contains("Slash") && !clipName.Contains("Attack")) continue;

            bool hasEvent = false;
            AnimationEvent[] existingEvents = clip.events;
            if (existingEvents != null)
            {
                for (int j = 0; j < existingEvents.Length; j++)
                {
                    if (existingEvents[j].functionName == nameof(DealSwordDamage) ||
                        existingEvents[j].functionName == "DealDamage")
                    {
                        hasEvent = true;
                        break;
                    }
                }
            }

            if (!hasEvent && clip.length > 0.01f)
            {
                AnimationEvent evt = new AnimationEvent
                {
                    functionName = nameof(DealSwordDamage),
                    time = clip.length * normTime
                };
                clip.AddEvent(evt);
            }
        }
    }

    void SetupBladeTrails()
    {
        if (swordWeapon != null)
            shortSwordTrail = GetOrCreateWeaponTrail(swordWeapon);
        if (katanaWeapon != null)
            katanaTrail = GetOrCreateWeaponTrail(katanaWeapon);
        if (axeWeapon != null)
            axeTrail = GetOrCreateWeaponTrail(axeWeapon);
        if (dragonSlayerWeapon != null)
            dragonSlayerTrail = GetOrCreateWeaponTrail(dragonSlayerWeapon);

        if (swordTrail == null)
        {
            if (currentWeapon == 2 && katanaTrail != null) swordTrail = katanaTrail;
            else if (currentWeapon == 3 && axeTrail != null) swordTrail = axeTrail;
            else if (currentWeapon == 4 && dragonSlayerTrail != null) swordTrail = dragonSlayerTrail;
            else swordTrail = shortSwordTrail;
        }

        SetSwordTrailEmitting(false, true);
    }

    TrailRenderer GetOrCreateWeaponTrail(GameObject weaponObj)
    {
        if (weaponObj == null) return null;

        TrailRenderer tr = weaponObj.GetComponentInChildren<TrailRenderer>(true);
        if (tr == null)
        {
            GameObject trailGO = new GameObject("BladeTrail");
            trailGO.layer = weaponObj.layer;
            trailGO.transform.SetParent(weaponObj.transform, false);

            // Position near the blade tip using the mesh bounds longest axis (works for both Short Sword +X and Katana +Z)
            Vector3 tipLocalPos = new Vector3(0.45f, 0f, 0f);
            MeshFilter mf = weaponObj.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center;
                if (b.size.z >= b.size.x && b.size.z >= b.size.y)
                    tipLocalPos = new Vector3(c.x, c.y, Mathf.Lerp(c.z, b.max.z, 0.78f));
                else if (b.size.x >= b.size.y && b.size.x >= b.size.z)
                    tipLocalPos = new Vector3(Mathf.Lerp(c.x, b.max.x, 0.78f), c.y, c.z);
                else
                    tipLocalPos = new Vector3(c.x, Mathf.Lerp(c.y, b.max.y, 0.78f), c.z);

                if (mf.transform != weaponObj.transform)
                    tipLocalPos = weaponObj.transform.InverseTransformPoint(mf.transform.TransformPoint(tipLocalPos));
            }

            trailGO.transform.localPosition = tipLocalPos;
            trailGO.transform.localRotation = Quaternion.identity;
            tr = trailGO.AddComponent<TrailRenderer>();
        }

        ConfigureTrailRenderer(tr);
        return tr;
    }

    void ConfigureTrailRenderer(TrailRenderer tr)
    {
        if (tr == null) return;

        tr.time = Mathf.Max(0.03f, trailTime);
        tr.startWidth = Mathf.Max(0.01f, trailStartWidth);
        tr.endWidth = Mathf.Max(0.001f, trailEndWidth);
        tr.minVertexDistance = 0.02f;
        tr.numCornerVertices = 2;
        tr.numCapVertices = 2;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;

        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(trailStartColor.r, trailStartColor.g, trailStartColor.b), 0f),
                new GradientColorKey(new Color(trailEndColor.r, trailEndColor.g, trailEndColor.b), 1f)
            },
            new[]
            {
                new GradientAlphaKey(trailStartColor.a, 0f),
                new GradientAlphaKey(trailEndColor.a, 1f)
            });
        tr.colorGradient = grad;

        if (tr.sharedMaterial == null)
        {
            if (generatedTrailMaterial == null)
            {
                Shader s = Shader.Find("Sprites/Default");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
                if (s != null)
                    generatedTrailMaterial = new Material(s) { name = "RuntimeBladeTrailMat" };
            }
            if (generatedTrailMaterial != null)
                tr.sharedMaterial = generatedTrailMaterial;
        }
    }

    void SetSwordTrailEmitting(bool emit, bool clear)
    {
        if (shortSwordTrail == null && swordWeapon != null)
            shortSwordTrail = GetOrCreateWeaponTrail(swordWeapon);
        if (katanaTrail == null && katanaWeapon != null)
            katanaTrail = GetOrCreateWeaponTrail(katanaWeapon);
        if (axeTrail == null && axeWeapon != null)
            axeTrail = GetOrCreateWeaponTrail(axeWeapon);
        if (dragonSlayerTrail == null && dragonSlayerWeapon != null)
            dragonSlayerTrail = GetOrCreateWeaponTrail(dragonSlayerWeapon);

        TrailRenderer activeTrail = (currentWeapon == 2 && katanaTrail != null)
            ? katanaTrail
            : ((currentWeapon == 3 && axeTrail != null)
                ? axeTrail
                : ((currentWeapon == 4 && dragonSlayerTrail != null)
                    ? dragonSlayerTrail
                    : (shortSwordTrail != null ? shortSwordTrail : swordTrail)));

        if (activeTrail != null)
            swordTrail = activeTrail;

        if (shortSwordTrail != null)
        {
            ConfigureTrailRenderer(shortSwordTrail);
            if (clear) shortSwordTrail.Clear();
            shortSwordTrail.emitting = emit && currentWeapon == 0;
        }

        if (katanaTrail != null)
        {
            ConfigureTrailRenderer(katanaTrail);
            if (clear) katanaTrail.Clear();
            katanaTrail.emitting = emit && currentWeapon == 2;
        }

        if (axeTrail != null)
        {
            ConfigureTrailRenderer(axeTrail);
            if (clear) axeTrail.Clear();
            axeTrail.emitting = emit && currentWeapon == 3;
        }

        if (dragonSlayerTrail != null)
        {
            ConfigureTrailRenderer(dragonSlayerTrail);
            if (clear) dragonSlayerTrail.Clear();
            dragonSlayerTrail.emitting = emit && currentWeapon == 4;
        }

        if (swordTrail != null && swordTrail != shortSwordTrail && swordTrail != katanaTrail && swordTrail != axeTrail && swordTrail != dragonSlayerTrail)
        {
            ConfigureTrailRenderer(swordTrail);
            if (clear) swordTrail.Clear();
            swordTrail.emitting = emit;
        }
    }

    public void Attack()
    {
        PerformSwordAttack(0f);
    }

    void BeginSwordCharge()
    {
        if (attacking)
        {
            attackBuffered = true;
            return;
        }
        if (!readyToAttack || isKicking || isSwitchingWeapon) return;
        if (IsBlocking) return;

        isChargingSword = true;
        swordChargeTimer = 0f;
    }

    void UpdateSwordCharge()
    {
        if (!isChargingSword) return;
        swordChargeTimer = Mathf.Min(swordChargeTimer + Time.deltaTime, Mathf.Max(0.01f, swordChargeDuration));
    }

    void ReleaseSwordCharge()
    {
        if (!isChargingSword) return;

        float charge = SwordChargeProgress;
        CancelSwordCharge();
        PerformSwordAttack(charge);
    }

    void CancelSwordCharge()
    {
        isChargingSword = false;
        swordChargeTimer = 0f;
        if (armsTransform != null)
            armsTransform.localPosition = defaultArmsLocalPos;
    }

    void PerformSwordAttack(float charge)
    {
        if (!IsMeleeWeapon || isKicking || isSwitchingWeapon) return;
        if(!readyToAttack || attacking) return;

        readyToAttack = false;
        attacking = true;
        swordDamageDealtThisSwing = false;
        lastAttackCharge = Mathf.Clamp01(charge);

        float chainMultiplier = 1f + Mathf.Max(0, chainStep) * Mathf.Max(0f, chainDamageStep);
        float weaponMultiplier = IsHeavyTwoHandedWeapon ? Mathf.Max(1f, axeDamageMultiplier) : 1f;
        currentAttackDamage = Mathf.Max(1, Mathf.RoundToInt(
            attackDamage * weaponMultiplier * chainMultiplier * Mathf.Lerp(1f, Mathf.Max(1f, chargedAttackDamageMultiplier), lastAttackCharge)));

        float attackCooldown = attackSpeed * (IsHeavyTwoHandedWeapon ? Mathf.Max(1f, axeCooldownMultiplier) : 1f);
        float chainWindow = IsHeavyTwoHandedWeapon ? Mathf.Max(chainInputWindow, attackCooldown + chainInputWindow) : chainInputWindow;

        chainWindowUntil = Time.time + Mathf.Max(0.1f, chainWindow);
        chainStep = Mathf.Min(Mathf.Max(1, maxChain), chainStep + 1);

        Invoke(nameof(ResetAttack), attackCooldown);
        if (useInvokeFallback)
        {
            Invoke(nameof(DealSwordDamage), attackDelay);
        }

        currentSwingMultiplier = Mathf.Lerp(1f, Mathf.Max(1f, chargedSwingMultiplier), lastAttackCharge);

        swingTimer = 0f;
        swingActive = true;
        axeSwingTimer = 0f;
        axeSwingDuration = Mathf.Max(0.35f, attackCooldown * 0.72f);

        if(attackCount == 0)
        {
            swingDir = -1f;
            ChangeAnimationState(ATTACK1);
            attackCount++;
        }
        else
        {
            swingDir = 1f;
            ChangeAnimationState(ATTACK2);
            attackCount = 0;
        }

        SetSwordTrailEmitting(true, true);

        if (audioSource != null && swordSwing != null)
        {
            float basePitch = currentWeapon == 2 ? 1.06f : (IsHeavyTwoHandedWeapon ? Mathf.Clamp(axeSwingPitch, 0.5f, 1.5f) : 0.96f);
            audioSource.pitch = Random.Range(basePitch - 0.08f, basePitch + 0.08f) * Mathf.Lerp(1f, 0.85f, lastAttackCharge);
            audioSource.PlayOneShot(swordSwing, Mathf.Clamp01(swingWhooshVolume));
        }

        if (shadowAnimator != null && shadowAnimator.isActiveAndEnabled)
        {
            shadowAnimator.SetTrigger("Attack");
        }
    }

    void ResetAttack()
    {
        attacking = false;
        readyToAttack = true;
        SetSwordTrailEmitting(false, false);

        if (attackBuffered)
        {
            attackBuffered = false;
            if (!isKicking && !isSwitchingWeapon && !IsBlocking)
                PerformSwordAttack(0f);
            else
                chainStep = 0;
        }
        else if (chainStep > 0 && Time.time > chainWindowUntil)
        {
            chainStep = 0;
        }
    }

    void BlockBash()
    {
        if (Time.time < bashReadyAt) return;
        bashReadyAt = Time.time + Mathf.Max(0.1f, bashCooldown);

        if (audioSource != null && swordSwing != null)
        {
            audioSource.pitch = Random.Range(0.85f, 0.95f);
            audioSource.PlayOneShot(swordSwing, 0.55f);
        }

        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
        Collider[] hits = Physics.OverlapSphere(origin + forward * 1.1f, bashRadius, attackLayer);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit == null) continue;

            Vector3 toTarget = hit.bounds.center - origin;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f && Vector3.Dot(forward, toTarget.normalized) < 0.15f) continue;

            EnemyChase chase = hit.GetComponentInParent<EnemyChase>();
            if (chase == null || !chase.enabled) continue;

            chase.BreakGuard();
            chase.OnHit();
            Vector3 push = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : new Vector3(forward.x, 0f, forward.z).normalized;
            Rigidbody rb = chase.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
                rb.AddForce((push + Vector3.up * 0.35f) * 6f, ForceMode.Impulse);
            }
            else
            {
                Ragdoll rag = chase.GetComponent<Ragdoll>();
                StartCoroutine(DisplaceEnemyKnockback(chase.transform, rag, push, 0.75f));
            }
        }
    }

    public void TriggerHitStop()
    {
        if (!hitStopEnabled) return;
        if (GameUIStateManager.Instance != null && !GameUIStateManager.Instance.ControlsEnabled) return;

        if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
        hitStopRoutine = StartCoroutine(HitStopRoutine());
    }

    System.Collections.IEnumerator HitStopRoutine()
    {
        Time.timeScale = Mathf.Clamp(hitStopScale, 0.01f, 1f);
        yield return new WaitForSecondsRealtime(Mathf.Max(0.005f, hitStopDuration));
        if (GameUIStateManager.Instance == null || GameUIStateManager.Instance.ControlsEnabled)
            Time.timeScale = 1f;
        hitStopRoutine = null;
    }

    public void DealSwordDamage()
    {
        if (playerHealth != null && playerHealth.IsDead) return;
        if (!IsMeleeWeapon) return;
        if (attacking && swordDamageDealtThisSwing) return;
        if (attacking) swordDamageDealtThisSwing = true;

        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (cam == null) return;

        Vector3 origin = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        flatForward.Normalize();

        int baseDamage = currentAttackDamage > 0 ? currentAttackDamage : Mathf.Max(1, attackDamage);
        float maxRadius = Mathf.Max(0.1f, attackDistance * (currentWeapon == 4 ? 1.45f : 1f));
        float halfAngle = (currentWeapon == 4 ? Mathf.Max(attackAngle, 135f) : attackAngle) * 0.5f;

        Collider[] hits = Physics.OverlapSphere(origin, maxRadius, attackLayer, QueryTriggerInteraction.Ignore);
        HashSet<Actor> damaged = new HashSet<Actor>();

        foreach (Collider hit in hits)
        {
            if (hit == null) continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

            MeshCollider meshCol = hit as MeshCollider;
            Vector3 point = (meshCol != null && !meshCol.convex)
                ? hit.bounds.ClosestPoint(origin)
                : hit.ClosestPoint(origin);

            Vector3 toPoint = point - origin;
            Vector3 flatToPoint = new Vector3(toPoint.x, 0f, toPoint.z);
            float flatDist = flatToPoint.magnitude;

            if (flatDist > maxRadius) continue;
            if (flatDist > 0.05f && Vector3.Angle(flatForward, flatToPoint) > halfAngle) continue;

            if (!HasLineOfSight(origin, point, hit.transform)) continue;

            HitTarget(point);

            float dist01 = Mathf.Clamp01(flatDist / maxRadius);
            float falloffMult = Mathf.Lerp(1f, Mathf.Clamp(damageFalloff, 0.1f, 1f), dist01);

            // Blend forward look with sword sweep direction so enemies fly along the slash arc
            Vector3 awayFlat = new Vector3(hit.bounds.center.x - origin.x, 0f, hit.bounds.center.z - origin.z);
            if (awayFlat.sqrMagnitude > 0.0001f) awayFlat.Normalize();
            else awayFlat = flatForward;

            Vector3 slashLateral = cam.transform.right * (swingDir * 0.22f);
            slashLateral.y = 0f;
            Vector3 knockDir = (flatForward * 0.68f + awayFlat * 0.32f + slashLateral).normalized;
            if (knockDir.sqrMagnitude < 0.0001f) knockDir = flatForward;

            Actor target = hit.GetComponentInParent<Actor>();
            if (target != null)
            {
                if (!damaged.Add(target)) continue;

                int finalDamage = Mathf.Max(1, Mathf.RoundToInt(baseDamage * falloffMult));
                target.TakeDamage(finalDamage, point, knockDir);
                ApplySwordKnockback(target, hit, knockDir, falloffMult);
                TriggerHitStop();
            }
            else if (hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic)
            {
                float chargeScale = Mathf.Lerp(1f, 1.6f, lastAttackCharge) * falloffMult;
                Vector3 impulse = (knockDir * swordKnockback + Vector3.up * swordKnockbackUp) * chargeScale;
                hit.attachedRigidbody.AddForce(impulse, ForceMode.Impulse);
            }
        }
    }

    void ApplySwordKnockback(Actor target, Collider hit, Vector3 knockDir, float falloffMult)
    {
        if (target == null) return;

        // Scale knockback by charge level, distance falloff, and enemy toughness/type
        float chargeScale = Mathf.Lerp(1f, 1.65f, lastAttackCharge);
        float enemyTypeScale = target.maxHealth > 1
            ? 1f / Mathf.Sqrt(Mathf.Max(1f, target.maxHealth * 0.5f))
            : 1f;
        float totalScale = chargeScale * Mathf.Lerp(0.6f, 1f, falloffMult) * enemyTypeScale;

        Ragdoll rag = target.GetComponent<Ragdoll>();
        if (rag != null && rag.IsActive)
        {
            Vector3 ragImpulse = (knockDir * swordKnockback + Vector3.up * swordKnockbackUp) * (totalScale * 0.35f);
            Rigidbody[] ragBodies = target.GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < ragBodies.Length; i++)
            {
                if (ragBodies[i] != null && !ragBodies[i].isKinematic)
                {
                    ragBodies[i].AddForce(ragImpulse, ForceMode.Impulse);
                }
            }
            return;
        }

        Rigidbody rootRb = target.GetComponent<Rigidbody>();
        if (rootRb != null && !rootRb.isKinematic)
        {
            Vector3 rbImpulse = (knockDir * swordKnockback + Vector3.up * swordKnockbackUp) * totalScale;
            rootRb.AddForce(rbImpulse, ForceMode.Impulse);
            return;
        }

        // Same obstacle-checked displacement pattern as PerformKickHit(), smoothed over a short impulse window
        float pushDist = Mathf.Max(0f, swordKnockback * 0.14f * totalScale);
        if (pushDist > 0.001f)
        {
            StartCoroutine(DisplaceEnemyKnockback(target.transform, rag, knockDir, pushDist));
        }
    }

    IEnumerator DisplaceEnemyKnockback(Transform targetTransform, Ragdoll rag, Vector3 knockDir, float totalPushDist)
    {
        const float duration = 0.12f;
        float elapsed = 0f;
        float moved = 0f;

        while (elapsed < duration && targetTransform != null && (rag == null || !rag.IsActive))
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - (1f - t) * (1f - t);
            float desiredMoved = totalPushDist * easeOut;
            float step = Mathf.Max(0f, desiredMoved - moved);

            if (step > 0.0001f)
            {
                Vector3 chestPos = targetTransform.position + Vector3.up * 0.9f;
                if (Physics.SphereCast(chestPos, 0.35f, knockDir, out RaycastHit blockHit, step + 0.35f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (blockHit.collider != null &&
                        blockHit.collider.transform != targetTransform &&
                        !blockHit.collider.transform.IsChildOf(targetTransform))
                    {
                        step = Mathf.Max(0f, blockHit.distance - 0.35f);
                        targetTransform.position += knockDir * step;
                        yield break;
                    }
                }

                targetTransform.position += knockDir * step;
                moved = desiredMoved;
            }

            yield return null;
        }
    }

    void AttackRaycast()
    {
        DealSwordDamage();
    }

    bool HasLineOfSight(Vector3 origin, Vector3 point, Transform target)
    {
        Vector3 delta = point - origin;
        float distance = delta.magnitude;
        if (distance <= 0.05f) return true;

        RaycastHit[] blockers = Physics.RaycastAll(origin, delta / distance, distance - 0.02f, ~0, QueryTriggerInteraction.Ignore);
        Actor targetActor = target != null ? target.GetComponentInParent<Actor>() : null;

        for (int i = 0; i < blockers.Length; i++)
        {
            Collider blocker = blockers[i].collider;
            if (blocker == null) continue;
            if (blocker.transform == transform || blocker.transform.IsChildOf(transform)) continue;
            if (target != null && (blocker.transform == target || blocker.transform.IsChildOf(target))) continue;
            if (targetActor != null && blocker.GetComponentInParent<Actor>() == targetActor) continue;
            return false;
        }

        return true;
    }

    public void OnDeathStateChanged(bool dead)
    {
        ResetFallState();
        CancelSwordCharge();
        CancelInvoke(nameof(ResetAttack));
        CancelInvoke(nameof(DealSwordDamage));
        CancelInvoke(nameof(AttackRaycast));
        attacking = false;
        readyToAttack = true;
        swingActive = false;
        isDrawingBow = false;
        forceBowHold = false;
        bowDrawTimer = 0f;
        bowReloadTimer = 0f;

        ResetSwingCameraState();
        SetSwordTrailEmitting(false, true);

        if (isKicking)
            EndKick();

        if (armsTransform != null)
            armsTransform.gameObject.SetActive(!dead);

        if (kickHolder != null && dead)
            kickHolder.gameObject.SetActive(false);

        if (playerShadowBody != null)
            playerShadowBody.gameObject.SetActive(false);

        if (!dead && cam != null)
            cam.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    void HitTarget(Vector3 pos)
    {
        if (audioSource != null && hitSound != null)
        {
            audioSource.pitch = 1;
            audioSource.PlayOneShot(hitSound);
        }

        if (hitEffect == null) return;

        GameObject GO = Instantiate(hitEffect, pos, Quaternion.identity);
        Destroy(GO, 20);
    }
}
