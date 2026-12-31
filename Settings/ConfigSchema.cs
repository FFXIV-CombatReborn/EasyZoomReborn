using System.Collections.Generic;
using System.Reflection;
using System;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

namespace EasyZoomReborn.Settings;

internal sealed class ConfigNodeInfo
{
	private readonly List<ConfigSetting> _settings = [];

	internal ConfigNodeInfo(ConfigNodeAttribute attribute)
	{
		Key = attribute.Key;
		Version = attribute.Version;
		Retired = new HashSet<string>(attribute.Retired, StringComparer.Ordinal);
		Migrations = ConfigMigrations.For(Key);
		if (Key != Key.ToLowerInvariant())
		{
			throw new InvalidOperationException($"Config node key '{Key}' must be lowercase.");
		}

		if (Migrations.Count != Version - 1)
		{
			throw new InvalidOperationException($"Config node {Key} is version {Version} but has {Migrations.Count} migration steps.");
		}
	}

	public string Key { get; }
	public int Version { get; }
	public IReadOnlySet<string> Retired { get; }
	public IReadOnlyList<Func<JObject, JObject>> Migrations { get; }
	public IReadOnlyList<ConfigSetting> Settings => _settings;

	public ConfigSetting? Find(string key, StringComparison comparison = StringComparison.Ordinal)
	{
		foreach (var setting in _settings)
		{
			if (setting.Key.Equals(key, comparison))
			{
				return setting;
			}
		}

		foreach (var setting in _settings)
		{
			foreach (var former in setting.FormerKeys)
			{
				if (former.Equals(key, comparison))
				{
					return setting;
				}
			}
		}

		return null;
	}

	internal void Add(ConfigSetting setting)
	{
		foreach (var key in (string[])[setting.Key, .. setting.FormerKeys])
		{
			if (Retired.Contains(key) || Find(key) != null)
			{
				throw new InvalidOperationException($"The key {Key}.{key} of {setting.Path} is retired or used twice.");
			}
		}

		_settings.Add(setting);
		_settings.Sort(static (a, b) => string.CompareOrdinal(a.Key, b.Key));
	}
}

internal static class ConfigSchema
{
	private static readonly List<ConfigSetting> SettingList = [];
	private static readonly List<ConfigNodeInfo> NodeList = Build();

	public static IReadOnlyList<ConfigNodeInfo> Nodes => NodeList;

	public static IReadOnlyList<ConfigSetting> AllSettings => SettingList;

	public static ConfigNodeInfo? FindNode(string key, StringComparison comparison = StringComparison.Ordinal)
	{
		foreach (var node in NodeList)
		{
			if (node.Key.Equals(key, comparison))
			{
				return node;
			}
		}

		return null;
	}

	public static ConfigSetting? FindPath(string? path)
	{
		var dot = path?.LastIndexOf('.') ?? -1;
		return dot > 0
			? FindNode(path![..dot], StringComparison.OrdinalIgnoreCase)?.Find(path[(dot + 1)..], StringComparison.OrdinalIgnoreCase)
			: null;
	}

	public static ConfigSetting<T> Get<T>(string key)
	{
		foreach (var setting in SettingList)
		{
			if (setting.Key == key)
			{
				return setting as ConfigSetting<T> ?? throw new ArgumentException($"{key} is not a {typeof(T).Name} setting.");
			}
		}

		throw new ArgumentException($"{key} is not a setting.");
	}

	private static List<ConfigNodeInfo> Build()
	{
		var nodes = new List<ConfigNodeInfo>();
		foreach (var attribute in typeof(Configuration).GetCustomAttributes<ConfigNodeAttribute>())
		{
			nodes.Add(new ConfigNodeInfo(attribute));
		}

		var defaults = new Configuration();
		foreach (var property in typeof(Configuration).GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (property is not { CanRead: true, SetMethod.IsPublic: true } || property.IsDefined(typeof(JsonIgnoreAttribute)))
			{
				continue;
			}

			var key = property.GetCustomAttribute<NodeAttribute>()?.Key;
			var node = nodes.Find(candidate => candidate.Key == key)
				?? throw new InvalidOperationException($"{property.Name} names no known config node.");
			var setting = ConfigSetting.Create(node, property);
			setting.DefaultToken = ConfigJson.ToToken(setting.GetBoxed(defaults));
			node.Add(setting);
		}

		nodes.Sort(static (a, b) => string.CompareOrdinal(a.Key, b.Key));
		foreach (var node in nodes)
		{
			foreach (var setting in node.Settings)
			{
				SettingList.Add(setting);
				if (setting.DependsOnKey is { } key)
				{
					setting.DependsOn = node.Find(key) as ConfigSetting<bool>
						?? throw new InvalidOperationException($"{setting.Path} depends on {node.Key}.{key}, which is not a switch in the same node.");
				}
			}
		}

		return nodes;
	}
}

internal static class ConfigMigrations
{
	private static readonly Dictionary<string, Func<JObject, JObject>[]> Steps = new(StringComparer.Ordinal);

	public static IReadOnlyList<Func<JObject, JObject>> For(string node)
	{
		return Steps.GetValueOrDefault(node) ?? [];
	}
}
