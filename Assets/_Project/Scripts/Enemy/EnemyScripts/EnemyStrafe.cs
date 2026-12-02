using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EnemyBase))]
public class EnemyStrafe : MonoBehaviour
{
    private const float SampleRadius = 2f;

    [Tooltip("Degrees around the player each move covers, picked at random between the two values.")]
    [SerializeField, MinMaxSlider(5f, 120f, true)] private Vector2 _strafeAngle = new(25f, 60f);
    [Tooltip("Chance from 0 to 1 that the enemy switches direction on each new move.")]
    [SerializeField, Range(0f, 1f)] private float _switchDirectionChance = 0.35f;
    [Tooltip("Seconds the enemy stands still between moves, picked at random between the two values.")]
    [SerializeField, MinMaxSlider(0f, 2f, true)] private Vector2 _pauseBetweenMoves = new(0.2f, 0.6f);
    [Tooltip("Multiplies Move Speed while strafing, so it moves slower than it chases.")]
    [SerializeField, Range(0.1f, 1f)] private float _strafeSpeedMultiplier = 0.6f;
    [Tooltip("Meters kept inside Min Range and Max Range, so strafing doesn't push it out of range.")]
    [SerializeField, Min(0f)] private float _rangePadding = 1f;
    [Tooltip("Seconds before a move that hasn't arrived is given up and a new one is picked.")]
    [SerializeField, Min(0.5f)] private float _maxMoveTime = 2.5f;

    private EnemyBase _enemy;
    private bool _isStrafing;
    private bool _isPausing;
    private float _strafeSign = 1f;
    private float _moveEndTime;
    private float _pauseEndTime;

    private void Awake()
    {
        _enemy = GetComponent<EnemyBase>();
        _strafeSign = Random.value < 0.5f ? -1f : 1f;
    }

    private void OnDisable()
    {
        StopStrafing(false);
    }

    private void Update()
    {
        if (_enemy.IsDead || _enemy.CurrentState != _enemy.AttackState || !_enemy.HasTarget)
        {
            StopStrafing(false);
            return;
        }

        if (_enemy.IsAttacking)
        {
            StopStrafing(true);
            return;
        }

        if (!_isStrafing)
        {
            _isStrafing = true;
            _enemy.PlayStateAnimation(EnemyAnimation.Reposition);
            StartMove();
            return;
        }

        if (_isPausing)
        {
            if (Time.time >= _pauseEndTime) StartMove();
            return;
        }

        if (_enemy.Movement.HasReachedDestination() || Time.time >= _moveEndTime)
            StartPause();
    }

    private void StartMove()
    {
        _isPausing = false;
        _enemy.Movement.StrafeSpeedMultiplier = _strafeSpeedMultiplier;

        if (Random.value < _switchDirectionChance) _strafeSign = -_strafeSign;

        if (TryMoveAround(_strafeSign) || TryMoveAround(-_strafeSign))
        {
            _moveEndTime = Time.time + _maxMoveTime;
            return;
        }

        StartPause();
    }

    private bool TryMoveAround(float sign)
    {
        Vector3 fromTarget = transform.position - _enemy.Target.position;
        fromTarget.y = 0f;
        if (fromTarget.sqrMagnitude < 0.001f) fromTarget = -transform.forward;

        float minDistance = _enemy.MinRange + _rangePadding;
        float maxDistance = _enemy.MaxRange - _rangePadding;
        float distance = minDistance <= maxDistance
            ? Mathf.Clamp(fromTarget.magnitude, minDistance, maxDistance)
            : (_enemy.MinRange + _enemy.MaxRange) * 0.5f;

        float angle = Random.Range(_strafeAngle.x, _strafeAngle.y) * sign;
        Vector3 direction = Quaternion.Euler(0f, angle, 0f) * fromTarget.normalized;
        Vector3 desired = _enemy.Target.position + direction * distance;

        if (!NavMesh.SamplePosition(desired, out NavMeshHit point, SampleRadius, NavMesh.AllAreas))
            return false;

        if (NavMesh.Raycast(transform.position, point.position, out _, NavMesh.AllAreas))
            return false;

        _enemy.Movement.MoveTo(point.position);
        _strafeSign = sign;
        return true;
    }

    private void StartPause()
    {
        _isPausing = true;
        _pauseEndTime = Time.time + Random.Range(_pauseBetweenMoves.x, _pauseBetweenMoves.y);
        _enemy.Movement.StopMoving();
    }

    private void StopStrafing(bool stopMoving)
    {
        if (!_isStrafing) return;

        _isStrafing = false;
        _isPausing = false;

        if (_enemy.Movement == null) return;

        _enemy.Movement.StrafeSpeedMultiplier = 1f;

        if (stopMoving) _enemy.Movement.StopMoving();
    }
}