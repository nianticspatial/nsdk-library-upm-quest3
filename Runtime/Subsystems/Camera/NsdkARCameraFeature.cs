// Copyright 2022-2026 Niantic Spatial.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NianticSpatial.NSDK.AR.Core;
using NianticSpatial.Nsdk.MetaQuest.Runtime.Utilities;
using Unity.XR.CoreUtils;
using UnityEngine;
#if MODULE_URP_ENABLED
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.NativeTypes;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

namespace NianticSpatial.Nsdk.MetaQuest
{
    /// <summary>
    /// Enables AR Foundation passthrough support via NSDK for Meta Quest devices.
    /// </summary>
#if UNITY_EDITOR
    [OpenXRFeature(UiName = "NSDK Meta AR Camera (Passthrough)",
        BuildTargetGroups = new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone },
        Company = "Niantic Spatial Inc.",
        Desc = "NSDK camera image support on Meta Quest devices",
        OpenxrExtensionStrings = KOpenXRMetaPassthroughExtension,
        Category = FeatureCategory.Feature,
        FeatureId = FeatureId,
        Version = "3.16.0")
    ]
#endif

    public class NsdkARCameraFeature : OpenXRFeature
    {
        /// <summary>
        /// The feature id string. This is used to give the feature a well known id for reference.
        /// </summary>
        public const string FeatureId = "com.nianticspatial.nsdk.features.meta.arfoundation-meta-camera";

        /// <summary>
        /// The required OpenXR feature to render the camera passthrough.
        /// </summary>
        private const string KOpenXRMetaPassthroughExtension = "XR_FB_passthrough";

        /// <summary>
        /// Specifies the functionalities supported by a provider of the <see cref="XRCameraSubsystem"/>.
        /// </summary>
        private static readonly List<XRCameraSubsystemDescriptor> s_cameraDescriptors = new();

        /// <inheritdoc />
        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            if (!OpenXRRuntime.IsExtensionEnabled(KOpenXRMetaPassthroughExtension))
            {
                Debug.LogError($"This OpenXR runtime failed to enable {KOpenXRMetaPassthroughExtension}. " +
                    "NsdkARCameraFeature will be disabled.");
                return false;
            }

            NativeApi.NSDK_Unity_OpenXR_Passthrough_SetInstance(xrInstance);
            return true;
        }

        /// <inheritdoc />
        protected override void OnSessionCreate(ulong xrSession) =>
            NativeApi.NSDK_Unity_OpenXR_Passthrough_SetSession(xrSession);

        /// <inheritdoc />
        protected override void OnSessionBegin(ulong xrSession) =>
            NativeApi.NSDK_Unity_OpenXR_Passthrough_Construct();

        /// <inheritdoc />
        protected override void OnSessionEnd(ulong xrSession) =>
            NativeApi.NSDK_Unity_OpenXR_Passthrough_Destruct();

        /// <inheritdoc />
        protected override void OnSubsystemStart() =>
            NativeApi.NSDK_Unity_OpenXR_Passthrough_Start();

        /// <inheritdoc />
        protected override void OnSubsystemStop() =>
            NativeApi.NSDK_Unity_OpenXR_Passthrough_Stop();

        /// <inheritdoc />
        protected override IntPtr HookGetInstanceProcAddr(IntPtr func) =>
            NativeApi.NSDK_Unity_OpenXR_Passthrough_HookGetInstanceProcAddr(func);

        // True when the camera permission(s) have been granted (either pre-cached or
        // via the permission dialog). Set in OnSubsystemCreate's callback.
        private bool _cameraPermissionGranted;

        // True once we've observed the OpenXR session transition into the FOCUSED
        // state, i.e. the app process is in the foreground and Android's Camera2 API
        // will accept openCamera() calls.
        private bool _sessionFocused;

        // True once CreateSubsystem has been called. Used to prevent re-creation when
        // the session bounces in and out of FOCUSED.
        private bool _cameraSubsystemCreated;

        /// <inheritdoc />
        protected override void OnSubsystemCreate()
        {
            // The initialization of the camera subsystem must be delayed until BOTH:
            //   (1) the camera permission is granted, AND
            //   (2) the OpenXR session has reached the FOCUSED state, i.e. the app
            //       is in the foreground. Without (2), Android's Camera2 API rejects
            //       openCamera() with "cannot open camera from background" because
            //       OnSubsystemCreate fires during xrCreateInstance, before the app
            //       has gained focus. The original permission-only delay only worked
            //       on first launch (where the permission dialog forced the app to
            //       wait); on subsequent launches the permission is pre-granted and
            //       the camera open fires too early.
            //
            // We create a weak reference to prevent the closure from capturing the
            // feature instance, in case the permission dialog never completes.
            var featureRef = new WeakReference<NsdkARCameraFeature>(this);

            // Verify camera permissions
            CameraPermissionUtils.AskCameraPermission(granted =>
            {
                if (granted && featureRef.TryGetTarget(out NsdkARCameraFeature feature))
                {
                    feature._cameraPermissionGranted = true;
                    feature.TryCreateCameraSubsystem();
                }
            });
        }

        /// <inheritdoc />
        protected override void OnSessionStateChange(int oldState, int newState)
        {
            base.OnSessionStateChange(oldState, newState);
            if ((XrSessionState)newState == XrSessionState.Focused)
            {
                _sessionFocused = true;
                TryCreateCameraSubsystem();
            }
        }

        /// <summary>
        /// Creates the camera subsystem once both prerequisites are satisfied:
        /// permission granted AND the OpenXR session is FOCUSED. Safe to call
        /// multiple times; subsequent calls are no-ops once the subsystem is created.
        /// </summary>
        private void TryCreateCameraSubsystem()
        {
            if (_cameraSubsystemCreated)
            {
                return;
            }
            if (!_cameraPermissionGranted || !_sessionFocused)
            {
                return;
            }

            CreateSubsystem<XRCameraSubsystemDescriptor, XRCameraSubsystem>(
                s_cameraDescriptors, NsdkMetaOpenXRCameraSubsystem.SubsystemId);
            _cameraSubsystemCreated = true;
        }

        /// <inheritdoc />
        protected override void OnSubsystemDestroy()
        {
            DestroySubsystem<XRCameraSubsystem>();
            _cameraSubsystemCreated = false;
            _cameraPermissionGranted = false;
            _sessionFocused = false;
        }

        private static class NativeApi
        {
            [DllImport(NsdkPlugin.Name,
                EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_HookGetInstanceProcAddr")]
            public static extern IntPtr NSDK_Unity_OpenXR_Passthrough_HookGetInstanceProcAddr(
                IntPtr curInstanceProcAddr);

            [DllImport(NsdkPlugin.Name, EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_SetInstance")]
            public static extern void NSDK_Unity_OpenXR_Passthrough_SetInstance(ulong instance);

            [DllImport(NsdkPlugin.Name, EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_SetSession")]
            public static extern void NSDK_Unity_OpenXR_Passthrough_SetSession(ulong session);

            [DllImport(NsdkPlugin.Name, EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_Construct")]
            public static extern bool NSDK_Unity_OpenXR_Passthrough_Construct();

            [DllImport(NsdkPlugin.Name, EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_Destruct")]
            public static extern void NSDK_Unity_OpenXR_Passthrough_Destruct();

            [DllImport(NsdkPlugin.Name, EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_Start")]
            public static extern void NSDK_Unity_OpenXR_Passthrough_Start();

            [DllImport(NsdkPlugin.Name, EntryPoint = "Lightship_ARDK_Unity_OpenXR_Passthrough_Stop")]
            public static extern void NSDK_Unity_OpenXR_Passthrough_Stop();
        }

#if UNITY_EDITOR
        protected override void GetValidationChecks(List<ValidationRule> rules, BuildTargetGroup targetGroup)
        {
            // Rule for disabling the original camera implementation by Meta (custom rule)
            rules.Add(new ValidationRule(this)
            {
                message =
                    "Meta Quest: AR Camera (Passthrough) feature must be disabled for using the camera via NSDK.",
                checkPredicate = () =>
                {
                    var metaCameraFeature = OpenXRSettings.ActiveBuildTargetInstance
                        .GetFeature<UnityEngine.XR.OpenXR.Features.Meta.ARCameraFeature>();
                    var metaCameraFeatureEnabled = metaCameraFeature != null && metaCameraFeature.enabled;
                    return !metaCameraFeatureEnabled;
                },
                fixItAutomatic = true,
                fixItMessage = "Disable the Meta Quest: AR Camera (Passthrough) feature.",
                fixIt = () =>
                {
                    var metaCameraFeature = OpenXRSettings.ActiveBuildTargetInstance
                        .GetFeature<UnityEngine.XR.OpenXR.Features.Meta.ARCameraFeature>();
                    if (metaCameraFeature != null)
                        metaCameraFeature.enabled = false;
                },
                error = false
            });

            // Copied from UnityEngine.XR.OpenXR.Features.Meta.ARCameraFeature
            // Rule for the camera clear flags
            rules.Add(new ValidationRule(this)
            {
                message = "Passthrough requires Camera clear flags set to solid color with alpha value zero.",
                checkPredicate = () =>
                {
                    var xrOrigin = FindAnyObjectByType<XROrigin>();
                    if (xrOrigin == null || !xrOrigin.enabled) return true;

                    var camera = xrOrigin.Camera;
                    if (camera == null || camera.GetComponent<ARCameraManager>() == null) return true;

                    return camera.clearFlags == CameraClearFlags.SolidColor &&
                        Mathf.Approximately(camera.backgroundColor.a, 0);
                },
                fixItAutomatic = true,
                fixItMessage = "Set your XR Origin camera's Clear Flags to solid color with alpha value zero.",
                fixIt = () =>
                {
                    var xrOrigin = FindAnyObjectByType<XROrigin>();
                    if (xrOrigin != null || xrOrigin.enabled)
                    {
                        var camera = xrOrigin.Camera;
                        if (camera != null || camera.GetComponent<ARCameraManager>() != null)
                        {
                            camera.clearFlags = CameraClearFlags.SolidColor;
                            Color clearColor = camera.backgroundColor;
                            clearColor.a = 0;
                            camera.backgroundColor = clearColor;
                        }
                    }
                },
                error = false
            });

#if MODULE_URP_ENABLED
            // Copied from UnityEngine.XR.OpenXR.Features.Meta.ARCameraFeature
            // Rule for URP settings
            rules.Add(new ValidationRule(this)
            {
                message =
                    "Vulkan supports the most setting configurations to enable Passthrough on Meta Quest when using URP.",
                checkPredicate = () =>
                {
                    if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                    {
                        var graphicsApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
                        return graphicsApis.Length > 0 && graphicsApis[0] == GraphicsDeviceType.Vulkan;
                    }

                    return true;
                },
                fixItAutomatic = true,
                fixItMessage =
                    "Go to Project Settings > Player Settings > Android. In the list of 'Graphics APIs', make sure that " +
                    "'Vulkan' is listed as the first API.",
                fixIt = () =>
                {
                    var currentGraphicsApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
                    int apiLength = currentGraphicsApis.Length;
                    apiLength += Array.Exists(currentGraphicsApis, element => element == GraphicsDeviceType.Vulkan)
                        ? 0
                        : 1;
                    GraphicsDeviceType[] correctGraphicsApis = new GraphicsDeviceType[apiLength];
                    correctGraphicsApis[0] = GraphicsDeviceType.Vulkan;
                    var id = 1;
                    for (var i = 0; i < currentGraphicsApis.Length; ++i)
                    {
                        if (currentGraphicsApis[i] != GraphicsDeviceType.Vulkan)
                        {
                            correctGraphicsApis[id] = currentGraphicsApis[i];
                            id++;
                        }
                    }

                    PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, correctGraphicsApis);
                },
                error = false,
            });
#endif
        }
#endif
    }
}
