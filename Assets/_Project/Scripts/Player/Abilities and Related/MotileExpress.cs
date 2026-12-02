using UnityEngine;

public class MotileExpressAbility : ItemAbility
{
    [SerializeField] private StatModifier _damageModifierTemplate;
    [SerializeField] private float _moveDamageBonus = 0.1f;
    [SerializeField] private float _maxDamageBonus = 0.25f;
    
    [Header("Debug")]
    [SerializeField] private float _debugCurrentSpeed;
    [SerializeField] private float _debugDamageBonus;
    [SerializeField] private float _debugFinalDamage;

    private PlayerMovement _movement;
    private CharacterController _controller;
    private Stats _gunStats;
    private StatModifier _damageModifier;

    private void Start()
    {
        _movement = Player.PlayerMovement;
        _gunStats = PlayerGun.Stats;
        
        _controller = _movement.GetComponent<CharacterController>();

        _damageModifier = _gunStats.AddModifier(_damageModifierTemplate, this);
    }

    private void Update()
    {
        if (_damageModifier == null) return;

        Vector3 velocity = _controller.velocity;
        velocity.y = 0f;

        float currentSpeed = velocity.magnitude;
        float maxSpeed = _movement.MaxSpeed;

        float damageBonus = 0f;

        if (maxSpeed > 0f)
        {
            float speedRatio = currentSpeed / maxSpeed;

            damageBonus = Mathf.Clamp(
                speedRatio * _moveDamageBonus,
                0f,
                _maxDamageBonus
            );
        }

        float multiplier = 1f + damageBonus;

        bool bonusStarted =
            _damageModifier.Value <= 1f && multiplier > 1f;

        _gunStats.UpdateModifierValue(_damageModifier, multiplier);
        _debugCurrentSpeed = currentSpeed;
        _debugDamageBonus = damageBonus * 100f;
        _debugFinalDamage = _gunStats.GetValue(_damageModifier.Stat);

        if (bonusStarted)
        {
            ReportActivated();
        }
    }

    private void OnDisable()
    {
        if (_gunStats != null)
        {
            _gunStats.RemoveAllFromSource(this);
        }

        _damageModifier = null;
    }
}