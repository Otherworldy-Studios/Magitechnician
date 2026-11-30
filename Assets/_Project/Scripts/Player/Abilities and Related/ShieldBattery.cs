using UnityEngine;

/// <summary>Refills the player's shield as soon as the consumable is used.</summary>
public class ShieldBattery : ItemAbility
{
    // ItemAbility.Awake already logged an error if there's no PlayerRoot, so this only skips.
    private void OnEnable()
    {
        if (Player == null || Player.Shield == null) return;

        Player.Shield.Restore(Player.Shield.MaxShield);
        ReportActivated();
    }
}