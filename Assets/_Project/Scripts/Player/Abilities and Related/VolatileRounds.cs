using System.Collections.Generic;
using UnityEngine;

public class VolatileRounds : ItemAbility
{
    [SerializeField, Min(0.1f)] private float _explosionRadius = 2f;

    private readonly HashSet<EnemyBase> _damagedEnemies = new();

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
        if (target == null) return;

        EnemyBase hitEnemy = target.GetComponentInParent<EnemyBase>();
        if (hitEnemy == null) return;

        Collider hitCollider = hitEnemy.GetComponentInChildren<Collider>();

        Vector3 explosionCenter = hitCollider != null
            ? hitCollider.bounds.center
            : hitEnemy.transform.position;

        Collider[] nearbyColliders = Physics.OverlapSphere(
            explosionCenter,
            _explosionRadius
        );

        _damagedEnemies.Clear();

        foreach (Collider nearbyCollider in nearbyColliders)
        {
            EnemyBase nearbyEnemy = nearbyCollider.GetComponentInParent<EnemyBase>();

            if (nearbyEnemy == null) continue;
            if (!_damagedEnemies.Add(nearbyEnemy)) continue;

            Health enemyHealth = nearbyEnemy.Health;

            if (enemyHealth == null || enemyHealth.CurrentHealth <= 0)
                continue;

            Vector3 direction =
                (nearbyEnemy.transform.position - explosionCenter).normalized;

            DamageInfo explosionDamage = new DamageInfo
            {
                DamageAmount = damageInfo.DamageAmount,
                DamageSource = Player != null ? Player.gameObject : damageInfo.DamageSource,
                DamageDirection = direction,
                DamageType = damageInfo.DamageType
            };

            DamageReceiver receiver =
                nearbyEnemy.GetComponentInChildren<DamageReceiver>();

            if (receiver != null)
                receiver.TakeDamage(explosionDamage);
            else
                enemyHealth.TakeDamage(explosionDamage);
        }

        ReportActivated();
    }
}