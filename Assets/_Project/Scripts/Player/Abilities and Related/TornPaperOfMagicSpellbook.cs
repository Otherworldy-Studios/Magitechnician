using UnityEngine;

public class TornPaperOfMagicSpellbook : ItemAbility
{
    [Header("Ability Stats")]
    [SerializeField] private int _damageAmount = 10;
    [SerializeField] private float _time = 3f;
    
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
        if (!target.GetComponent<DamageReceiver>()) return;

        DamageInfo tpomsDamageInfo = new DamageInfo
        {
            DamageAmount = _damageAmount,
            DamageType = DamageType.Fire,
            DamageDirection = damageInfo.DamageDirection,
            DamageSource = damageInfo.DamageSource
        };
        
        target.GetComponent<DamageReceiver>().TakeDamageOverTime(tpomsDamageInfo, _time);
        ReportActivated();
    }
}
