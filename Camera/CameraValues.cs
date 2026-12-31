using EasyZoomReborn.Core;
using EasyZoomReborn.Presets;
using System;

namespace EasyZoomReborn.Camera;

internal static class CameraValues
{
	private static CameraPreset? Preset => EasyZoomRebornPlugin.Presets.Active;

	public static (float Min, float Max) ZoomLimits => Ordered(PresetValues.ZoomMin.Resolve(Preset), PresetValues.ZoomMax.Resolve(Preset));

	public static (float Min, float Max) FovLimits => Ordered(PresetValues.FovMin.Resolve(Preset), PresetValues.FovMax.Resolve(Preset));

	public static float ZoomSpeed => PresetValues.ZoomSpeed.Resolve(Preset);

	public static bool ScaleZoomSpeed => PresetValues.ScaleZoomSpeed.Resolve(Preset);

	public static float LookDownLimit => PresetValues.LookDownLimit.Resolve(Preset);

	public static float LookUpLimit => PresetValues.LookUpLimit.Resolve(Preset);

	public static bool NoCollision => PresetValues.NoCollision.Resolve(Preset);

	public static float SideOffset => PresetValues.SideOffset.Resolve(Preset);

	public static float HeightOffset => PresetValues.HeightOffset.Resolve(Preset);

	public static float? Height
	{
		get
		{
			var config = EasyZoomRebornPlugin.Configuration;
			return PresetValues.Height.Get(Preset) ?? (config.OverrideLookAtHeightOffset ? config.LookAtHeightOffset : null);
		}
	}

	private static (float Min, float Max) Ordered(float a, float b)
	{
		return (MathF.Min(a, b), MathF.Max(a, b));
	}
}
