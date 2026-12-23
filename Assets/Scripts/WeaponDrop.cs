using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class WeaponDrop : MonoBehaviour
{
    [Header("Drop")]
    [Tooltip("Impulse speed (m/s) given to each dropped weapon.")]
    public float impulse = 2.5f;
    [Tooltip("Random spin (rad/s) given to each dropped weapon.")]
    public float spin = 4f;
    public float mass = 1.2f;
    [Tooltip("Destroy the dropped weapon after this many seconds. 0 = keep forever.")]
    public float lifetime = 25f;
    [Tooltip("Seconds before the end of lifetime during which the drop shrinks away.")]
    public float fadeDuration = 2.5f;

    [Header("Bones")]
    [Tooltip("Bones whose skinned meshes are detached on death (sword, shield...).")]
    public string[] dropBones = { "Sword", "Shield" };

    readonly List<SkinnedMeshRenderer> droppables = new List<SkinnedMeshRenderer>();
    readonly List<GameObject> spawnedDrops = new List<GameObject>();
    bool dropped;

    void Awake()
    {
        FindDroppables();
    }

    public void FindDroppables()
    {
        droppables.Clear();

        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // Safeguard: never drop the character's main body mesh
            if (smr.sharedMesh != null && smr.sharedMesh.vertexCount > 2000) continue;

            string bone = DominantBone(smr);
            if (bone == null) continue;

            foreach (string key in dropBones)
            {
                if (string.IsNullOrEmpty(key)) continue;
                if (bone.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                droppables.Add(smr);
                break;
            }
        }
    }

    static Transform DominantBoneTransform(SkinnedMeshRenderer smr)
    {
        Mesh mesh = smr.sharedMesh;
        if (mesh == null || smr.bones.Length == 0) return null;

        BoneWeight[] weights = mesh.boneWeights;
        if (weights == null || weights.Length == 0) return null;

        Dictionary<int, int> counts = new Dictionary<int, int>();
        foreach (BoneWeight w in weights)
        {
            int index = w.boneIndex0;
            float best = w.weight0;

            if (w.weight1 > best) { best = w.weight1; index = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; index = w.boneIndex2; }
            if (w.weight3 > best) { best = w.weight3; index = w.boneIndex3; }

            if (index < 0 || index >= smr.bones.Length) continue;
            counts[index] = counts.TryGetValue(index, out int c) ? c + 1 : 1;
        }

        int dominant = -1;
        int max = 0;
        foreach (KeyValuePair<int, int> pair in counts)
        {
            if (pair.Value > max)
            {
                max = pair.Value;
                dominant = pair.Key;
            }
        }

        return dominant >= 0 ? smr.bones[dominant] : null;
    }

    static string DominantBone(SkinnedMeshRenderer smr)
    {
        Transform t = DominantBoneTransform(smr);
        return t != null ? t.name : null;
    }

    public void Drop(Vector3 hitPoint, Vector3 hitDirection)
    {
        if (dropped) return;
        dropped = true;

        if (droppables.Count == 0) FindDroppables();
        if (hitDirection.sqrMagnitude < 0.0001f) hitDirection = -transform.forward;

        foreach (SkinnedMeshRenderer smr in droppables)
        {
            if (smr == null || !smr.enabled) continue;

            Mesh baked = new Mesh();
            baked.name = smr.sharedMesh.name + "_Dropped";
            smr.BakeMesh(baked, true);

            Transform boneTransform = DominantBoneTransform(smr);
            Quaternion dropRotation = boneTransform != null ? boneTransform.rotation : smr.transform.rotation;
            Quaternion toLocalRot = Quaternion.Inverse(dropRotation) * smr.transform.rotation;

            Vector3[] vertices = baked.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = toLocalRot * vertices[i];
            baked.vertices = vertices;

            Vector3[] normals = baked.normals;
            if (normals != null && normals.Length == vertices.Length)
            {
                for (int i = 0; i < normals.Length; i++)
                    normals[i] = toLocalRot * normals[i];
                baked.normals = normals;
            }

            baked.RecalculateBounds();
            Bounds bounds = baked.bounds;
            Vector3 worldCenter = smr.transform.position + dropRotation * bounds.center;

            for (int i = 0; i < vertices.Length; i++)
                vertices[i] -= bounds.center;
            baked.vertices = vertices;
            baked.RecalculateBounds();

            string bone = boneTransform != null ? boneTransform.name : null;
            string dropName = smr.name + "_Dropped";
            bool isSword = false;
            if (bone != null && bone.IndexOf("Sword", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                dropName = "Sword_Dropped";
                isSword = true;
            }
            else if (bone != null && bone.IndexOf("Shield", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                dropName = "Shield_Dropped";
            }

            GameObject go = new GameObject(dropName);
            int defaultLayer = LayerMask.NameToLayer("Default");
            go.layer = defaultLayer >= 0 ? defaultLayer : 0;
            go.transform.SetPositionAndRotation(worldCenter, dropRotation);
            go.transform.localScale = Vector3.one;

            go.AddComponent<MeshFilter>().sharedMesh = baked;

            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = smr.sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            Vector3 boxSize = baked.bounds.size;
            if (isSword)
            {
                // Find the thinnest axis (blade flat thickness) and make the collider a wide, thin slab
                // so the sword always settles flat against the ground instead of standing on edge.
                if (boxSize.y <= boxSize.x && boxSize.y <= boxSize.z)
                    boxSize = new Vector3(Mathf.Max(boxSize.x, 0.34f), Mathf.Min(boxSize.y, 0.035f), boxSize.z);
                else if (boxSize.x <= boxSize.y && boxSize.x <= boxSize.z)
                    boxSize = new Vector3(Mathf.Min(boxSize.x, 0.035f), Mathf.Max(boxSize.y, 0.34f), boxSize.z);
                else
                    boxSize = new Vector3(Mathf.Max(boxSize.x, 0.34f), boxSize.y, Mathf.Min(boxSize.z, 0.035f));
            }
            box.size = boxSize;

            // Ignore collision with the enemy's own body and ragdoll colliders
            Collider[] characterColliders = GetComponentsInChildren<Collider>(true);
            foreach (Collider c in characterColliders)
            {
                if (c != null && c != box)
                    Physics.IgnoreCollision(box, c, true);
            }

            Rigidbody body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.4f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            Vector3 away = go.transform.position - hitPoint;
            if (away.sqrMagnitude < 0.0001f) away = Vector3.up;

            Vector3 direction = (hitDirection.normalized * 0.6f + away.normalized * 0.6f + Vector3.up * 0.5f).normalized;
            body.AddForce(direction * impulse * mass, ForceMode.Impulse);
            body.angularVelocity = Random.insideUnitSphere * spin;

            smr.enabled = false;
            spawnedDrops.Add(go);

            if (lifetime > 0f)
            {
                WeaponDropTimer timer = go.AddComponent<WeaponDropTimer>();
                timer.Init(lifetime, fadeDuration);
            }
        }
    }

    public void RestoreWeapons()
    {
        dropped = false;

        for (int i = 0; i < spawnedDrops.Count; i++)
        {
            if (spawnedDrops[i] != null)
                Destroy(spawnedDrops[i]);
        }
        spawnedDrops.Clear();

        if (droppables.Count == 0)
            FindDroppables();

        foreach (SkinnedMeshRenderer smr in droppables)
        {
            if (smr != null)
                smr.enabled = true;
        }
    }

}
