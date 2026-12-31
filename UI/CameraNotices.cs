using Dalamud.Interface;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Core;
using EasyZoomReborn.Presets;
using EasyZoomReborn.UI.Pages;
using RebornMaterial;
using System.Collections.Generic;

namespace EasyZoomReborn.UI;

internal sealed unsafe class CameraNotices
{
	private static readonly M3PluginRequirement Cammy = new("Cammy");

	private string _presetNotice = string.Empty;
	private string _presetNoticePage = string.Empty;
	private int _presetNoticeRevision = -1;

	public bool Draw(string pageId)
	{
		if (M3Plugins.IsLoaded(Cammy))
		{
			_ = M3Widgets.Banner("##cammy_loaded", "Cammy is also running. Both plugins control the camera and will override each other, so use only one of them.", M3Severity.Warning, FontAwesomeIcon.ExclamationTriangle);
		}

		if (CameraController.Current == null)
		{
			_ = M3Widgets.Banner("##camera_missing", "The game camera isn't ready yet. Your settings will apply once it is.", M3Severity.Info, FontAwesomeIcon.Hourglass);
		}

		if (pageId == ZoomPage.PageId && !EasyZoomRebornPlugin.Camera.HoldsMaximumZoom)
		{
			_ = M3Widgets.Banner("##maximum_zoom_not_held", "The game may set your maximum zoom back to 20 until the plugin is updated for this game version.", M3Severity.Warning, FontAwesomeIcon.ExclamationTriangle);
		}

		return EasyZoomRebornPlugin.Presets.Active is { } preset
			&& PresetNotice(preset, pageId) is { Length: > 0 } notice
			&& M3Widgets.Banner("##preset_active", notice, M3Severity.Info, FontAwesomeIcon.LayerGroup, "Open presets");
	}

	private string PresetNotice(CameraPreset preset, string pageId)
	{
		var revision = EasyZoomRebornPlugin.Presets.Revision;
		if (_presetNoticeRevision != revision || _presetNoticePage != pageId)
		{
			_presetNoticeRevision = revision;
			_presetNoticePage = pageId;
			var labels = new List<string>();
			foreach (var value in PresetValues.All)
			{
				if (value.Node == pageId && value.IsSet(preset))
				{
					labels.Add(value.Label);
				}
			}

			_presetNotice = labels.Count == 0
				? string.Empty
				: $"The preset \"{preset.DisplayName}\" is active and overrides these settings: {string.Join(", ", labels)}.";
		}

		return _presetNotice;
	}
}
