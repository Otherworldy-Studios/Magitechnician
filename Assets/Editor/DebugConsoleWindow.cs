using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using _Project.Scripts.Dungeon;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

public class DebugConsoleWindow : OdinEditorWindow
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [MenuItem("Tools/Debug Console %#d")]
    private static void Open()
    {
        GetWindow<DebugConsoleWindow>("Debug Console").Show();
    }

    private void OnInspectorUpdate()
    {
        Repaint();
    }

    [PropertyOrder(-10), OnInspectorGUI]
    private void DrawStatus()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play mode to use the debug controls. Only the Data tab works outside Play mode.", MessageType.Info);
            return;
        }

        string player = Player != null ? "found" : "not registered";
        string room = CurrentRoom != null ? CurrentRoom.name : "none";
        string state = GameManager.HasInstance ? GameManager.Instance.CurrentState.ToString() : "no GameManager";
        EditorGUILayout.HelpBox($"State: {state}    Player: {player}    Room: {room}    Time scale: {Time.timeScale:0.##}", MessageType.None);
    }

    #region Game

    [TabGroup("Tabs", "Game")]
    [BoxGroup("Tabs/Game/Run"), ButtonGroup("Tabs/Game/Run/Buttons"), DisableInEditorMode]
    private void StartRun() => Call(GameManagerOrNull, "DEBUGInitializeRun");

    [BoxGroup("Tabs/Game/Run"), ButtonGroup("Tabs/Game/Run/Buttons"), DisableInEditorMode]
    private void ForcePlaying() => Call(GameManagerOrNull, "ForcePlaying");

    [BoxGroup("Tabs/Game/Run"), ButtonGroup("Tabs/Game/Run/Buttons"), DisableInEditorMode]
    private void Pause() => Call(GameManagerOrNull, "SetPause", true);

    [BoxGroup("Tabs/Game/Run"), ButtonGroup("Tabs/Game/Run/Buttons"), DisableInEditorMode]
    private void Unpause() => Call(GameManagerOrNull, "SetPause", false);

    [BoxGroup("Tabs/Game/Run"), HorizontalGroup("Tabs/Game/Run/State"), HideLabel]
    [SerializeField] private GameManager.GameState _gameState = GameManager.GameState.Hub;

    [HorizontalGroup("Tabs/Game/Run/State", Width = 160), Button("Change Game State"), DisableInEditorMode]
    private void ChangeGameState() => Call(GameManagerOrNull, "ChangeState", _gameState, true);

    [BoxGroup("Tabs/Game/Time"), PropertyRange(0.05f, 1f), LabelText("Slow Motion Scale")]
    [SerializeField] private float _slowMotionScale = 0.2f;

    [BoxGroup("Tabs/Game/Time"), LabelText("Hitstop Seconds"), MinValue(0.01f)]
    [SerializeField] private float _hitstopSeconds = 0.05f;

    [BoxGroup("Tabs/Game/Time"), ButtonGroup("Tabs/Game/Time/Buttons"), DisableInEditorMode]
    private void Freeze() => Call(GameManagerOrNull, "PauseTime");

    [BoxGroup("Tabs/Game/Time"), ButtonGroup("Tabs/Game/Time/Buttons"), DisableInEditorMode]
    private void SlowMotion() => Call(GameManagerOrNull, "SlowMotion", _slowMotionScale);

    [BoxGroup("Tabs/Game/Time"), ButtonGroup("Tabs/Game/Time/Buttons"), DisableInEditorMode]
    private void NormalSpeed() => Call(GameManagerOrNull, "NormalSpeed");

    [BoxGroup("Tabs/Game/Time"), ButtonGroup("Tabs/Game/Time/Buttons"), DisableInEditorMode]
    private void TestHitstop()
    {
        if (Require(GameManagerOrNull, "GameManager")) GameManager.Instance.StartHitstop(_hitstopSeconds);
    }

    [BoxGroup("Tabs/Game/UI"), ButtonGroup("Tabs/Game/UI/Buttons"), DisableInEditorMode]
    private void OpenShop() => Call(UIManagerOrNull, "OpenShop");

    [BoxGroup("Tabs/Game/UI"), ButtonGroup("Tabs/Game/UI/Buttons"), DisableInEditorMode]
    private void OpenCharms() => Call(UIManagerOrNull, "OpenCharmScreen");

    [BoxGroup("Tabs/Game/UI"), ButtonGroup("Tabs/Game/UI/Buttons"), DisableInEditorMode]
    private void ShowGameOver() => Call(UIManagerOrNull, "GameOver");

    [BoxGroup("Tabs/Game/UI"), ButtonGroup("Tabs/Game/UI/Buttons"), DisableInEditorMode]
    private void ShowWin() => Call(UIManagerOrNull, "GameWin");

    [BoxGroup("Tabs/Game/UI"), HorizontalGroup("Tabs/Game/UI/State"), HideLabel, ValueDropdown(nameof(GetUIStateNames))]
    [SerializeField] private string _uiState = "Gameplay";

    [HorizontalGroup("Tabs/Game/UI/State", Width = 160), Button("Change UI State"), DisableInEditorMode]
    private void ChangeUIState()
    {
        Type stateType = typeof(UIManager).GetNestedType("UIStates", BindingFlags.NonPublic | BindingFlags.Public);
        if (stateType == null || !Enum.IsDefined(stateType, _uiState))
        {
            Debug.LogWarning($"Debug Console: UIManager has no UI state named {_uiState}.");
            return;
        }

        Call(UIManagerOrNull, "DEBUGChangeUIState", Enum.Parse(stateType, _uiState));
    }

    [BoxGroup("Tabs/Game/Sound"), ValueDropdown(nameof(GetSfxNames)), LabelText("SFX")]
    [SerializeField] private string _sfxName;

    [BoxGroup("Tabs/Game/Sound"), ValueDropdown(nameof(GetUINames)), LabelText("UI Sound")]
    [SerializeField] private string _uiSoundName;

    [BoxGroup("Tabs/Game/Sound"), ValueDropdown(nameof(GetMusicNames)), LabelText("Music")]
    [SerializeField] private string _musicName;

    [BoxGroup("Tabs/Game/Sound"), ButtonGroup("Tabs/Game/Sound/Buttons"), DisableInEditorMode]
    private void PlaySfx() => Call(SoundControllerOrNull, "DEBUGPlaySFX", _sfxName);

    [BoxGroup("Tabs/Game/Sound"), ButtonGroup("Tabs/Game/Sound/Buttons"), DisableInEditorMode]
    private void PlayUISound() => Call(SoundControllerOrNull, "DEBUGPlayUI", _uiSoundName);

    [BoxGroup("Tabs/Game/Sound"), ButtonGroup("Tabs/Game/Sound/Buttons"), DisableInEditorMode]
    private void PlayMusic() => Call(SoundControllerOrNull, "DEBUGPlayMusic", _musicName);

    [BoxGroup("Tabs/Game/Sound"), ButtonGroup("Tabs/Game/Sound/Buttons"), DisableInEditorMode]
    private void StopMusic() => Call(SoundControllerOrNull, "DEBUGStopMusic");

    #endregion

    #region Player

    [TabGroup("Tabs", "Player")]
    [BoxGroup("Tabs/Player/Health"), MinValue(1)]
    [SerializeField] private int _amount = 25;

    [BoxGroup("Tabs/Player/Health"), MinValue(0.1f), LabelText("Over Seconds")]
    [SerializeField] private float _overSeconds = 10f;

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Heal"), DisableInEditorMode]
    private void Heal() => Call(Player?.PlayerHealth, "DebugHeal", _amount);

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Heal"), DisableInEditorMode]
    private void HealOverTime() => Call(Player?.PlayerHealth, "DebugHealOverTime", _amount, _overSeconds);

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Heal"), DisableInEditorMode]
    private void StopHealOverTime() => Call(Player?.PlayerHealth, "DebugStopHealOverTime");

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Heal"), DisableInEditorMode]
    private void ToggleInvincibility() => Call(Player?.PlayerHealth, "DebugToggleInvincibility");

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Damage"), DisableInEditorMode]
    private void Damage() => Call(PlayerComponent<DamageReceiver>(), "DebugDamage", _amount);

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Damage"), DisableInEditorMode]
    private void DamageOverTime() => Call(PlayerComponent<DamageReceiver>(), "DebugDamageOverTime", _amount, _overSeconds);

    [BoxGroup("Tabs/Player/Health"), ButtonGroup("Tabs/Player/Health/Damage"), DisableInEditorMode]
    private void StopDamageOverTime() => Call(PlayerComponent<DamageReceiver>(), "DebugStopDamageOverTime");

    [BoxGroup("Tabs/Player/Shield and Ghost Health"), ButtonGroup("Tabs/Player/Shield and Ghost Health/Buttons"), DisableInEditorMode]
    private void RestoreShield()
    {
        ShieldSystem shield = Player?.Shield;
        if (Require(shield, "player ShieldSystem")) shield.Restore(_amount);
    }

    [BoxGroup("Tabs/Player/Shield and Ghost Health"), ButtonGroup("Tabs/Player/Shield and Ghost Health/Buttons"), DisableInEditorMode]
    private void FillShield()
    {
        ShieldSystem shield = Player?.Shield;
        if (Require(shield, "player ShieldSystem")) shield.Restore(shield.MaxShield);
    }

    [BoxGroup("Tabs/Player/Shield and Ghost Health"), ButtonGroup("Tabs/Player/Shield and Ghost Health/Buttons"), DisableInEditorMode]
    private void AddGhostHealth() => Call(PlayerComponent<GhostHealth>(), "DebugGhostHealth");

    [BoxGroup("Tabs/Player/Shield and Ghost Health"), ButtonGroup("Tabs/Player/Shield and Ghost Health/Buttons"), DisableInEditorMode]
    private void RecoverGhostHealth() => Call(PlayerComponent<GhostHealth>(), "DebugRecoverGhostHealth");

    [BoxGroup("Tabs/Player/Inventory"), HorizontalGroup("Tabs/Player/Inventory/Item"), HideLabel, AssetsOnly]
    [SerializeField] private ScriptableObject _item;

    [HorizontalGroup("Tabs/Player/Inventory/Item", Width = 160), Button("Add Charm or Consumable"), DisableInEditorMode]
    private void AddItem() => Call(Player?.Inventory, "DEBUGAddItem", _item);

    [BoxGroup("Tabs/Player/Inventory"), HorizontalGroup("Tabs/Player/Inventory/Crystals"), HideLabel, MinValue(0)]
    [SerializeField] private int _crystals = 500;

    [HorizontalGroup("Tabs/Player/Inventory/Crystals", Width = 160), Button("Set Crystals"), DisableInEditorMode]
    private void SetCrystals() => Call(Player?.Inventory, "Motherlode", _crystals);

    [BoxGroup("Tabs/Player/Gun"), HorizontalGroup("Tabs/Player/Gun/Equip"), HideLabel, AssetsOnly]
    [SerializeField] private GunPart _gunPart;

    [HorizontalGroup("Tabs/Player/Gun/Equip", Width = 160), Button("Equip Part"), DisableInEditorMode]
    private void EquipPart()
    {
        Gun gun = Player?.Gun;
        if (Require(gun, "player Gun") && Require(_gunPart, "gun part")) gun.EquipPart(_gunPart);
    }

    [BoxGroup("Tabs/Player/Gun"), HorizontalGroup("Tabs/Player/Gun/Remove"), HideLabel]
    [SerializeField] private GunPartType _socket = GunPartType.Barrel;

    [HorizontalGroup("Tabs/Player/Gun/Remove", Width = 160), Button("Remove Part"), DisableInEditorMode]
    private void RemovePart()
    {
        Gun gun = Player?.Gun;
        if (Require(gun, "player Gun")) gun.RemovePart(_socket);
    }

    [BoxGroup("Tabs/Player/Abilities"), AssetsOnly, LabelText("Item With Ability")]
    [ValidateInput(nameof(IsInventoryItem), "Drag in a charm, consumable, or gun part.")]
    [SerializeField] private ScriptableObject _abilityItem;

    [BoxGroup("Tabs/Player/Abilities"), MinValue(0f), LabelText("Duration (0 = permanent)")]
    [SerializeField] private float _abilityDuration = 5f;

    [BoxGroup("Tabs/Player/Abilities"), ButtonGroup("Tabs/Player/Abilities/Buttons"), DisableInEditorMode]
    private void AddAbility()
    {
        PlayerAbilities abilities = Player?.PlayerAbilities;
        if (!Require(abilities, "PlayerAbilities") || !Require(_abilityItem as IInventoryItem, "item with an ability")) return;

        IInventoryItem item = (IInventoryItem)_abilityItem;
        if (_abilityDuration > 0f) abilities.Add(item, _abilityDuration);
        else abilities.Add(item);
    }

    [BoxGroup("Tabs/Player/Abilities"), ButtonGroup("Tabs/Player/Abilities/Buttons"), DisableInEditorMode]
    private void RemoveAbility()
    {
        PlayerAbilities abilities = Player?.PlayerAbilities;
        if (Require(abilities, "PlayerAbilities") && Require(_abilityItem as IInventoryItem, "item with an ability"))
            abilities.Remove((IInventoryItem)_abilityItem);
    }

    [BoxGroup("Tabs/Player/Stats"), ButtonGroup("Tabs/Player/Stats/Buttons"), DisableInEditorMode]
    private void ClearPlayerModifiers()
    {
        Stats stats = Player?.PlayerStats;
        if (Require(stats, "player Stats")) stats.ClearAllModifiers();
    }

    [BoxGroup("Tabs/Player/Stats"), ButtonGroup("Tabs/Player/Stats/Buttons"), DisableInEditorMode]
    private void ClearGunModifiers()
    {
        Stats stats = Player?.Gun != null ? Player.Gun.Stats : null;
        if (Require(stats, "gun Stats")) stats.ClearAllModifiers();
    }

    #endregion

    #region Dungeon

    [TabGroup("Tabs", "Dungeon")]
    [BoxGroup("Tabs/Dungeon/Level"), ButtonGroup("Tabs/Dungeon/Level/Buttons"), DisableInEditorMode]
    private void Regenerate() => Call(LevelGeneratorOrNull, "DEBUGRegenerate");

    [BoxGroup("Tabs/Dungeon/Level"), ButtonGroup("Tabs/Dungeon/Level/Buttons"), DisableInEditorMode]
    private void CompleteStartRoom() => Call(LevelGeneratorOrNull, "DEBUGCompleteStartRoom");

    [BoxGroup("Tabs/Dungeon/Current Room"), ButtonGroup("Tabs/Dungeon/Current Room/Buttons"), DisableInEditorMode]
    private void CompleteRoom()
    {
        if (Require(CurrentRoom, "current room")) CurrentRoom.OnComplete(true);
    }

    [BoxGroup("Tabs/Dungeon/Current Room"), ButtonGroup("Tabs/Dungeon/Current Room/Buttons"), DisableInEditorMode]
    private void SpawnChest()
    {
        if (Require(CurrentRoom, "current room")) CurrentRoom.SpawnChest();
    }

    [BoxGroup("Tabs/Dungeon/Current Room"), ButtonGroup("Tabs/Dungeon/Current Room/Buttons"), DisableInEditorMode]
    private void OpenNearestChest() => Call(Nearest<TreasureChest>(), "DEBUGOpen");

    [BoxGroup("Tabs/Dungeon/Current Room"), ButtonGroup("Tabs/Dungeon/Current Room/Buttons"), DisableInEditorMode]
    private void KillAllEnemies()
    {
        if (Require(WaveManager.HasInstance ? WaveManager.Instance : null, "WaveManager")) WaveManager.Instance.KillAll();
    }

    #endregion

    #region Enemies

    [TabGroup("Tabs", "Enemies")]
    [OnInspectorGUI, PropertyOrder(-1)]
    private void DrawSelectedEnemy()
    {
        EnemyBase enemy = SelectedEnemy;
        string label = enemy != null ? $"Selected enemy: {enemy.name}" : "Select an enemy in the Hierarchy or Scene view for the Selected Enemy buttons.";
        EditorGUILayout.HelpBox(label, MessageType.None);
    }

    [BoxGroup("Tabs/Enemies/All Enemies"), ButtonGroup("Tabs/Enemies/All Enemies/Buttons"), DisableInEditorMode]
    private void KillAll() => KillAllEnemies();

    [BoxGroup("Tabs/Enemies/All Enemies"), ButtonGroup("Tabs/Enemies/All Enemies/Buttons"), DisableInEditorMode]
    private void MakeAllAggressive()
    {
        foreach (EnemyBase enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            enemy.MakeAggressive();
        }
    }

    [BoxGroup("Tabs/Enemies/Selected Enemy"), MinValue(1), LabelText("Damage Amount")]
    [SerializeField] private int _enemyDamage = 25;

    [BoxGroup("Tabs/Enemies/Selected Enemy"), ButtonGroup("Tabs/Enemies/Selected Enemy/Buttons"), DisableInEditorMode]
    private void DamageSelected() => Call(SelectedEnemyComponent<DamageReceiver>(), "DebugDamage", _enemyDamage);

    [BoxGroup("Tabs/Enemies/Selected Enemy"), ButtonGroup("Tabs/Enemies/Selected Enemy/Buttons"), DisableInEditorMode]
    private void KillSelected()
    {
        Health health = SelectedEnemyComponent<Health>();
        if (Require(health, "selected enemy's Health"))
            Call(SelectedEnemyComponent<DamageReceiver>(), "DebugDamage", Mathf.Max(1, health.CurrentHealth));
    }

    [BoxGroup("Tabs/Enemies/Selected Enemy"), ButtonGroup("Tabs/Enemies/Selected Enemy/Buttons"), DisableInEditorMode]
    private void MakeSelectedAggressive()
    {
        if (Require(SelectedEnemy, "selected enemy")) SelectedEnemy.MakeAggressive();
    }

    [BoxGroup("Tabs/Enemies/Selected Enemy"), ButtonGroup("Tabs/Enemies/Selected Enemy/Buttons"), DisableInEditorMode]
    private void CheckAnimatorStates() => Call(SelectedEnemyComponent<EnemyAnimator>(), "CheckStates");

    [BoxGroup("Tabs/Enemies/Selected Enemy"), ButtonGroup("Tabs/Enemies/Selected Enemy/Buttons"), DisableInEditorMode]
    private void ClearSelectedModifiers()
    {
        Stats stats = SelectedEnemy != null ? SelectedEnemy.Stats : null;
        if (Require(stats, "selected enemy's Stats")) stats.ClearAllModifiers();
    }

    #endregion

    #region Data

    [TabGroup("Tabs", "Data")]
    [BoxGroup("Tabs/Data/Item Database"), ButtonGroup("Tabs/Data/Item Database/Buttons"), DisableInPlayMode]
    private void RefreshItemDatabase()
    {
        ItemDatabase database = FindItemDatabase();
        if (Require(database, "ItemDatabase asset") && !database.RefreshFromProject())
            Debug.Log("Debug Console: the ItemDatabase was already up to date.", database);
    }

    [BoxGroup("Tabs/Data/Item Database"), ButtonGroup("Tabs/Data/Item Database/Buttons"), DisableInPlayMode]
    private void RemoveEmptySlots() => Call(FindItemDatabase(), "RemoveEmptySlots");

    [BoxGroup("Tabs/Data/Item Database"), ButtonGroup("Tabs/Data/Item Database/Buttons")]
    private void SelectItemDatabase()
    {
        ItemDatabase database = FindItemDatabase();
        if (!Require(database, "ItemDatabase asset")) return;

        Selection.activeObject = database;
        EditorGUIUtility.PingObject(database);
    }

    #endregion

    private static GameManager GameManagerOrNull => GameManager.HasInstance ? GameManager.Instance : null;
    private static UIManager UIManagerOrNull => UIManager.HasInstance ? UIManager.Instance : null;
    private static SoundController SoundControllerOrNull => SoundController.HasInstance ? SoundController.Instance : null;
    private static LevelGenerator LevelGeneratorOrNull => LevelGenerator.HasInstance ? LevelGenerator.Instance : null;
    private static Room CurrentRoom => GameManagerOrNull != null ? GameManager.Instance.CurrentRoom : null;

    private static PlayerRoot Player
    {
        get
        {
            GameManager manager = GameManagerOrNull;
            return manager != null && manager.Player != null ? manager.Player.GetComponent<PlayerRoot>() : null;
        }
    }

    private static T PlayerComponent<T>() where T : Component
    {
        PlayerRoot player = Player;
        return player != null ? player.GetComponentInChildren<T>(true) : null;
    }

    private static EnemyBase SelectedEnemy =>
        Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<EnemyBase>() : null;

    private static T SelectedEnemyComponent<T>() where T : Component
    {
        EnemyBase enemy = SelectedEnemy;
        return enemy != null ? enemy.GetComponentInChildren<T>(true) : null;
    }

    private static T Nearest<T>() where T : Component
    {
        PlayerRoot player = Player;
        T[] all = FindObjectsByType<T>(FindObjectsSortMode.None);
        if (all.Length == 0) return null;
        if (player == null) return all[0];

        Vector3 origin = player.transform.position;
        return all.OrderBy(item => (item.transform.position - origin).sqrMagnitude).First();
    }

    private static ItemDatabase FindItemDatabase()
    {
        string guid = AssetDatabase.FindAssets("t:ItemDatabase").FirstOrDefault();
        return guid != null ? AssetDatabase.LoadAssetAtPath<ItemDatabase>(AssetDatabase.GUIDToAssetPath(guid)) : null;
    }

    private static bool IsInventoryItem(ScriptableObject item) => item == null || item is IInventoryItem;

    private static IEnumerable<string> GetUIStateNames()
    {
        Type stateType = typeof(UIManager).GetNestedType("UIStates", BindingFlags.NonPublic | BindingFlags.Public);
        return stateType != null ? Enum.GetNames(stateType) : Array.Empty<string>();
    }

    private static IEnumerable<string> GetSfxNames() => GetSoundNames("_sfxSounds");
    private static IEnumerable<string> GetUINames() => GetSoundNames("_uiSounds");
    private static IEnumerable<string> GetMusicNames() => GetSoundNames("_musicTracks");

    private static IEnumerable<string> GetSoundNames(string listField)
    {
        SoundController controller = SoundControllerOrNull;
        if (controller == null) return Array.Empty<string>();

        FieldInfo field = typeof(SoundController).GetField(listField, AnyInstance);
        if (field?.GetValue(controller) is not SoundController.Sound[] sounds) return Array.Empty<string>();

        return sounds.Where(sound => sound != null && !string.IsNullOrEmpty(sound.Name)).Select(sound => sound.Name);
    }

    private static bool Require(object target, string what)
    {
        if (target is UnityEngine.Object unityObject ? unityObject != null : target != null) return true;

        Debug.LogWarning($"Debug Console: no {what} found.");
        return false;
    }

    private static void Call(object target, string methodName, params object[] args)
    {
        if (!Require(target, methodName.Replace("DEBUG", "") + " target")) return;

        MethodInfo method = target.GetType().GetMethods(AnyInstance)
            .FirstOrDefault(m => m.Name == methodName && m.GetParameters().Length == args.Length);

        if (method == null)
        {
            Debug.LogWarning($"Debug Console: {target.GetType().Name} has no {methodName} with {args.Length} parameters. It may have been renamed.");
            return;
        }

        method.Invoke(target, args);
    }
}