using System.Collections.Generic;
using System.Reflection;
using System;
using Newtonsoft.Json.Linq;

namespace EasyZoomReborn.Settings;

internal abstract class ConfigSetting
{
	private string? _defaultText;
	private string? _rowLabel;
	private string? _resetId;
	private string? _overrideId;
	private string? _resetTooltip;
	private (ConfigSetting Blocker, string Source, string Text)? _blockedText;
	private (string Owner, string Source, string Tooltip, string Text)? _overrideText;

	private protected ConfigSetting(ConfigNodeInfo node, PropertyInfo property)
	{
		Node = node;
		Key = property.Name;
		Path = $"{node.Key}.{Key}";
		ValueType = property.PropertyType;
		Display = property.GetCustomAttribute<SettingAttribute>();
		Range = property.GetCustomAttribute<SettingRangeAttribute>();
		DependsOnKey = property.GetCustomAttribute<DependsOnAttribute>()?.Setting;
		FormerKeys = property.GetCustomAttribute<FormerKeysAttribute>()?.Keys ?? [];
	}

	public ConfigNodeInfo Node { get; }
	public string Key { get; }
	public string Path { get; }
	public Type ValueType { get; }
	public SettingAttribute? Display { get; }
	public SettingRangeAttribute? Range { get; }
	public string? DependsOnKey { get; }
	public ConfigSetting<bool>? DependsOn { get; internal set; }
	public IReadOnlyList<string> FormerKeys { get; }
	public JToken DefaultToken { get; internal set; } = JValue.CreateNull();

	public string Label => Display?.Label ?? Key;
	public string Description => Display?.Description ?? string.Empty;
	public string SearchText => $"{Label} {Description} {Display?.Keywords}";

	public string DefaultText => _defaultText ??= ConfigJson.Format(CreateDefault()) is { Length: > 0 } text ? text : "empty";
	public string RowLabel => _rowLabel ??= $"{Label}###{Path}";
	public string ResetId => _resetId ??= $"##reset_{Path}";
	public string OverrideId => _overrideId ??= $"##override_{Path}";
	public string ResetTooltip => _resetTooltip ??= $"You set this value. Click to reset it to the default ({DefaultText}).";

	public abstract object? GetBoxed(Configuration root);

	public abstract void SetBoxed(Configuration root, object? value);

	public object? CreateDefault()
	{
		return ConfigJson.ToValue(DefaultToken, ValueType);
	}

	public ConfigSetting? Blocker(Configuration root)
	{
		for (var parent = DependsOn; parent != null; parent = parent.DependsOn)
		{
			if (!parent.Get(root))
			{
				return parent;
			}
		}

		return null;
	}

	public string BlockedText(ConfigSetting blocker, string source)
	{
		if (_blockedText is not { } cached || cached.Blocker != blocker || !ReferenceEquals(cached.Source, source))
		{
			cached = (blocker, source, $"{source} Turn on \"{blocker.Label}\" to change this.".TrimStart());
			_blockedText = cached;
		}

		return cached.Text;
	}

	public (string Tooltip, string Text) OverrideText(string owner, string source)
	{
		if (_overrideText is not { } cached || cached.Owner != owner || !ReferenceEquals(cached.Source, source))
		{
			var tooltip = $"Set by {owner}. Changing it here keeps your value.";
			cached = (owner, source, tooltip, $"{tooltip} {source}".TrimEnd());
			_overrideText = cached;
		}

		return (cached.Tooltip, cached.Text);
	}

	public override string ToString()
	{
		return Path;
	}

	internal static ConfigSetting Create(ConfigNodeInfo node, PropertyInfo property)
	{
		var type = typeof(ConfigSetting<>).MakeGenericType(property.PropertyType);
		return (ConfigSetting)Activator.CreateInstance(type, BindingFlags.NonPublic | BindingFlags.Instance, null, [node, property], null)!;
	}
}

internal sealed class ConfigSetting<T> : ConfigSetting
{
	private readonly Func<Configuration, T> _getter;
	private readonly Action<Configuration, T> _setter;

	private ConfigSetting(ConfigNodeInfo node, PropertyInfo property) : base(node, property)
	{
		_getter = property.GetMethod!.CreateDelegate<Func<Configuration, T>>();
		_setter = property.SetMethod!.CreateDelegate<Action<Configuration, T>>();
	}

	public T Get(Configuration root)
	{
		return _getter(root);
	}

	public override object? GetBoxed(Configuration root)
	{
		return _getter(root);
	}

	public override void SetBoxed(Configuration root, object? value)
	{
		_setter(root, (T)value!);
	}
}
