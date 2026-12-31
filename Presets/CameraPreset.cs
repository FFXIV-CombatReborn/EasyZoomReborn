using EasyZoomReborn.Settings;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace EasyZoomReborn.Presets;

[JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
public sealed class CameraPreset
{
	public const int MaxNameLength = 40;

	private string? _statesText;

	public string Id { get; set; } = NewId();
	public string Name { get; set; } = "New preset";
	public bool Automatic { get; set; } = true;
	public List<string> States { get; set; } = [];

	public float? ZoomMin { get; set; }
	public float? ZoomMax { get; set; }
	public float? ZoomSpeed { get; set; }
	public bool? ScaleZoomSpeed { get; set; }
	public float? StartZoom { get; set; }
	public float? FovMin { get; set; }
	public float? FovMax { get; set; }
	public float? StartFov { get; set; }
	public float? LookDownLimit { get; set; }
	public float? LookUpLimit { get; set; }
	public bool? NoCollision { get; set; }
	public float? LookAtHeightOffset { get; set; }
	public float? SideOffset { get; set; }
	public float? HeightOffset { get; set; }

	[JsonExtensionData]
	public IDictionary<string, JToken>? Unknown { get; set; }

	internal string DisplayName => string.IsNullOrWhiteSpace(Name) ? "Unnamed preset" : Name;

	internal string StatesText => _statesText ??= DescribeStates();

	internal void ToggleState(string key)
	{
		if (!States.Remove(key))
		{
			States.Add(key);
		}

		_statesText = null;
	}

	internal CameraPreset Duplicate()
	{
		var copy = (CameraPreset)ConfigJson.ToValue(ConfigJson.ToToken(this), typeof(CameraPreset))!;
		copy.Id = NewId();
		copy.Name = Shorten($"{DisplayName} copy");
		return copy;
	}

	internal static List<CameraPreset> Normalize(List<CameraPreset>? presets)
	{
		var result = new List<CameraPreset>();
		if (presets == null)
		{
			return result;
		}

		var ids = new HashSet<string>(StringComparer.Ordinal);
		foreach (var preset in presets)
		{
			if (preset == null)
			{
				continue;
			}

			preset.Name = Shorten(preset.Name ?? string.Empty);
			while (string.IsNullOrWhiteSpace(preset.Id) || !ids.Add(preset.Id))
			{
				preset.Id = NewId();
			}

			var states = new List<string>();
			foreach (var state in preset.States ?? [])
			{
				if (!string.IsNullOrWhiteSpace(state) && !states.Contains(state))
				{
					states.Add(state);
				}
			}

			preset.States = states;
			preset._statesText = null;
			foreach (var value in PresetValues.All)
			{
				value.Sanitize(preset);
			}

			result.Add(preset);
		}

		return result;
	}

	private string DescribeStates()
	{
		if (!Automatic || States.Count == 0)
		{
			return "Manual";
		}

		var labels = new List<string>();
		foreach (var key in States)
		{
			labels.Add(PresetState.Find(key)?.Label ?? key);
		}

		return string.Join(" + ", labels);
	}

	internal void SetAutomatic(bool automatic)
	{
		Automatic = automatic;
		_statesText = null;
	}

	private static string Shorten(string name)
	{
		return name.Length > MaxNameLength ? name[..MaxNameLength] : name;
	}

	private static string NewId()
	{
		return Guid.NewGuid().ToString("N")[..8];
	}
}
