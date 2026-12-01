using UnityEngine;

public class HighStakes : ItemAbility
{
    [Header("Settings")]
    [SerializeField] private float _stakePercentage = 1f;
    [SerializeField] private float _baseDamage = 15f;
    [SerializeField] private float _lossOnDamage = 0.15f;
    [SerializeField] private float _maxStake = 1.5f;
    [SerializeField] private float _maxVulnerability = 0.5f;

    private void OnEnable()
    {
        PlayerGun.OnDamageDealt += HandleDealingDamage;
        PlayerHealth.OnDamaged += HandleTakeDamage;

        UpdateMultipliers();
    }

    private void OnDisable()
    {
        PlayerGun.OnDamageDealt -= HandleDealingDamage;
        PlayerHealth.OnDamaged -= HandleTakeDamage;

        _stakePercentage = 1f;
        UpdateMultipliers();
    }

    private void HandleDealingDamage(GameObject obj, DamageInfo damageInfo)
    {
        if (_stakePercentage >= _maxStake)
            return;

        float addPercentage = (damageInfo.DamageAmount / _baseDamage) / 100f;

        _stakePercentage = Mathf.Min(_stakePercentage + addPercentage, _maxStake);

        UpdateMultipliers();
    }

    private void HandleTakeDamage(int obj, GameObject gameObject)
    {
        if (_stakePercentage <= 1f)
            return;

        _stakePercentage -= (_stakePercentage - 1f) * _lossOnDamage;

        UpdateMultipliers();
    }

    private void UpdateMultipliers()
    {
        float progress = Mathf.InverseLerp(
            1f, _maxStake, _stakePercentage);

        PlayerGun.SetDamageMultiplier(_stakePercentage);

        PlayerHealth.SetDamageMultiplier(1f + progress * _maxVulnerability);
    }
}