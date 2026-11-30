using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The longest-range enemy. Fires a cannonball in an arc with ArcProjectileAttack, which can leave a HealingPool where
/// it lands. High Min Range and Max Range stats make RepositionState back it away when the player closes in. Between
/// shots it strafes around the player inside its range, and it plants its feet for each wind-up and shot.
/// </summary>
public class SkeletalOrc : EnemyBase
{
    private const float SampleRadius = 2f;

    [Header("Strafing")]
    [Tooltip("Degrees around the player each move covers, picked at random between the two values.")]
    [SerializeField, MinMaxSlider(5f, 120f, true)] private Vector2 _strafeAngle = new(25f, 60f);
    [Tooltip("Chance from 0 to 1 that the orc switches direction on each new move.")]
    [SerializeField, Range(0f, 1f)] private float _switchDirectionChance = 0.35f;
    [Tooltip("Seconds the orc stands still between moves, picked at random between the two values.")]
    [SerializeField, MinMaxSlider(0f, 2f, true)] private Vector2 _pauseBetweenMoves = new(0.2f, 0.6f);
    [Tooltip("Multiplies Move Speed while strafing, so it moves slower than it chases.")]
    [SerializeField, Range(0.1f, 1f)] private float _strafeSpeedMultiplier = 0.6f;
    [Tooltip("Meters kept inside Min Range and Max Range, so strafing doesn't push it out of range.")]
    [SerializeField, Min(0f)] private float _rangePadding = 1f;
    [Tooltip("Seconds before a move that hasn't arrived is given up and a new one is picked.")]
    [SerializeField, Min(0.5f)] private float _maxMoveTime = 2.5f;

    private bool _isStrafing;
    private bool _isPausing;
    private float _strafeSign = 1f;
    private float _moveEndTime;
    private float _pauseEndTime;

    protected override void Awake()
    {
        base.Awake();
        _strafeSign = Random.value < 0.5f ? -1f : 1f;
    }

    protected override void Update()
    {
        base.Update();

        if (IsDead || CurrentState != AttackState || !HasTarget)
        {
            StopStrafing(false);
            return;
        }

        if (IsAttacking)
        {
            StopStrafing(true);
            return;
        }

        if (!_isStrafing)
        {
            _isStrafing = true;
            PlayStateAnimation(EnemyAnimation.Reposition);
            StartMove();
            return;
        }

        if (_isPausing)
        {
            if (Time.time >= _pauseEndTime) StartMove();
            return;
        }

        if (Movement.HasReachedDestination() || Time.time >= _moveEndTime)
            StartPause();
    }

    private void StartMove()
    {
        _isPausing = false;
        Movement.SpeedMultiplier = _strafeSpeedMultiplier;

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
        Vector3 fromTarget = transform.position - Target.position;
        fromTarget.y = 0f;
        if (fromTarget.sqrMagnitude < 0.001f) fromTarget = -transform.forward;

        float minDistance = MinRange + _rangePadding;
        float maxDistance = MaxRange - _rangePadding;
        float distance = minDistance <= maxDistance
            ? Mathf.Clamp(fromTarget.magnitude, minDistance, maxDistance)
            : (MinRange + MaxRange) * 0.5f;

        float angle = Random.Range(_strafeAngle.x, _strafeAngle.y) * sign;
        Vector3 direction = Quaternion.Euler(0f, angle, 0f) * fromTarget.normalized;
        Vector3 desired = Target.position + direction * distance;

        if (!NavMesh.SamplePosition(desired, out NavMeshHit point, SampleRadius, NavMesh.AllAreas))
            return false;

        if (NavMesh.Raycast(transform.position, point.position, out _, NavMesh.AllAreas))
            return false;

        Movement.MoveTo(point.position);
        _strafeSign = sign;
        return true;
    }

    private void StartPause()
    {
        _isPausing = true;
        _pauseEndTime = Time.time + Random.Range(_pauseBetweenMoves.x, _pauseBetweenMoves.y);
        Movement.StopMoving();
    }

    private void StopStrafing(bool stopMoving)
    {
        if (!_isStrafing) return;

        _isStrafing = false;
        _isPausing = false;
        Movement.SpeedMultiplier = 1f;

        if (stopMoving) Movement.StopMoving();
    }
}