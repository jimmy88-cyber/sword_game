using UnityEngine;

public class IslandFallGuard : MonoBehaviour
{
    public float minY = -3f;
    public Vector3 respawnPoint = new Vector3(0f, 1.1f, 0f);

    CharacterController controller;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Update()
    {
        if (transform.position.y >= minY) return;
        if (controller != null) controller.enabled = false;
        transform.position = respawnPoint;
        if (controller != null) controller.enabled = true;
        PlayerController pc = GetComponent<PlayerController>();
        if (pc != null) pc.ResetFallState();
    }
}
