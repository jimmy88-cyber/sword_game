using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    public int maxHealth = 100;

    [Tooltip("Name of the UI Image whose width is used as the health fill.")]
    public string fillObjectName = "HPFill";

    [Tooltip("Seconds before the player respawns at the start position after dying.")]
    public float respawnDelay = 3.5f;

    [Tooltip("When false the player stays dead until RespawnNow() is called (death shop flow).")]
    public bool autoRespawn = true;

    public float damageFlashTime = 0.12f;
    public Color fillColor = new Color(0.78f, 0.08f, 0.08f, 1f);

    [Header("Death Ragdoll & Camera")]
    [Tooltip("Knight_model_rigged prefab or template object spawned as a ragdoll when the player dies.")]
    public GameObject deathModelTemplate;
    public Vector3 deathModelLocalOffset = new Vector3(0f, 0.90f, 0f);
    public Vector3 deathModelScale = new Vector3(0.60f, 0.60f, 0.60f);
    public float deathCameraDistance = 3.0f;
    public float deathCameraHeight = 1.85f;
    public float deathCameraMoveSpeed = 6.5f;
    public float deathCameraLookSpeed = 10f;

    int currentHealth;
    float flashTimer;
    float respawnTimer;
    bool awaitingManualRespawn;

    public event System.Action Died;
    public event System.Action Respawned;
    float fullWidth;
    float fillHeight;

    RectTransform fillRect;
    Image fillImage;

    Vector3 spawnPosition;
    Quaternion spawnRotation;

    PlayerController playerController;
    Camera playerCam;
    Vector3 defaultCamLocalPos;
    Quaternion defaultCamLocalRot;
    GameObject activeDeathBody;
    Ragdoll activeDeathRagdoll;
    Vector3 deathCamBackDir;

    public int CurrentHealth => currentHealth;
    public bool IsDead => respawnTimer > 0f || awaitingManualRespawn;
    public GameObject ActiveDeathBody => activeDeathBody;
    public Ragdoll ActiveDeathRagdoll => activeDeathRagdoll;

    void Awake()
    {
        currentHealth = maxHealth;
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;

        PlayerController pc = GetComponent<PlayerController>();
        playerController = pc;
        playerCam = (pc != null && pc.cam != null) ? pc.cam : GetComponentInChildren<Camera>();
        if (playerCam != null)
        {
            defaultCamLocalPos = playerCam.transform.localPosition;
            defaultCamLocalRot = playerCam.transform.localRotation;
        }

        if (deathModelTemplate == null)
        {
            Transform childTemplate = transform.Find("Knight_model_rigged");
            if (childTemplate != null)
            {
                deathModelTemplate = childTemplate.gameObject;
                deathModelTemplate.SetActive(false);
            }
        }

        FindFill();
        Refresh();
    }

    void FindFill()
    {
        if (fillRect != null) return;

        GameObject go = GameObject.Find(fillObjectName);
        if (go == null) return;

        fillRect = go.GetComponent<RectTransform>();
        fillImage = go.GetComponent<Image>();

        if (fillRect != null)
        {
            fullWidth = fillRect.sizeDelta.x;
            fillHeight = fillRect.sizeDelta.y;
        }
        if (fillImage != null) fillImage.color = fillColor;
    }

    public void TakeDamage(int amount)
    {
        TakeDamage(amount, transform.position, transform.forward);
    }

    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        if (IsDead) return;
        if (amount <= 0) return;

        bool blocked = false;
        if (playerController != null && playerController.IsBlocking)
        {
            Vector3 flatHitDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (flatHitDir.sqrMagnitude < 0.0001f) flatHitDir = -flatForward;
            if (flatForward.sqrMagnitude > 0.0001f &&
                Vector3.Dot(flatForward.normalized, -flatHitDir.normalized) > 0.2f)
            {
                blocked = true;
                amount = Mathf.Max(1, Mathf.RoundToInt(amount * Mathf.Clamp(playerController.blockDamageMultiplier, 0f, 1f)));
            }
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        IsBlockingHit = blocked;
        flashTimer = damageFlashTime;
        Refresh();

        if (currentHealth <= 0)
        {
            respawnTimer = Mathf.Max(2.5f, respawnDelay);
            awaitingManualRespawn = !autoRespawn;
            StartDeathRagdoll(hitPoint, hitDirection);

            if (Died != null) Died();
            if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.NotifyPlayerDied();
        }
    }

    void StartDeathRagdoll(Vector3 hitPoint, Vector3 hitDirection)
    {
        PlayerController pc = GetComponent<PlayerController>();
        if (pc != null)
            pc.OnDeathStateChanged(true);

        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null)
            cc.enabled = false;

        if (activeDeathBody != null)
            Destroy(activeDeathBody);

        if (deathModelTemplate == null)
        {
            Transform childTemplate = transform.Find("Knight_model_rigged");
            if (childTemplate != null)
                deathModelTemplate = childTemplate.gameObject;
        }

        if (deathModelTemplate != null)
        {
            Vector3 spawnPos = transform.position + deathModelLocalOffset;
            activeDeathBody = Instantiate(deathModelTemplate, spawnPos, transform.rotation);
            activeDeathBody.name = "PlayerDeathRagdoll_Knight";
            activeDeathBody.transform.localScale = deathModelScale;
            activeDeathBody.SetActive(true);

            foreach (Renderer r in activeDeathBody.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            activeDeathRagdoll = activeDeathBody.GetComponent<Ragdoll>();
            if (activeDeathRagdoll == null)
            {
                activeDeathRagdoll = activeDeathBody.AddComponent<Ragdoll>();
                activeDeathRagdoll.buildOnAwake = false;
            }

            activeDeathRagdoll.Build();
            activeDeathRagdoll.Activate(hitPoint, hitDirection);

            // Ignore collision between player death ragdoll and enemy capsules so enemies don't launch the ragdoll
            Collider[] ragCols = activeDeathBody.GetComponentsInChildren<Collider>(true);
            foreach (EnemyChase enemy in FindObjectsOfType<EnemyChase>())
            {
                Collider enemyCol = enemy.GetComponent<Collider>();
                if (enemyCol == null) continue;
                foreach (Collider rc in ragCols)
                {
                    if (rc != null) Physics.IgnoreCollision(rc, enemyCol, true);
                }
            }
        }

        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, flatForward).normalized;
        Vector3[] candidates =
        {
            (-flatForward * 0.85f + right * 0.45f).normalized,
            (-flatForward * 0.85f - right * 0.45f).normalized,
            (flatForward * 0.85f + right * 0.45f).normalized,
            (flatForward * 0.85f - right * 0.45f).normalized,
            right,
            -right,
            flatForward,
            -flatForward
        };

        Vector3 origin = transform.position + Vector3.up * 1.0f;
        float bestClearance = -1f;
        deathCamBackDir = candidates[0];

        for (int i = 0; i < candidates.Length; i++)
        {
            Vector3 offset = candidates[i] * deathCameraDistance + Vector3.up * deathCameraHeight;
            float clear = GetCameraClearance(origin, offset.normalized, offset.magnitude);
            if (clear > bestClearance)
            {
                bestClearance = clear;
                deathCamBackDir = candidates[i];
            }
        }
    }

    float GetCameraClearance(Vector3 origin, Vector3 dir, float maxDist)
    {
        RaycastHit[] hits = Physics.SphereCastAll(origin, 0.22f, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
        float allowed = maxDist;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (activeDeathBody != null && (c.transform == activeDeathBody.transform || c.transform.IsChildOf(activeDeathBody.transform))) continue;
            if (c.GetComponentInParent<EnemyChase>() != null) continue;
            // Ignore invisible water barriers that have no Renderer
            if (c.GetComponent<Renderer>() == null && c.GetComponentInChildren<Renderer>() == null) continue;
            if (hits[i].distance < allowed)
                allowed = Mathf.Max(0.8f, hits[i].distance - 0.15f);
        }
        return allowed;
    }

    public bool IsBlockingHit { get; private set; }

    public void Heal(int amount)
    {
        if (amount <= 0) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        Refresh();
    }

    void Update()
    {
        if (respawnTimer > 0f)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f && autoRespawn) Respawn();
        }

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (fillImage != null)
                fillImage.color = flashTimer > 0f ? Color.white : fillColor;
        }
    }

    void LateUpdate()
    {
        if (!IsDead || playerCam == null) return;

        Vector3 focusPoint = transform.position + Vector3.up * 0.75f;
        if (activeDeathRagdoll != null && activeDeathRagdoll.PelvisTransform != null)
        {
            focusPoint = activeDeathRagdoll.PelvisTransform.position + Vector3.up * 0.1f;
        }
        else if (activeDeathBody != null)
        {
            focusPoint = activeDeathBody.transform.position;
        }

        Vector3 desiredOffset = deathCamBackDir * deathCameraDistance + Vector3.up * deathCameraHeight;
        float dist = desiredOffset.magnitude;
        Vector3 dir = dist > 0.001f ? desiredOffset / dist : Vector3.up;

        float allowedDist = GetCameraClearance(focusPoint + Vector3.up * 0.25f, dir, dist);
        Vector3 desiredCamPos = (focusPoint + Vector3.up * 0.25f) + dir * allowedDist;

        playerCam.transform.position = Vector3.Lerp(
            playerCam.transform.position,
            desiredCamPos,
            Mathf.Clamp01(Time.deltaTime * deathCameraMoveSpeed));

        Vector3 toFocus = focusPoint - playerCam.transform.position;
        if (toFocus.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(toFocus.normalized, Vector3.up);
            playerCam.transform.rotation = Quaternion.Slerp(
                playerCam.transform.rotation,
                targetRot,
                Mathf.Clamp01(Time.deltaTime * deathCameraLookSpeed));
        }
    }

    public void RespawnNow()
    {
        if (!IsDead) return;
        Respawn();
    }

    void Respawn()
    {
        currentHealth = maxHealth;
        flashTimer = 0f;
        respawnTimer = 0f;
        awaitingManualRespawn = false;

        if (activeDeathBody != null)
        {
            Destroy(activeDeathBody);
            activeDeathBody = null;
            activeDeathRagdoll = null;
        }

        CharacterController controller = GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        transform.position = spawnPosition;
        transform.rotation = spawnRotation;
        if (controller != null) controller.enabled = true;

        if (playerCam != null)
        {
            playerCam.transform.localPosition = defaultCamLocalPos;
            playerCam.transform.localRotation = defaultCamLocalRot;
        }

        PlayerController pc = GetComponent<PlayerController>();
        if (pc != null)
            pc.OnDeathStateChanged(false);

        if (fillImage != null) fillImage.color = fillColor;
        Refresh();

        if (Respawned != null) Respawned();
    }

    public void Refresh()
    {
        if (fillRect == null) FindFill();
        if (fillRect == null) return;

        float ratio = maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
        fillRect.sizeDelta = new Vector2(Mathf.Max(0f, fullWidth * ratio), fillHeight);
    }
}
