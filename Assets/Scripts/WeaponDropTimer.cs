using UnityEngine;

public class WeaponDropTimer : MonoBehaviour
{
    float lifetime = 25f;
    float fadeDuration = 2.5f;
    float lifeTimer;
    Vector3 baseScale = Vector3.one;

    public void Init(float life, float fade)
    {
        lifetime = Mathf.Max(0.1f, life);
        fadeDuration = Mathf.Clamp(fade, 0f, lifetime);
        baseScale = transform.localScale;
    }

    void Update()
    {
        lifeTimer += Time.deltaTime;

        float remaining = lifetime - lifeTimer;
        if (remaining <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (fadeDuration > 0f && remaining < fadeDuration)
        {
            float t = Mathf.Clamp01(remaining / fadeDuration);
            transform.localScale = baseScale * t;
        }
    }
}
