using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Moves the enemy with its NavMeshAgent. The enemy states call these methods instead of using the agent directly.
/// Every method returns without moving the enemy while the agent is off the NavMesh.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyMovement : MonoBehaviour
{
    private NavMeshAgent _agent;
    private EnemyBase _enemy; // Source of the MoveSpeed stat.

    private Vector3 _knockbackOffset;
    private float _knockbackDuration;
    private float _knockbackTimer;
    private float _knockbackProgress;
    private AnimationCurve _knockbackCurve;
    private bool _resumeAfterKnockback;

    /// <summary>
    /// Multiplies the MoveSpeed stat, such as 0.3 to slow down or 0 to stop. BlockReaction lowers it while the Dark
    /// Knight blocks. 1 by default.
    /// </summary>
    public float SpeedMultiplier { get; set; } = 1f;

    public float StrafeSpeedMultiplier { get; set; } = 1f;

    /// <summary>
    /// True when the NavMeshAgent turns the enemy toward its path. States that face the player instead, such as
    /// AttackState and RepositionState, turn it off in Enter and put it back in Exit.
    /// </summary>
    public bool FacesPath
    {
        get => _agent.updateRotation;
        set => _agent.updateRotation = value;
    }

    public Vector3 Velocity => _agent.velocity;

    public bool IsKnockedBack { get; private set; }

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _enemy = GetComponent<EnemyBase>();
        _agent.avoidancePriority = Random.Range(40, 61); // So they don't push each other.
    }

    private void Update()
    {
        // Read every frame, so slows and buffs from StatModifiers change the speed while they last.
        if (_enemy != null)
            _agent.speed = _enemy.MoveSpeed * SpeedMultiplier * StrafeSpeedMultiplier;

        UpdateKnockback();
    }

    public void MoveTo(Vector3 destination)
    {
        if (!_agent.isOnNavMesh)
            return;

        _agent.SetDestination(destination);

        if (IsKnockedBack)
            _resumeAfterKnockback = true;
        else
            _agent.isStopped = false;
    }

    public void StopMoving()
    {
        if (!_agent.isOnNavMesh)
            return;

        _agent.isStopped = true;
        _resumeAfterKnockback = false;
    }

    public void ResumeMoving()
    {
        if (!_agent.isOnNavMesh)
            return;

        if (IsKnockedBack)
            _resumeAfterKnockback = true;
        else
            _agent.isStopped = false;
    }

    public bool Warp(Vector3 position)
    {
        return _agent.isOnNavMesh && _agent.Warp(position);
    }

    public bool HasReachedDestination()
    {
        if (!_agent.isOnNavMesh || _agent.pathPending)
            return false;

        return !float.IsInfinity(_agent.remainingDistance)
            && _agent.remainingDistance <= _agent.stoppingDistance
            && (!_agent.hasPath || _agent.velocity.sqrMagnitude < 0.01f);
    }

    public void Knockback(Vector3 offset, float duration, AnimationCurve curve)
    {
        if (!_agent.isOnNavMesh || duration <= 0f || curve == null)
            return;

        if (!IsKnockedBack)
            _resumeAfterKnockback = !_agent.isStopped;

        _knockbackOffset = offset;
        _knockbackDuration = duration;
        _knockbackCurve = curve;
        _knockbackTimer = 0f;
        _knockbackProgress = 0f;
        IsKnockedBack = true;
        _agent.isStopped = true;
    }

    private void UpdateKnockback()
    {
        if (!IsKnockedBack)
            return;

        if (!_agent.isOnNavMesh)
        {
            IsKnockedBack = false;
            return;
        }

        _knockbackTimer += Time.deltaTime;
        float time = Mathf.Clamp01(_knockbackTimer / _knockbackDuration);
        float progress = _knockbackCurve.Evaluate(time);

        _agent.Move(_knockbackOffset * (progress - _knockbackProgress));
        _knockbackProgress = progress;

        if (time >= 1f)
            EndKnockback();
    }

    private void EndKnockback()
    {
        IsKnockedBack = false;
        _agent.isStopped = !_resumeAfterKnockback;
    }
}