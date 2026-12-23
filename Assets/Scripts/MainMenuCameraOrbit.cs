using UnityEngine;

public class MainMenuCameraOrbit : MonoBehaviour
{
    [Header("Orbit Target")]
    public Vector3 targetCenter = new Vector3(0f, 10f, 41.7f);
    public float orbitRadius = 128f;
    public float orbitHeight = 42f;
    public float orbitSpeed = 7f;
    public float startAngle = 215f;

    [Header("Cinematic Motion")]
    public float heightBobAmplitude = 3.5f;
    public float heightBobSpeed = 0.22f;
    public float radiusBreathingAmplitude = 4f;
    public float radiusBreathingSpeed = 0.15f;

    float currentAngle;
    float elapsed;

    void Start()
    {
        currentAngle = startAngle;
        elapsed = 0f;
        UpdateCameraTransform();
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        currentAngle = (currentAngle + orbitSpeed * dt) % 360f;
        elapsed += dt;
        UpdateCameraTransform();
    }

    void UpdateCameraTransform()
    {
        float rad = currentAngle * Mathf.Deg2Rad;
        float radius = orbitRadius + Mathf.Sin(elapsed * radiusBreathingSpeed) * radiusBreathingAmplitude;
        float height = orbitHeight + Mathf.Sin(elapsed * heightBobSpeed) * heightBobAmplitude;

        Vector3 offset = new Vector3(Mathf.Sin(rad) * radius, height, Mathf.Cos(rad) * radius);
        transform.position = targetCenter + offset;
        transform.LookAt(targetCenter + new Vector3(0f, 3f, 0f));
    }
}
