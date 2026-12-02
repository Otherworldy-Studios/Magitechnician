using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Launches a grenade that deals area damage upon impact.
/// Cooldown is handled by SecondaryFireAbility.
/// </summary>
public class GrenadeLauncherAbility : SecondaryFireAbility
{
    [Header("Ability Stats")]
    [SerializeField] private Projectile _grenadePrefab;
    [SerializeField] private float _launchSpeed = 20f;
    [SerializeField] private float _projectileRange = 50f;
    [SerializeField] private int _damage = 50;
    [SerializeField] private float _explosionRadius = 3f;
    [SerializeField] private LayerMask _enemyLayers;

    [Header("Effects")]
    [SerializeField] private GameObject _explosionPrefab;

    protected override void Fire(Vector3 origin, Vector3 direction)
    {
        if (_grenadePrefab == null || Player == null) return;

        Projectile grenade = Instantiate(
            _grenadePrefab,
            origin,
            Quaternion.LookRotation(direction)
        );

        // Damage is handled by the explosion rather than direct impact.
        DamageInfo info = new DamageInfo
        {
            DamageAmount = 0,
            DamageSource = Player.gameObject,
            DamageDirection = direction,
            DamageType = DamageType.Physical
        };

        // Enable gravity so the grenade travels in an arc.
        grenade.Initialize(info, _launchSpeed, _projectileRange, useGravity: true);

        grenade.OnImpact += HandleImpact;
    }

    /// Deals damage to enemies within the explosion radius.
    private void HandleImpact(Vector3 point, Vector3 normal)
    {
        if (Player == null) return;

        if (_explosionPrefab != null)
            Instantiate(_explosionPrefab, point, Quaternion.identity);

        Collider[] hits = Physics.OverlapSphere(
            point,
            _explosionRadius,
            _enemyLayers
        );

        // Prevent enemies with multiple colliders from taking damage twice.
        HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        foreach (Collider hit in hits)
        {
            if (hit.transform.IsChildOf(Player.transform)) continue;

            IDamageable target = hit.GetComponentInParent<IDamageable>();

            if (target == null || !damagedTargets.Add(target)) continue;

            DamageInfo info = new DamageInfo
            {
                DamageAmount = _damage,
                DamageSource = Player.gameObject,
                DamageDirection = (hit.transform.position - point).normalized,
                DamageType = DamageType.Physical
            };

            target.TakeDamage(info);
        }
    }
}