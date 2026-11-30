using UnityEngine;

/// <summary>Heals the player over a few seconds when the consumable is used.</summary>
public class HealthInjector : ItemAbility
{
    [Tooltip("Total health restored.")]
    [SerializeField] private int _healAmount = 30;
    [Tooltip("Seconds the healing is spread over.")]
    [SerializeField] private float _healDuration = 5f;

    // ItemAbility.Awake already logged an error if there's no PlayerRoot, so this only skips.
    private void OnEnable()
    {
        if (PlayerHealth == null) return;

        PlayerHealth.RegenHealthOverTime(_healAmount, _healDuration);
        ReportActivated();
    }
}