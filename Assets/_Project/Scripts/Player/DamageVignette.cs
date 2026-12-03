using MoreMountains.Feedbacks;
using UnityEngine;

public class DamageVignette : MonoBehaviour
{
    [Header("Feedbacks")]
    [Tooltip("Flashes the shield vignette when the shield takes damage.")]
    [SerializeField] private MMF_Player _shieldHitFeedback;
    [Tooltip("A stronger flash when the shield breaks. Optional.")]
    [SerializeField] private MMF_Player _shieldBrokenFeedback;
    [Tooltip("Flashes the red vignette when health takes damage.")]
    [SerializeField] private MMF_Player _healthHitFeedback;

    [Header("Vignettes")]
    [Tooltip("The CanvasGroups the feedbacks fade. Set back to 0 when the HUD turns on, so a flash cut off by a menu doesn't stay on screen.")]
    [SerializeField] private CanvasGroup[] _vignettes;

    private Health _health;
    private ShieldSystem _shield;

    private void Awake()
    {
        GameManager.Instance.OnPlayerRegistered += HandlePlayerRegistered;
    }

    private void Start()
    {
        if (GameManager.Instance.Player != null)
        {
            HandlePlayerRegistered(GameManager.Instance.Player.GetComponent<PlayerRoot>());
        }
    }

    private void OnEnable()
    {
        if (_vignettes == null) return;

        foreach (CanvasGroup vignette in _vignettes)
        {
            if (vignette != null)
                vignette.alpha = 0f;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.HasInstance)
        {
            GameManager.Instance.OnPlayerRegistered -= HandlePlayerRegistered;
        }

        Unbind();
    }

    private void HandlePlayerRegistered(PlayerRoot player)
    {
        Unbind();

        if (player == null) return;

        _health = player.PlayerHealth;
        _shield = player.Shield;

        if (_health != null)
        {
            _health.OnDamaged += HandleHealthDamaged;
        }

        if (_shield != null)
        {
            _shield.OnShieldDamaged += HandleShieldDamaged;
            _shield.OnShieldBroken += HandleShieldBroken;
        }
    }

    private void Unbind()
    {
        if (_health != null)
        {
            _health.OnDamaged -= HandleHealthDamaged;
        }

        if (_shield != null)
        {
            _shield.OnShieldDamaged -= HandleShieldDamaged;
            _shield.OnShieldBroken -= HandleShieldBroken;
        }

        _health = null;
        _shield = null;
    }

    private void HandleHealthDamaged(int currentHealth, GameObject sender)
    {
        if (currentHealth <= 0) return;

        Play(_healthHitFeedback);
    }

    private void HandleShieldDamaged(float currentShield)
    {
        Play(_shieldHitFeedback);
    }

    private void HandleShieldBroken()
    {
        Play(_shieldBrokenFeedback != null ? _shieldBrokenFeedback : _shieldHitFeedback);
    }

    private static void Play(MMF_Player feedback)
    {
        if (feedback != null)
            feedback.PlayFeedbacks();
    }

    [ContextMenu("Test Shield Hit")]
    private void TestShieldHit()
    {
        Play(_shieldHitFeedback);
    }

    [ContextMenu("Test Health Hit")]
    private void TestHealthHit()
    {
        Play(_healthHitFeedback);
    }
}