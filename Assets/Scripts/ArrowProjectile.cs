using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    public float speed = 40f;
    public float gravity = 9.8f;
    public int damage = 1;
    public float maxLifetime = 20f;
    public LayerMask hitMask = ~0;

    [Tooltip("ตัวคูณดาเมจเมื่อธนูโดนหัว (คูณจาก damage ปกติ)")]
    public float headshotMultiplier = 2.5f;

    public GameObject hitEffect;
    public AudioClip hitSound;
    public Transform owner;

    // In Arrow.prefab, the shaft points along +Y, tail is at y = -0.096, arrowhead tip is at y = 0.65
    private const float TipOffset = 0.60f;
    private const float TailOffset = -0.09f;

    private Vector3 velocity;
    private bool hasHit;
    private Transform stuckTarget;
    private Vector3 stuckLocalPos;
    private Quaternion stuckLocalRot;
    private float lifeTimer;

    public void Launch(Vector3 direction, float launchSpeed, int arrowDamage, LayerMask mask, Transform shooter, GameObject vfx, AudioClip sfx)
    {
        Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        speed = launchSpeed;
        damage = arrowDamage;
        hitMask = mask;
        owner = shooter;
        hitEffect = vfx;
        hitSound = sfx;

        velocity = dir * speed;
        transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
    }

    void Update()
    {
        lifeTimer += Time.deltaTime;
        if (lifeTimer >= maxLifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (hasHit) return;

        Vector3 dir = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : transform.up;
        float stepDist = velocity.magnitude * Time.deltaTime;

        // Cast from tail to next tip position so fast arrows never tunnel through targets
        Vector3 tailPos = transform.position + dir * TailOffset;
        float castLength = (TipOffset - TailOffset) + stepDist;

        RaycastHit[] hits = Physics.RaycastAll(tailPos, dir, castLength, hitMask, QueryTriggerInteraction.Ignore);
        RaycastHit bestHit = default;
        float bestDist = float.MaxValue;
        bool foundHit = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (owner != null && (col.transform == owner || col.transform.IsChildOf(owner))) continue;
            if (col.GetComponentInParent<ArrowProjectile>() != null) continue;

            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                bestHit = hits[i];
                foundHit = true;
            }
        }

        if (foundHit)
        {
            StickIntoTarget(bestHit, dir);
            return;
        }

        // Advance arrow along trajectory
        transform.position += velocity * Time.deltaTime;
        velocity += Vector3.down * gravity * Time.deltaTime;
        if (velocity.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(velocity.normalized) * Quaternion.Euler(90f, 0f, 0f);
        }
    }

    void LateUpdate()
    {
        if (!hasHit) return;

        if (stuckTarget == null)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = stuckTarget.TransformPoint(stuckLocalPos);
        transform.rotation = stuckTarget.rotation * stuckLocalRot;
    }

    private void StickIntoTarget(RaycastHit hit, Vector3 flightDir)
    {
        hasHit = true;

        Transform attachTransform = hit.collider.transform;
        Vector3 embedPoint = hit.point;

        Actor targetActor = hit.collider.GetComponentInParent<Actor>();
        if (targetActor != null)
        {
            // Find the closest skeleton bone or ragdoll Rigidbody so the arrow embeds directly into the character's mesh/body
            // (instead of floating at the outer surface of the 0.35m radius root CapsuleCollider)
            Transform bestBone = null;
            Transform headBone = null;
            float minRayDist = float.MaxValue;
            Vector3 bestBonePos = hit.point;

            SkinnedMeshRenderer smr = targetActor.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null && smr.bones != null && smr.bones.Length > 0)
            {
                Transform[] bones = smr.bones;
                for (int i = 0; i < bones.Length; i++)
                {
                    Transform b = bones[i];
                    if (b == null) continue;
                    string bName = b.name;

                    if (headBone == null && (bName.EndsWith("Head") || bName.Contains(":Head")))
                    {
                        headBone = b;
                    }

                    if (bName.Contains("Hand") || bName.Contains("Finger") || bName.Contains("Thumb") ||
                        bName.Contains("Index") || bName.Contains("Middle") || bName.Contains("Ring") ||
                        bName.Contains("Pinky") || bName.Contains("Sword") || bName.Contains("Shield") ||
                        bName.Contains("Toe") || bName.Contains("Eye") || bName.Contains("End"))
                        continue;

                    // For the Head bone, use the center of the head/helmet (~8 cm above the base of the skull)
                    Vector3 boneCenter = (b == headBone) ? (b.position + b.up * 0.08f) : b.position;
                    Vector3 toBone = boneCenter - hit.point;
                    float along = Vector3.Dot(toBone, flightDir);
                    Vector3 perp = toBone - flightDir * along;
                    // Score combines perpendicular distance to the arrow's flight line + small weight on depth
                    float score = perp.sqrMagnitude + (along * along * 0.15f);
                    if (score < minRayDist)
                    {
                        minRayDist = score;
                        bestBone = b;
                        bestBonePos = boneCenter;
                    }
                }
            }

            if (bestBone == null)
            {
                Rigidbody[] bodies = targetActor.GetComponentsInChildren<Rigidbody>();
                for (int i = 0; i < bodies.Length; i++)
                {
                    if (bodies[i] == null || bodies[i].GetComponent<WeaponDrop>() != null) continue;
                    if (headBone == null && bodies[i].name.Contains("Head")) headBone = bodies[i].transform;
                    float d = (bodies[i].worldCenterOfMass - hit.point).sqrMagnitude;
                    if (d < minRayDist)
                    {
                        minRayDist = d;
                        bestBone = bodies[i].transform;
                        bestBonePos = bodies[i].worldCenterOfMass;
                    }
                }
            }

            // Check if the arrow hit the enemy's head (Head / Neck bone or trajectory passing through the head sphere)
            bool isHeadshot = false;
            if (hit.collider.name.Contains("Head") || hit.collider.name.Contains("Neck"))
            {
                isHeadshot = true;
            }
            else if (bestBone != null && (bestBone.name.Contains("Head") || bestBone.name.Contains("Neck")))
            {
                isHeadshot = true;
            }
            else if (headBone != null)
            {
                Vector3 headCenter = headBone.position + headBone.up * 0.08f;
                Vector3 toHead = headCenter - hit.point;
                float alongHead = Vector3.Dot(toHead, flightDir);
                Vector3 perpHead = toHead - flightDir * alongHead;
                if (perpHead.sqrMagnitude <= 0.16f * 0.16f && hit.point.y >= headBone.position.y - 0.06f)
                {
                    isHeadshot = true;
                    bestBone = headBone;
                    bestBonePos = headCenter;
                }
            }
            else
            {
                Vector3 localHit = targetActor.transform.InverseTransformPoint(hit.point);
                if (localHit.y >= 1.45f)
                {
                    isHeadshot = true;
                }
            }

            if (bestBone != null)
            {
                attachTransform = bestBone;
                // Advance the hit point along the flight path to the bone's depth (minus ~4 cm surface thickness)
                // so the arrowhead is visibly embedded inside the character's helmet/armor!
                float depthToBone = Vector3.Dot(bestBonePos - hit.point, flightDir);
                float pushIn = Mathf.Clamp(depthToBone - 0.04f, 0.08f, 0.35f);
                embedPoint = hit.point + flightDir * pushIn;
            }

            int finalDamage = isHeadshot
                ? Mathf.Max(1, Mathf.RoundToInt(damage * Mathf.Max(1f, headshotMultiplier)))
                : damage;
            targetActor.TakeDamage(finalDamage, embedPoint, flightDir, isHeadshot);
        }
        else
        {
            PlayerHealth targetPlayer = hit.collider.GetComponentInParent<PlayerHealth>();
            if (targetPlayer != null)
            {
                targetPlayer.TakeDamage(damage, embedPoint, flightDir);
                float maxChestY = targetPlayer.transform.position.y + 1.05f;
                if (embedPoint.y > maxChestY)
                    embedPoint.y = maxChestY;
            }
        }

        // Position arrow so the arrowhead embeds into the surface at embedPoint
        transform.rotation = Quaternion.LookRotation(flightDir) * Quaternion.Euler(90f, 0f, 0f);
        transform.position = embedPoint - flightDir * TipOffset;

        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, embedPoint, 1f * BackgroundMusicManager.SfxVolume);
        }

        if (hitEffect != null)
        {
            GameObject vfx = Instantiate(hitEffect, embedPoint, Quaternion.identity);
            Destroy(vfx, 20f);
        }

        stuckTarget = attachTransform;
        stuckLocalPos = stuckTarget.InverseTransformPoint(transform.position);
        stuckLocalRot = Quaternion.Inverse(stuckTarget.rotation) * transform.rotation;
    }
}
