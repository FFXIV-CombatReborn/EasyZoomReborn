using Dalamud.Interface;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using RebornMaterial;

namespace EasyZoomReborn.UI.Pages;

internal static unsafe class PositionPage
{
	public const string PageId = "camera";

	private static readonly ConfigSetting<float> SideOffset = ConfigSchema.Get<float>(nameof(Configuration.SideOffset));
	private static readonly ConfigSetting<float> HeightOffset = ConfigSchema.Get<float>(nameof(Configuration.HeightOffset));
	private static readonly ConfigSetting<bool> CustomHeight = ConfigSchema.Get<bool>(nameof(Configuration.OverrideLookAtHeightOffset));
	private static readonly ConfigSetting<float> LookAtHeight = ConfigSchema.Get<float>(nameof(Configuration.LookAtHeightOffset));
	private static readonly ConfigSetting<float> LookDown = ConfigSchema.Get<float>(nameof(Configuration.LookDownLimit));
	private static readonly ConfigSetting<float> LookUp = ConfigSchema.Get<float>(nameof(Configuration.LookUpLimit));
	private static readonly ConfigSetting<bool> NoCollision = ConfigSchema.Get<bool>(nameof(Configuration.NoCollision));

	public static M3SettingsPage Create()
	{
		return new M3SettingsPage(PageId, "Position", FontAwesomeIcon.ArrowsAlt, "Offset, look-at height, angle limits and collision",
			new M3SettingsGroup("offset", "Offset", FontAwesomeIcon.ArrowsAlt, "These settings only work in third person.",
				SettingRows.Entry(SideOffset, () => CameraRows.Slider(SideOffset, EasyZoomRebornPlugin.Offset.Available)),
				SettingRows.Entry(HeightOffset, () => CameraRows.Slider(HeightOffset, EasyZoomRebornPlugin.Offset.Available))),
			new M3SettingsGroup("aim", "Aim", FontAwesomeIcon.Crosshairs, null,
				SettingRows.Entry(CustomHeight, DrawCustomHeight),
				SettingRows.Entry(LookAtHeight, () => CameraRows.Slider(LookAtHeight, CameraExtras.Available)),
				SettingRows.Entry(LookDown, () => SettingRows.Number(LookDown, 0f, Configuration.AngleLimit, 1f, "\u00b0")),
				SettingRows.Entry(LookUp, () => SettingRows.Number(LookUp, 0f, Configuration.AngleLimit, 1f, "\u00b0"))),
			new M3SettingsGroup("collision", "Collision", FontAwesomeIcon.Cube, null,
				SettingRows.Entry(NoCollision, () => CameraRows.Switch(NoCollision, EasyZoomRebornPlugin.Camera.CollisionAvailable))));
	}

	private static void DrawCustomHeight()
	{
		var cam = CameraController.Current;
		var available = CameraExtras.Available;
		var height = available && cam != null ? CameraExtras.Of(cam)->LookAtHeight : 0f;
		if (CameraRows.Switch(CustomHeight, available) && EasyZoomRebornPlugin.Configuration.OverrideLookAtHeightOffset && cam != null)
		{
			CameraRows.SetIfUnset(LookAtHeight, height);
		}
	}
}
