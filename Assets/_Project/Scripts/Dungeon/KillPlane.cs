using UnityEngine;
using _Project.Scripts.Dungeon;

public class KillPlane : MonoBehaviour
{
    [SerializeField] private int _fallDamage = 50;

    private float _nextPlayerFallTime;

    private readonly DamageInfo _damageInfo = new DamageInfo
    {
        DamageAmount = int.MaxValue,
        DamageDirection = Vector3.zero,
        DamageSource = null,
        DamageType = DamageType.Physical
    };

    private void OnTriggerEnter(Collider other)
    {
        EnemyBase enemy = other.GetComponentInParent<EnemyBase>();

        if (enemy != null)
        {
            if (enemy.Health != null) enemy.Health.TakeDamage(_damageInfo);
            return;
        }

        PlayerRoot player = other.GetComponentInParent<PlayerRoot>();

        if (player != null && player.PlayerHealth != null)
        {
            HandlePlayerFall(player);
        }
    }

    private void HandlePlayerFall(PlayerRoot player)
    {
        if (Time.time < _nextPlayerFallTime)
        {
            return;
        }

        if (player.PlayerHealth.CurrentHealth <= 0)
        {
            return;
        }

        if (!GameManager.HasInstance)
        {
            return;
        }

        Room room = GameManager.Instance.CurrentRoom;
        PlayerSpawner spawner = player.GetComponentInChildren<PlayerSpawner>();

        if (room == null || spawner == null)
        {
            Debug.LogError("Unable to respawn player: missing room or spawner.", this);
            return;
        }

        _nextPlayerFallTime = Time.time + 0.5f;
        
        int damage = _fallDamage;

        if (player.PlayerHealth.CurrentHealth > 1)
        {
            int maxDamage = Mathf.FloorToInt(player.PlayerHealth.CurrentHealth - 1);
            damage = Mathf.Min(_fallDamage, maxDamage);
        }

        DamageInfo fallDamage = new DamageInfo
        {
            DamageAmount = damage,
            DamageDirection = Vector3.zero,
            DamageSource = null,
            DamageType = DamageType.Physical
        };
        
        player.PlayerHealth.TakeDamage(fallDamage);

        if (player.PlayerHealth.CurrentHealth > 0)
        {
            spawner.TeleportToRoom(room);
        }
    }
}