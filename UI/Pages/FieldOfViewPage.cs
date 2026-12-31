using Dalamud.Interface;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using RebornMaterial;
using System;

namespace EasyZoomReborn.UI.Pages;

internal static unsafe class FieldOfViewPage
{
	public const string PageId = "fov";

	private const float DegreesPerRadian = 180f / MathF.PI;

	private static readonly ConfigSetting<float> FovMin = ConfigSchema.Get<float>(nameof(Configuration.FovMin));
	private static readonly ConfigSetting<float> FovMax = ConfigSchema.Get<float>(nameof(Configuration.FovMax));
	private static readonly ConfigSetting<bool> SetAtLogin = ConfigSchema.Get<bool>(nameof(Configuration.SetFovAtLogin));
	private static readonly ConfigSetting<float> AtLogin = ConfigSchema.Get<float>(nameof(Configuration.LoginFov));
	private static readonly ConfigSetting[] Limits = [FovMin, FovMax];

	private static Configuration Config => EasyZoomRebornPlugin.Configuration;

	public static M3SettingsPage Create()
	{
		return new M3SettingsPage(PageId, "Field of view", FontAwesomeIcon.Eye, "How wide the view is, and field of view at login",
			new M3SettingsGroup("range", "Range", FontAwesomeIcon.ArrowsAltH, null,
				new M3SettingsEntry("Current field of view fov", DrawCurrent),
				SettingRows.Entry(FovMin, DrawMinimum),
				SettingRows.Entry(FovMax, DrawMaximum),
				new M3SettingsEntry("Reset field of view limits fov", () => CameraRows.ResetLimits("##reset_fov_limits", "Reset field of view limits", Limits))),
			new M3SettingsGroup("login", "At login", FontAwesomeIcon.SignInAlt, null,
				SettingRows.Entry(SetAtLogin, DrawSetAtLogin),
				SettingRows.Entry(AtLogin, DrawAtLogin)));
	}

	private static void DrawCurrent()
	{
		var cam = CameraController.Current;
		var (min, max) = CameraValues.FovLimits;
		var current = cam != null ? cam->FoV * DegreesPerRadian : Config.LoginFov;
		if (M3Widgets.RowDragFloat("Current field of view", ref current, min, max, "%.1f\u00b0",
			"How wide the view is right now.", enabled: cam != null) && cam != null)
		{
			cam->FoV = Math.Clamp(current, min, max) / DegreesPerRadian;
		}
	}

	private static void DrawMinimum()
	{
		_ = SettingRows.Number(FovMin, Configuration.FovLimitMin, Config.FovLimits.Max, 1f, "\u00b0");
	}

	private static void DrawMaximum()
	{
		_ = SettingRows.Number(FovMax, Config.FovLimits.Min, Configuration.FovLimitMax, 1f, "\u00b0");
	}

	private static void DrawSetAtLogin()
	{
		var cam = CameraController.Current;
		if (SettingRows.Switch(SetAtLogin) && Config.SetFovAtLogin && cam != null)
		{
			CameraRows.SetIfUnset(AtLogin, cam->FoV * DegreesPerRadian);
		}
	}

	private static void DrawAtLogin()
	{
		var (min, max) = Config.FovLimits;
		_ = SettingRows.BoundedSlider(AtLogin, min, max, "%.1f\u00b0");
	}
}
