using System.Collections.Generic;
using System;

namespace EasyZoomReborn.Settings;

internal static class ConfigCommand
{
	private const string TemporaryFlag = " --temp";
	private const string Usage = "Usage: /ez cfg list [node] | get <path> | set <path> <value> [--temp] | reset <path or node> | clear-temp";
	private const int MaxListedMatches = 15;
	private const int MaxValueLength = 160;

	public static List<string> Run(ConfigStore store, string arguments)
	{
		var (verb, rest) = SplitFirst(arguments);
		return verb.ToLowerInvariant() switch
		{
			"list" => List(store, rest),
			"get" when rest.Length > 0 => WithSetting(rest, setting => [Describe(store, setting)]),
			"set" => Set(store, rest),
			"reset" when rest.Length > 0 => Reset(store, rest),
			"clear-temp" => [$"Temporary values cleared: {store.ClearTemporary(ConfigStore.CommandOwner)}."],
			_ => [Usage],
		};
	}

	private static List<string> List(ConfigStore store, string name)
	{
		var lines = new List<string>();
		if (name.Length == 0)
		{
			foreach (var node in ConfigSchema.Nodes)
			{
				lines.Add($"{node.Key} ({node.Settings.Count} settings)");
			}

			return lines;
		}

		var nodes = MatchNodes(name);
		if (nodes.Count != 1)
		{
			return [Mismatch("node", name, nodes)];
		}

		foreach (var setting in nodes[0].Settings)
		{
			lines.Add(Describe(store, setting));
		}

		return lines;
	}

	private static List<string> Set(ConfigStore store, string arguments)
	{
		var temporary = arguments.EndsWith(TemporaryFlag, StringComparison.OrdinalIgnoreCase);
		var (path, value) = SplitFirst(temporary ? arguments[..^TemporaryFlag.Length] : arguments);
		if (value.Length == 0)
		{
			return [Usage];
		}

		return WithSetting(path, setting =>
		{
			if (!ConfigJson.TryParse(setting, value, out var parsed, out var error))
			{
				return [error];
			}

			var accepted = temporary ? store.SetTemporary(ConfigStore.CommandOwner, setting, parsed) : store.Set(setting, parsed);
			return [accepted ? Describe(store, setting) : $"'{value}' is not a valid value for {setting.Path}."];
		});
	}

	private static List<string> Reset(ConfigStore store, string name)
	{
		var node = ConfigSchema.FindNode(name, StringComparison.OrdinalIgnoreCase);
		if (node == null && MatchSettings(name).Count == 0 && MatchNodes(name) is { Count: > 0 } nodes)
		{
			if (nodes.Count > 1)
			{
				return [Mismatch("node", name, nodes)];
			}

			node = nodes[0];
		}

		if (node == null)
		{
			return WithSetting(name, setting =>
			{
				store.Reset(setting);
				return [Describe(store, setting)];
			});
		}

		foreach (var setting in node.Settings)
		{
			store.Reset(setting);
		}

		return [$"Reset every setting in {node.Key}."];
	}

	private static List<string> WithSetting(string name, Func<ConfigSetting, List<string>> action)
	{
		var matches = MatchSettings(name);
		return matches.Count == 1 ? action(matches[0]) : [Mismatch("setting", name, matches)];
	}

	private static string Describe(ConfigStore store, ConfigSetting setting)
	{
		var text = ConfigJson.Format(setting.GetBoxed(store.Config));
		var value = text.Length == 0 ? "(empty)" : text.Length > MaxValueLength ? $"{text[..MaxValueLength]}…" : text;
		var state = store.OverrideOwner(setting) is { } owner ? $" (temporary, set by {owner})"
			: store.IsStored(setting) ? string.Empty
			: " (default)";
		return $"{setting.Path} = {value}{state}";
	}

	private static List<ConfigNodeInfo> MatchNodes(string name)
	{
		return Match(ConfigSchema.Nodes, name, static node => node.Key);
	}

	private static List<ConfigSetting> MatchSettings(string name)
	{
		if (ConfigSchema.FindPath(name) is { } exact)
		{
			return [exact];
		}

		var dot = name.LastIndexOf('.');
		if (dot < 0)
		{
			return Match(ConfigSchema.AllSettings, name, static setting => setting.Key);
		}

		var candidates = new List<ConfigSetting>();
		foreach (var node in MatchNodes(name[..dot]))
		{
			candidates.AddRange(node.Settings);
		}

		return Match(candidates, name[(dot + 1)..], static setting => setting.Key);
	}

	private static List<T> Match<T>(IEnumerable<T> items, string name, Func<T, string> key)
	{
		var exact = new List<T>();
		var partial = new List<T>();
		foreach (var item in items)
		{
			if (key(item).Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				exact.Add(item);
			}
			else if (key(item).Contains(name, StringComparison.OrdinalIgnoreCase))
			{
				partial.Add(item);
			}
		}

		return exact.Count > 0 ? exact : partial;
	}

	private static string Mismatch<T>(string kind, string name, List<T> matches)
	{
		if (matches.Count == 0)
		{
			return $"No {kind} matches '{name}'. Use /ez cfg list to see what's available.";
		}

		var names = new List<string>();
		foreach (var match in matches.GetRange(0, int.Min(matches.Count, MaxListedMatches)))
		{
			names.Add(match is ConfigNodeInfo node ? node.Key : $"{match}");
		}

		return $"'{name}' matches several {kind}s: {string.Join(", ", names)}{(matches.Count > MaxListedMatches ? ", …" : string.Empty)}";
	}

	private static (string First, string Remainder) SplitFirst(string text)
	{
		var trimmed = text.Trim();
		var space = trimmed.IndexOf(' ');
		return space < 0 ? (trimmed, string.Empty) : (trimmed[..space], trimmed[(space + 1)..].Trim());
	}
}
