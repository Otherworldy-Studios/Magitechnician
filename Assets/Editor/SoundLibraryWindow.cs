using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

public class SoundLibraryWindow : OdinEditorWindow
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string[] SharedSettings =
    {
        "MinVolume", "MaxVolume", "MinPitch", "MaxPitch", "SpatialBlend", "PanStereo",
        "MinDistance", "MaxDistance", "RolloffMode", "DopplerLevel", "Spread"
    };

    private static readonly string[] TrackFilters = { "All", "SFX", "Music", "UI" };

    private static SoundLibraryWindow _open;
    private static AudioSource _preview;

    public enum Track
    {
        SFX,
        Music,
        UI
    }

    [Serializable]
    private class NewSound
    {
        [AssetsOnly, Required] public AudioClip Clip;
        [Required] public string Name;
        [DisplayAsString, GUIColor(1f, 0.55f, 0.55f)] public string Problem;

        [Button("Play"), TableColumnWidth(50, false)]
        private void Preview()
        {
            if (_open != null) PlayPreview(Clip, _open._volume, _open._pitch);
        }
    }

    private class SoundEntry
    {
        public Track Track;
        public int Index;
        public ScriptableObject Data;
        public bool Checked;
    }

    [MenuItem("Tools/Sound Library")]
    private static void Open()
    {
        GetWindow<SoundLibraryWindow>("Sound Library").Show();
    }

    [PropertyOrder(-10), Title("Sound Controller")]
    [SerializeField, Required, HideLabel, OnValueChanged(nameof(OnControllerChanged))]
    private SoundController _controller;

    #region All Sounds

    private readonly List<SoundEntry> _entries = new();
    private readonly Dictionary<UnityEngine.Object, SerializedObject> _serialized = new();
    private Dictionary<(Track, string), int> _nameCounts = new();
    private SoundEntry _selected;
    private string _filterSearch = "";
    private int _filterTrack;
    private Vector2 _listScroll;
    private bool _showAllSettings;

    [TabGroup("Tabs", "All Sounds"), OnInspectorGUI]
    private void DrawAllSounds()
    {
        if (_controller == null)
        {
            EditorGUILayout.HelpBox("Assign the Sound Controller at the top of the window.", MessageType.Info);
            return;
        }

        EditorGUILayout.BeginHorizontal();
        _filterSearch = EditorGUILayout.TextField(_filterSearch, EditorStyles.toolbarSearchField);
        _filterTrack = GUILayout.Toolbar(_filterTrack, TrackFilters, GUILayout.Width(260));
        if (GUILayout.Button("Rescan", GUILayout.Width(70))) Scan();
        EditorGUILayout.EndHorizontal();

        ControllerObject().Update();
        _nameCounts = _entries.GroupBy(entry => (entry.Track, NameOf(entry)))
            .ToDictionary(group => group.Key, group => group.Count());

        List<SoundEntry> shown = _entries.Where(Matches).ToList();
        EditorGUILayout.LabelField($"{shown.Count} of {_entries.Count} sounds. Click a name to edit it.", EditorStyles.miniLabel);

        _listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Height(260));
        foreach (SoundEntry entry in shown) DrawRow(entry);
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Check All Shown")) shown.ForEach(entry => entry.Checked = true);
        if (GUILayout.Button("Uncheck All")) _entries.ForEach(entry => entry.Checked = false);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);
        if (_selected == null)
        {
            EditorGUILayout.HelpBox("Select a sound in the list to edit its clips, volume, pitch, and spatial settings.", MessageType.Info);
            return;
        }

        DrawEditor(_selected);
    }

    private bool Matches(SoundEntry entry)
    {
        if (_filterTrack > 0 && entry.Track.ToString() != TrackFilters[_filterTrack]) return false;
        if (string.IsNullOrWhiteSpace(_filterSearch)) return true;

        string text = $"{NameOf(entry)} {ClipNames(entry)} {(entry.Data != null ? entry.Data.name : "")}";
        return text.IndexOf(_filterSearch, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void DrawRow(SoundEntry entry)
    {
        Color background = GUI.backgroundColor;
        if (entry == _selected) GUI.backgroundColor = new Color(0.45f, 0.7f, 1f);

        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        entry.Checked = EditorGUILayout.Toggle(entry.Checked, GUILayout.Width(16));
        EditorGUILayout.LabelField(entry.Track.ToString(), EditorStyles.miniBoldLabel, GUILayout.Width(44));
        if (GUILayout.Button(DisplayName(entry), EditorStyles.label, GUILayout.MinWidth(120))) Select(entry);
        EditorGUILayout.LabelField(ClipNames(entry), EditorStyles.miniLabel, GUILayout.MinWidth(120));

        string problem = ProblemOf(entry);
        if (!string.IsNullOrEmpty(problem))
        {
            Color content = GUI.contentColor;
            GUI.contentColor = new Color(1f, 0.55f, 0.55f);
            EditorGUILayout.LabelField(problem, EditorStyles.miniLabel, GUILayout.Width(110));
            GUI.contentColor = content;
        }

        if (GUILayout.Button("Play", EditorStyles.miniButton, GUILayout.Width(40))) PlayEntry(entry);
        EditorGUILayout.EndHorizontal();

        GUI.backgroundColor = background;
    }

    private void Select(SoundEntry entry)
    {
        _selected = entry;
        GUI.FocusControl(null);
    }

    private void DrawEditor(SoundEntry entry)
    {
        SerializedObject controller = ControllerObject();
        SerializedProperty element = Element(entry);
        if (element == null)
        {
            _selected = null;
            return;
        }

        SirenixEditorGUI.Title(DisplayName(entry), $"{entry.Track} track", TextAlignment.Left, true);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Play")) PlayEntry(entry);
        if (GUILayout.Button("Stop")) StopPreview();
        using (new EditorGUI.DisabledScope(entry.Data == null))
        {
            if (GUILayout.Button("Ping Sound Data")) EditorGUIUtility.PingObject(entry.Data);
        }

        if (GUILayout.Button("Copy Code"))
        {
            string method = entry.Track == Track.Music ? "PlayMusic" : entry.Track == Track.UI ? "PlayUI" : "PlaySFX";
            EditorGUIUtility.systemCopyBuffer = $"SoundController.Instance.{method}(\"{NameOf(entry)}\");";
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.PropertyField(element.FindPropertyRelative("_name"), new GUIContent("Name"));
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(element.FindPropertyRelative("_soundData"), new GUIContent("Sound Data"));
        bool dataChanged = EditorGUI.EndChangeCheck();

        if (controller.ApplyModifiedProperties() && dataChanged)
        {
            Scan();
            return;
        }

        if (entry.Data == null)
        {
            EditorGUILayout.HelpBox("This sound has no Sound Data, so it has no clip or settings.", MessageType.Warning);
            if (GUILayout.Button("Create Sound Data")) CreateMissingData(entry);
            return;
        }

        if (_entries.Any(other => other != entry && other.Data == entry.Data))
            EditorGUILayout.HelpBox("Other sounds use this Sound Data too. Changes here change them as well.", MessageType.Info);

        SerializedObject data = DataObject(entry);
        data.Update();
        SerializedProperty Find(string field) => data.FindProperty(field);

        SirenixEditorGUI.BeginBox("Clips");
        Field(Find("Sfx"), "Clip");
        Field(Find("RandomSfx"), "Random Clips", true);
        Field(Find("SequentialOrder"), "Play In Order");
        Field(Find("RandomUnique"), "No Repeats");
        EditorGUILayout.LabelField("When Random Clips has any clips, one of them plays and Clip is ignored.", EditorStyles.miniLabel);
        SirenixEditorGUI.EndBox();

        SirenixEditorGUI.BeginBox("Volume and Pitch");
        Range("Volume", Find("MinVolume"), Find("MaxVolume"), 0f, 2f);
        Range("Pitch", Find("MinPitch"), Find("MaxPitch"), 0.1f, 3f);
        EditorGUILayout.LabelField("Each play picks a random value between the two ends. Set both ends the same for no variation.", EditorStyles.miniLabel);
        SirenixEditorGUI.EndBox();

        SirenixEditorGUI.BeginBox("Spatial");
        Slider(Find("SpatialBlend"), "Spatial Blend (0 = 2D, 1 = 3D)", 0f, 1f);
        Slider(Find("PanStereo"), "Stereo Pan", -1f, 1f);
        Field(Find("MinDistance"), "Min Distance");
        Field(Find("MaxDistance"), "Max Distance");
        Field(Find("RolloffMode"), "Rolloff");
        Slider(Find("DopplerLevel"), "Doppler", 0f, 5f);
        IntSlider(Find("Spread"), "Spread", 0, 360);
        SirenixEditorGUI.EndBox();

        SirenixEditorGUI.BeginBox("Playback");
        Field(Find("Loop"), "Loop");
        Field(Find("DoNotPlayIfClipAlreadyPlaying"), "Don't Restart If Playing");
        Field(Find("MaximumConcurrentInstances"), "Max At Once (-1 = no limit)");
        SirenixEditorGUI.EndBox();

        _showAllSettings = EditorGUILayout.Foldout(_showAllSettings, "All Sound Data Settings", true);
        if (_showAllSettings) DrawAll(data);

        if (data.ApplyModifiedProperties()) Repaint();

        int checkedCount = _entries.Count(other => other.Checked && other.Data != null && other.Data != entry.Data);
        using (new EditorGUI.DisabledScope(checkedCount == 0))
        {
            if (GUILayout.Button($"Copy Volume, Pitch, and Spatial Settings to {checkedCount} Checked Sound(s)", GUILayout.Height(26)))
                CopySettingsToChecked(entry);
        }
    }

    private void CopySettingsToChecked(SoundEntry source)
    {
        SerializedObject from = DataObject(source);
        HashSet<ScriptableObject> done = new() { source.Data };

        foreach (SoundEntry target in _entries.Where(other => other.Checked && other.Data != null))
        {
            if (!done.Add(target.Data)) continue;

            SerializedObject to = DataObject(target);
            to.Update();
            foreach (string field in SharedSettings)
            {
                SerializedProperty a = from.FindProperty(field);
                SerializedProperty b = to.FindProperty(field);
                if (a != null && b != null && a.propertyType == b.propertyType) b.boxedValue = a.boxedValue;
            }

            to.ApplyModifiedProperties();
        }

        Debug.Log($"Sound Library: copied the settings of {NameOf(source)} to the checked sounds.");
    }

    private void CreateMissingData(SoundEntry entry)
    {
        ScriptableObject data = CreateDataAsset(NameOf(entry), null);
        if (data == null) return;

        SerializedObject controller = ControllerObject();
        controller.Update();
        Element(entry).FindPropertyRelative("_soundData").objectReferenceValue = data;
        controller.ApplyModifiedProperties();
        Scan();
    }

    private void Scan()
    {
        SoundEntry previous = _selected;
        _entries.Clear();
        _serialized.Clear();
        _selected = null;
        if (_controller == null) return;

        SerializedObject controller = ControllerObject();
        controller.Update();
        foreach (Track track in Enum.GetValues(typeof(Track)))
        {
            SerializedProperty list = controller.FindProperty(ListField(track));
            if (list == null) continue;

            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty data = list.GetArrayElementAtIndex(i).FindPropertyRelative("_soundData");
                _entries.Add(new SoundEntry
                {
                    Track = track,
                    Index = i,
                    Data = data?.objectReferenceValue as ScriptableObject
                });
            }
        }

        if (previous != null)
            _selected = _entries.FirstOrDefault(entry => entry.Track == previous.Track && entry.Index == previous.Index);
    }

    private SerializedObject ControllerObject() => Serialized(_controller);

    private SerializedObject DataObject(SoundEntry entry) => entry.Data != null ? Serialized(entry.Data) : null;

    private SerializedObject Serialized(UnityEngine.Object target)
    {
        if (!_serialized.TryGetValue(target, out SerializedObject serialized) || serialized.targetObject == null)
        {
            serialized = new SerializedObject(target);
            _serialized[target] = serialized;
        }

        return serialized;
    }

    private SerializedProperty Element(SoundEntry entry)
    {
        SerializedProperty list = ControllerObject().FindProperty(ListField(entry.Track));
        return list != null && entry.Index < list.arraySize ? list.GetArrayElementAtIndex(entry.Index) : null;
    }

    private string NameOf(SoundEntry entry) => Element(entry)?.FindPropertyRelative("_name")?.stringValue;

    private string DisplayName(SoundEntry entry)
    {
        string name = NameOf(entry);
        return string.IsNullOrWhiteSpace(name) ? "(no name)" : name;
    }

    private string ClipNames(SoundEntry entry)
    {
        if (entry.Data == null) return "no sound data";

        List<AudioClip> clips = ClipsOf(entry);
        if (clips.Count == 0) return "no clip";
        return clips.Count == 1 ? clips[0].name : $"{clips.Count} random clips";
    }

    private List<AudioClip> ClipsOf(SoundEntry entry)
    {
        List<AudioClip> clips = new();
        SerializedObject data = DataObject(entry);
        if (data == null) return clips;

        SerializedProperty random = data.FindProperty("RandomSfx");
        if (random != null && random.isArray)
        {
            for (int i = 0; i < random.arraySize; i++)
            {
                if (random.GetArrayElementAtIndex(i).objectReferenceValue is AudioClip clip) clips.Add(clip);
            }
        }

        if (clips.Count == 0 && data.FindProperty("Sfx")?.objectReferenceValue is AudioClip single) clips.Add(single);
        return clips;
    }

    private string ProblemOf(SoundEntry entry)
    {
        string name = NameOf(entry);
        if (string.IsNullOrWhiteSpace(name)) return "No name";
        if (entry.Data == null) return "No sound data";
        if (ClipsOf(entry).Count == 0) return "No clip";

        return _nameCounts.TryGetValue((entry.Track, name), out int count) && count > 1 ? "Duplicate name" : null;
    }

    private void PlayEntry(SoundEntry entry)
    {
        List<AudioClip> clips = ClipsOf(entry);
        if (clips.Count == 0) return;

        SerializedObject data = DataObject(entry);
        Vector2 volume = new(data.FindProperty("MinVolume")?.floatValue ?? 1f, data.FindProperty("MaxVolume")?.floatValue ?? 1f);
        Vector2 pitch = new(data.FindProperty("MinPitch")?.floatValue ?? 1f, data.FindProperty("MaxPitch")?.floatValue ?? 1f);
        PlayPreview(clips[UnityEngine.Random.Range(0, clips.Count)], volume, pitch);
    }

    private static void Field(SerializedProperty property, string label, bool children = false)
    {
        if (property != null) EditorGUILayout.PropertyField(property, new GUIContent(label), children);
    }

    private static void Slider(SerializedProperty property, string label, float min, float max)
    {
        if (property != null) EditorGUILayout.Slider(property, min, max, new GUIContent(label));
    }

    private static void IntSlider(SerializedProperty property, string label, int min, int max)
    {
        if (property != null && property.propertyType == SerializedPropertyType.Integer)
            EditorGUILayout.IntSlider(property, min, max, new GUIContent(label));
        else if (property != null) EditorGUILayout.Slider(property, min, max, new GUIContent(label));
    }

    private static void Range(string label, SerializedProperty min, SerializedProperty max, float lowest, float highest)
    {
        if (min == null || max == null) return;

        float low = min.floatValue;
        float high = max.floatValue;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PrefixLabel(label);
        low = EditorGUILayout.FloatField(low, GUILayout.Width(50));
        EditorGUILayout.MinMaxSlider(ref low, ref high, lowest, highest);
        high = EditorGUILayout.FloatField(high, GUILayout.Width(50));
        EditorGUILayout.EndHorizontal();

        min.floatValue = Mathf.Min(low, high);
        max.floatValue = Mathf.Max(low, high);
    }

    private static void DrawAll(SerializedObject serialized)
    {
        SerializedProperty property = serialized.GetIterator();
        if (!property.NextVisible(true)) return;

        do
        {
            if (property.propertyPath != "m_Script") EditorGUILayout.PropertyField(property, true);
        }
        while (property.NextVisible(false));
    }

    #endregion

    #region Add Sounds

    [TabGroup("Tabs", "Add Sounds")]
    [SerializeField, EnumToggleButtons, LabelText("Add To"), OnValueChanged(nameof(Validate))]
    private Track _track = Track.SFX;

    [TabGroup("Tabs", "Add Sounds")]
    [SerializeField, FolderPath(RequireExistingPath = true), LabelText("Save Sound Data In")]
    private string _dataFolder;

    [TabGroup("Tabs", "Add Sounds"), OnInspectorGUI]
    private void DrawDropArea()
    {
        GUIStyle style = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        Rect area = GUILayoutUtility.GetRect(0f, 56f, GUILayout.ExpandWidth(true));
        GUI.Box(area, "Drag audio clips or a folder of clips here", style);

        Event current = Event.current;
        if (!area.Contains(current.mousePosition)) return;
        if (current.type != EventType.DragUpdated && current.type != EventType.DragPerform) return;

        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
        if (current.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            foreach (AudioClip clip in ClipsFrom(DragAndDrop.objectReferences))
            {
                if (_newSounds.Any(sound => sound.Clip == clip)) continue;
                _newSounds.Add(new NewSound { Clip = clip, Name = NameFromClip(clip.name) });
            }

            Validate();
        }

        current.Use();
    }

    [TabGroup("Tabs", "Add Sounds")]
    [SerializeField, TableList(AlwaysExpanded = true, ShowIndexLabels = false), LabelText("New Sounds"), OnValueChanged(nameof(Validate), true)]
    private List<NewSound> _newSounds = new();

    [TabGroup("Tabs", "Add Sounds"), BoxGroup("Tabs/Add Sounds/Settings", LabelText = "Settings for the New Sounds")]
    [SerializeField, MinMaxSlider(0f, 2f, true)]
    private Vector2 _volume = Vector2.one;

    [BoxGroup("Tabs/Add Sounds/Settings")]
    [SerializeField, MinMaxSlider(0.1f, 3f, true)]
    private Vector2 _pitch = Vector2.one;

    [BoxGroup("Tabs/Add Sounds/Settings")]
    [SerializeField, Range(0f, 1f), LabelText("Spatial Blend (0 = 2D, 1 = 3D)")]
    private float _spatialBlend;

    [BoxGroup("Tabs/Add Sounds/Settings"), ShowIf(nameof(Is3D))]
    [SerializeField, MinValue(0f)]
    private float _minDistance = 1f;

    [BoxGroup("Tabs/Add Sounds/Settings"), ShowIf(nameof(Is3D))]
    [SerializeField, MinValue(0f)]
    private float _maxDistance = 500f;

    [BoxGroup("Tabs/Add Sounds/Settings"), ShowIf(nameof(Is3D))]
    [SerializeField]
    private AudioRolloffMode _rolloff = AudioRolloffMode.Logarithmic;

    [BoxGroup("Tabs/Add Sounds/Settings")]
    [SerializeField]
    private bool _loop;

    [BoxGroup("Tabs/Add Sounds/Settings"), ButtonGroup("Tabs/Add Sounds/Settings/Presets"), Button("2D Preset (UI and Music)")]
    private void Preset2D()
    {
        _spatialBlend = 0f;
    }

    [ButtonGroup("Tabs/Add Sounds/Settings/Presets"), Button("3D Preset (Sounds in the World)")]
    private void Preset3D()
    {
        _spatialBlend = 1f;
        _minDistance = 2f;
        _maxDistance = 40f;
        _rolloff = AudioRolloffMode.Logarithmic;
    }

    [ButtonGroup("Tabs/Add Sounds/Settings/Presets"), Button("Slight Variation")]
    private void PresetVariation()
    {
        _volume = new Vector2(0.9f, 1f);
        _pitch = new Vector2(0.95f, 1.05f);
    }

    [TabGroup("Tabs", "Add Sounds"), ButtonGroup("Tabs/Add Sounds/Add")]
    [Button("Add To Sound Controller", ButtonSizes.Large), GUIColor(0.55f, 0.9f, 0.55f), EnableIf(nameof(CanAdd))]
    private void AddSounds()
    {
        Validate();
        List<NewSound> ready = _newSounds.Where(sound => string.IsNullOrEmpty(sound.Problem)).ToList();

        SerializedObject controller = ControllerObject();
        controller.Update();
        SerializedProperty list = controller.FindProperty(ListField(_track));
        List<NewSound> added = new();

        foreach (NewSound sound in ready)
        {
            ScriptableObject data = CreateDataAsset(sound.Name, sound.Clip);
            if (data == null) break;

            list.InsertArrayElementAtIndex(list.arraySize);
            SerializedProperty element = list.GetArrayElementAtIndex(list.arraySize - 1);
            element.FindPropertyRelative("_name").stringValue = sound.Name.Trim();
            element.FindPropertyRelative("_soundData").objectReferenceValue = data;
            added.Add(sound);
        }

        controller.ApplyModifiedProperties();
        if (EditorUtility.IsPersistent(_controller)) AssetDatabase.SaveAssetIfDirty(_controller);

        Debug.Log($"Sound Library: added {added.Count} sound(s) to {_track}.", _controller);
        _newSounds.RemoveAll(added.Contains);
        Validate();
        Scan();
    }

    [ButtonGroup("Tabs/Add Sounds/Add"), Button(ButtonSizes.Large)]
    private void ClearNewSounds()
    {
        _newSounds.Clear();
    }

    private bool Is3D => _spatialBlend > 0f;

    private bool CanAdd => _controller != null && AssetDatabase.IsValidFolder(_dataFolder) &&
                           _newSounds.Any(sound => string.IsNullOrEmpty(sound.Problem));

    private static Type DataType => typeof(SoundController.Sound).GetField("_soundData", AnyInstance)?.FieldType;

    private ScriptableObject CreateDataAsset(string soundName, AudioClip clip)
    {
        if (DataType == null || !typeof(ScriptableObject).IsAssignableFrom(DataType))
        {
            Debug.LogError("Sound Library: SoundController.Sound._soundData is no longer a ScriptableObject field.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(_dataFolder))
        {
            Debug.LogWarning("Sound Library: pick a folder for the Sound Data on the Add Sounds tab.");
            return null;
        }

        ScriptableObject data = CreateInstance(DataType);
        string fileName = Regex.Replace(string.IsNullOrWhiteSpace(soundName) ? "Sound" : soundName.Trim(), @"[^\w\- ]", "");
        AssetDatabase.CreateAsset(data, AssetDatabase.GenerateUniqueAssetPath($"{_dataFolder}/SD_{fileName}.asset"));

        SerializedObject serialized = new SerializedObject(data);
        SerializedProperty clipProperty = serialized.FindProperty("Sfx");
        if (clipProperty != null) clipProperty.objectReferenceValue = clip;
        ApplySettings(serialized);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(data);
        return data;
    }

    private void ApplySettings(SerializedObject data)
    {
        void SetFloat(string field, float value)
        {
            SerializedProperty property = data.FindProperty(field);
            if (property != null) property.floatValue = value;
        }

        SetFloat("MinVolume", _volume.x);
        SetFloat("MaxVolume", _volume.y);
        SetFloat("MinPitch", _pitch.x);
        SetFloat("MaxPitch", _pitch.y);
        SetFloat("SpatialBlend", _spatialBlend);
        SetFloat("MinDistance", _minDistance);
        SetFloat("MaxDistance", _maxDistance);

        SerializedProperty rolloff = data.FindProperty("RolloffMode");
        if (rolloff != null) rolloff.intValue = (int)_rolloff;

        SerializedProperty loop = data.FindProperty("Loop");
        if (loop != null) loop.boolValue = _loop;
    }

    private void Validate()
    {
        HashSet<string> existing = new();
        if (_controller != null)
        {
            FieldInfo field = typeof(SoundController).GetField(ListField(_track), AnyInstance);
            if (field?.GetValue(_controller) is SoundController.Sound[] sounds)
                existing.UnionWith(sounds.Where(sound => sound != null && !string.IsNullOrEmpty(sound.Name)).Select(sound => sound.Name));
        }

        foreach (NewSound sound in _newSounds)
        {
            if (sound.Clip == null) sound.Problem = "No clip";
            else if (string.IsNullOrWhiteSpace(sound.Name)) sound.Problem = "No name";
            else if (existing.Contains(sound.Name)) sound.Problem = $"{_track} already has this name";
            else if (_newSounds.Count(other => other.Name == sound.Name) > 1) sound.Problem = "Name used twice in this list";
            else sound.Problem = "";
        }
    }

    #endregion

    protected override void OnEnable()
    {
        base.OnEnable();
        _open = this;
        if (string.IsNullOrEmpty(_dataFolder)) _dataFolder = DefaultDataFolder();
        if (_controller == null) FindController();
        else Scan();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        AssetDatabase.SaveAssets();
        if (_preview != null) DestroyImmediate(_preview.gameObject);
    }

    private void OnLostFocus()
    {
        AssetDatabase.SaveAssets();
    }

    private void OnControllerChanged()
    {
        if (_controller != null && PrefabUtility.IsPartOfPrefabInstance(_controller))
            _controller = PrefabUtility.GetCorrespondingObjectFromOriginalSource(_controller);

        Scan();
        Validate();
    }

    private void FindController()
    {
        string folder = AssetDatabase.IsValidFolder("Assets/_Project") ? "Assets/_Project" : "Assets";
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            SoundController found = prefab != null ? prefab.GetComponentInChildren<SoundController>(true) : null;
            if (found == null) continue;

            _controller = found;
            break;
        }

        if (_controller == null) _controller = FindFirstObjectByType<SoundController>(FindObjectsInactive.Include);
        OnControllerChanged();
    }

    private static string DefaultDataFolder()
    {
        if (DataType != null)
        {
            string guid = AssetDatabase.FindAssets("t:" + DataType.Name).FirstOrDefault();
            if (guid != null) return Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(guid))?.Replace('\\', '/');
        }

        return AssetDatabase.IsValidFolder("Assets/_Project/Audio") ? "Assets/_Project/Audio" : "Assets";
    }

    private static void PlayPreview(AudioClip clip, Vector2 volume, Vector2 pitch)
    {
        if (clip == null) return;

        if (_preview == null)
        {
            GameObject holder = EditorUtility.CreateGameObjectWithHideFlags("Sound Library Preview", HideFlags.HideAndDontSave, typeof(AudioSource));
            _preview = holder.GetComponent<AudioSource>();
            _preview.playOnAwake = false;
            _preview.spatialBlend = 0f;
        }

        _preview.Stop();
        _preview.clip = clip;
        _preview.volume = Mathf.Clamp01(UnityEngine.Random.Range(volume.x, volume.y));
        _preview.pitch = UnityEngine.Random.Range(pitch.x, pitch.y);
        _preview.Play();
    }

    private static void StopPreview()
    {
        if (_preview != null) _preview.Stop();
    }

    private static string ListField(Track track)
    {
        return track switch
        {
            Track.Music => "_musicTracks",
            Track.UI => "_uiSounds",
            _ => "_sfxSounds"
        };
    }

    private static IEnumerable<AudioClip> ClipsFrom(IEnumerable<UnityEngine.Object> dropped)
    {
        foreach (UnityEngine.Object item in dropped)
        {
            if (item is AudioClip clip)
            {
                yield return clip;
                continue;
            }

            string path = AssetDatabase.GetAssetPath(item);
            if (!AssetDatabase.IsValidFolder(path)) continue;

            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { path }))
            {
                yield return AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
            }
        }
    }

    private static string NameFromClip(string clipName)
    {
        string name = Regex.Replace(clipName, @"^(sfx|music|mus|ui|snd)[_\-\s]+", "", RegexOptions.IgnoreCase);
        name = Regex.Replace(name, @"(?<=[a-z])(?=[A-Z])", " ");
        name = Regex.Replace(name, @"[_\-\s]+", " ").Trim();
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
    }
}