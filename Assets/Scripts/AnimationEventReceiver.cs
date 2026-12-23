using UnityEngine;

public class AnimationEventReceiver : MonoBehaviour
{
    EnemyChase chase;
    PlayerController playerController;

    void Awake()
    {
        chase = GetComponentInParent<EnemyChase>();
        playerController = GetComponentInParent<PlayerController>();
    }

    public void PlayFootstep() { }

    public void DealDamage()
    {
        if (chase != null)
            chase.DealDamage();
        else if (playerController != null)
            playerController.DealSwordDamage();
    }

    public void DealSwordDamage()
    {
        if (playerController == null)
            playerController = GetComponentInParent<PlayerController>();
        if (playerController != null)
            playerController.DealSwordDamage();
    }
}
