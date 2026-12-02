using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(EnemyMovement))]
public class EnemyHitReaction : MonoBehaviour
{
    private const float MinDirectionSqrMagnitude = 0.01f;
    private const float NavMeshSampleRadius = 2f;

    [Tooltip("Plays on every hit. Holds the scale punch and the white flash.")]
    [SerializeField] private MMF_Player _hitFeedbacks;

    [Header("Knockback")]
    [Tooltip("Scales every push. Set it to 0 for enemies that shouldn't move, such as the boss.")]
    [SerializeField] private float _knockbackMultiplier = 1f;
    [SerializeField] private float _hitDistance = 0.5f;
    [SerializeField] private float _hitDuration = 0.12f;
    [SerializeField] private float _killDistance = 2f;
    [SerializeField] private float _killDuration = 0.25f;
    [Tooltip("The push's progress over its duration, from 0 to 1. Steep at the start for a fast push that slows down.")]
    [SerializeField]
    private AnimationCurve _knockbackCurve =
        new AnimationCurve(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));

    [Header("Knockback Resistance")]
    [Tooltip("Seconds after a push before a hit can push again. Hits during it still play the hit feedbacks.")]
    [SerializeField, Min(0f)] private float _knockbackCooldown = 0.25f;
    [Tooltip("Resistance each push adds. At 1 resistance, hits stop pushing until it recovers.")]
    [SerializeField, Range(0f, 1f)] private float _resistancePerPush = 0.3f;
    [Tooltip("Seconds for resistance to drop from 1 back to 0.")]
    [SerializeField, Min(0.01f)] private float _resistanceRecoveryTime = 1.5f;
    [Tooltip("Hits don't push the enemy while it attacks, so its attacks can't be canceled by knockback.")]
    [SerializeField] private bool _ignoreWhileAttacking = true;

    [Header("Stagger")]
    [Tooltip("Damage taken in a short time that stuns the enemy. 0 turns staggering off, such as for the boss.")]
    [SerializeField, Min(0f)] private float _staggerThreshold;
    [Tooltip("Seconds for a full stagger meter to drain back to 0.")]
    [SerializeField, Min(0.01f)] private float _staggerDrainTime = 1.5f;
    [Tooltip("Seconds the enemy stays stunned when staggered.")]
    [SerializeField, Min(0f)] private float _staggerDuration = 0.4f;
    [Tooltip("Seconds after a stagger before the enemy can be staggered again.")]
    [SerializeField, Min(0f)] private float _staggerCooldown = 3f;

    private Health _health;
    private EnemyMovement _movement;
    private NavMeshAgent _agent;
    private EnemyBase _enemy;

    private float _resistance;
    private float _nextKnockbackTime;

    private float _staggerDamage;
    private float _nextStaggerTime;

    private bool _isDeathPushing;
    private Vector3 _deathPushOffset;
    private float _deathPushTimer;
    private float _deathPushProgress;

    private void Awake()
    {
        _health = GetComponent<Health>();
        _movement = GetComponent<EnemyMovement>();
        _agent = GetComponent<NavMeshAgent>();
        _enemy = GetComponent<EnemyBase>();
    }

    private void OnEnable()
    {
        _health.OnDamageInstance += HandleDamageInstance;
    }

    private void OnDisable()
    {
        _health.OnDamageInstance -= HandleDamageInstance;
    }

    private void Update()
    {
        _resistance = Mathf.MoveTowards(_resistance, 0f, Time.deltaTime / _resistanceRecoveryTime);
        _staggerDamage = Mathf.MoveTowards(_staggerDamage, 0f, _staggerThreshold / _staggerDrainTime * Time.deltaTime);

        if (!_isDeathPushing)
            return;

        _deathPushTimer += Time.deltaTime;
        float time = Mathf.Clamp01(_deathPushTimer / _killDuration);
        float progress = _knockbackCurve.Evaluate(time);

        transform.position += _deathPushOffset * (progress - _deathPushProgress);
        _deathPushProgress = progress;

        if (time >= 1f)
            _isDeathPushing = false;
    }

    private void HandleDamageInstance(DamageInfo damageInfo)
    {
        if (_hitFeedbacks != null)
            _hitFeedbacks.PlayFeedbacks();

        TryStagger(damageInfo.DamageAmount);

        Vector3 direction = damageInfo.DamageDirection;
        direction.y = 0f;

        if (_knockbackMultiplier <= 0f || direction.sqrMagnitude < MinDirectionSqrMagnitude)
            return;

        direction.Normalize();

        if (_health.CurrentHealth <= 0)
        {
            StartDeathPush(direction * (_killDistance * _knockbackMultiplier));
            return;
        }

        if (!CanBePushed())
            return;

        float distance = _hitDistance * _knockbackMultiplier * (1f - _resistance);
        _movement.Knockback(direction * distance, _hitDuration, _knockbackCurve);

        _resistance = Mathf.Clamp01(_resistance + _resistancePerPush);
        _nextKnockbackTime = Time.time + _knockbackCooldown;
    }

    private bool CanBePushed()
    {
        if (Time.time < _nextKnockbackTime || _resistance >= 1f)
            return false;

        return !_ignoreWhileAttacking || _enemy == null || !_enemy.IsAttacking;
    }

    private void TryStagger(int damage)
    {
        if (_staggerThreshold <= 0f || _enemy == null || _health.CurrentHealth <= 0)
            return;

        _staggerDamage += damage;

        if (_staggerDamage < _staggerThreshold || Time.time < _nextStaggerTime)
            return;

        _staggerDamage = 0f;
        _nextStaggerTime = Time.time + _staggerCooldown;
        _enemy.Stun(_staggerDuration);
    }

    private void StartDeathPush(Vector3 offset)
    {
        _deathPushOffset = ClampToNavMesh(offset);
        _deathPushTimer = 0f;
        _deathPushProgress = 0f;
        _isDeathPushing = _killDuration > 0f && _deathPushOffset.sqrMagnitude > 0f;
    }

    private Vector3 ClampToNavMesh(Vector3 offset)
    {
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit start, NavMeshSampleRadius, NavMesh.AllAreas))
            return Vector3.zero;

        if (!NavMesh.Raycast(start.position, start.position + offset, out NavMeshHit edge, NavMesh.AllAreas))
            return offset;

        float radius = _agent != null ? _agent.radius : 0f;
        return offset.normalized * Mathf.Max(0f, edge.distance - radius);
    }
}