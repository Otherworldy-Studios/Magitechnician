using System.Collections.Generic;
using UnityEngine;

public static class EnemyCoordinator
{
    public const int MaxAttackers = 3;
    public const float MinTimeBetweenAttacks = 0.25f;

    private const int AngleCandidates = 12;
    private const float PreferredAngleWeight = 0.15f;

    private static readonly List<EnemyBase> Attackers = new();
    private static readonly Dictionary<EnemyBase, float> ClaimedAngles = new();
    private static readonly List<EnemyBase> Stale = new();
    private static float _lastAttackStartTime = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        Attackers.Clear();
        ClaimedAngles.Clear();
        _lastAttackStartTime = float.NegativeInfinity;
    }

    public static bool TryClaimAttack(EnemyBase enemy)
    {
        Attackers.RemoveAll(attacker => attacker == null || attacker.IsDead || !attacker.IsAttacking);

        if (Time.time - _lastAttackStartTime < MinTimeBetweenAttacks)
            return false;

        if (Attackers.Count >= MaxAttackers)
            return false;

        Attackers.Add(enemy);
        _lastAttackStartTime = Time.time;
        return true;
    }

    public static float ClaimAngle(EnemyBase enemy, float preferredAngle)
    {
        RemoveStaleAngles();

        float bestAngle = preferredAngle;
        float bestScore = float.MinValue;
        float step = Mathf.PI * 2f / AngleCandidates;

        for (int i = 0; i < AngleCandidates; i++)
        {
            float offset = (i + 1) / 2 * step * (i % 2 == 0 ? 1f : -1f);
            float angle = preferredAngle + offset;

            float closestGap = Mathf.PI;
            foreach (KeyValuePair<EnemyBase, float> claim in ClaimedAngles)
            {
                if (claim.Key == enemy) continue;
                closestGap = Mathf.Min(closestGap, Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, claim.Value * Mathf.Rad2Deg)) * Mathf.Deg2Rad);
            }

            float score = closestGap - Mathf.Abs(offset) * PreferredAngleWeight;
            if (score > bestScore)
            {
                bestScore = score;
                bestAngle = angle;
            }
        }

        ClaimedAngles[enemy] = bestAngle;
        return bestAngle;
    }

    private static void RemoveStaleAngles()
    {
        Stale.Clear();
        foreach (EnemyBase enemy in ClaimedAngles.Keys)
        {
            if (enemy == null || enemy.IsDead || !enemy.HasTarget)
                Stale.Add(enemy);
        }

        foreach (EnemyBase enemy in Stale)
        {
            ClaimedAngles.Remove(enemy);
        }
    }
}