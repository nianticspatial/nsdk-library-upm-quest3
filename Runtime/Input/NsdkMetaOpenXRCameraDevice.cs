using NianticSpatial.NSDK.AR;
using UnityEngine.InputSystem.Layouts;

namespace NianticSpatial.Nsdk.MetaQuest
{
    /// <summary>
    /// The default OpenXR head tracking device does not differentiate between the center and left eye.
    /// We deploy this custom input device to provide the correct eye poses required when processing
    /// images captured from the device camera.
    /// </summary>
    [InputControlLayout(
        stateType = typeof(NsdkInputState),
        displayName = ProductName)]
    internal sealed class NsdkMetaOpenXRCameraDevice : NsdkInputDevice
    {
        public const string ProductName = "NsdkMetaOpenXRCameraDevice";
    }
}
