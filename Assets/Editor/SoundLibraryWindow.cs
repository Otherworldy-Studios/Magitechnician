using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

public class SoundLibraryWindow : OdinEditorWindow
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string FeedbacksGroup = "Feedbacks";

    private static readonly string[] SharedSettings =
    {
        "MinVolume", "MaxVolume", "MinPitch", "MaxPitch", "SpatialBlend", "PanStereo",
        "MinDistance", "MaxDistance", "RolloffMode", "DopplerLevel", "Spread"
    };

    private static readonly string[] GroupFilters = { "All", "SFX", "Music", "UI", FeedbacksGroup };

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
        public string Group;
        public string Owner;
        public UnityEngine.Object Target;
        public string DataPath;
        public string NamePath;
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
    private SoundEntry _selected;
    private string _filterSearch = "";
    private int _filterGroup;
    private Vector2 _listScroll;
    private bool _showAllSettings;
    private Dictionary<(string, string), int> _nameCounts = new();

    [TabGroup("Tabs", "All Sounds"), OnInspectorGUI]
    private void DrawAllSounds()
    {
        EditorGUILayout.BeginHorizontal();
        _filterSearch = EditorGUILayout.TextField(_filterSearch, EditorStyles.toolbarSearchField);
        _filterGroup = GUILayout.Toolbar(_filterGroup, GroupFilters, GUILayout.Width(330));
        if (GUILayout.Button("Rescan", GUILayout.Width(70))) Scan();
        EditorGUILayout.EndHorizontal();

        List<SoundEntry> shown = _entries.Where(Matches).ToList();
        _nameCounts = _entries.Where(entry => entry.Group != FeedbacksGroup)
            .GroupBy(entry => (entry.Group, NameOf(entry)))
            .ToDictionary(group => group.Key, group => group.Count());
        EditorGUILayout.LabelField($"{shown.Count} of {_entries.Count} sounds. Click a name to edit it.", EditorStyles.miniLabel);

        _listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Height(260));
        foreach (SoundEntry entry in shown) DrawRow(entry);
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Check All Shown")) shown.ForEach(entry => entry.Checked = true);
        if (GUILayout.Button("Uncheck All")) _entries.ForEach(entry => entry.Checked = false);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);
        if (_selected == null || _selected.Target == null)
        {
            EditorGUILayout.HelpBox("Select a sound in the list to edit its clips, volume, pitch, and spatial settings.", MessageType.Info);
            return;
        }

        DrawEditor(_selected);
    }

    private bool Matches(SoundEntry entry)
    {
        if (_filterGroup > 0 && entry.Group != GroupFilters[_filterGroup]) return false;
        if (string.IsNullOrWhiteSpace(_filterSearch)) return true;

        string text = $"{DisplayName(entry)} {entry.Owner} {ClipNames(entry)}";
        return text.IndexOf(_filterSearch, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void DrawRow(SoundEntry entry)
    {
        Color background = GUI.backgroundColor;
        if (entry == _selected) GUI.backgroundColor = new Color(0.45f, 0.7f, 1f);

        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        entry.Checked = EditorGUILayout.Toggle(entry.Checked, GUILayout.Width(16));
        EditorGUILayout.LabelField(entry.Group, EditorStyles.miniBoldLabel, GUILayout.Width(66));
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
        SerializedObject serialized = Serialized(entry.Target);
        serialized.Update();
        SerializedProperty Find(string field) => serialized.FindProperty($"{entry.DataPath}.{field}");

        SirenixEditorGUI.Title(DisplayName(entry), entry.Owner, TextAlignment.Left, true);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Play")) PlayEntry(entry);
        if (GUILayout.Button("Stop")) StopPreview();
        if (GUILayout.Button("Ping Owner")) EditorGUIUtility.PingObject(entry.Target);
        if (entry.Group != FeedbacksGroup && GUILayout.Button("Copy Code"))
        {
            string method = entry.Group == "Music" ? "PlayMusic" : entry.Group == "UI" ? "PlayUI" : "PlaySFX";
            EditorGUIUtility.systemCopyBuffer = $"SoundController.Instance.{method}(\"{DisplayName(entry)}\");";
        }

        EditorGUILayout.EndHorizontal();

        if (entry.NamePath != null)
        {
            SerializedProperty name = serialized.FindProperty(entry.NamePath);
            if (name != null) EditorGUILayout.PropertyField(name, new GUIContent(entry.Group == FeedbacksGroup ? "Label" : "Name"));
        }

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

        _showAllSettings = EditorGUILayout.Foldout(_showAllSettings, "All Feel Settings", true);
        if (_showAllSettings)
        {
            SerializedProperty all = serialized.FindProperty(entry.DataPath);
            if (all != null && entry.Group != FeedbacksGroup) EditorGUILayout.PropertyField(all, GUIContent.none, true);
            else if (all != null) DrawChildren(all);
        }

        if (serialized.ApplyModifiedProperties()) Repaint();

        int checkedCount = _entries.Count(other => other.Checked && other != entry);
        using (new EditorGUI.DisabledScope(checkedCount == 0))
        {
            if (GUILayout.Button($"Copy Volume, Pitch, and Spatial Settings to {checkedCount} Checked Sound(s)", GUILayout.Height(26)))
                CopySettingsToChecked(entry);
        }
    }

    private void CopySettingsToChecked(SoundEntry source)
    {
        SerializedObject from = Serialized(source.Target);
        foreach (SoundEntry target in _entries.Where(other => other.Checked && other != source))
        {
            SerializedObject to = Serialized(target.Target);
            to.Update();
            foreach (string field in SharedSettings)
            {
                SerializedProperty a = from.FindProperty($"{source.DataPath}.{field}");
                SerializedProperty b = to.FindProperty($"{target.DataPath}.{field}");
                if (a != null && b != null && a.propertyType == b.propertyType) b.boxedValue = a.boxedValue;
            }

            to.ApplyModifiedProperties();
        }

        Debug.Log($"Sound Library: copied the settings of {DisplayName(source)} to the checked sounds.");
    }

    private void Scan()
    {
        SoundEntry previous = _selected;
        _entries.Clear();
        _serialized.Clear();
        _selected = null;

        if (_controller != null)
        {
            SerializedObject serialized = Serialized(_controller);
            foreach (Track track in Enum.GetValues(typeof(Track)))
            {
                SerializedProperty list = serialized.FindProperty(ListField(track));
                if (list == null) continue;

                for (int i = 0; i < list.arraySize; i++)
                {
                    string element = list.GetArrayElementAtIndex(i).propertyPath;
                    _entries.Add(new SoundEntry
                    {
                        Group = track.ToString(),
                        Owner = "Sound Controller",
                        Target = _controller,
                        DataPath = element + "._soundData",
                        NamePath = element + "._name"
                    });
                }
            }
        }

        string folder = AssetDatabase.IsValidFolder("Assets/_Project") ? "Assets/_Project" : "Assets";
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null) continue;

            foreach (MMF_Player player in prefab.GetComponentsInChildren<MMF_Player>(true))
            {
                if (PrefabUtility.GetCorrespondingObjectFromSource(player) != null) continue;
                AddFeedbackSounds(player, $"{prefab.name} > {player.name}");
            }
        }

        foreach (MMF_Player player in FindObjectsByType<MMF_Player>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(player)) continue;
            AddFeedbackSounds(player, $"Scene {player.gameObject.scene.name} > {player.name}");
        }

        if (previous != null)
            _selected = _entries.FirstOrDefault(entry => entry.Target == previous.Target && entry.DataPath == previous.DataPath);
    }

    private void AddFeedbackSounds(MMF_Player player, string owner)
    {
        SerializedObject serialized = Serialized(player);
        SerializedProperty list = serialized.FindProperty("FeedbacksList");
        if (list == null) return;

        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty feedback = list.GetArrayElementAtIndex(i);
            if (feedback.propertyType != SerializedPropertyType.ManagedReference) continue;

            string typeName = feedback.managedReferenceFullTypename ?? "";
            if (!typeName.EndsWith("MMF_MMSoundManagerSound") && !typeName.EndsWith("MMF_Sound")) continue;

            _entries.Add(new SoundEntry
            {
                Group = FeedbacksGroup,
                Owner = owner,
                Target = player,
                DataPath = feedback.propertyPath,
                NamePath = feedback.propertyPath + ".Label"
            });
        }
    }

    private SerializedObject Serialized(UnityEngine.Object target)
    {
        if (!_serialized.TryGetValue(target, out SerializedObject serialized) || serialized.targetObject == null)
        {
            serialized = new SerializedObject(target);
            _serialized[target] = serialized;
        }

        return serialized;
    }

    private SerializedProperty Data(SoundEntry entry, string field)
    {
        if (entry.Target == null) return null;
        return Serialized(entry.Target).FindProperty($"{entry.DataPath}.{field}");
    }

    private string DisplayName(SoundEntry entry)
    {
        string name = NameOf(entry);
        if (string.IsNullOrWhiteSpace(name)) name = "(no name)";
        return entry.Group == FeedbacksGroup ? $"{name}  ({entry.Owner})" : name;
    }

    private string ClipNames(SoundEntry entry)
    {
        List<AudioClip> clips = ClipsOf(entry);
        if (clips.Count == 0) return "no clip";
        return clips.Count == 1 ? clips[0].name : $"{clips.Count} random clips";
    }

    private List<AudioClip> ClipsOf(SoundEntry entry)
    {
        List<AudioClip> clips = new();
        SerializedProperty random = Data(entry, "RandomSfx");
        if (random != null && random.isArray)
        {
            for (int i = 0; i < random.arraySize; i++)
            {
                if (random.GetArrayElementAtIndex(i).objectReferenceValue is AudioClip clip) clips.Add(clip);
            }
        }

        if (clips.Count == 0 && Data(entry, "Sfx")?.objectReferenceValue is AudioClip single) clips.Add(single);
        return clips;
    }

    private string ProblemOf(SoundEntry entry)
    {
        if (ClipsOf(entry).Count == 0) return "No clip";
        if (entry.Group == FeedbacksGroup) return null;

        string name = NameOf(entry);
        if (string.IsNullOrWhiteSpace(name)) return "No name";

        return _nameCounts.TryGetValue((entry.Group, name), out int count) && count > 1 ? "Duplicate name" : null;
    }

    private string NameOf(SoundEntry entry)
    {
        return entry.NamePath != null && entry.Target != null ? Serialized(entry.Target).FindProperty(entry.NamePath)?.stringValue : null;
    }

    private void PlayEntry(SoundEntry entry)
    {
        List<AudioClip> clips = ClipsOf(entry);
        if (clips.Count == 0) return;

        Vector2 volume = new(Data(entry, "MinVolume")?.floatValue ?? 1f, Data(entry, "MaxVolume")?.floatValue ?? 1f);
        Vector2 pitch = new(Data(entry, "MinPitch")?.floatValue ?? 1f, Data(entry, "MaxPitch")?.floatValue ?? 1f);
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

    private static void DrawChildren(SerializedProperty parent)
    {
        SerializedProperty child = parent.Copy();
        SerializedProperty end = parent.GetEndProperty();
        if (!child.NextVisible(true)) return;

        while (!SerializedProperty.EqualContents(child, end))
        {
            EditorGUILayout.PropertyField(child, true);
            if (!child.NextVisible(false)) break;
        }
    }

    #endregion

    #region Add Sounds

    [TabGroup("Tabs", "Add Sounds")]
    [SerializeField, EnumToggleButtons, LabelText("Add To"), OnValueChanged(nameof(Validate))]
    private Track _track = Track.SFX;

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

        SerializedObject serialized = Serialized(_controller);
        serialized.Update();
        SerializedProperty list = serialized.FindProperty(ListField(_track));
        foreach (NewSound sound in ready)
        {
            object entry = CreateSound(sound.Name, sound.Clip);
            if (entry == null) return;

            list.InsertArrayElementAtIndex(list.arraySize);
            SerializedProperty element = list.GetArrayElementAtIndex(list.arraySize - 1);
            element.boxedValue = entry;
            ApplySettings(element.FindPropertyRelative("_soundData"));
        }

        serialized.ApplyModifiedProperties();
        if (EditorUtility.IsPersistent(_controller)) AssetDatabase.SaveAssetIfDirty(_controller);

        Debug.Log($"Sound Library: added {ready.Count} sound(s) to {_track}.", _controller);
        _newSounds.RemoveAll(ready.Contains);
        Validate();
        Scan();
    }

    [ButtonGroup("Tabs/Add Sounds/Add"), Button(ButtonSizes.Large)]
    private void ClearNewSounds()
    {
        _newSounds.Clear();
    }

    private bool Is3D => _spatialBlend > 0f;

    private bool CanAdd => _controller != null && _newSounds.Any(sound => string.IsNullOrEmpty(sound.Problem));

    private void ApplySettings(SerializedProperty data)
    {
        if (data == null) return;

        void SetFloat(string field, float value)
        {
            SerializedProperty property = data.FindPropertyRelative(field);
            if (property != null) property.floatValue = value;
        }

        SetFloat("MinVolume", _volume.x);
        SetFloat("MaxVolume", _volume.y);
        SetFloat("MinPitch", _pitch.x);
        SetFloat("MaxPitch", _pitch.y);
        SetFloat("SpatialBlend", _spatialBlend);
        SetFloat("MinDistance", _minDistance);
        SetFloat("MaxDistance", _maxDistance);

        SerializedProperty rolloff = data.FindPropertyRelative("RolloffMode");
        if (rolloff != null) rolloff.intValue = (int)_rolloff;

        SerializedProperty loop = data.FindPropertyRelative("Loop");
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

    private static object CreateSound(string soundName, AudioClip clip)
    {
        Type soundType = typeof(SoundController.Sound);
        FieldInfo nameField = soundType.GetField("_name", AnyInstance);
        FieldInfo dataField = soundType.GetField("_soundData", AnyInstance);
        FieldInfo clipField = dataField?.FieldType.GetFields(AnyInstance).FirstOrDefault(field => field.FieldType == typeof(AudioClip));

        if (nameField == null || clipField == null)
        {
            Debug.LogError("Sound Library: SoundController.Sound no longer has _name and _soundData with an AudioClip field.");
            return null;
        }

        object sound = Activator.CreateInstance(soundType);
        object data = Activator.CreateInstance(dataField.FieldType);
        clipField.SetValue(data, clip);
        dataField.SetValue(sound, data);
        nameField.SetValue(sound, soundName.Trim());
        return sound;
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