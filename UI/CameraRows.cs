using Dalamud.Interface;
using EasyZoomReborn.Settings;
using RebornMaterial;

namespace EasyZoomReborn.UI;

internal static class CameraRows
{
	private const string NeedsUpdate = "This won't work until the plugin is updated for this game version.";

	public static bool Switch(ConfigSetting<bool> setting, bool available)
	{
		return SettingRows.Switch(setting, available, available ? null : NeedsUpdate);
	}

	public static bool Slider(ConfigSetting<float> setting, bool available)
	{
		return SettingRows.Slider(setting, available, available ? null : NeedsUpdate);
	}

	public static void ResetLimits(string id, string label, ConfigSetting[] settings)
	{
		var stored = false;
		foreach (var setting in settings)
		{
			stored |= ConfigStore.Instance.IsStored(setting);
		}

		if (M3Widgets.Button(id, label, M3ButtonStyle.Text, FontAwesomeIcon.Undo, enabled: stored))
		{
			SettingRows.ResetWithUndo(settings, "Limits reset to their defaults.");
		}
	}

	public static void SetIfUnset(ConfigSetting<float> setting, float value)
	{
		if (!ConfigStore.Instance.IsStored(setting))
		{
			_ = ConfigStore.Instance.Set(setting, value);
		}
	}
}
