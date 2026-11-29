using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

public class ItemCreatorWindow : OdinEditorWindow
{
    public enum ItemKind
    {
        Consumable,
        Charm,
        Barrel,
        Magazine,
        Scope,
        Stock,
        Underbarrel
    }

    [Serializable]
    private class ModifierDraft
    {
        [ValueDropdown(nameof(GetStats)), Required] public StatDefinition Stat;
        [TableColumnWidth(110, false)] public ModifierOperation Operation;
        [TableColumnWidth(80, false)] public float Value;

        private static IEnumerable<ValueDropdownItem<StatDefinition>> GetStats() => StatOptions();
    }

    [MenuItem("Tools/Item Creator")]
    private static void Open()
    {
        GetWindow<ItemCreatorWindow>("Item Creator").Show();
    }

    [Title("Item Type")]
    [SerializeField, EnumToggleButtons, HideLabel, OnValueChanged(nameof(OnKindChanged))]
    private ItemKind _kind = ItemKind.Consumable;

    [SerializeField, FolderPath(RequireExistingPath = true), LabelText("Save In")]
    private string _folder;

    [Title("Shared Fields")]
    [SerializeField, LabelText("@IsGunPart ? \"Part Name\" : \"Display Name\""), Required]
    private string _displayName;

    [SerializeField, MultiLineProperty(3)]
    private string _description;

    [SerializeField, EnumToggleButtons]
    private ItemRarity _rarity = ItemRarity.Common;

    [SerializeField, AssetsOnly, PreviewField(64, ObjectFieldAlignment.Left)]
    private Sprite _icon;

    [SerializeField, AssetsOnly, ValidateInput(nameof(HasAbility), "This prefab has no ItemAbility component.")]
    [InfoBox("Optional. Only for items that do something a stat change can't.")]
    private GameObject _abilityPrefab;

    [Title("@_kind + \" Fields\"")]
    [SerializeField, ShowIf(nameof(IsCharm)), MinValue(0), SuffixLabel("crystals", true)]
    private int _price = 100;

    [SerializeField, ShowIf(nameof(IsConsumable)), MinValue(0), SuffixLabel("0 = rest of run", true)]
    private float _duration;

    [SerializeField, ShowIf(nameof(IsConsumable)), MinValue(0)]
    private int _instantHeal;

    [SerializeField, ShowIf(nameof(IsGunPart)), AssetsOnly, Required]
    private GameObject _partPrefab;

    [SerializeField, ShowIf(nameof(IsBarrel)), EnumToggleButtons]
    private FireMode _fireMode = FireMode.Semi;

    [SerializeField, ShowIf(nameof(IsBurstBarrel)), MinValue(1)]
    private int _burstCount = 3;

    [SerializeField, ShowIf(nameof(IsBurstBarrel)), MinValue(0.01f)]
    private float _burstDelay = 0.1f;

    [SerializeField, ShowIf(nameof(IsScope))]
    private float _zoom;

    [Title("Modifiers", "Permanent is turned on for every modifier.")]
    [SerializeField, TableList(AlwaysExpanded = true, ShowIndexLabels = false), HideLabel]
    private List<ModifierDraft> _modifiers = new();

    [Title("Options")]
    [SerializeField, LabelText("Rename Placeholders to PH_")]
    [InfoBox("Renames the icon and part prefab files to PH_ItemName. Write the original names in the item's row on Accepted Items.")]
    private bool _renamePlaceholders = true;

    [SerializeField, LabelText("@AddToGameLabel")]
    private bool _addToGame = true;

    [OnInspectorGUI, PropertyOrder(100)]
    private void DrawProblems()
    {
        foreach (string problem in Problems(true)) EditorGUILayout.HelpBox(problem, MessageType.Error);
        foreach (string problem in Problems(false)) EditorGUILayout.HelpBox(problem, MessageType.Warning);
    }

    [PropertyOrder(101), Button("Create Item", ButtonSizes.Large), GUIColor(0.55f, 0.9f, 0.55f), EnableIf(nameof(CanCreate))]
    private void CreateItem()
    {
        Type type = TypeFor(_kind);
        ScriptableObject item = CreateInstance(type);
        string path = AssetDatabase.GenerateUniqueAssetPath($"{_folder}/{_displayName.Trim()}.asset");
        AssetDatabase.CreateAsset(item, path);

        SerializedObject serialized = new SerializedObject(item);
        Set(serialized, IsGunPart ? "_partName" : "_displayName", p => p.stringValue = _displayName.Trim());
        Set(serialized, "_description", p => p.stringValue = _description ?? "");
        Set(serialized, "_icon", p => p.objectReferenceValue = _icon);
        Set(serialized, "_rarity", p => p.intValue = (int)_rarity);
        Set(serialized, "_abilityPrefab", p => p.objectReferenceValue = _abilityPrefab);

        if (IsCharm) Set(serialized, "_price", p => p.intValue = _price);
        if (IsConsumable)
        {
            Set(serialized, "_category", p => p.intValue = (int)ItemCategory.Consumable);
            Set(serialized, "_duration", p => p.floatValue = _duration);
            Set(serialized, "_instantHeal", p => p.intValue = _instantHeal);
        }

        if (IsGunPart) Set(serialized, "_partPrefab", p => p.objectReferenceValue = _partPrefab);
        if (IsBarrel)
        {
            Set(serialized, "_fireMode", p => p.intValue = (int)_fireMode);
            Set(serialized, "_burstCount", p => p.intValue = _burstCount);
            Set(serialized, "_burstDelay", p => p.floatValue = _burstDelay);
        }

        if (IsScope) Set(serialized, "_zoom", p => p.floatValue = _zoom);

        SerializedProperty modifiers = serialized.FindProperty("_modifiers");
        modifiers.ClearArray();
        foreach (ModifierDraft draft in _modifiers)
        {
            modifiers.InsertArrayElementAtIndex(modifiers.arraySize);
            SerializedProperty modifier = modifiers.GetArrayElementAtIndex(modifiers.arraySize - 1);
            modifier.FindPropertyRelative("_stat").objectReferenceValue = draft.Stat;
            modifier.FindPropertyRelative("_operation").intValue = (int)draft.Operation;
            modifier.FindPropertyRelative("_value").floatValue = draft.Value;
            modifier.FindPropertyRelative("_duration").floatValue = 0f;
            modifier.FindPropertyRelative("_permanent").boolValue = true;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(item);

        List<string> report = new() { $"Created {path}." };
        if (_renamePlaceholders)
        {
            RenamePlaceholder(_icon, report);
            RenamePlaceholder(_partPrefab, report);
        }

        if (_addToGame) AddToGame(item, report);

        Debug.Log("Item Creator: " + string.Join("\n", report), item);
        Selection.activeObject = item;
        EditorGUIUtility.PingObject(item);
        ResetForm();
    }

    [PropertyOrder(102), Button("Clear Form")]
    private void ResetForm()
    {
        _displayName = "";
        _description = "";
        _icon = null;
        _abilityPrefab = null;
        _partPrefab = null;
        _rarity = ItemRarity.Common;
        _price = 100;
        _duration = 0f;
        _instantHeal = 0;
        _fireMode = FireMode.Semi;
        _burstCount = 3;
        _burstDelay = 0.1f;
        _zoom = 0f;
        _modifiers = new List<ModifierDraft>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (string.IsNullOrEmpty(_folder)) _folder = DefaultFolder(TypeFor(_kind));
    }

    private bool IsCharm => _kind == ItemKind.Charm;
    private bool IsConsumable => _kind == ItemKind.Consumable;
    private bool IsGunPart => !IsCharm && !IsConsumable;
    private bool IsBarrel => _kind == ItemKind.Barrel;
    private bool IsBurstBarrel => IsBarrel && _fireMode == FireMode.Burst;
    private bool IsScope => _kind == ItemKind.Scope;
    private bool CanCreate => !Problems(true).Any();

    private string AddToGameLabel => _kind switch
    {
        ItemKind.Consumable => "Add to Treasure Chest",
        ItemKind.Charm => "Add to Shop Stock",
        _ => "Add to Room Completion Loot Pool"
    };

    private void OnKindChanged()
    {
        _folder = DefaultFolder(TypeFor(_kind));
    }

    private IEnumerable<string> Problems(bool errors)
    {
        if (errors)
        {
            if (string.IsNullOrWhiteSpace(_displayName)) yield return "Enter a name.";
            if (string.IsNullOrEmpty(_folder) || !AssetDatabase.IsValidFolder(_folder)) yield return "Pick a folder to save in.";
            if (IsGunPart && _partPrefab == null) yield return "Gun parts need a Part Prefab.";
            if (IsBarrel && _partPrefab != null && !HasChild(_partPrefab, "LeftHandGrip"))
                yield return "The barrel prefab needs a child named LeftHandGrip where the left hand holds it.";
            if (_abilityPrefab != null && !HasAbility(_abilityPrefab)) yield return "The ability prefab has no ItemAbility component.";
            if (_modifiers.Any(modifier => modifier.Stat == null)) yield return "Every modifier needs a stat.";
            yield break;
        }

        if (!string.IsNullOrWhiteSpace(_displayName) && AssetDatabase.FindAssets($"t:{TypeFor(_kind).Name} {_displayName.Trim()}")
                .Any(guid => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)) == _displayName.Trim()))
            yield return $"A {_kind} named {_displayName.Trim()} already exists.";
        if (string.IsNullOrWhiteSpace(_description)) yield return "No description yet.";
        if (_icon == null) yield return "No icon yet. The item slot shows an empty icon.";
        if (IsBarrel && _partPrefab != null && !HasChild(_partPrefab, "Muzzle"))
            yield return "The barrel prefab has no child named Muzzle. Bullets fire from the gun's origin.";
        if (_modifiers.Any(modifier => modifier.Operation == ModifierOperation.Multiply && Mathf.Approximately(modifier.Value, 0f)))
            yield return "A Multiply modifier with a value of 0 sets the stat to its minimum.";
        if (_modifiers.Count == 0 && _abilityPrefab == null) yield return "The item has no modifiers and no ability.";
    }

    private static Type TypeFor(ItemKind kind)
    {
        return kind switch
        {
            ItemKind.Charm => typeof(Charm),
            ItemKind.Barrel => typeof(GunBarrel),
            ItemKind.Magazine => typeof(GunMagazine),
            ItemKind.Scope => typeof(GunScope),
            ItemKind.Stock => typeof(GunStock),
            ItemKind.Underbarrel => typeof(GunUnderbarrel),
            _ => typeof(Consumable)
        };
    }

    private static string DefaultFolder(Type type)
    {
        string guid = AssetDatabase.FindAssets("t:" + type.Name)
            .FirstOrDefault(found => AssetDatabase.GetMainAssetTypeAtPath(AssetDatabase.GUIDToAssetPath(found)) == type);
        if (guid != null) return Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(guid))?.Replace('\\', '/');

        return AssetDatabase.IsValidFolder("Assets/_Project/Data/Items") ? "Assets/_Project/Data/Items" : "Assets";
    }

    private static IEnumerable<ValueDropdownItem<StatDefinition>> StatOptions()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:StatBlock"))
        {
            StatBlock block = AssetDatabase.LoadAssetAtPath<StatBlock>(AssetDatabase.GUIDToAssetPath(guid));
            if (block == null || block.Entries == null) continue;

            foreach (StatEntry entry in block.Entries.Where(entry => entry != null && entry.Stat != null))
            {
                string statName = string.IsNullOrEmpty(entry.Stat.DisplayName) ? entry.Stat.name : entry.Stat.DisplayName;
                yield return new ValueDropdownItem<StatDefinition>($"{block.name}/{statName} (base {entry.BaseValue})", entry.Stat);
            }
        }
    }

    private static bool HasChild(GameObject prefab, string childName) =>
        prefab.GetComponentsInChildren<Transform>(true).Any(child => child.name == childName);

    private static bool HasAbility(GameObject prefab) => prefab == null || prefab.GetComponentInChildren<ItemAbility>(true) != null;

    private static void Set(SerializedObject serialized, string field, Action<SerializedProperty> apply)
    {
        SerializedProperty property = serialized.FindProperty(field);
        if (property != null) apply(property);
        else Debug.LogWarning($"Item Creator: {serialized.targetObject.GetType().Name} has no field {field}. It may have been renamed.");
    }

    private void RenamePlaceholder(UnityEngine.Object asset, List<string> report)
    {
        if (asset == null) return;

        string path = AssetDatabase.GetAssetPath(asset);
        string original = Path.GetFileNameWithoutExtension(path);
        if (original.StartsWith("PH_")) return;

        if (asset is Sprite && AssetImporter.GetAtPath(path) is TextureImporter importer && importer.spriteImportMode != SpriteImportMode.Single)
        {
            report.Add($"Kept the icon name {original}, because it is part of a sprite sheet.");
            return;
        }

        string newName = "PH_" + Regex.Replace(_displayName, @"[^A-Za-z0-9]", "");
        string error = AssetDatabase.RenameAsset(path, newName);
        report.Add(string.IsNullOrEmpty(error)
            ? $"Renamed {original} to {newName}. Write {original} in the item's row on Accepted Items."
            : $"Couldn't rename {original}: {error}");
    }

    private void AddToGame(ScriptableObject item, List<string> report)
    {
        switch (_kind)
        {
            case ItemKind.Consumable:
                AppendToComponentList<TreasureChest>("_possibleConsumables", item, null, report);
                break;
            case ItemKind.Charm:
                AppendToComponentList<Shop>("_stock", item, null, report);
                break;
            default:
                string guid = AssetDatabase.FindAssets("t:RoomCompletionLootPool").FirstOrDefault();
                RoomCompletionLootPool pool = guid != null ? AssetDatabase.LoadAssetAtPath<RoomCompletionLootPool>(AssetDatabase.GUIDToAssetPath(guid)) : null;
                if (pool == null)
                {
                    report.Add("No Room Completion Loot Pool asset found. Add the part to it by hand.");
                    return;
                }

                AppendToList(pool, "_rewards", item, (int)Enum.Parse(typeof(RarityChance), _rarity.ToString()), report);
                break;
        }
    }

    private static void AppendToComponentList<T>(string field, ScriptableObject item, int? weight, List<string> report) where T : Component
    {
        T target = null;
        string folder = AssetDatabase.IsValidFolder("Assets/_Project") ? "Assets/_Project" : "Assets";
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            target = prefab != null ? prefab.GetComponentInChildren<T>(true) : null;
            if (target != null) break;
        }

        if (target == null)
        {
            target = FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (target != null && PrefabUtility.IsPartOfPrefabInstance(target))
                target = PrefabUtility.GetCorrespondingObjectFromOriginalSource(target);
        }

        if (target == null)
        {
            report.Add($"No {typeof(T).Name} found in a prefab or the open scene. Add the item to it by hand.");
            return;
        }

        AppendToList(target, field, item, weight, report);
    }

    private static void AppendToList(UnityEngine.Object target, string field, ScriptableObject item, int? weight, List<string> report)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty list = serialized.FindProperty(field);
        if (list == null || !list.isArray)
        {
            report.Add($"{target.name} has no list named {field}. Add the item by hand.");
            return;
        }

        list.InsertArrayElementAtIndex(list.arraySize);
        SerializedProperty entry = list.GetArrayElementAtIndex(list.arraySize - 1);
        if (weight.HasValue)
        {
            entry.FindPropertyRelative("_item").objectReferenceValue = item;
            entry.FindPropertyRelative("_weight").intValue = weight.Value;
        }
        else
        {
            entry.objectReferenceValue = item;
        }

        serialized.ApplyModifiedProperties();
        if (EditorUtility.IsPersistent(target)) AssetDatabase.SaveAssetIfDirty(target);

        string where = EditorUtility.IsPersistent(target) ? AssetDatabase.GetAssetPath(target) : $"{target.name} in the open scene. Save the scene";
        report.Add($"Added to {field} on {where}.");
    }
}