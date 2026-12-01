using UnityEngine;

public class SpinUpBarrel : ItemAbility
{
    [SerializeField] private StatModifier _fireRateModifierTemplate;
    [SerializeField] private float _rampTime = 3f;
    [SerializeField] private float _maxMultiplier = 2f;
    [SerializeField] private StatModifier _moveSpeedModifierTemplate;
    [SerializeField] private float _maxMovementPenalty = 0.4f;

    [Header("Debug")]
    [SerializeField] private float _debugHeldTime;
    [SerializeField] private float _debugMultiplier;
    [SerializeField] private float _debugFireRate;
    [SerializeField] private float _debugMoveSpeed;

    private Stats _gunStats;
    private Stats _playerStats;
    private StatModifier _moveSpeedModifier;
    private StatModifier _fireRateModifier;
    

    private float _triggerStartTime;
    private bool _wasTriggerHeld;

    private void Start()
    {
        _gunStats = PlayerGun.Stats;
        
        _playerStats = Player.PlayerStats;

        _fireRateModifier = _gunStats.AddModifier(_fireRateModifierTemplate, this);

        _moveSpeedModifier = _playerStats.AddModifier(_moveSpeedModifierTemplate, this);
    }

    private void Update()
    {
        if (_fireRateModifier == null || _moveSpeedModifier == null) return;

        float progress = 0f;
        float heldTime = 0f;

        if (PlayerGun.IsTriggerHeld)
        {
            if (!_wasTriggerHeld)
            {
                _triggerStartTime = Time.time;
                _wasTriggerHeld = true;

                ReportActivated();
            }

            heldTime = Time.time - _triggerStartTime;

            progress = Mathf.Clamp01(heldTime / Mathf.Max(0.01f, _rampTime));
        }
        else
        {
            _wasTriggerHeld = false;
        }

        float fireMultiplier = Mathf.Lerp(1f, _maxMultiplier, progress);
        float moveMultiplier = 1f - (_maxMovementPenalty * progress);

        _gunStats.UpdateModifierValue(_fireRateModifier, fireMultiplier);
        _playerStats.UpdateModifierValue(_moveSpeedModifier, moveMultiplier);

        _debugHeldTime = heldTime;
        _debugMultiplier = fireMultiplier;
        _debugFireRate = PlayerGun.FireRate;
        _debugMoveSpeed = _playerStats.GetValue(_moveSpeedModifier.Stat);
    }

    private void OnDisable()
    {
        if (_gunStats != null)
        {
            _gunStats.RemoveAllFromSource(this);
        }
        
        if (_playerStats != null)
        {
            _playerStats.RemoveAllFromSource(this);
        }

        _moveSpeedModifier = null;

        _fireRateModifier = null;
    }
}