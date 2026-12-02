using UnityEngine;

public class OverwatchScope : ItemAbility
{
    [SerializeField] private StatModifier _damageModifierTemplate;
    [SerializeField] private float _requiredStandTime = 1f;
    [SerializeField] private float _damageMultiplier = 2f;
    [SerializeField] private float _movementThreshold = 0.1f;

    [Header("Debug")]
    [SerializeField] private float _debugStandTime;
    [SerializeField] private bool _debugBonusActive;
    [SerializeField] private float _debugFinalDamage;

    private CharacterController _controller;
    private Stats _gunStats;
    private StatModifier _damageModifier;

    private float _lastMoveTime;
    private bool _bonusActive;

    private void Start()
    {
        _controller = Player.PlayerMovement.GetComponent<CharacterController>();
        _gunStats = PlayerGun.Stats;
        
        _damageModifier = _gunStats.AddModifier(_damageModifierTemplate, this);

        _lastMoveTime = Time.time;
    }

    private void Update()
    {
        if (_damageModifier == null) return;

        Vector3 velocity = _controller.velocity;
        velocity.y = 0f;

        if (velocity.magnitude > _movementThreshold)
        {
            _lastMoveTime = Time.time; //time.time my beloved
        }

        float standTime = Time.time - _lastMoveTime;

        if (standTime >= _requiredStandTime)
        {
            _gunStats.UpdateModifierValue(_damageModifier, _damageMultiplier);

            if (!_bonusActive)
            {
                _bonusActive = true;
                ReportActivated();
            }
        }
        else
        {
            _gunStats.UpdateModifierValue(_damageModifier, 1f);
            _bonusActive = false;
        }

        _debugStandTime = standTime;
        _debugBonusActive = _bonusActive;
        _debugFinalDamage = _gunStats.GetValue(_damageModifier.Stat);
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