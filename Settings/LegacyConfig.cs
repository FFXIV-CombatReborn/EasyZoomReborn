using Newtonsoft.Json.Linq;
using System;

namespace EasyZoomReborn.Settings;

internal static class LegacyConfig
{
	public static JObject Convert(JObject root)
	{
		if (root["NoCollision2"] is { } collision)
		{
			root[nameof(Configuration.NoCollision)] = collision.DeepClone();
		}

		ToDegrees(root, nameof(Configuration.FovMin));
		ToDegrees(root, nameof(Configuration.FovMax));

		if (root[nameof(Configuration.OverrideLookAtHeightOffset)] == null
			&& root[nameof(Configuration.LookAtHeightOffset)] is { Type: JTokenType.Float or JTokenType.Integer } height)
		{
			root[nameof(Configuration.OverrideLookAtHeightOffset)] = height.Value<double>() != 0d;
		}

		return root;
	}

	private static void ToDegrees(JObject root, string key)
	{
		if (root[key] is { Type: JTokenType.Float or JTokenType.Integer } radians)
		{
			root[key] = radians.Value<double>() * 180d / Math.PI;
		}
	}
}
