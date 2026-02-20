// Copyright 2022-2026 Niantic Spatial.using System.Linq;

using System.Linq;
using NianticSpatial.NSDK.AR.Semantics;
using UnityEngine;
using UnityEngine.UI;

namespace NianticSpatial.Nsdk.MetaQuest.InternalSamples
{
    public class FilterSemantics : MonoBehaviour
    {
        [SerializeField]
        private ARSemanticSegmentationManager _semanticSegmentationManager;

        [SerializeField]
        private NsdkSemanticsOverlay _semanticsOverlay;

        [SerializeField]
        private Dropdown _channelDropdown;

        // Display ground by default
        private const int DefaultChannel = 3;

        private void OnEnable()
        {
            _semanticSegmentationManager.MetadataInitialized += OnMetadataInitialized;
            _channelDropdown.onValueChanged.AddListener(OnChannelDropdownValueChanged);
        }

        private void OnDisable()
        {
            _semanticSegmentationManager.MetadataInitialized -= OnMetadataInitialized;
            _channelDropdown.onValueChanged.RemoveListener(OnChannelDropdownValueChanged);
        }

        private void OnChannelDropdownValueChanged(int val)
        {
            _semanticsOverlay.SetChannel(val);
        }

        private void OnMetadataInitialized(ARSemanticSegmentationModelEventArgs obj)
        {
            // Initialize the channel names in the dropdown menu.
            var channels = _semanticSegmentationManager.Channels;
            // Convert channels to strings for UI display
            var channelNames = channels.Select(ARSemanticSegmentationManager.GetChannelNameFromEnum).ToList();

            // Set the default channel.
            _semanticsOverlay.SetChannel(DefaultChannel);

            if (_channelDropdown is not null)
            {
                _channelDropdown.AddOptions(channelNames);
                _channelDropdown.value = DefaultChannel;
            }
        }
    }
}
