using UnityEngine;

public class TotemOfInvincibility : ItemAbility
{
    [SerializeField]
    private float _duration;

    private void OnEnable()
    {
        PlayerHealth.MakeInvincible(5);
    }
}
