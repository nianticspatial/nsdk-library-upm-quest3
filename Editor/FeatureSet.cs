// Copyright 2022-2026 Niantic Spatial.

using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.XR.OpenXR.Features.Meta;
#endif // UNITY_EDITOR

namespace NianticSpatial.Nsdk.MetaQuest.Editor
{
#if UNITY_EDITOR
    [OpenXRFeatureSet(
        FeatureIds = new[]
        {
            NsdkIntegrationFeature.FeatureID, NsdkARCameraFeature.FeatureId
        },
        DefaultFeatureIds = new[]
        {
            NsdkIntegrationFeature.FeatureID, NsdkARCameraFeature.FeatureId
        },
        RequiredFeatureIds = new[] { NsdkIntegrationFeature.FeatureID, MetaQuestFeature.featureId },
        UiName = "NSDK support for Meta Quest",
        Description = "Features to use NSDK functionality on the Meta Quest.",
        FeatureSetId = Constants.NsdkFeatureSetId,
        SupportedBuildTargets = new[] { BuildTargetGroup.Android }
    )]
    internal class NsdkMetaOpenXrFeatureSet { }

    internal static class Constants
    {
        public const string MetaFeatureSetId = "com.unity.openxr.featureset.meta";
        public const string NsdkFeatureSetId = "com.nianticspatial.nsdk.featureset.meta";
    }

    internal static class MenuItems
    {
        [MenuItem("NSDK/Run Setup For Meta")]
        private static void SetupMeta()
        {
            // Build and player settings
            BuildSymbolsUtils.Add("NIANTICSPATIAL_NSDK_META_ENABLED");
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] {GraphicsDeviceType.Vulkan});

            // Enable the Meta feature group
            var featureSet = OpenXRFeatureSetManager.GetFeatureSetWithId(BuildTargetGroup.Android, Constants.MetaFeatureSetId);
            if (featureSet != null)
            {
                featureSet.isEnabled = true;
            }
            else
            {
                Debug.LogError($"FeatureSet {Constants.MetaFeatureSetId} not found.");
            }

            // Enable NSDK feature group
            var featureGroup = OpenXRFeatureSetManager.GetFeatureSetWithId(BuildTargetGroup.Android, Constants.NsdkFeatureSetId);
            if (featureGroup != null)
            {
                featureGroup.isEnabled = true;
            }
            else
            {
                Debug.LogError($"FeatureSet {Constants.NsdkFeatureSetId} not found.");
            }

            // Check individual features for android
            var oxrSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);

            // Check for Meta Quest support
            var metaXrSettings = oxrSettings.GetFeature<MetaQuestFeature>();
            if (metaXrSettings != null)
            {
                metaXrSettings.enabled = true;
            }
            else
            {
                Debug.LogError("Couldn't find MetaQuestFeature in OpenXR settings");
            }

            // Check for NSDK integration
            var integration = oxrSettings.GetFeature<NsdkIntegrationFeature>();
            if (integration != null)
            {
                integration.enabled = true;
            }
            else
            {
                Debug.LogError("Couldn't find NsdkIntegrationFeature in OpenXR settings");
            }

            // Disable the default camera feature for Meta
            var metaCamera = oxrSettings.GetFeature<ARCameraFeature>();
            if (metaCamera != null)
            {
                metaCamera.enabled = false;
            }

            // Enable the NSDK camera feature for Meta
            var lsCamera = oxrSettings.GetFeature<NsdkARCameraFeature>();
            if (lsCamera != null)
            {
                lsCamera.enabled = true;
            }
            else
            {
                Debug.LogError("Couldn't find NsdkARCameraFeature in OpenXR settings");
            }

            // Check individual features
            var features = FeatureHelpers.GetFeaturesWithIdsForBuildTarget(BuildTargetGroup.Android, featureSet.featureIds);
            foreach (var feature in features)
            {
                // Enable everything except the ARCameraFeature
                var isFeatureReplaced = feature is ARCameraFeature;
                var isFeatureCompatible = feature is not BoundaryVisibilityFeature;
                feature.enabled = !isFeatureReplaced && isFeatureCompatible;
            }

            // Add the NSDK semantics overlay to the always included shaders
            AddAlwaysIncludedShader(FindShaderAsset("UnpackDepth"));
            AddAlwaysIncludedShader(FindShaderAsset("OcclusionMeshStereo"));
            AddAlwaysIncludedShader(FindShaderAsset("LightshipSceneSegmentationOverlay", local: false));
        }

        private static void AddAlwaysIncludedShader(Shader shader)
        {
            if (shader == null)
            {
                return;
            }

            // Get the Graphics Settings asset
            var graphicsSettingsObj = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettingsObj == null)
            {
                Debug.LogError("GraphicsSettings.asset not found!");
                return;
            }

            // Use SerializedObject to access alwaysIncludedShaders
            var so = new SerializedObject(graphicsSettingsObj);
            var shadersProp = so.FindProperty("m_AlwaysIncludedShaders");

            // Check if the shader is already in the list
            bool alreadyIncluded = false;
            for (int i = 0; i < shadersProp.arraySize; i++)
            {
                var prop = shadersProp.GetArrayElementAtIndex(i);
                if (prop.objectReferenceValue == shader)
                {
                    alreadyIncluded = true;
                    break;
                }
            }

            if (!alreadyIncluded)
            {
                int newIndex = shadersProp.arraySize;
                shadersProp.InsertArrayElementAtIndex(newIndex);
                shadersProp.GetArrayElementAtIndex(newIndex).objectReferenceValue = shader;
                so.ApplyModifiedProperties();
                Debug.Log($"Shader '{shader.name}' added to Always Included Shaders.");
            }
        }

        private static Shader FindShaderAsset(string fileName, bool local = true)
        {
            // Search for all shaders in the package
            var root = new[]{"Packages/com.nianticspatial.nsdk.metaquest/Assets/Shaders/"};
            string[] guids = local
                ? AssetDatabase.FindAssets("t:Shader " + fileName, root)
                : AssetDatabase.FindAssets("t:Shader " + fileName);
            if (guids.Length == 0)
            {
                return null;
            }

            // Find the first shader with an exact name match (or use the first result)
            Shader foundShader = null;
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader != null)
                {
                    foundShader = shader;
                    break;
                }
            }

            return foundShader;
        }

        private static class BuildSymbolsUtils
        {
            public static void Add(string define)
            {
                // Get a set of existing defines
                string definesString = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
                var allDefines = new HashSet<string>(definesString.Split(';'));

                // Add the new define if it doesn't already exist
                if (allDefines.Add(define))
                {
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, string.Join(";", allDefines));
                }
            }

            public static void Remove(string define)
            {
                // Get a set of existing defines
                string definesString = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
                var allDefines = new HashSet<string>(definesString.Split(';'));

                // Remove the define if it exists
                if (allDefines.Remove(define))
                {
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, string.Join(";", allDefines));
                }
            }
        }
    }
#endif // UNITY_EDITOR
}
