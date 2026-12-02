using UnityEngine;

public class SpinUpBarrel : ItemAbility
{
    [SerializeField] private StatModifier _fireRateModifierTemplate;
    [SerializeField] private StatModifier _moveSpeedModifierTemplate;

    [SerializeField] private float _rampTime = 3f;
    [SerializeField] private float _maxMultiplier = 2f;
    [SerializeField] private float _maxMovementPenalty = 0.4f;
    [SerializeField] private float _recoveryTime = 0.75f;

    [Header("Debug")]
    [SerializeField] private float _debugHeldTime;
    [SerializeField] private float _debugMultiplier;
    [SerializeField] private float _debugFireRate;
    [SerializeField] private float _debugMoveSpeed;
    [SerializeField] private float _debugDamagePerShot;

    private Stats _gunStats;
    private Stats _playerStats;

    private StatModifier _moveSpeedModifier;
    private StatModifier _fireRateModifier;

    private float _triggerStartTime;
    private bool _wasTriggerHeld;

    private float _releaseTime;
    private float _releaseMultiplier = 1f;
    private float _currentMoveMultiplier = 1f;

    private void Start()
    {
        if (Player == null || PlayerGun == null) return;

        _gunStats = PlayerGun.Stats;
        _playerStats = Player.PlayerStats;

        if (_gunStats == null || _playerStats == null) return;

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
            if (_wasTriggerHeld)
            {
                _releaseTime = Time.time;
                _releaseMultiplier = _currentMoveMultiplier;
            }

            _wasTriggerHeld = false;
        }

        float fireMultiplier = Mathf.Lerp(1f, _maxMultiplier, progress);
        float moveMultiplier = 1f - (_maxMovementPenalty * progress);

        //gradually recover movement speed after release
        float recoveryProgress = Mathf.Clamp01((Time.time - _releaseTime) / Mathf.Max(0.01f, _recoveryTime));
        float recoveryMultiplier = Mathf.SmoothStep(_releaseMultiplier, 1f, recoveryProgress);

        _currentMoveMultiplier = Mathf.Min(moveMultiplier, recoveryMultiplier);

        _gunStats.UpdateModifierValue(_fireRateModifier, fireMultiplier);
        _playerStats.UpdateModifierValue(_moveSpeedModifier, _currentMoveMultiplier);

        _debugHeldTime = heldTime;
        _debugMultiplier = fireMultiplier;
        _debugFireRate = PlayerGun.FireRate;
        _debugMoveSpeed = _playerStats.GetValue(_moveSpeedModifier.Stat);
        _debugDamagePerShot = PlayerGun.Damage;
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