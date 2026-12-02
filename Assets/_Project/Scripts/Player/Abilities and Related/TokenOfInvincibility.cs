using UnityEngine;

/// <summary>
/// The Invulnerability Token's ability: the player is invincible for as long as this exists.
/// Inventory.UseConsumable passes the consumable to PlayerAbilities.Add with its Duration, and
/// PlayerAbilities spawns the prefab under the player and destroys it when the Duration runs out. This ability holds
/// one invincibility token from the player's Health the whole time.
/// Each use spawns its own copy with its own token. Using a second token while one is running keeps the player
/// invincible until the later one ends, and neither one interferes with the dash's token.
/// </summary>
public class InvulnerabilityTokenAbility : ItemAbility
{
    // The Health the token came from, so it goes back to the same one.
    private Health _health;

    // The token from Health.StartInvincibility. Null while this component is disabled.
    private object _token;

    /// <summary>
    /// Takes a token when spawned, right after ItemAbility.Awake sets Player. Also takes a new one if the player is
    /// turned off and on again while the ability still has time left.
    /// </summary>
    private void OnEnable()
    {
        if (_token != null || !Player)
            return;

        _health = Player.PlayerHealth;

        if (!_health)
        {
            Debug.LogWarning($"{name}: the player has no Health, so the invulnerability does nothing.", this);
            return;
        }

        _token = _health.StartInvincibility();
    }

    /// <summary>
    /// Reports the activation once. This runs in Start, not OnEnable, because OnEnable runs inside Instantiate,
    /// before PlayerAbilities subscribes to OnActivated.
    /// </summary>
    private void Start()
    {
        if (_token != null)
        {
            ReportActivated();
        }
    }

    /// <summary>
    /// Returns the token when PlayerAbilities destroys this at the end of the Duration, or when the player is turned off.
    /// </summary>
    private void OnDisable()
    {
        if (_token == null)
            return;

        _health.StopInvincibility(_token);
        _token = null;
    }
}