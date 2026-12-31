using EasyZoomReborn.Settings;
using RebornMaterial;
using System;

namespace EasyZoomReborn.Presets;

internal abstract class PresetValue(string label, string description)
{
	public string Label { get; } = label;
	public string Description { get; } = description;

	public abstract string Node { get; }

	public abstract bool IsSet(CameraPreset preset);

	public abstract void Include(CameraPreset preset);

	public abstract void Clear(CameraPreset preset);

	public abstract void Sanitize(CameraPreset preset);

	public abstract bool Draw(CameraPreset preset);
}

internal sealed class PresetValue<T> : PresetValue where T : struct
{
	public delegate bool RowDraw(PresetValue<T> value, ref T current);

	private readonly Func<CameraPreset, T?> _get;
	private readonly Action<CameraPreset, T?> _set;
	private readonly RowDraw _draw;

	public PresetValue(string key, Func<CameraPreset, T?> get, Action<CameraPreset, T?> set, RowDraw draw, string? label = null, string? description = null)
		: this(ConfigSchema.Get<T>(key), get, set, draw, label, description)
	{
	}

	private PresetValue(ConfigSetting<T> setting, Func<CameraPreset, T?> get, Action<CameraPreset, T?> set, RowDraw draw, string? label, string? description)
		: base(label ?? setting.Label, description ?? setting.Description)
	{
		Setting = setting;
		_get = get;
		_set = set;
		_draw = draw;
	}

	public ConfigSetting<T> Setting { get; }

	public override string Node => Setting.Node.Key;

	public T? Get(CameraPreset? preset)
	{
		return preset != null && ConfigStore.Instance.OverrideOwner(Setting) == null ? _get(preset) : null;
	}

	public T Resolve(CameraPreset? preset)
	{
		return Get(preset) ?? Setting.Get(ConfigStore.Instance.Config);
	}

	public override bool IsSet(CameraPreset preset)
	{
		return _get(preset) != null;
	}

	public override void Include(CameraPreset preset)
	{
		_set(preset, Setting.Get(ConfigStore.Instance.Config));
	}

	public override void Clear(CameraPreset preset)
	{
		_set(preset, null);
	}

	public override void Sanitize(CameraPreset preset)
	{
		if (_get(preset) is { } value)
		{
			var validated = ConfigValidation.Validate(Setting, value, out var valid);
			_set(preset, valid ? (T)validated! : null);
		}
	}

	public override bool Draw(CameraPreset preset)
	{
		if (_get(preset) is not { } value || !_draw(this, ref value))
		{
			return false;
		}

		_set(preset, value);
		Sanitize(preset);
		return true;
	}
}

internal static class PresetValues
{
	public static readonly PresetValue<float> ZoomMin = new(nameof(Configuration.ZoomMin), static p => p.ZoomMin, static (p, v) => p.ZoomMin = v, Number(0.5f));
	public static readonly PresetValue<float> ZoomMax = new(nameof(Configuration.ZoomMax), static p => p.ZoomMax, static (p, v) => p.ZoomMax = v, Number(5f));
	public static readonly PresetValue<float> ZoomSpeed = new(nameof(Configuration.ZoomSpeed), static p => p.ZoomSpeed, static (p, v) => p.ZoomSpeed = v, Slider);
	public static readonly PresetValue<bool> ScaleZoomSpeed = new(nameof(Configuration.ScaleZoomSpeed), static p => p.ScaleZoomSpeed, static (p, v) => p.ScaleZoomSpeed = v, Switch);
	public static readonly PresetValue<float> StartZoom = new(nameof(Configuration.LoginZoom), static p => p.StartZoom, static (p, v) => p.StartZoom = v, Number(1f),
		"Starting zoom", "Moves the camera to this distance when the preset turns on, and back when it turns off.");
	public static readonly PresetValue<float> FovMin = new(nameof(Configuration.FovMin), static p => p.FovMin, static (p, v) => p.FovMin = v, Number(1f, "\u00b0"));
	public static readonly PresetValue<float> FovMax = new(nameof(Configuration.FovMax), static p => p.FovMax, static (p, v) => p.FovMax = v, Number(1f, "\u00b0"));
	public static readonly PresetValue<float> StartFov = new(nameof(Configuration.LoginFov), static p => p.StartFov, static (p, v) => p.StartFov = v, Number(1f, "\u00b0"),
		"Starting field of view", "Changes to this field of view when the preset turns on, and back when it turns off.");
	public static readonly PresetValue<float> LookDownLimit = new(nameof(Configuration.LookDownLimit), static p => p.LookDownLimit, static (p, v) => p.LookDownLimit = v, Number(1f, "\u00b0"));
	public static readonly PresetValue<float> LookUpLimit = new(nameof(Configuration.LookUpLimit), static p => p.LookUpLimit, static (p, v) => p.LookUpLimit = v, Number(1f, "\u00b0"));
	public static readonly PresetValue<bool> NoCollision = new(nameof(Configuration.NoCollision), static p => p.NoCollision, static (p, v) => p.NoCollision = v, Switch);
	public static readonly PresetValue<float> Height = new(nameof(Configuration.LookAtHeightOffset), static p => p.LookAtHeightOffset, static (p, v) => p.LookAtHeightOffset = v, Slider);
	public static readonly PresetValue<float> SideOffset = new(nameof(Configuration.SideOffset), static p => p.SideOffset, static (p, v) => p.SideOffset = v, Slider);
	public static readonly PresetValue<float> HeightOffset = new(nameof(Configuration.HeightOffset), static p => p.HeightOffset, static (p, v) => p.HeightOffset = v, Slider);

	public static readonly PresetValue[] All =
		[ZoomMin, ZoomMax, ZoomSpeed, ScaleZoomSpeed, StartZoom, FovMin, FovMax, StartFov, LookDownLimit, LookUpLimit, NoCollision, Height, SideOffset, HeightOffset];

	private static PresetValue<float>.RowDraw Number(float step, string? unit = null)
	{
		return (PresetValue<float> value, ref float current) =>
		{
			var range = value.Setting.Range!;
			return M3Widgets.RowNumber(value.Label, ref current, step, (float)range.Min, (float)range.Max, range.Format, unit, value.Description);
		};
	}

	private static bool Slider(PresetValue<float> value, ref float current)
	{
		var range = value.Setting.Range!;
		return M3Widgets.RowDragFloat(value.Label, ref current, (float)range.Min, (float)range.Max, range.Format, value.Description, step: (float)range.Step);
	}

	private static bool Switch(PresetValue<bool> value, ref bool current)
	{
		return M3Widgets.RowSwitch(value.Label, ref current, value.Description);
	}
}
