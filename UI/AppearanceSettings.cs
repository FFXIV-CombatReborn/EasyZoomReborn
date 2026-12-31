using Dalamud.Interface;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using RebornMaterial;
using System.Numerics;

namespace EasyZoomReborn.UI;

internal static class AppearanceSettings
{
	private static readonly ConfigSetting[] Sizes =
	[
		ConfigSchema.Get<float>(nameof(Configuration.UiTextScale)),
		ConfigSchema.Get<float>(nameof(Configuration.UiElementScale)),
		ConfigSchema.Get<float>(nameof(Configuration.UiPaddingScale)),
		ConfigSchema.Get<float>(nameof(Configuration.UiMotionScale)),
	];

	public static M3SettingsPage CreatePage(string pageId, string accentName, Vector4 defaultAccent, params M3SettingsGroup[] others)
	{
		var accent = ConfigSchema.Get<Vector4>(nameof(Configuration.UiAccentColor));
		var presets = M3Appearance.AccentPresets(accentName, defaultAccent);
		var motion = ConfigSchema.Get<float>(nameof(Configuration.UiMotionScale));
		return new M3SettingsPage(pageId, M3Appearance.PageLabel, M3Appearance.PageIcon, M3Appearance.PageDescription,
			[new M3SettingsGroup("theme", "Theme", FontAwesomeIcon.Palette, "Applies to every EasyZoom Reborn window.",
				SettingRows.Entry(accent, () => SettingRows.ColorChoices(accent, presets)),
				SettingRows.SliderEntry(nameof(Configuration.UiTextScale)),
				SettingRows.SliderEntry(nameof(Configuration.UiTextContrast)),
				SettingRows.SliderEntry(nameof(Configuration.UiElementScale)),
				SettingRows.SliderEntry(nameof(Configuration.UiPaddingScale)),
				SettingRows.Entry(motion, () => DrawAnimationLength(motion)),
				SettingRows.SwitchEntry(nameof(Configuration.UiCompactLayout)),
				SettingRows.SwitchEntry(nameof(Configuration.UiInlineDescriptions)),
				SettingRows.SwitchEntry(nameof(Configuration.UiIconSidebar)),
				new M3SettingsEntry("Reset sizes", DrawResetSizes)), .. others]);
	}

	private static void DrawAnimationLength(ConfigSetting<float> motion)
	{
		var reduced = EasyZoomRebornPlugin.PluginInterface.UiBuilder.ShouldUseReducedMotion;
		SettingRows.Slider(motion, !reduced, reduced ? "Dalamud's Reduced Motion setting is active, so animations are currently off." : null);
	}

	private static void DrawResetSizes()
	{
		var config = ConfigStore.Instance.Config;
		var isDefault = config is { UiTextScale: 1f, UiElementScale: 1f, UiPaddingScale: 1f, UiMotionScale: 1f };
		if (M3Widgets.Button("##appearance_reset_sizes", "Reset sizes", M3ButtonStyle.Text, FontAwesomeIcon.Undo, enabled: !isDefault))
		{
			SettingRows.ResetWithUndo(Sizes, "Sizes reset to their defaults.");
		}
	}
}
