using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

namespace EasyZoomReborn.Settings;

internal static class ConfigJson
{
	private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
	{
		TypeNameHandling = TypeNameHandling.None,
		ObjectCreationHandling = ObjectCreationHandling.Replace,
		NullValueHandling = NullValueHandling.Include,
		DateParseHandling = DateParseHandling.None,
		Culture = CultureInfo.InvariantCulture,
		Converters = { new ColorConverter(), new StringEnumConverter() },
	});

	public static JObject ParseObject(string text)
	{
		using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
		var root = JObject.Load(reader);
		while (reader.Read())
		{
			if (reader.TokenType != JsonToken.Comment)
			{
				throw new JsonReaderException("The file has content after its end.");
			}
		}

		return root;
	}

	public static JToken ToToken(object? value)
	{
		return value == null ? JValue.CreateNull() : JToken.FromObject(value, Serializer);
	}

	public static object? ToValue(JToken token, Type type)
	{
		return token.Type == JTokenType.Null ? null : token.ToObject(type, Serializer);
	}

	public static string Write(JToken token, bool indented)
	{
		return token.ToString(indented ? Formatting.Indented : Formatting.None);
	}

	public static JObject Sorted(JObject source)
	{
		var properties = new List<JProperty>(source.Properties());
		properties.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));
		var result = new JObject();
		foreach (var property in properties)
		{
			result.Add(property.Name, property.Value.DeepClone());
		}

		return result;
	}

	public static void RemoveTypeNames(JToken token)
	{
		if (token is JObject item)
		{
			item.Remove("$type");
		}

		foreach (var child in token.Children())
		{
			RemoveTypeNames(child);
		}
	}

	public static string Format(object? value)
	{
		return value switch
		{
			null => "null",
			bool flag => flag ? "true" : "false",
			string text => text,
			Enum choice => choice.ToString(),
			Vector4 color => ConfigColor.Format(color),
			IFormattable number when value.GetType().IsPrimitive => number.ToString(null, CultureInfo.InvariantCulture),
			_ => Write(ToToken(value), false),
		};
	}

	public static bool TryParse(ConfigSetting setting, string text, out object? value, out string error)
	{
		value = null;
		error = string.Empty;
		var type = setting.ValueType;
		var trimmed = text.Trim();
		try
		{
			if (type == typeof(string))
			{
				value = text;
				return true;
			}

			if (type == typeof(bool))
			{
				value = trimmed.ToLowerInvariant() switch
				{
					"true" or "on" => true,
					"false" or "off" => false,
					_ => null,
				};
				error = value == null ? $"'{text}' is not true, false, on or off." : string.Empty;
				return value != null;
			}

			if (type.IsEnum)
			{
				if (Enum.TryParse(type, trimmed, true, out value))
				{
					return true;
				}

				error = $"'{text}' is not one of: {string.Join(", ", Enum.GetNames(type))}.";
				return false;
			}

			if (type == typeof(Vector4))
			{
				if (ConfigColor.TryParse(trimmed, out var color))
				{
					value = color;
					return true;
				}

				error = $"'{text}' is not a color such as #024A8A.";
				return false;
			}

			value = type.IsPrimitive
				? Convert.ChangeType(trimmed, type, CultureInfo.InvariantCulture)
				: ToValue(JToken.Parse(trimmed), type);
			return true;
		}
		catch (Exception ex)
		{
			error = $"'{text}' can't be used for {setting.Path}: {ex.Message}";
			return false;
		}
	}
}

internal static class ConfigColor
{
	public static string Format(Vector4 color)
	{
		return $"#{ToByte(color.X):X2}{ToByte(color.Y):X2}{ToByte(color.Z):X2}{ToByte(color.W):X2}";
	}

	public static Vector4 Read(JToken token)
	{
		if (token.Type == JTokenType.String && TryParse(token.Value<string>()!, out var color))
		{
			return color;
		}

		if (token is JObject components && components["X"] != null && components["Y"] != null && components["Z"] != null)
		{
			return new Vector4(components.Value<float>("X"), components.Value<float>("Y"), components.Value<float>("Z"),
				components["W"] == null ? 1f : components.Value<float>("W"));
		}

		throw new JsonSerializationException("The value is not a color.");
	}

	public static bool TryParse(string text, out Vector4 color)
	{
		color = default;
		var digits = text.AsSpan().Trim().TrimStart('#');
		if (digits.Length is not (6 or 8) || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var packed))
		{
			return false;
		}

		if (digits.Length == 6)
		{
			packed = (packed << 8) | 0xFF;
		}

		color = new Vector4((packed >> 24) / 255f, ((packed >> 16) & 0xFF) / 255f, ((packed >> 8) & 0xFF) / 255f, (packed & 0xFF) / 255f);
		return true;
	}

	public static Vector4 Quantize(Vector4 color)
	{
		return new Vector4(ToByte(color.X) / 255f, ToByte(color.Y) / 255f, ToByte(color.Z) / 255f, ToByte(color.W) / 255f);
	}

	private static byte ToByte(float component)
	{
		return (byte)MathF.Round(Math.Clamp(component, 0f, 1f) * 255f);
	}
}

internal sealed class ColorConverter : JsonConverter<Vector4>
{
	public override void WriteJson(JsonWriter writer, Vector4 value, JsonSerializer serializer)
	{
		writer.WriteValue(ConfigColor.Format(value));
	}

	public override Vector4 ReadJson(JsonReader reader, Type objectType, Vector4 existingValue, bool hasExistingValue, JsonSerializer serializer)
	{
		return ConfigColor.Read(JToken.Load(reader));
	}
}
