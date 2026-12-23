using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class Ragdoll : MonoBehaviour
{
    [Header("Death Impulse")]
    [Tooltip("Velocity (m/s) given to every part when the ragdoll activates.")]
    public float deathImpulse = 2.5f;
    [Tooltip("Random spin (rad/s) given to every part when the ragdoll activates.")]
    public float deathSpin = 3f;

    [Header("Bone Ragdoll")]
    [Tooltip("Leave empty to use the built-in humanoid bone setup.")]
    public BoneDef[] bones;
    [Tooltip("Layer for the generated ragdoll parts. 0 (Default) keeps corpses out of the sword's Hittable attack mask.")]
    public int ragdollLayer = 0;

    [Header("Procedural Fallback (no skeleton)")]
    [Tooltip("Material for the ragdoll parts. Defaults to this object's material.")]
    public Material bodyMaterial;
    [Tooltip("Hide the original mesh while the procedural ragdoll is built.")]
    public bool hideSourceMesh = true;
    public bool buildOnAwake = true;

    [System.Serializable]
    public class BoneDef
    {
        public string bone;
        public string parent;
        public bool box;
        public float radius = 0.08f;
        public float length = 0.30f;
        public Vector3 center;
        public Vector3 size = new Vector3(0.2f, 0.2f, 0.2f);
        public float mass = 2f;
        public float twist = 30f;
        public float swing = 60f;
    }

    class Part
    {
        public Rigidbody body;
        public Collider collider;
        public Renderer renderer;
        public Vector3 pivot;
        public Vector3 initialLocalPos;
        public Quaternion initialLocalRot;
    }

    readonly List<Part> parts = new List<Part>();
    readonly List<Transform> cachedBones = new List<Transform>();
    readonly List<Vector3> cachedBoneLocalPos = new List<Vector3>();
    readonly List<Quaternion> cachedBoneLocalRot = new List<Quaternion>();
    Transform container;
    bool built;
    bool active;
    bool procedural;

    public bool IsActive => active;
    public Transform PelvisTransform => (parts.Count > 0 && parts[0].body != null) ? parts[0].body.transform : transform;

    void Awake()
    {
        if (buildOnAwake) Build();
    }

    [ContextMenu("Activate Ragdoll")]
    void ActivateFromContextMenu()
    {
        Activate(transform.position + Vector3.up, transform.forward);
    }

    public void Build()
    {
        if (built) return;
        built = true;

        cachedBones.Clear();
        cachedBoneLocalPos.Clear();
        cachedBoneLocalRot.Clear();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t == transform) continue;
            cachedBones.Add(t);
            cachedBoneLocalPos.Add(t.localPosition);
            cachedBoneLocalRot.Add(t.localRotation);
        }

        SkinnedMeshRenderer smr = GetComponentInChildren<SkinnedMeshRenderer>();
        bool boneBuilt = smr != null && BuildBoneRagdoll(smr);
        if (!boneBuilt)
            BuildProceduralRagdoll();

        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].body != null)
            {
                parts[i].initialLocalPos = parts[i].body.transform.localPosition;
                parts[i].initialLocalRot = parts[i].body.transform.localRotation;
            }
        }

        SetAliveState();
    }

    public void Deactivate()
    {
        if (!active) return;
        active = false;

        foreach (Part part in parts)
        {
            if (part.body != null)
            {
                if (!part.body.isKinematic)
                {
                    part.body.linearVelocity = Vector3.zero;
                    part.body.angularVelocity = Vector3.zero;
                }
                part.body.isKinematic = true;
                part.body.useGravity = false;
                part.body.transform.localPosition = part.initialLocalPos;
                part.body.transform.localRotation = part.initialLocalRot;
            }
            if (part.collider != null)
            {
                part.collider.enabled = false;
            }
        }

        for (int i = 0; i < cachedBones.Count; i++)
        {
            Transform b = cachedBones[i];
            if (b != null)
            {
                b.localPosition = cachedBoneLocalPos[i];
                b.localRotation = cachedBoneLocalRot[i];
            }
        }

        Collider sourceCollider = GetComponent<Collider>();
        if (sourceCollider != null) sourceCollider.enabled = true;

        if (procedural && hideSourceMesh)
        {
            MeshRenderer sourceRenderer = GetComponent<MeshRenderer>();
            if (sourceRenderer != null) sourceRenderer.enabled = true;
        }

        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.enabled = true;
            animator.Rebind();
            animator.Update(0f);
        }
    }

    public void Activate(Vector3 hitPoint, Vector3 hitDirection)
    {
        if (active) return;
        if (!built) Build();
        active = true;

        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = false;

        Collider sourceCollider = GetComponent<Collider>();
        if (sourceCollider != null) sourceCollider.enabled = false;

        if (procedural && hideSourceMesh)
        {
            MeshRenderer sourceRenderer = GetComponent<MeshRenderer>();
            if (sourceRenderer != null) sourceRenderer.enabled = false;
        }

        if (hitDirection.sqrMagnitude < 0.0001f)
            hitDirection = -transform.forward;

        foreach (Part part in parts)
        {
            part.collider.enabled = true;
            part.body.useGravity = true;
            part.body.isKinematic = false;

            Vector3 away = part.body.position - hitPoint;
            if (away.sqrMagnitude < 0.0001f) away = Vector3.up;
            away.Normalize();

            Vector3 velocity = (hitDirection.normalized * 0.7f + away * 0.5f + Vector3.up * 0.35f) * deathImpulse;
            part.body.AddForce(velocity * part.body.mass, ForceMode.Impulse);
            part.body.angularVelocity = Random.insideUnitSphere * deathSpin;
        }
    }

    void SetAliveState()
    {
        foreach (Part part in parts)
        {
            part.body.isKinematic = true;
            part.body.useGravity = false;
            part.collider.enabled = false;
            if (part.renderer != null) part.renderer.enabled = true;
        }

        if (procedural && hideSourceMesh)
        {
            MeshRenderer source = GetComponent<MeshRenderer>();
            if (source != null) source.enabled = false;
        }
    }

    // ---------------------------------------------------------------- //
    // BONE RAGDOLL (skinned model)                                     //
    // ---------------------------------------------------------------- //

    bool BuildBoneRagdoll(SkinnedMeshRenderer smr)
    {
        foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer != null) renderer.updateWhenOffscreen = true;
        }

        Dictionary<string, Transform> boneMap = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!boneMap.ContainsKey(t.name))
                boneMap.Add(t.name, t);
        }

        bool isRigify = boneMap.ContainsKey("DEF-spine");
        if (isRigify)
        {
            if (boneMap.TryGetValue("ORG-spine", out Transform orgSpine) && boneMap.TryGetValue("DEF-spine", out Transform defSpine))
                orgSpine.SetParent(defSpine, true);
            if (boneMap.TryGetValue("ORG-spine.003", out Transform orgSpine3) && boneMap.TryGetValue("DEF-spine.003", out Transform defSpine3))
                orgSpine3.SetParent(defSpine3, true);
            if (boneMap.TryGetValue("Visor screws_LP", out Transform visorScrews) && boneMap.TryGetValue("DEF-spine.006", out Transform defHead))
                visorScrews.SetParent(defHead, true);
        }

        BoneDef[] defs = (bones != null && bones.Length > 0)
            ? bones
            : (isRigify ? DefaultRigifyBones() : DefaultBones());
        Dictionary<string, Part> created = new Dictionary<string, Part>();

        float rootScale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));

        foreach (BoneDef def in defs)
        {
            if (!boneMap.TryGetValue(def.bone, out Transform bone)) continue;

            bone.gameObject.layer = ragdollLayer;
            float boneScale = Mathf.Max(0.0001f, Mathf.Abs(bone.lossyScale.y) / rootScale);

            Rigidbody body = bone.GetComponent<Rigidbody>();
            if (body == null) body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass = def.mass;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            Collider collider;
            if (def.box)
            {
                BoxCollider box = bone.GetComponent<BoxCollider>();
                if (box == null) box = bone.gameObject.AddComponent<BoxCollider>();
                box.center = def.center / boneScale;
                box.size = def.size / boneScale;
                collider = box;
            }
            else
            {
                CapsuleCollider capsule = bone.GetComponent<CapsuleCollider>();
                if (capsule == null) capsule = bone.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.center = def.center / boneScale;
                capsule.radius = def.radius / boneScale;
                capsule.height = Mathf.Max(def.length, def.radius * 2f) / boneScale;
                collider = capsule;
            }

            Part part = new Part();
            part.body = body;
            part.collider = collider;
            parts.Add(part);
            created[def.bone] = part;
        }

        if (created.Count == 0) return false;

        foreach (BoneDef def in defs)
        {
            if (string.IsNullOrEmpty(def.parent)) continue;
            if (!created.TryGetValue(def.bone, out Part child)) continue;
            if (!created.TryGetValue(def.parent, out Part parent)) continue;

            Transform childBone = child.body.transform;
            Transform parentBone = parent.body.transform;

            ConfigurableJoint joint = child.body.GetComponent<ConfigurableJoint>();
            if (joint == null) joint = child.body.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = parent.body;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = parentBone.InverseTransformPoint(childBone.position);

            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;

            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = ConfigurableJointMotion.Limited;
            joint.angularZMotion = ConfigurableJointMotion.Limited;

            joint.lowAngularXLimit = new SoftJointLimit { limit = -def.twist };
            joint.highAngularXLimit = new SoftJointLimit { limit = def.twist };
            joint.angularYLimit = new SoftJointLimit { limit = def.swing };
            joint.angularZLimit = new SoftJointLimit { limit = def.swing };

            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = 0.05f;
            joint.projectionAngle = 20f;
        }

        // Ignore collisions between all ragdoll body parts to prevent self-collision explosion
        for (int i = 0; i < parts.Count; i++)
        {
            for (int j = i + 1; j < parts.Count; j++)
            {
                if (parts[i].collider != null && parts[j].collider != null)
                    Physics.IgnoreCollision(parts[i].collider, parts[j].collider, true);
            }
        }

        return true;
    }

    static BoneDef[] DefaultBones()
    {
        return new BoneDef[]
        {
            B("mixamorig:Hips", null, true, 0f, 0f, new Vector3(0f, 0.012f, -0.022f), new Vector3(0.40f, 0.184f, 0.276f), 10f, 0f, 0f),
            B("mixamorig:Spine", "mixamorig:Hips", true, 0f, 0f, new Vector3(0f, 0.067f, 0.016f), new Vector3(0.286f, 0.141f, 0.234f), 4f, 15f, 20f),
            B("mixamorig:Spine1", "mixamorig:Spine", true, 0f, 0f, new Vector3(0f, 0.059f, 0.030f), new Vector3(0.40f, 0.201f, 0.289f), 6f, 15f, 20f),
            B("mixamorig:Spine2", "mixamorig:Spine1", true, 0f, 0f, new Vector3(0f, 0.07f, 0.02f), new Vector3(0.40f, 0.14f, 0.30f), 8f, 15f, 25f),
            B("mixamorig:Neck", "mixamorig:Spine2", false, 0.05f, 0.10f, new Vector3(0f, 0.03f, 0f), Vector3.zero, 1.5f, 30f, 30f),
            B("mixamorig:Head", "mixamorig:Neck", true, 0f, 0f, new Vector3(0f, 0.07f, 0.01f), new Vector3(0.19f, 0.22f, 0.26f), 5f, 40f, 45f),

            B("mixamorig:LeftShoulder", "mixamorig:Spine2", false, 0.06f, 0.14f, new Vector3(0f, 0.07f, 0f), Vector3.zero, 1.5f, 30f, 40f),
            B("mixamorig:LeftArm", "mixamorig:LeftShoulder", false, 0.09f, 0.243f, new Vector3(0f, 0.146f, 0f), Vector3.zero, 2f, 50f, 80f),
            B("mixamorig:LeftForeArm", "mixamorig:LeftArm", false, 0.07f, 0.244f, new Vector3(0f, 0.122f, 0f), Vector3.zero, 1.6f, 20f, 75f),
            B("mixamorig:LeftHand", "mixamorig:LeftForeArm", true, 0f, 0f, new Vector3(-0.013f, 0.053f, -0.002f), new Vector3(0.10f, 0.105f, 0.06f), 0.8f, 30f, 40f),
            B("mixamorig:RightShoulder", "mixamorig:Spine2", false, 0.06f, 0.14f, new Vector3(0f, 0.07f, 0f), Vector3.zero, 1.5f, 30f, 40f),
            B("mixamorig:RightArm", "mixamorig:RightShoulder", false, 0.09f, 0.243f, new Vector3(0f, 0.146f, 0f), Vector3.zero, 2f, 50f, 80f),
            B("mixamorig:RightForeArm", "mixamorig:RightArm", false, 0.07f, 0.244f, new Vector3(0f, 0.122f, 0f), Vector3.zero, 1.6f, 20f, 75f),
            B("mixamorig:RightHand", "mixamorig:RightForeArm", true, 0f, 0f, new Vector3(0.013f, 0.053f, -0.002f), new Vector3(0.10f, 0.105f, 0.06f), 0.8f, 30f, 40f),

            B("mixamorig:LeftUpLeg", "mixamorig:Hips", false, 0.095f, 0.444f, new Vector3(0f, 0.22f, 0f), Vector3.zero, 6f, 30f, 70f),
            B("mixamorig:LeftLeg", "mixamorig:LeftUpLeg", false, 0.08f, 0.348f, new Vector3(0f, 0.196f, 0f), Vector3.zero, 4f, 10f, 80f),
            B("mixamorig:LeftFoot", "mixamorig:LeftLeg", true, 0f, 0f, new Vector3(0f, 0.053f, -0.034f), new Vector3(0.11f, 0.163f, 0.165f), 1.5f, 10f, 30f),
            B("mixamorig:RightUpLeg", "mixamorig:Hips", false, 0.095f, 0.444f, new Vector3(0f, 0.22f, 0f), Vector3.zero, 6f, 30f, 70f),
            B("mixamorig:RightLeg", "mixamorig:RightUpLeg", false, 0.08f, 0.348f, new Vector3(0f, 0.196f, 0f), Vector3.zero, 4f, 10f, 80f),
            B("mixamorig:RightFoot", "mixamorig:RightLeg", true, 0f, 0f, new Vector3(0f, 0.053f, -0.034f), new Vector3(0.11f, 0.163f, 0.165f), 1.5f, 10f, 30f),
        };
    }

    static BoneDef[] DefaultRigifyBones()
    {
        return new BoneDef[]
        {
            B("DEF-spine", null, true, 0f, 0f, new Vector3(0f, 0.15f, 0.02f), new Vector3(0.52f, 0.36f, 0.36f), 10f, 0f, 0f),
            B("DEF-spine.002", "DEF-spine", true, 0f, 0f, new Vector3(0f, 0.12f, 0.02f), new Vector3(0.50f, 0.25f, 0.34f), 6f, 18f, 22f),
            B("DEF-spine.003", "DEF-spine.002", true, 0f, 0f, new Vector3(0f, 0.15f, 0.02f), new Vector3(0.56f, 0.30f, 0.38f), 8f, 18f, 25f),
            B("DEF-spine.006", "DEF-spine.003", true, 0f, 0f, new Vector3(0f, 0.16f, 0.02f), new Vector3(0.32f, 0.38f, 0.36f), 4f, 35f, 40f),

            B("DEF-upper_arm.L", "DEF-spine.003", false, 0.11f, 0.42f, new Vector3(0f, 0.21f, 0f), Vector3.zero, 2f, 45f, 75f),
            B("DEF-forearm.L", "DEF-upper_arm.L", false, 0.095f, 0.44f, new Vector3(0f, 0.22f, 0f), Vector3.zero, 1.6f, 20f, 70f),
            B("DEF-hand.L", "DEF-forearm.L", true, 0f, 0f, new Vector3(0f, 0.10f, 0f), new Vector3(0.16f, 0.20f, 0.10f), 0.8f, 25f, 35f),

            B("DEF-upper_arm.R", "DEF-spine.003", false, 0.11f, 0.42f, new Vector3(0f, 0.21f, 0f), Vector3.zero, 2f, 45f, 75f),
            B("DEF-forearm.R", "DEF-upper_arm.R", false, 0.095f, 0.44f, new Vector3(0f, 0.22f, 0f), Vector3.zero, 1.6f, 20f, 70f),
            B("DEF-hand.R", "DEF-forearm.R", true, 0f, 0f, new Vector3(0f, 0.10f, 0f), new Vector3(0.16f, 0.20f, 0.10f), 0.8f, 25f, 35f),

            B("DEF-thigh.L", "DEF-spine", false, 0.14f, 0.52f, new Vector3(0f, 0.26f, 0f), Vector3.zero, 6f, 25f, 65f),
            B("DEF-shin.L", "DEF-thigh.L", false, 0.12f, 0.88f, new Vector3(0f, 0.44f, 0f), Vector3.zero, 4f, 10f, 75f),
            B("DEF-foot.L", "DEF-shin.L", true, 0f, 0f, new Vector3(0f, 0.12f, -0.04f), new Vector3(0.20f, 0.32f, 0.24f), 1.5f, 10f, 25f),

            B("DEF-thigh.R", "DEF-spine", false, 0.14f, 0.52f, new Vector3(0f, 0.26f, 0f), Vector3.zero, 6f, 25f, 65f),
            B("DEF-shin.R", "DEF-thigh.R", false, 0.12f, 0.88f, new Vector3(0f, 0.44f, 0f), Vector3.zero, 4f, 10f, 75f),
            B("DEF-foot.R", "DEF-shin.R", true, 0f, 0f, new Vector3(0f, 0.12f, -0.04f), new Vector3(0.20f, 0.32f, 0.24f), 1.5f, 10f, 25f),
        };
    }

    static BoneDef B(string bone, string parent, bool box, float radius, float length, Vector3 center, Vector3 size, float mass, float twist, float swing)
    {
        BoneDef def = new BoneDef();
        def.bone = bone;
        def.parent = parent;
        def.box = box;
        def.radius = radius;
        def.length = length;
        def.center = center;
        def.size = size;
        def.mass = mass;
        def.twist = twist;
        def.swing = swing;
        return def;
    }

    // ---------------------------------------------------------------- //
    // PROCEDURAL FALLBACK (no skeleton)                                //
    // ---------------------------------------------------------------- //

    void BuildProceduralRagdoll()
    {
        procedural = true;

        if (bodyMaterial == null)
        {
            MeshRenderer source = GetComponent<MeshRenderer>();
            if (source != null) bodyMaterial = source.sharedMaterial;
        }

        container = new GameObject("RagdollBody").transform;
        container.SetParent(transform, false);
        container.localPosition = Vector3.zero;
        container.localRotation = Quaternion.identity;
        container.localScale = Vector3.one;

        Part pelvis = AddBox("Pelvis", new Vector3(0f, 0f, 0f), new Vector3(0.40f, 0.28f, 0.26f), new Vector3(0f, -0.14f, 0f), 8f);
        Part chest = AddBox("Chest", new Vector3(0f, 0f, 0f), new Vector3(0.44f, 0.68f, 0.26f), new Vector3(0f, 0.34f, 0f), 12f);
        Part head = AddSphere("Head", new Vector3(0f, 0.68f, 0f), 0.14f, new Vector3(0f, 0.14f, 0f), 3f);

        Part upperArmL = AddCapsule("UpperArm.L", new Vector3(0.26f, 0.60f, 0f), 0.06f, 0.30f, new Vector3(0f, -0.15f, 0f), 1.5f);
        Part lowerArmL = AddCapsule("LowerArm.L", new Vector3(0.26f, 0.30f, 0f), 0.055f, 0.28f, new Vector3(0f, -0.14f, 0f), 1.2f);
        Part upperArmR = AddCapsule("UpperArm.R", new Vector3(-0.26f, 0.60f, 0f), 0.06f, 0.30f, new Vector3(0f, -0.15f, 0f), 1.5f);
        Part lowerArmR = AddCapsule("LowerArm.R", new Vector3(-0.26f, 0.30f, 0f), 0.055f, 0.28f, new Vector3(0f, -0.14f, 0f), 1.2f);

        Part thighL = AddCapsule("Thigh.L", new Vector3(0.11f, -0.28f, 0f), 0.085f, 0.34f, new Vector3(0f, -0.17f, 0f), 4f);
        Part shinL = AddCapsule("Shin.L", new Vector3(0.11f, -0.62f, 0f), 0.07f, 0.38f, new Vector3(0f, -0.19f, 0f), 3f);
        Part thighR = AddCapsule("Thigh.R", new Vector3(-0.11f, -0.28f, 0f), 0.085f, 0.34f, new Vector3(0f, -0.17f, 0f), 4f);
        Part shinR = AddCapsule("Shin.R", new Vector3(-0.11f, -0.62f, 0f), 0.07f, 0.38f, new Vector3(0f, -0.19f, 0f), 3f);

        Connect(chest, pelvis, chest.pivot - pelvis.pivot, 25f, 30f);
        Connect(head, chest, head.pivot - chest.pivot, 40f, 45f);

        Connect(upperArmL, chest, upperArmL.pivot - chest.pivot, 50f, 80f);
        Connect(lowerArmL, upperArmL, lowerArmL.pivot - upperArmL.pivot, 20f, 80f);
        Connect(upperArmR, chest, upperArmR.pivot - chest.pivot, 50f, 80f);
        Connect(lowerArmR, upperArmR, lowerArmR.pivot - upperArmR.pivot, 20f, 80f);

        Connect(thighL, pelvis, thighL.pivot - pelvis.pivot, 30f, 70f);
        Connect(shinL, thighL, shinL.pivot - thighL.pivot, 10f, 80f);
        Connect(thighR, pelvis, thighR.pivot - pelvis.pivot, 30f, 70f);
        Connect(shinR, thighR, shinR.pivot - thighR.pivot, 10f, 80f);

        for (int i = 0; i < parts.Count; i++)
        {
            for (int j = i + 1; j < parts.Count; j++)
            {
                if (parts[i].collider != null && parts[j].collider != null)
                    Physics.IgnoreCollision(parts[i].collider, parts[j].collider, true);
            }
        }
    }

    Part CreatePart(string partName, Vector3 pivot, float mass)
    {
        GameObject go = new GameObject(partName);
        go.layer = ragdollLayer;
        go.transform.SetParent(container, false);
        go.transform.localPosition = pivot;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        Rigidbody body = go.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.5f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        Part part = new Part();
        part.body = body;
        part.pivot = pivot;
        return part;
    }

    Part AddBox(string partName, Vector3 pivot, Vector3 size, Vector3 center, float mass)
    {
        Part part = CreatePart(partName, pivot, mass);

        BoxCollider box = part.body.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        part.collider = box;
        part.renderer = AddVisual(part.body.transform, PrimitiveType.Cube, center, size);

        parts.Add(part);
        return part;
    }

    Part AddSphere(string partName, Vector3 pivot, float radius, Vector3 center, float mass)
    {
        Part part = CreatePart(partName, pivot, mass);

        SphereCollider sphere = part.body.gameObject.AddComponent<SphereCollider>();
        sphere.center = center;
        sphere.radius = radius;
        part.collider = sphere;
        part.renderer = AddVisual(part.body.transform, PrimitiveType.Sphere, center, Vector3.one * (radius * 2f));

        parts.Add(part);
        return part;
    }

    Part AddCapsule(string partName, Vector3 pivot, float radius, float height, Vector3 center, float mass)
    {
        Part part = CreatePart(partName, pivot, mass);

        CapsuleCollider capsule = part.body.gameObject.AddComponent<CapsuleCollider>();
        capsule.center = center;
        capsule.radius = radius;
        capsule.height = Mathf.Max(height, radius * 2f);
        capsule.direction = 1;
        part.collider = capsule;
        part.renderer = AddVisual(part.body.transform, PrimitiveType.Capsule, center, new Vector3(radius * 2f, height * 0.5f, radius * 2f));

        parts.Add(part);
        return part;
    }

    Renderer AddVisual(Transform parent, PrimitiveType shape, Vector3 center, Vector3 scale)
    {
        GameObject visual = GameObject.CreatePrimitive(shape);
        visual.name = "Visual";
        visual.layer = ragdollLayer;

        Collider stray = visual.GetComponent<Collider>();
        if (stray != null)
        {
            stray.enabled = false;
            Destroy(stray);
        }

        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = center;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = scale;

        Renderer renderer = visual.GetComponent<Renderer>();
        if (renderer != null && bodyMaterial != null)
            renderer.sharedMaterial = bodyMaterial;

        return renderer;
    }

    void Connect(Part child, Part parent, Vector3 connectedAnchor, float twistLimit, float swingLimit)
    {
        ConfigurableJoint joint = child.body.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody = parent.body;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Vector3.zero;
        joint.connectedAnchor = connectedAnchor;

        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;

        joint.angularXMotion = ConfigurableJointMotion.Limited;
        joint.angularYMotion = ConfigurableJointMotion.Limited;
        joint.angularZMotion = ConfigurableJointMotion.Limited;

        joint.lowAngularXLimit = new SoftJointLimit { limit = -twistLimit };
        joint.highAngularXLimit = new SoftJointLimit { limit = twistLimit };
        joint.angularYLimit = new SoftJointLimit { limit = swingLimit };
        joint.angularZLimit = new SoftJointLimit { limit = swingLimit };

        joint.projectionMode = JointProjectionMode.PositionAndRotation;
        joint.projectionDistance = 0.1f;
        joint.projectionAngle = 30f;
    }
}
