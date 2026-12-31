using Dalamud.Interface;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using RebornMaterial;
using System;

namespace EasyZoomReborn.UI.Pages;

internal static unsafe class ZoomPage
{
	public const string PageId = "zoom";

	private static readonly ConfigSetting<float> ZoomMin = ConfigSchema.Get<float>(nameof(Configuration.ZoomMin));
	private static readonly ConfigSetting<float> ZoomMax = ConfigSchema.Get<float>(nameof(Configuration.ZoomMax));
	private static readonly ConfigSetting<bool> SetAtLogin = ConfigSchema.Get<bool>(nameof(Configuration.SetZoomAtLogin));
	private static readonly ConfigSetting<float> AtLogin = ConfigSchema.Get<float>(nameof(Configuration.LoginZoom));
	private static readonly ConfigSetting[] Limits = [ZoomMin, ZoomMax];

	private static Configuration Config => EasyZoomRebornPlugin.Configuration;

	public static M3SettingsPage Create()
	{
		return new M3SettingsPage(PageId, "Zoom", FontAwesomeIcon.SearchPlus, "How far the camera can zoom, mouse wheel speed and zoom at login",
			new M3SettingsGroup("range", "Range", FontAwesomeIcon.ArrowsAltH, null,
				new M3SettingsEntry("Current zoom distance", DrawCurrent),
				SettingRows.Entry(ZoomMin, DrawMinimum),
				SettingRows.Entry(ZoomMax, DrawMaximum),
				new M3SettingsEntry("Reset zoom limits", () => CameraRows.ResetLimits("##reset_zoom_limits", "Reset zoom limits", Limits))),
			new M3SettingsGroup("wheel", "Mouse wheel", FontAwesomeIcon.Mouse, null,
				SettingRows.SliderEntry(nameof(Configuration.ZoomSpeed)),
				SettingRows.SwitchEntry(nameof(Configuration.ScaleZoomSpeed))),
			new M3SettingsGroup("login", "At login", FontAwesomeIcon.SignInAlt, null,
				SettingRows.Entry(SetAtLogin, DrawSetAtLogin),
				SettingRows.Entry(AtLogin, DrawAtLogin)));
	}

	private static void DrawCurrent()
	{
		var cam = CameraController.Current;
		var (min, max) = CameraValues.ZoomLimits;
		var current = cam != null ? cam->Distance : Config.LoginZoom;
		if (M3Widgets.RowDragFloat("Current zoom", ref current, min, max, "%.1f",
			"How far away the camera is right now. The mouse wheel changes it too.", logarithmic: true, enabled: cam != null && !EasyZoomRebornPlugin.FreeCam.Active) && cam != null)
		{
			cam->Distance = Math.Clamp(current, min, max);
		}
	}

	private static void DrawMinimum()
	{
		_ = SettingRows.Number(ZoomMin, Configuration.ZoomLimitMin, Config.ZoomLimits.Max, 0.5f);
	}

	private static void DrawMaximum()
	{
		_ = SettingRows.Number(ZoomMax, Config.ZoomLimits.Min, Configuration.ZoomLimitMax, 5f);
	}

	private static void DrawSetAtLogin()
	{
		var cam = CameraController.Current;
		if (SettingRows.Switch(SetAtLogin) && Config.SetZoomAtLogin && cam != null)
		{
			CameraRows.SetIfUnset(AtLogin, cam->Distance);
		}
	}

	private static void DrawAtLogin()
	{
		var (min, max) = Config.ZoomLimits;
		_ = SettingRows.BoundedSlider(AtLogin, min, max, "%.1f", true);
	}
}
