using System.Collections;
using System.Numerics;
using System;

namespace EasyZoomReborn.Settings;

internal static class ConfigValidation
{
	public static object? Validate(ConfigSetting setting, object? value, out bool valid)
	{
		valid = true;
		var type = setting.ValueType;
		if (value == null && type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type))
		{
			return Activator.CreateInstance(type);
		}

		if (!type.IsInstanceOfType(value) || !IsUsable(type, value))
		{
			valid = false;
			return setting.CreateDefault();
		}

		if (value is Vector4 color)
		{
			return ConfigColor.Quantize(setting.Display?.AllowTransparency == true ? color : color with { W = 1f });
		}

		if (setting.Range is not { } range || !type.IsPrimitive)
		{
			return value;
		}

		var number = Math.Clamp(Convert.ToDouble(value), range.Min, range.Max);
		var floating = type == typeof(float) || type == typeof(double);
		return Convert.ChangeType(floating ? Math.Round(number, StepDecimals(range.Step)) : number, type);
	}

	private static bool IsUsable(Type type, object? value)
	{
		return value switch
		{
			float number => float.IsFinite(number),
			double number => double.IsFinite(number),
			Vector4 color => float.IsFinite(color.X) && float.IsFinite(color.Y) && float.IsFinite(color.Z) && float.IsFinite(color.W),
			Enum => Enum.IsDefined(type, value),
			_ => true,
		};
	}

	private static int StepDecimals(double step)
	{
		var decimals = 0;
		while (decimals < 6 && Math.Abs(step - Math.Round(step, decimals)) > 1e-9)
		{
			decimals++;
		}

		return decimals;
	}
}
