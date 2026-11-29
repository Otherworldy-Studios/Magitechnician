using UnityEngine;

/// <summary>
/// Inventory.UseConsumable passes the consumable to PlayerAbilities.Add with its Duration, and
/// PlayerAbilities spawns the prefab under the player and destroys it when the Duration runs out. This component holds
/// one invincibility token from the player's Health the whole time.
/// Each use spawns its own copy with its own token. Using a second token while one is running keeps the player
/// invincible until the later one ends, and neither one interferes with the dash's token.
/// </summary>
public class InvulnerabilityTokenAbility : MonoBehaviour
{
    private Health _health;

    // The token from Health.StartInvincibility. Null while this component is disabled.
    private object _token;

    /// <summary>
    /// Takes a token when spawned. Runs inside Instantiate, after PlayerAbilities has parented this under the player.
    /// Also takes a new one if the player is turned off and on again while the ability still has time left.
    /// </summary>
    private void OnEnable()
    {
        if (_health == null)
        {
            _health = FindPlayerHealth();
        }

        if (_health == null)
        {
            Debug.LogWarning($"{name}: no player Health found above this ability, so it does nothing.", this);
            return;
        }

        if (_token == null)
        {
            _token = _health.StartInvincibility();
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

    /// <summary>Finds the player's Health through PlayerRoot, the same way Inventory does.</summary>
    private Health FindPlayerHealth()
    {
        PlayerRoot root = GetComponentInParent<PlayerRoot>();

        if (root != null && root.PlayerHealth != null)
            return root.PlayerHealth;

        return GetComponentInParent<Health>();
    }
}