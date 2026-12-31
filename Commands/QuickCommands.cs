using EasyZoomReborn.Camera;
using EasyZoomReborn.Core;
using EasyZoomReborn.Presets;
using EasyZoomReborn.Settings;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace EasyZoomReborn.Commands;

internal static unsafe class QuickCommands
{
	private const float DegreesPerRadian = 180f / MathF.PI;
	private const string NoCamera = "The game camera isn't ready yet. Try again once your character has loaded.";

	private static readonly ConfigSetting<bool> NoCollision = ConfigSchema.Get<bool>(nameof(Configuration.NoCollision));

	public static (string Message, bool Failed) Run(ConfigStore store, string verb, string value)
	{
		return verb switch
		{
			"zoom" => Zoom(value),
			"fov" => Fov(value),
			"collision" => Collision(store, value),
			"preset" => Preset(store.Config.Presets, value),
			"freecam" => FreeCam(value),
			_ => ($"Unknown option \"{verb}\". Use zoom, fov, collision, preset, freecam or cfg.", true),
		};
	}

	private static (string Message, bool Failed) Zoom(string value)
	{
		var cam = CameraController.Current;
		if (cam == null)
		{
			return (NoCamera, true);
		}

		var limits = CameraValues.ZoomLimits;
		if (value.Length == 0)
		{
			return ($"Zoom is {Text(cam->Distance)}. {Describe(limits)}", false);
		}

		if (!TryParse(value, out var requested))
		{
			return ($"\"{value}\" is not a number. Try {EasyZoomRebornPlugin.Command} zoom 15.", true);
		}

		if (EasyZoomRebornPlugin.FreeCam.Active)
		{
			return ("You can't change the zoom while free cam is on.", true);
		}

		var applied = Math.Clamp(requested, limits.Min, limits.Max);
		cam->Distance = applied;
		return (applied == requested ? string.Empty : $"Zoom set to {Text(applied)}. {Describe(limits)}", false);
	}

	private static (string Message, bool Failed) Fov(string value)
	{
		var cam = CameraController.Current;
		if (cam == null)
		{
			return (NoCamera, true);
		}

		var limits = CameraValues.FovLimits;
		if (value.Length == 0)
		{
			return ($"Field of view is {Text(cam->FoV * DegreesPerRadian)}\u00b0. {Describe(limits)}", false);
		}

		if (!TryParse(value.TrimEnd('\u00b0'), out var requested))
		{
			return ($"\"{value}\" is not a number. Try {EasyZoomRebornPlugin.Command} fov 44.", true);
		}

		var applied = Math.Clamp(requested, limits.Min, limits.Max);
		cam->FoV = applied / DegreesPerRadian;
		return (applied == requested ? string.Empty : $"Field of view set to {Text(applied)}\u00b0. {Describe(limits)}", false);
	}

	private static (string Message, bool Failed) Collision(ConfigStore store, string value)
	{
		if (!EasyZoomRebornPlugin.Camera.CollisionAvailable)
		{
			return ("Camera collision can't be changed until the plugin is updated for this game version.", true);
		}

		bool collide;
		switch (value.ToLowerInvariant())
		{
			case "":
				collide = CameraValues.NoCollision;
				break;
			case "on":
				collide = true;
				break;
			case "off":
				collide = false;
				break;
			default:
				return ($"\"{value}\" is not on or off. Try {EasyZoomRebornPlugin.Command} collision off.", true);
		}

		_ = store.Set(NoCollision, !collide);
		var state = collide ? "on" : "off";
		return CameraValues.NoCollision == !collide
			? ($"Camera collision is {state}.", false)
			: ($"Camera collision is set to {state}, but the preset \"{EasyZoomRebornPlugin.Presets.Active?.DisplayName}\" overrides that while it's active.", false);
	}

	private static (string Message, bool Failed) FreeCam(string value)
	{
		var freeCam = EasyZoomRebornPlugin.FreeCam;
		return value.ToLowerInvariant() switch
		{
			"" => freeCam.Toggle(),
			"on" => freeCam.Start(),
			"off" => freeCam.Stop(),
			_ => ($"\"{value}\" is not on or off. Try {EasyZoomRebornPlugin.Command} freecam off.", true),
		};
	}

	private static (string Message, bool Failed) Preset(List<CameraPreset> presets, string value)
	{
		var manager = EasyZoomRebornPlugin.Presets;
		if (presets.Count == 0)
		{
			return ("You have no presets yet. Add one on the Presets page.", true);
		}

		if (value.Length == 0)
		{
			var names = new List<string>();
			foreach (var preset in presets)
			{
				names.Add(preset.DisplayName);
			}

			var current = manager.Active is { } active ? $"\"{active.DisplayName}\" is active{(manager.IsPicked ? " because you turned it on" : string.Empty)}." : "No preset is active.";
			return ($"{current} Your presets: {string.Join(", ", names)}.", false);
		}

		if (value.Equals("auto", StringComparison.OrdinalIgnoreCase))
		{
			manager.Pick(null);
			return ("Presets will switch automatically again.", false);
		}

		var matches = Match(presets, value);
		if (matches.Count != 1)
		{
			return ($"{(matches.Count == 0 ? "No preset matches" : "Several presets match")} \"{value}\".", true);
		}

		manager.Pick(matches[0]);
		return ($"\"{matches[0].DisplayName}\" is active until you run {EasyZoomRebornPlugin.Command} preset auto.", false);
	}

	private static List<CameraPreset> Match(List<CameraPreset> presets, string name)
	{
		var partial = new List<CameraPreset>();
		foreach (var preset in presets)
		{
			if (preset.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return [preset];
			}

			if (preset.DisplayName.Contains(name, StringComparison.OrdinalIgnoreCase))
			{
				partial.Add(preset);
			}
		}

		return partial;
	}

	private static bool TryParse(string value, out float number)
	{
		return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);
	}

	private static string Describe((float Min, float Max) limits)
	{
		return $"Your limits are {Text(limits.Min)} to {Text(limits.Max)}.";
	}

	private static string Text(float value)
	{
		return value.ToString("0.##", CultureInfo.InvariantCulture);
	}
}
