using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EvilSanta.EditorTools
{
    /// <summary>
    /// Applies the Art Style Guide's "Project and URP asset" values (creepy indoor-night version)
    /// to every URP asset used by a quality level: Forward+, HDR, 25 m shadows in 2 cascades,
    /// shadowed additional lights for lamps and candles, tight SSAO for dark corners.
    /// Assets named Mobile/Low get the lighter Xbox Series S preset (render scale 0.75, MSAA 2x,
    /// 1024 shadows, smaller light shadow atlas, no SSAO).
    /// Uses serialized field names so it works even where URP has no public setter;
    /// anything it can't find is reported in the Console instead of failing silently.
    /// </summary>
    public static class StyleGuideRenderSettings
    {
        [MenuItem("Evil Santa/3. Apply Style Guide Render Settings", priority = 20)]
        public static void Apply()
        {
            var log = new StringBuilder("[Evil Santa] Style guide render settings\n");

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                log.AppendLine("  Color space -> Linear");
            }

            var assets = new HashSet<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset main) assets.Add(main);
            for (int i = 0; i < QualitySettings.names.Length; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset q) assets.Add(q);

            if (assets.Count == 0)
            {
                Debug.LogError("[Evil Santa] No URP asset found. Create the project from the Universal 3D template.");
                return;
            }

            foreach (var asset in assets)
            {
                string n = asset.name.ToLowerInvariant();
                bool low = n.Contains("mobile") || n.Contains("low") || n.Contains("switch") || n.Contains("series");
                ApplyTo(asset, low, log);
            }

            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        static void ApplyTo(UniversalRenderPipelineAsset asset, bool low, StringBuilder log)
        {
            log.AppendLine($"  {asset.name} ({(low ? "low / Series S preset" : "PC preset")})");
            var so = new SerializedObject(asset);

            SetBool(so, "m_SupportsHDR", true, log);
            SetInt(so, "m_MSAA", low ? 2 : 4, log);
            SetFloat(so, "m_RenderScale", low ? 0.75f : 1f, log);
            SetBool(so, "m_MainLightShadowsSupported", true, log);
            SetInt(so, "m_MainLightShadowmapResolution", low ? 1024 : 2048, log);
            SetFloat(so, "m_ShadowDistance", 25f, log); // rooms are small, camera is close
            SetInt(so, "m_ShadowCascadeCount", 2, log);
            SetFloat(so, "m_Cascade2Split", 0.25f, log);
            SetBool(so, "m_SoftShadowsSupported", true, log);
            SetInt(so, "m_SoftShadowQuality", 2, log, optional: true); // Medium
            SetInt(so, "m_AdditionalLightsRenderingMode", 1, log);     // Per Pixel
            SetInt(so, "m_AdditionalLightsPerObjectLimit", low ? 4 : 8, log);
            // Candles and lamps cast shadows. Keep at most 4 shadowed lights on screen (2 on Series S).
            SetBool(so, "m_AdditionalLightShadowsSupported", true, log);
            SetInt(so, "m_AdditionalLightsShadowmapResolution", low ? 1024 : 2048, log, optional: true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            // SSAO and the rendering path live on the renderer. SSAO's class is internal to URP, so match it by name.
            SerializedProperty list = so.FindProperty("m_RendererDataList");
            bool foundSsao = false;
            for (int i = 0; list != null && i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is not ScriptableRendererData data) continue;
                if (data is UniversalRendererData)
                {
                    var rso = new SerializedObject(data);
                    SerializedProperty mode = rso.FindProperty("m_RenderingMode");
                    if (mode != null)
                    {
                        mode.intValue = 2; // Forward+ (many small lamps and candles per room)
                        rso.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(data);
                        log.AppendLine($"    {data.name}: rendering path Forward+");
                    }
                    else log.AppendLine($"    ! {data.name}: m_RenderingMode not found. Set Rendering Path to Forward+ by hand.");
                }
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                {
                    if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                    foundSsao = true;
                    feature.SetActive(!low);
                    var fso = new SerializedObject(feature);
                    SetFloat(fso, "m_Settings.Intensity", 0.8f, log);
                    SetFloat(fso, "m_Settings.Radius", 0.15f, log);
                    SetFloat(fso, "m_Settings.DirectLightingStrength", 0.25f, log);
                    SetBool(fso, "m_Settings.Downsample", true, log, optional: true);
                    fso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feature);
                    EditorUtility.SetDirty(data);
                    log.AppendLine($"    SSAO on {data.name}: {(low ? "off" : "on, 0.8 / 0.15 / 0.25, downsampled")}");
                }
            }
            if (!foundSsao && !low)
                log.AppendLine("    ! No SSAO feature on this renderer. Add 'Screen Space Ambient Occlusion' to its Renderer Features by hand.");
        }

        static SerializedProperty Find(SerializedObject so, string path, StringBuilder log, bool optional)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p == null && !optional) log.AppendLine($"    ! {path} not found (URP version changed?). Set it by hand.");
            return p;
        }

        static void SetBool(SerializedObject so, string path, bool v, StringBuilder log, bool optional = false)
        { var p = Find(so, path, log, optional); if (p != null) p.boolValue = v; }

        static void SetInt(SerializedObject so, string path, int v, StringBuilder log, bool optional = false)
        { var p = Find(so, path, log, optional); if (p != null) p.intValue = v; }

        static void SetFloat(SerializedObject so, string path, float v, StringBuilder log, bool optional = false)
        { var p = Find(so, path, log, optional); if (p != null) p.floatValue = v; }
    }
}
