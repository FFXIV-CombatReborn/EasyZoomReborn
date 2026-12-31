using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EasyZoomReborn.Settings;
using RebornMaterial;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace EasyZoomReborn.UI;

internal static class SettingRows
{
	public delegate bool RowDraw<T, TState>(ConfigSetting<T> setting, TState state, string description, bool enabled, ref T value);

	private static float ActionSize => 22f * M3.Scale;

	public static M3SettingsEntry Entry(ConfigSetting setting, Action draw, Func<bool>? visible = null)
	{
		return new M3SettingsEntry(setting.SearchText, draw, visible);
	}

	public static M3SettingsEntry SwitchEntry(string key)
	{
		var setting = ConfigSchema.Get<bool>(key);
		return Entry(setting, () => Switch(setting));
	}

	public static M3SettingsEntry SliderEntry(string key)
	{
		var setting = ConfigSchema.Get<float>(key);
		return Entry(setting, () => Slider(setting));
	}

	public static bool Switch(ConfigSetting<bool> setting, bool available = true, string? description = null)
	{
		return Row(setting, 0, static (ConfigSetting<bool> s, int _, string text, bool on, ref bool value) =>
			M3Widgets.RowSwitch(s.RowLabel, ref value, text, on), available, description);
	}

	public static bool Slider(ConfigSetting<float> setting, bool available = true, string? description = null)
	{
		return Row(setting, 0, static (ConfigSetting<float> s, int _, string text, bool on, ref float value) =>
		{
			var range = s.Range!;
			var factor = range.DisplayFactor;
			var shown = value * factor;
			if (!M3Widgets.RowDragFloat(s.RowLabel, ref shown, (float)range.SliderMin * factor, (float)range.SliderMax * factor, range.Format, text,
					enabled: on, step: (float)range.Step * factor))
			{
				return false;
			}

			value = shown / factor;
			return true;
		}, available, description);
	}

	public static bool Number(ConfigSetting<float> setting, float min, float max, float step, string? unit = null)
	{
		return Row(setting, (Min: min, Max: max, Step: step, Unit: unit), static (ConfigSetting<float> s, (float Min, float Max, float Step, string? Unit) limits, string text, bool on, ref float value) =>
			M3Widgets.RowNumber(s.RowLabel, ref value, limits.Step, limits.Min, limits.Max, s.Range!.Format, limits.Unit, text, on));
	}

	public static bool BoundedSlider(ConfigSetting<float> setting, float min, float max, string format, bool logarithmic = false)
	{
		return Row(setting, (Min: min, Max: max, Format: format, Logarithmic: logarithmic), static (ConfigSetting<float> s, (float Min, float Max, string Format, bool Logarithmic) options, string text, bool on, ref float value) =>
		{
			var shown = Math.Clamp(value, options.Min, options.Max);
			if (!M3Widgets.RowDragFloat(s.RowLabel, ref shown, options.Min, options.Max, options.Format, text, options.Logarithmic, on))
			{
				return false;
			}

			value = shown;
			return true;
		});
	}

	public static bool ColorChoices(ConfigSetting<Vector4> setting, M3ColorChoice[] choices)
	{
		return Row(setting, choices, static (ConfigSetting<Vector4> s, M3ColorChoice[] presets, string text, bool on, ref Vector4 value) =>
			M3Widgets.RowColorChoices(s.RowLabel, ref value, presets, text, enabled: on));
	}

	public static bool Row<T, TState>(ConfigSetting<T> setting, TState state, RowDraw<T, TState> draw, bool available = true, string? description = null)
	{
		var store = ConfigStore.Instance;
		var text = description ?? setting.Description;
		var enabled = available;
		var owner = store.OverrideOwner(setting);
		if (available && setting.Blocker(store.Config) is { } blocker)
		{
			text = setting.BlockedText(blocker, text);
			enabled = false;
		}
		else if (owner != null)
		{
			text = setting.OverrideText(owner, text).Text;
		}

		var current = setting.Get(store.Config);
		var value = current;
		var start = ImGui.GetCursorScreenPos();
		M3SettingRow.ReserveNext(ActionSize);
		bool changed;
		try
		{
			changed = draw(setting, state, text, enabled, ref value);
		}
		finally
		{
			M3SettingRow.ReserveNext(0f);
		}

		DrawAction(store, setting, owner, start);
		if (!changed || EqualityComparer<T>.Default.Equals(value, current))
		{
			return false;
		}

		if (ImGui.IsAnyItemActive())
		{
			store.Draft(setting, value);
		}
		else
		{
			store.Set(setting, value);
		}

		return true;
	}

	private static void DrawAction(ConfigStore store, ConfigSetting setting, string? owner, Vector2 start)
	{
		var row = M3SettingRow.ReservedRow;
		if ((owner == null && !store.IsStored(setting)) || row.AccessorySize <= 0f || row.Min.Y < start.Y - 0.5f)
		{
			return;
		}

		var end = ImGui.GetCursorScreenPos();
		ImGui.SetCursorScreenPos(row.AccessoryPosition);
		if (owner != null)
		{
			var tertiary = M3.Scheme.Tertiary;
			ImGui.GetWindowDrawList().AddRectFilled(row.Min, row.Max, M3.U32(tertiary, 0.12f), M3.ShapeMedium);
			_ = M3Widgets.IconButton(setting.OverrideId, FontAwesomeIcon.Plug, setting.OverrideText(owner, setting.Description).Tooltip, tint: tertiary,
				diameter: row.AccessorySize);
		}
		else if (M3Widgets.IconButton(setting.ResetId, FontAwesomeIcon.Undo, setting.ResetTooltip, tint: M3.Scheme.Primary, diameter: row.AccessorySize))
		{
			ResetWithUndo([setting], $"{setting.Label} reset to its default.");
		}

		ImGui.SetCursorScreenPos(end);
	}

	public static void ResetWithUndo(ConfigSetting[] settings, string message)
	{
		var store = ConfigStore.Instance;
		List<(ConfigSetting Setting, object? Value)> previous = [];
		foreach (var setting in settings)
		{
			if (store.IsStored(setting))
			{
				previous.Add((setting, setting.GetBoxed(store.Config)));
			}

			store.Reset(setting);
		}

		M3Snackbar.Show(message, "Undo", () =>
		{
			foreach (var (setting, value) in previous)
			{
				store.Set(setting, value);
			}
		});
	}
}
