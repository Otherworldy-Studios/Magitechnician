using UnityEngine;

/// <summary>
/// Fires a projectile at the center of the player's body. Wind-up and cooldown are handled by EnemyAttack.
/// The Corrupted Insectoid's spike and the Skeletal Orc's shot use this.
/// </summary>
public class ProjectileAttack : EnemyAttack
{
    [SerializeField] private Projectile _projectilePrefab;
    [SerializeField] private Transform _firePoint;
    [SerializeField] private float _projectileSpeed = 15f;
    [Tooltip("Times Projectile Speed, read from the enemy's Stats, such as Stat_ProjectileSpeed. DifficultyScaling can raise it. " +
             "Leave empty, or leave the stat out of the enemy's StatBlock, to keep Projectile Speed as it is.")]
    [SerializeField] private StatDefinition _speedMultiplierStat;

    [Tooltip("Meters the projectile travels before it's destroyed.")]
    [SerializeField] private float _projectileRange = 20f;

    [Tooltip("How far ahead of a moving player to aim, from 0 to 1. 0 aims where the player is, and 1 aims where a player " +
             "who keeps moving the same way will be when the shot arrives. Around 0.5 hits players who run in a straight " +
             "line and misses players who change direction.")]
    [SerializeField, Range(0f, 1f)] private float _lead;

    // Cached, so the GetComponentInChildren search in GetAimPoint only runs when the target changes.
    private Transform _cachedTarget;
    private CharacterController _targetController;

    protected override void PerformAttack()
    {
        base.PerformAttack();

        if (_projectilePrefab == null || _firePoint == null || Owner == null || !Owner.HasTarget)
            return;

        float speed = _projectileSpeed * SpeedMultiplier;
        Vector3 direction = GetLeadPoint(speed) - _firePoint.position;

        if (direction.sqrMagnitude < 0.001f)
            return;

        Projectile projectile = Instantiate(_projectilePrefab, _firePoint.position, Quaternion.LookRotation(direction));

        DamageInfo info = new DamageInfo
        {
            DamageAmount = Damage,
            DamageSource = Owner.gameObject,
            DamageDirection = direction.normalized,
            DamageType = DamageType.Physical
        };

        projectile.Initialize(info, speed, _projectileRange);
    }

    private float SpeedMultiplier =>
        _speedMultiplierStat != null && Owner.Stats != null && Owner.Stats.HasStat(_speedMultiplierStat)
            ? Owner.Stats.GetValue(_speedMultiplierStat)
            : 1f;

    private Vector3 GetLeadPoint(float speed)
    {
        Vector3 aimPoint = GetAimPoint();

        if (_lead <= 0f || _targetController == null || speed <= 0f)
            return aimPoint;

        Vector3 velocity = _targetController.velocity;
        velocity.y = 0f;

        float flightTime = Vector3.Distance(_firePoint.position, aimPoint) / speed;
        return aimPoint + velocity * (flightTime * _lead);
    }

    /// <summary>
    /// The center of the target's CharacterController, the same point LineOfSight checks. Falls back to the target's
    /// position when there's no CharacterController.
    /// </summary>
    private Vector3 GetAimPoint()
    {
        Transform target = Owner.Target;

        if (target != _cachedTarget)
        {
            _cachedTarget = target;
            _targetController = target.GetComponentInChildren<CharacterController>();
        }

        return _targetController != null ? _targetController.bounds.center : target.position;
    }
}