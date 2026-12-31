using EasyZoomReborn.Presets;
using RebornMaterial;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace EasyZoomReborn.Settings;

[ConfigNode("zoom")]
[ConfigNode("fov")]
[ConfigNode("camera")]
[ConfigNode("presets")]
[ConfigNode("interface")]
public class Configuration : IM3Settings
{
	public const float ZoomLimitMin = 0f;
	public const float ZoomLimitMax = 10000f;
	public const float FovLimitMin = 1f;
	public const float FovLimitMax = 179f;
	public const float AngleLimit = 89.9f;
	public const float LookAtHeightOffsetLimit = 3f;
	public const float OffsetLimit = 5f;

	public static readonly Vector4 DefaultAccent = M3ColorMath.FromRgb(0x933165);

	[Node("zoom")]
	[SettingRange(ZoomLimitMin, ZoomLimitMax, 0.01, Format = "%g")]
	[Setting("Minimum zoom", "The closest the camera can get. The game's limit is 1.5.", Keywords = "distance near")]
	public float ZoomMin { get; set; } = 1.5f;

	[Node("zoom")]
	[SettingRange(ZoomLimitMin, ZoomLimitMax, 0.01, Format = "%g")]
	[Setting("Maximum zoom", "The farthest the camera can get. The game's limit is 20.", Keywords = "distance far")]
	public float ZoomMax { get; set; } = 20f;

	[Node("zoom")]
	[SettingRange(0.1, 5, 0.05, Format = "%.2fx")]
	[Setting("Zoom speed", "How far each notch of the mouse wheel moves the camera.", Keywords = "scroll wheel step sensitivity")]
	public float ZoomSpeed { get; set; } = 1f;

	[Node("zoom")]
	[Setting("Scale speed with distance", "Each notch moves the camera farther when you're zoomed out. When this is off, every notch moves it the same distance, as the game does.", Keywords = "scroll wheel step")]
	public bool ScaleZoomSpeed { get; set; } = true;

	[Node("zoom")]
	[Setting("Set zoom at login", "Uses the zoom distance below each time you log in.")]
	public bool SetZoomAtLogin { get; set; }

	[Node("zoom")]
	[DependsOn(nameof(SetZoomAtLogin))]
	[SettingRange(ZoomLimitMin, ZoomLimitMax, 0.01, Format = "%g")]
	[Setting("Zoom at login", "The zoom distance to use when you log in, kept within your limits.")]
	public float LoginZoom { get; set; } = 6f;

	[Node("fov")]
	[SettingRange(FovLimitMin, FovLimitMax, 0.01, Format = "%g")]
	[Setting("Minimum field of view", "The narrowest view allowed, in degrees. The game's limit is 39.53\u00b0.", Keywords = "fov")]
	public float FovMin { get; set; } = 39.53f;

	[Node("fov")]
	[SettingRange(FovLimitMin, FovLimitMax, 0.01, Format = "%g")]
	[Setting("Maximum field of view", "The widest view allowed, in degrees. The game's limit is 44.69\u00b0.", Keywords = "fov")]
	public float FovMax { get; set; } = 44.69f;

	[Node("fov")]
	[Setting("Set field of view at login", "Uses the field of view below each time you log in.", Keywords = "fov")]
	public bool SetFovAtLogin { get; set; }

	[Node("fov")]
	[DependsOn(nameof(SetFovAtLogin))]
	[SettingRange(FovLimitMin, FovLimitMax, 0.01, Format = "%g")]
	[Setting("Field of view at login", "The field of view to use when you log in, in degrees, kept within your limits.", Keywords = "fov")]
	public float LoginFov { get; set; } = 44.69f;

	[Node("camera")]
	[Setting("Disable camera collision", "Lets the camera pass through walls and objects.", Keywords = "clip")]
	public bool NoCollision { get; set; }

	[Node("camera")]
	[SettingRange(0, AngleLimit, 0.1, Format = "%g")]
	[Setting("Look down limit", "How steeply the camera can look down, in degrees. The game's limit is 85\u00b0.", Keywords = "vertical angle rotation")]
	public float LookDownLimit { get; set; } = AngleLimit;

	[Node("camera")]
	[SettingRange(0, AngleLimit, 0.1, Format = "%g")]
	[Setting("Look up limit", "How steeply the camera can look up, in degrees. The game's limit is 45\u00b0.", Keywords = "vertical angle rotation")]
	public float LookUpLimit { get; set; } = AngleLimit;

	[Node("camera")]
	[Setting("Custom look-at height", "Lets you set how high the camera aims. When this is off, the game sets it to suit your character.", Keywords = "camera height")]
	public bool OverrideLookAtHeightOffset { get; set; }

	[Node("camera")]
	[DependsOn(nameof(OverrideLookAtHeightOffset))]
	[SettingRange(-LookAtHeightOffsetLimit, LookAtHeightOffsetLimit, 0.01, Format = "%.2f")]
	[Setting("Look-at height", "How far above or below the usual point the camera aims. Zooming out reduces the effect.")]
	public float LookAtHeightOffset { get; set; }

	[Node("camera")]
	[SettingRange(-OffsetLimit, OffsetLimit, 0.05, Format = "%.2f")]
	[Setting("Side offset", "Moves the view sideways for an over-the-shoulder camera. Above zero, your character appears on the left.", Keywords = "shoulder horizontal position")]
	public float SideOffset { get; set; }

	[Node("camera")]
	[SettingRange(-OffsetLimit, OffsetLimit, 0.05, Format = "%.2f")]
	[Setting("Height offset", "Raises or lowers the whole view. Unlike look-at height, the effect is the same at every zoom distance.", Keywords = "shoulder vertical position")]
	public float HeightOffset { get; set; }

	[Node("camera")]
	[SettingRange(1, 100, 1, Format = "%.0f")]
	[Setting("Free cam speed", "How fast the camera moves when free cam starts, in yalms per second. The mouse wheel changes it for that flight only.", Keywords = "freecam fly")]
	public float FreeCamSpeed { get; set; } = 10f;

	[Node("presets")]
	[Setting("Presets", "Named groups of camera settings that turn on depending on what you're doing, such as fighting or riding. Edit them on the Presets page.")]
	public List<CameraPreset> Presets
	{
		get;
		set => field = CameraPreset.Normalize(value);
	} = [];

	[Node("interface")]
	[Setting("Accent color", "The whole color scheme is built from this one color. Pick a preset, or the last swatch for your own color.", Keywords = "theme colour")]
	public Vector4 UiAccentColor { get; set; } = DefaultAccent;

	[Node("interface")]
	[SettingRange(M3Appearance.MinTextScale, M3Appearance.MaxTextScale, 0.05, Format = "%.2fx")]
	[Setting("Text size", "Scales the text, on top of Dalamud's own font size.", Keywords = "font scale")]
	public float UiTextScale { get; set; } = 1f;

	[Node("interface")]
	[SettingRange(M3.MinTextContrast, M3.MaxTextContrast, 0.05, Format = "%.0f%%", DisplayFactor = 100f)]
	[Setting("Text contrast", "Brightens text and descriptions against the background. 0% is the standard look.")]
	public float UiTextContrast { get; set; }

	[Node("interface")]
	[SettingRange(M3Appearance.MinElementScale, M3Appearance.MaxElementScale, 0.05, Format = "%.2fx")]
	[Setting("Control size", "Scales buttons, switches, fields and the other controls.")]
	public float UiElementScale { get; set; } = 1f;

	[Node("interface")]
	[SettingRange(M3Appearance.MinPaddingScale, M3Appearance.MaxPaddingScale, 0.05, Format = "%.2fx")]
	[Setting("Spacing", "Scales the space around and between things, without resizing them.", Keywords = "padding")]
	public float UiPaddingScale { get; set; } = 1f;

	[Node("interface")]
	[SettingRange(M3Appearance.MinMotionScale, M3Appearance.MaxMotionScale, 0.05, Format = "%.0f%%", DisplayFactor = 100f)]
	[Setting("Animation length", "How long animations take, such as folding a window or opening a card. 0% turns them off.", Keywords = "motion")]
	public float UiMotionScale { get; set; } = 1f;

	[Node("interface")]
	[Setting("Compact layout", "Tighter padding and shorter rows, so more fits on screen.")]
	public bool UiCompactLayout { get; set; }

	[Node("interface")]
	[Setting("Inline descriptions", "Show each setting's description under its name. Turn it off to show descriptions on hover instead.")]
	public bool UiInlineDescriptions { get; set; } = true;

	[Node("interface")]
	[Setting("Icons-only sidebar", "Turn the sidebar into a narrow strip of icons. Hover an icon to see its name.")]
	public bool UiIconSidebar { get; set; }

	[Node("interface")]
	public Dictionary<string, float> WindowOpacities
	{
		get;
		set => field = M3WindowAppearanceStore.NormalizeOpacities(value);
	} = [];

	[Node("interface")]
	public Dictionary<string, float> WindowBlurs
	{
		get;
		set => field = M3WindowAppearanceStore.NormalizeBlurs(value);
	} = [];

	bool IM3Settings.UiDescriptionTooltips => !UiInlineDescriptions;

	internal (float Min, float Max) ZoomLimits => (MathF.Min(ZoomMin, ZoomMax), MathF.Max(ZoomMin, ZoomMax));

	internal (float Min, float Max) FovLimits => (MathF.Min(FovMin, FovMax), MathF.Max(FovMin, FovMax));
}
