using UnityEngine;

public class SlowMotionAbility : ItemAbility
{
    [SerializeField] private float _timeScale = 0.6f;
    [SerializeField] private float _duration = 5f;

    private float _endTime;
    private float _pauseStartTime;
    private bool _isPaused;
    private bool _isActive;

    private void Start()
    {
        _isActive = GameManager.Instance.SetGameplayTimeScale(_timeScale, this);

        if (!_isActive)
        {
            return;
        }

        _endTime = Time.unscaledTime + _duration;

        GameManager.OnPauseToggled += HandlePause;

        ReportActivated();
    }

    private void Update()
    {
        if (!_isActive || _isPaused)
        {
            return;
        }

        if (Time.unscaledTime >= _endTime)
        {
            EndEffect();
        }
    }

    private void HandlePause(bool paused)
    {
        if (paused == _isPaused) return;

        _isPaused = paused;

        if (paused)
        {
            _pauseStartTime = Time.unscaledTime;
        }
        else
        {
            _endTime += Time.unscaledTime - _pauseStartTime;
        }
    }

    private void EndEffect()
    {
        if (!_isActive) return;

        _isActive = false;

        GameManager.OnPauseToggled -= HandlePause;

        if (GameManager.HasInstance)
        {
            GameManager.Instance.ResetGameplayTimeScale(this);
        }
    }

    private void OnDisable()
    {
        EndEffect();
    }
}