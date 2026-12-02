using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace _Project.Scripts.EditorTools
{
    /// <summary>
    /// Converts Synty materials to FlatKit/Stylized Surface in place. Each material takes every setting from a template
    /// Flat Kit material, then gets back its own albedo texture, tiling, tint, cutout and, for glowing materials, its
    /// emission. Prefabs keep their links because the material assets themselves change.
    /// Open it from Tools > Magitechnician > Synty To Flat Kit.
    /// </summary>
    public class SyntyToFlatKitConverter : EditorWindow
    {
        private class SourceValues
        {
            public Texture Albedo;
            public Vector2 Tiling = Vector2.one;
            public Vector2 Offset = Vector2.zero;
            public Color Tint = Color.white;
            public Texture EmissionMap;
            public Color EmissionColor = Color.black;
            public bool Cutout;
            public float Cutoff = 0.5f;
        }

        private static readonly string[] AlbedoNames = { "_BaseMap", "_MainTex", "_Albedo_Map", "_AlbedoMap", "_Albedo", "_BaseColorMap", "_Diffuse", "_Texture" };
        private static readonly string[] TintNames = { "_BaseColor", "_Color", "_Albedo_Tint", "_AlbedoTint", "_Tint", "_ColorTint" };
        private static readonly string[] EmissionMapNames = { "_EmissionMap", "_Emission_Map", "_EmissiveMap", "_Emissive_Map" };
        private static readonly string[] EmissionColorNames = { "_EmissionColor", "_Emission_Color", "_EmissiveColor", "_Emissive_Color" };
        private static readonly Regex AlbedoLike = new Regex("albedo|base|main|diffuse|color", RegexOptions.IgnoreCase);
        private static readonly Regex NotAlbedo = new Regex("normal|bump|emiss|detail|mask|metal|occlusion|height|rough|smooth|spec", RegexOptions.IgnoreCase);

        [SerializeField] private Material _template;
        [SerializeField] private DefaultAsset _folder;
        [SerializeField] private bool _includeFlatKitMaterials = true;
        [SerializeField] private bool _skipTransparent = true;
        [SerializeField] private bool _dryRun;
        [SerializeField] private string _skipShaderNames = "Water, Particle, Skybox, Sprite, UI/, Hidden, Unlit, Lava, Liquid";
        [SerializeField] private string _skipMaterialNames = "Water, Lava, Liquid, Blob, Glass, Sky, FX_, Fire, Smoke, Portal";

        private readonly List<string> _converted = new List<string>();
        private readonly List<string> _skipped = new List<string>();
        private readonly List<string> _warnings = new List<string>();
        private Vector2 _scroll;

        [MenuItem("Tools/Magitechnician/Synty To Flat Kit")]
        private static void Open()
        {
            GetWindow<SyntyToFlatKitConverter>("Synty To Flat Kit");
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Template", EditorStyles.boldLabel);
            _template = (Material)EditorGUILayout.ObjectField(new GUIContent("Template Material", "A FlatKit/Stylized Surface material set up the way every converted material should look."), _template, typeof(Material), false);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            _folder = (DefaultAsset)EditorGUILayout.ObjectField(new GUIContent("Folder", "Every material in this folder and its subfolders."), _folder, typeof(DefaultAsset), false);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Options", EditorStyles.boldLabel);
            _includeFlatKitMaterials = EditorGUILayout.Toggle(new GUIContent("Redo Flat Kit Materials", "Also converts materials already on Flat Kit, such as ones switched by hand."), _includeFlatKitMaterials);
            _skipTransparent = EditorGUILayout.Toggle(new GUIContent("Skip Transparent", "Leaves materials in the transparent render queue alone."), _skipTransparent);
            _skipShaderNames = EditorGUILayout.TextField(new GUIContent("Skip Shaders Containing", "Comma-separated. Matched against the shader name."), _skipShaderNames);
            _skipMaterialNames = EditorGUILayout.TextField(new GUIContent("Skip Materials Containing", "Comma-separated. Matched against the material name."), _skipMaterialNames);
            _dryRun = EditorGUILayout.Toggle(new GUIContent("Dry Run", "Logs what would change without changing anything."), _dryRun);

            EditorGUILayout.Space();
            string error = TemplateError();
            if (error != null)
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            else
                EditorGUILayout.HelpBox("This changes the materials in place. Commit to version control first.", MessageType.Info);

            using (new EditorGUI.DisabledScope(error != null))
            {
                using (new EditorGUI.DisabledScope(_folder == null))
                {
                    if (GUILayout.Button("Convert Folder", GUILayout.Height(28)))
                        Convert(MaterialsInFolder());
                }

                if (GUILayout.Button("Convert Selected Materials", GUILayout.Height(28)))
                    Convert(Selection.GetFiltered<Material>(SelectionMode.Assets | SelectionMode.DeepAssets).ToList());
            }

            EditorGUILayout.EndScrollView();
        }

        private string TemplateError()
        {
            if (_template == null)
                return "Set a Template Material first.";

            if (_template.shader == null || _template.shader.name.IndexOf("FlatKit", StringComparison.OrdinalIgnoreCase) < 0)
                return "The Template Material has to use a FlatKit shader.";

            return null;
        }

        private List<Material> MaterialsInFolder()
        {
            string folderPath = AssetDatabase.GetAssetPath(_folder);
            return AssetDatabase.FindAssets("t:Material", new[] { folderPath })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(material => material != null)
                .ToList();
        }

        private void Convert(List<Material> materials)
        {
            _converted.Clear();
            _skipped.Clear();
            _warnings.Clear();

            materials = materials.Where(material => material != _template).Distinct().ToList();

            if (!_dryRun)
                Undo.RecordObjects(materials.Cast<UnityEngine.Object>().ToArray(), "Convert Synty To Flat Kit");

            try
            {
                for (int i = 0; i < materials.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Converting materials", materials[i].name, i / (float)Mathf.Max(1, materials.Count));
                    ConvertMaterial(materials[i]);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (!_dryRun)
                AssetDatabase.SaveAssets();

            string header = _dryRun ? "Synty To Flat Kit (dry run, nothing changed)" : "Synty To Flat Kit";
            Debug.Log($"{header}: {_converted.Count} converted, {_skipped.Count} skipped.\n\nConverted:\n{string.Join("\n", _converted)}\n\nSkipped:\n{string.Join("\n", _skipped)}");

            if (_warnings.Count > 0)
                Debug.LogWarning($"{header}: check these materials.\n{string.Join("\n", _warnings)}");
        }

        private void ConvertMaterial(Material material)
        {
            string skipReason = SkipReason(material);
            if (skipReason != null)
            {
                _skipped.Add($"{material.name}: {skipReason}");
                return;
            }

            SourceValues source = ReadSource(material);

            if (source.Albedo == null)
                _warnings.Add($"{material.name}: no albedo texture found, so it keeps only its tint color.");

            bool glows = source.EmissionMap != null;
            string summary = $"{material.name} ({material.shader.name})" + (glows ? ", emission on" : "") + (source.Cutout ? ", cutout" : "");

            if (_dryRun)
            {
                _converted.Add(summary);
                return;
            }

            material.shader = _template.shader;
            material.CopyPropertiesFromMaterial(_template);
            material.shaderKeywords = _template.shaderKeywords;
            material.renderQueue = _template.renderQueue;
            MaterialEditor.ApplyMaterialPropertyDrawers(material);

            ApplyAlbedo(material, source);
            ApplyTint(material, source.Tint);
            ApplyEmission(material, source, glows);

            if (source.Cutout)
                ApplyCutout(material, source.Cutoff);

            EditorUtility.SetDirty(material);
            _converted.Add(summary);
        }

        private string SkipReason(Material material)
        {
            if (material.shader == null)
                return "no shader";

            string shaderName = material.shader.name;

            if (!_includeFlatKitMaterials && shaderName.IndexOf("FlatKit", StringComparison.OrdinalIgnoreCase) >= 0)
                return "already on Flat Kit";

            if (shaderName.IndexOf("FlatKit", StringComparison.OrdinalIgnoreCase) >= 0 && shaderName != _template.shader.name)
                return $"uses another Flat Kit shader ({shaderName})";

            string shaderMatch = FirstMatch(shaderName, _skipShaderNames);
            if (shaderMatch != null)
                return $"shader name contains \"{shaderMatch}\"";

            string nameMatch = FirstMatch(material.name, _skipMaterialNames);
            if (nameMatch != null)
                return $"material name contains \"{nameMatch}\"";

            if (_skipTransparent && material.renderQueue > (int)RenderQueue.GeometryLast)
                return "transparent";

            if (AssetDatabase.IsSubAsset(material) || !AssetDatabase.GetAssetPath(material).EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                return "embedded in a model file, so it can't be edited";

            return null;
        }

        private static SourceValues ReadSource(Material material)
        {
            SourceValues source = new SourceValues();
            Shader shader = material.shader;

            string albedoName = FindFlagged(shader, ShaderPropertyFlags.MainTexture, ShaderPropertyType.Texture, material)
                                ?? FirstWithTexture(material, AlbedoNames)
                                ?? FindTextureByPattern(material);

            if (albedoName != null)
            {
                source.Albedo = material.GetTexture(albedoName);
                source.Tiling = material.GetTextureScale(albedoName);
                source.Offset = material.GetTextureOffset(albedoName);
            }

            string tintName = FindFlagged(shader, ShaderPropertyFlags.MainColor, ShaderPropertyType.Color, null)
                              ?? TintNames.FirstOrDefault(material.HasProperty);
            if (tintName != null)
                source.Tint = material.GetColor(tintName);

            string emissionMapName = FirstWithTexture(material, EmissionMapNames);
            if (emissionMapName != null)
                source.EmissionMap = material.GetTexture(emissionMapName);

            string emissionColorName = EmissionColorNames.FirstOrDefault(material.HasProperty);
            if (emissionColorName != null)
                source.EmissionColor = material.GetColor(emissionColorName);

            bool clipProperty = material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f;
            bool clipQueue = material.renderQueue >= (int)RenderQueue.AlphaTest && material.renderQueue <= (int)RenderQueue.GeometryLast;
            source.Cutout = material.IsKeywordEnabled("_ALPHATEST_ON") || clipProperty || clipQueue;

            if (material.HasProperty("_Cutoff"))
                source.Cutoff = material.GetFloat("_Cutoff");

            return source;
        }

        private void ApplyAlbedo(Material material, SourceValues source)
        {
            string albedoName = FindFlagged(material.shader, ShaderPropertyFlags.MainTexture, ShaderPropertyType.Texture, null)
                                ?? AlbedoNames.FirstOrDefault(material.HasProperty);

            if (albedoName == null)
            {
                _warnings.Add($"{material.name}: the Flat Kit shader has no albedo slot the tool could find.");
                return;
            }

            material.SetTexture(albedoName, source.Albedo);
            material.SetTextureScale(albedoName, source.Tiling);
            material.SetTextureOffset(albedoName, source.Offset);
        }

        /// <summary>Multiplies the template's lit and shaded colors by the Synty tint, so tinted materials stay tinted.</summary>
        private static void ApplyTint(Material material, Color tint)
        {
            string colorName = material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;
            if (colorName != null)
                material.SetColor(colorName, material.GetColor(colorName) * tint);

            if (material.HasProperty("_ColorDim"))
                material.SetColor("_ColorDim", material.GetColor("_ColorDim") * tint);
        }

        private void ApplyEmission(Material material, SourceValues source, bool glows)
        {
            string mapName = EmissionMapNames.FirstOrDefault(material.HasProperty);
            string colorName = EmissionColorNames.FirstOrDefault(material.HasProperty);

            if (!glows)
            {
                if (colorName != null)
                    material.SetColor(colorName, Color.black);

                material.DisableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                return;
            }

            if (mapName == null)
            {
                _warnings.Add($"{material.name}: glows in Synty, but the Flat Kit shader has no emission map slot the tool could find.");
                return;
            }

            material.SetTexture(mapName, source.EmissionMap);

            if (colorName != null)
            {
                Color color = source.EmissionColor.maxColorComponent > 0.001f ? source.EmissionColor : Color.white;
                material.SetColor(colorName, color);
            }

            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            _warnings.Add($"{material.name}: emission turned on. Check that it only glows where it should.");
        }

        private void ApplyCutout(Material material, float cutoff)
        {
            if (!material.HasProperty("_AlphaClip"))
            {
                _warnings.Add($"{material.name}: was a cutout in Synty, but the Flat Kit shader has no Alpha Clipping setting. Turn it on by hand.");
                return;
            }

            material.SetFloat("_AlphaClip", 1f);

            if (material.HasProperty("_Cutoff"))
                material.SetFloat("_Cutoff", cutoff);

            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }

        /// <summary>
        /// The property the shader marks as its main texture or main color. With a material given, only returns a
        /// texture property that has a texture assigned.
        /// </summary>
        private static string FindFlagged(Shader shader, ShaderPropertyFlags flag, ShaderPropertyType type, Material withTexture)
        {
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                if (shader.GetPropertyType(i) != type || (shader.GetPropertyFlags(i) & flag) == 0)
                    continue;

                string propertyName = shader.GetPropertyName(i);
                if (withTexture == null || withTexture.GetTexture(propertyName) != null)
                    return propertyName;
            }

            return null;
        }

        private static string FirstWithTexture(Material material, IEnumerable<string> names)
        {
            return names.FirstOrDefault(propertyName => material.HasProperty(propertyName) && material.GetTexture(propertyName) != null);
        }

        /// <summary>Falls back to any assigned texture whose property name looks like a color map.</summary>
        private static string FindTextureByPattern(Material material)
        {
            Shader shader = material.shader;
            string fallback = null;

            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                if (shader.GetPropertyType(i) != ShaderPropertyType.Texture)
                    continue;

                string propertyName = shader.GetPropertyName(i);
                if (material.GetTexture(propertyName) == null || NotAlbedo.IsMatch(propertyName))
                    continue;

                if (AlbedoLike.IsMatch(propertyName))
                    return propertyName;

                if (fallback == null)
                    fallback = propertyName;
            }

            return fallback;
        }

        private static string FirstMatch(string text, string commaSeparated)
        {
            foreach (string part in commaSeparated.Split(','))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0 && text.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                    return trimmed;
            }

            return null;
        }
    }
}