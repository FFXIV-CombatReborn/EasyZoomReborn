using System;

namespace EasyZoomReborn.Settings;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
internal sealed class ConfigNodeAttribute(string key) : Attribute
{
	public string Key { get; } = key;
	public int Version { get; init; } = 1;
	public string[] Retired { get; init; } = [];
}

[AttributeUsage(AttributeTargets.Property)]
internal sealed class NodeAttribute(string key) : Attribute
{
	public string Key { get; } = key;
}

[AttributeUsage(AttributeTargets.Property)]
internal sealed class SettingAttribute(string label, string description) : Attribute
{
	public string Label { get; } = label;
	public string Description { get; } = description;
	public string? Keywords { get; init; }
	public bool AllowTransparency { get; init; }
}

[AttributeUsage(AttributeTargets.Property)]
internal sealed class SettingRangeAttribute(double min, double max, double step) : Attribute
{
	public double Min { get; } = min;
	public double Max { get; } = max;
	public double Step { get; } = step;
	public double SliderMin { get; init; } = min;
	public double SliderMax { get; init; } = max;
	public string Format { get; init; } = "%.0f";
	public float DisplayFactor { get; init; } = 1f;
}

[AttributeUsage(AttributeTargets.Property)]
internal sealed class DependsOnAttribute(string setting) : Attribute
{
	public string Setting { get; } = setting;
}

[AttributeUsage(AttributeTargets.Property)]
internal sealed class FormerKeysAttribute(params string[] keys) : Attribute
{
	public string[] Keys { get; } = keys;
}
