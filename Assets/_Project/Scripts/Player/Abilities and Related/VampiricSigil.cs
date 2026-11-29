using UnityEngine;

public class VampiricSigil : ItemAbility
{
    [Header("Ability Stats")]
    [SerializeField] private int _healthRestored = 2;
    
    private void OnEnable()
    {
        if (PlayerGun == null) return;

        PlayerGun.OnDamageDealt += HandleDamageDealt;
    }

    private void OnDisable()
    {
        if (PlayerGun == null) return;
        
        PlayerGun.OnDamageDealt -= HandleDamageDealt;
    }

    private void HandleDamageDealt(GameObject target, DamageInfo damageInfo)
    {
        if (!target.GetComponent<Health>()) return;
        if (!PlayerHealth) return;

        if (target.GetComponent<Health>().CurrentHealth <= 0)
        {
            PlayerHealth.RegenHealth(_healthRestored);
            ReportActivated();
        }
    }
}
