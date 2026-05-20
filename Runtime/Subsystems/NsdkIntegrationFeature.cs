// Copyright 2022-2026 Niantic Spatial.

using System.Collections.Generic;
using System.Linq;
using NianticSpatial.NSDK.AR;
using NianticSpatial.NSDK.AR.Core;
using NianticSpatial.NSDK.AR.Loader;
using NianticSpatial.NSDK.AR.Subsystems.Meshing;
using NianticSpatial.NSDK.AR.Utilities.Logging;
using NianticSpatial.NSDK.AR.XRSubsystems;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR.Features;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

namespace NianticSpatial.Nsdk.MetaQuest
{
#if UNITY_EDITOR
    [OpenXRFeature(
        UiName = "NSDK Meta Features Integration",
        BuildTargetGroups = new[] {BuildTargetGroup.Android},
        Company = "Niantic Spatial Inc.",
        Desc = "Necessary to deploy a NSDK app to a Meta Quest",
        Version = "3.14.0",
        Required = false,
        Priority = -1,
        Category = FeatureCategory.Feature,
        FeatureId = FeatureID,
        OpenxrExtensionStrings = ""
    )]
#endif

    public sealed class NsdkIntegrationFeature : OpenXRFeature, INsdkInternalLoaderSupport
    {
        public const string FeatureID = "com.nianticspatial.nsdk.features.meta.integration";
        private NsdkLoaderHelper _nsdkLoaderHelper;
        private readonly List<INsdkExternalLoader> _externalLoaders = new();

        protected override void OnSubsystemCreate()
        {
            // Create the native subsystem loader
            NativeLoaderHelper nativeLoader = new MetaNativeLoaderHelper(this);

            // Create the playback loader helper if playback is enabled
            PlaybackLoaderHelper playbackLoader =
                NsdkSettingsHelper.ActiveSettings.UsePlayback ? new PlaybackLoaderHelper() : null;

            _nsdkLoaderHelper = new NsdkLoaderHelper(nativeLoader, playbackLoader);
            if (!_nsdkLoaderHelper.Initialize(this))
            {
                Log.Error("Could not initialize NSDK Meta support");
            }
        }

        public void AddExternalLoader(INsdkExternalLoader loader) => _externalLoaders.Add(loader);

        public new void CreateSubsystem<TDescriptor, TSubsystem>(List<TDescriptor> descriptors, string id)
            where TDescriptor : ISubsystemDescriptor where TSubsystem : ISubsystem =>
            base.CreateSubsystem<TDescriptor, TSubsystem>(descriptors, id);

        public new void DestroySubsystem<T>() where T : class, ISubsystem => base.DestroySubsystem<T>();

        public T GetLoadedSubsystem<T>() where T : class, ISubsystem
        {
            var xrLoader = XRGeneralSettings.Instance.Manager.activeLoaders.FirstOrDefault();
            if (xrLoader == null)
            {
                Log.Error("Could not find XRLoader");
                return null;
            }

            return xrLoader.GetLoadedSubsystem<T>();
        }

        public bool InitializeWithNsdkHelper(NsdkLoaderHelper nsdkLoaderHelper) =>
            throw new System.NotImplementedException();

        public bool InitializePlatform() => true;

        public bool DeinitializePlatform() => true;

        public bool IsPlatformDepthAvailable() => true;
    }

    internal sealed class MetaNativeLoaderHelper : NativeLoaderHelper
    {
        private readonly INsdkInternalLoaderSupport _internalLoader;

        public MetaNativeLoaderHelper(INsdkInternalLoaderSupport internalLoader) =>
            _internalLoader = internalLoader;

        internal override bool Initialize(INsdkInternalLoaderSupport loader, bool isLidarSupported) =>
            Initialize();

        private bool Initialize()
        {
            // Always use platform depth for Meta Quest
            const bool usePlatformDepth = true;

            var settings = NsdkSettingsHelper.ActiveSettings;
            NsdkUnityContext.Initialize(usePlatformDepth, settings.TestSettings.DisableTelemetry);

            // Substitute the semantics subsystem
            if (settings.UseNsdkSceneSegmentation)
            {
                SubstituteSubsystem<XRSceneSegmentationSubsystem, XRSceneSegmentationSubsystemDescriptor>(SceneSegmentationSubsystemDescriptors,
                    "Nsdk-SceneSegmentation");
            }


            // Create NSDK Persistent Anchor subsystem
            if (settings.UseNsdkVps2)
            {
                SubstituteSubsystem<XRVps2Subsystem, XRVps2SubsystemDescriptor>
                    (Vps2SubsystemDescriptors, "NSDK-VPS2");
            }

            // Substitute the meshing subsystem
            if (settings.UseNsdkMeshing)
            {
                // our C# "ghost" creates our meshing module to listen to Unity meshing lifecycle callbacks
                _internalLoader.DestroySubsystem<XRMeshSubsystem>();
                NsdkMeshingProvider.Construct(NsdkUnityContext.UnityContextHandle);

                // Create the Unity integrated subsystem
                _internalLoader.CreateSubsystem<XRMeshSubsystemDescriptor, XRMeshSubsystem>
                (
                    MeshingSubsystemDescriptors,
                    "LightshipMeshing"
                );
            }

            // Create NSDK Device Mapping subsystem
            if (settings.UseNsdkDeviceMapping)
            {
                _internalLoader.CreateSubsystem<XRDeviceMappingSubsystemDescriptor, XRDeviceMappingSubsystem>
                (
                    DeviceMappingSubsystemDescriptors,
                    "NSDK-DeviceMapping"
                );
            }

            return true;
        }

        /// <summary>
        /// Substitutes the given subsystem with an NSDK implementation.
        /// </summary>
        private void SubstituteSubsystem<TSubsystem, TDescriptor>(List<TDescriptor> descriptors, string id)
            where TSubsystem : class, ISubsystem
            where TDescriptor : ISubsystemDescriptor
        {
            // Destroy the existing subsystem
            _internalLoader.DestroySubsystem<TSubsystem>();

            // Create the new subsystem
            _internalLoader.CreateSubsystem<TDescriptor, TSubsystem>(descriptors, id);
            Log.Info("Created subsystem with id " + id);
        }
    }
}
