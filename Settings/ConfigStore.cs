using EasyZoomReborn.Core;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;

namespace EasyZoomReborn.Settings;

internal sealed class ConfigStore
{
	public const string CommandOwner = "command";

	private const int FormatVersion = 1;
	private const long SaveDelay = 250;
	private const long MaxSaveDelay = 2_000;
	private const long UiTimeout = 500;
	private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(5);

	private readonly ConfigFileWriter _writer;
	private readonly HashSet<ConfigSetting> _stored = [];
	private readonly Dictionary<ConfigSetting, JToken> _lastTokens = [];
	private readonly Dictionary<ConfigSetting, OverrideState> _overrides = [];
	private readonly Dictionary<ConfigSetting, object?> _drafts = [];
	private readonly Dictionary<ConfigNodeInfo, JObject> _unknownValues = [];
	private readonly Dictionary<ConfigNodeInfo, JObject> _nodeExtras = [];
	private readonly Dictionary<ConfigNodeInfo, JObject> _newerNodes = [];
	private readonly JObject _unknownNodes = [];
	private readonly JObject _rootExtras = [];
	private readonly Queue<ConfigSetting> _pendingChanges = [];
	private JToken _profiles = new JObject();
	private bool _changed;
	private bool _needsWrite;
	private bool _readOnly;
	private bool _raising;
	private bool _uiItemActive;
	private long _uiReportedAt;
	private long _firstChange;
	private long _lastChange;

	private ConfigStore(string path)
	{
		_writer = new ConfigFileWriter(path);
		foreach (var setting in ConfigSchema.AllSettings)
		{
			setting.SetBoxed(Config, setting.CreateDefault());
		}
	}

	public static ConfigStore Instance { get; private set; } = null!;

	public Configuration Config { get; } = new();

	public bool Detecting { get; private set; }

	public event Action<ConfigSetting>? Changed;

	public static ConfigStore Load(string path)
	{
		if (ConfigFiles.RecoverFromDowngrade(path, static text => ConfigJson.ParseObject(text).ContainsKey("Format")) is { } older)
		{
			ConfigProblems.Report($"An older version of the plugin replaced your settings. The ones this version saved last were restored, and the older file was kept as {Path.GetFileName(older)}.");
		}

		var store = Read(path);
		foreach (var setting in ConfigSchema.AllSettings)
		{
			store._lastTokens[setting] = store.Token(setting);
		}

		Instance = store;
		return store;
	}

	public bool IsStored(ConfigSetting setting)
	{
		return _stored.Contains(setting);
	}

	public string? OverrideOwner(ConfigSetting setting)
	{
		return _overrides.TryGetValue(setting, out var state) ? state.Entries[^1].Owner : null;
	}

	public bool Set(ConfigSetting setting, object? value)
	{
		var validated = ConfigValidation.Validate(setting, value, out var valid);
		if (!valid)
		{
			return false;
		}

		Store(setting, validated, true);
		return true;
	}

	public void Reset(ConfigSetting setting)
	{
		Store(setting, setting.CreateDefault(), false);
	}

	public void Draft(ConfigSetting setting, object? value)
	{
		var validated = ConfigValidation.Validate(setting, value, out var valid);
		if (!valid)
		{
			return;
		}

		_drafts[setting] = validated;
		setting.SetBoxed(Config, validated);
	}

	public bool SetTemporary(string owner, ConfigSetting setting, object? value)
	{
		var validated = ConfigValidation.Validate(setting, value, out var valid);
		if (!valid || string.IsNullOrWhiteSpace(owner))
		{
			return false;
		}

		CommitDrafts();
		DetectChanges();
		if (!_overrides.TryGetValue(setting, out var state))
		{
			state = new OverrideState(Token(setting));
			_overrides[setting] = state;
		}

		state.Remove(owner);
		state.Entries.Add((owner, ConfigJson.ToToken(validated)));
		Apply(setting, validated);
		return true;
	}

	public int ClearTemporary(string owner)
	{
		if (_overrides.Count == 0)
		{
			return 0;
		}

		CommitDrafts();
		DetectChanges();
		var cleared = 0;
		foreach (var setting in ConfigSchema.AllSettings)
		{
			if (!_overrides.TryGetValue(setting, out var state) || !state.Contains(owner))
			{
				continue;
			}

			cleared++;
			state.Remove(owner);
			var next = state.UserToken;
			if (state.Entries.Count > 0)
			{
				next = state.Entries[^1].Value;
			}
			else
			{
				_overrides.Remove(setting);
			}

			Apply(setting, ConfigJson.ToValue(next, setting.ValueType));
		}

		return cleared;
	}

	public void MarkChanged()
	{
		var now = Environment.TickCount64;
		if (!_changed)
		{
			_changed = true;
			_firstChange = now;
		}

		_lastChange = now;
	}

	public void ReportUi(bool itemActive)
	{
		_uiItemActive = itemActive;
		_uiReportedAt = Environment.TickCount64;
	}

	public void Update()
	{
		if (_drafts.Count == 0 && !_changed)
		{
			return;
		}

		var now = Environment.TickCount64;
		if (_uiItemActive && now - _uiReportedAt <= UiTimeout)
		{
			return;
		}

		CommitDrafts();
		if (now - _lastChange >= SaveDelay || now - _firstChange >= MaxSaveDelay)
		{
			Write();
		}
	}

	public void Flush()
	{
		CommitDrafts();
		Write();
		_writer.WaitIdle(FlushTimeout);
	}

	private static ConfigStore Read(string path)
	{
		var candidates = ConfigFiles.LoadCandidates(path);
		foreach (var candidate in candidates)
		{
			try
			{
				var root = ConfigJson.ParseObject(File.ReadAllText(candidate));
				var store = new ConfigStore(path);
				if (root.ContainsKey("Format"))
				{
					store.LoadStandard(root, candidate);
				}
				else
				{
					store.Import(root, candidate);
				}

				if (candidate != path)
				{
					ConfigProblems.Report($"Your settings were restored from {Path.GetFileName(candidate)}.");
					store.RequestWrite();
				}

				return store;
			}
			catch (Exception ex)
			{
				EasyZoomRebornPlugin.PluginLog.Error(ex, $"[Config] Could not read {Path.GetFileName(candidate)}.");
				if (candidate == path)
				{
					ConfigProblems.Report($"The settings file could not be read and was kept as {ConfigFiles.Quarantine(candidate) ?? Path.GetFileName(candidate)}.");
				}
			}
		}

		if (candidates.Count > 0)
		{
			ConfigProblems.Report("No readable settings were found, so every setting is back to its default.");
		}

		var fresh = new ConfigStore(path);
		fresh.RequestWrite();
		return fresh;
	}

	private void RequestWrite()
	{
		_needsWrite = true;
		MarkChanged();
	}

	private void Write()
	{
		_changed = false;
		DetectChanges();
		_changed = false;
		if (!_needsWrite)
		{
			return;
		}

		_needsWrite = false;
		if (!_readOnly)
		{
			_writer.Enqueue(Snapshot());
		}
	}

	private void Store(ConfigSetting setting, object? value, bool isUserValue)
	{
		_drafts.Remove(setting);
		_overrides.Remove(setting);
		if (isUserValue)
		{
			_stored.Add(setting);
		}
		else
		{
			_stored.Remove(setting);
		}

		RequestWrite();
		Apply(setting, value);
	}

	private void Apply(ConfigSetting setting, object? value)
	{
		setting.SetBoxed(Config, value);
		var token = Token(setting);
		if (!JToken.DeepEquals(_lastTokens[setting], token))
		{
			_lastTokens[setting] = token;
			Raise(setting);
		}
	}

	private void DetectChanges()
	{
		Detecting = true;
		foreach (var setting in ConfigSchema.AllSettings)
		{
			if (_drafts.ContainsKey(setting) || JToken.DeepEquals(_lastTokens[setting], Token(setting)))
			{
				continue;
			}

			var value = setting.GetBoxed(Config);
			var validated = ConfigValidation.Validate(setting, value, out _);
			if (!ReferenceEquals(value, validated))
			{
				setting.SetBoxed(Config, validated);
			}

			_overrides.Remove(setting);
			_stored.Add(setting);
			_lastTokens[setting] = Token(setting);
			_needsWrite = true;
			Raise(setting);
		}

		Detecting = false;
	}

	private void CommitDrafts()
	{
		if (_drafts.Count == 0)
		{
			return;
		}

		foreach (var (setting, value) in (KeyValuePair<ConfigSetting, object?>[])[.. _drafts])
		{
			Store(setting, value, true);
		}
	}

	private void Raise(ConfigSetting setting)
	{
		_pendingChanges.Enqueue(setting);
		if (_raising)
		{
			return;
		}

		_raising = true;
		while (_pendingChanges.TryDequeue(out var next))
		{
			foreach (var handler in Delegate.EnumerateInvocationList(Changed))
			{
				try
				{
					handler(next);
				}
				catch (Exception ex)
				{
					EasyZoomRebornPlugin.PluginLog.Error(ex, $"[Config] Reacting to a change of {next.Path} failed.");
				}
			}
		}

		_raising = false;
	}

	private JToken Token(ConfigSetting setting)
	{
		return ConfigJson.ToToken(setting.GetBoxed(Config));
	}

	private void Import(JObject root, string source)
	{
		if (!ConfigFiles.KeepPreStandardCopy(source))
		{
			_readOnly = true;
			ConfigProblems.Report("Your old settings could not be backed up, so changes won't be saved this session.");
		}

		ConfigJson.RemoveTypeNames(root);
		var legacy = LegacyConfig.Convert(root);
		foreach (var setting in ConfigSchema.AllSettings)
		{
			if (legacy[setting.Key] is { } value)
			{
				LoadValue(setting, value);
				if (JToken.DeepEquals(Token(setting), setting.DefaultToken))
				{
					_stored.Remove(setting);
				}
			}
		}

		RequestWrite();
		EasyZoomRebornPlugin.PluginLog.Information("[Config] Imported the settings from before the new format.");
	}

	private void LoadStandard(JObject root, string source)
	{
		if (root["Format"] is not { Type: JTokenType.Integer } format)
		{
			throw new InvalidDataException("The settings file has no usable format.");
		}

		if (format.Value<long>() > FormatVersion)
		{
			_readOnly = true;
			ConfigProblems.Report("Your settings come from a newer version of the plugin, so changes won't be saved this session.");
		}

		if (root["Nodes"] is not JObject nodes)
		{
			if (_readOnly)
			{
				return;
			}

			throw new InvalidDataException("The settings file has no usable nodes.");
		}

		foreach (var property in root.Properties())
		{
			if (property.Name == "Profiles")
			{
				_profiles = property.Value.DeepClone();
			}
			else if (property.Name is not ("Format" or "Nodes"))
			{
				_rootExtras[property.Name] = property.Value.DeepClone();
			}
		}

		string? kept = null;
		foreach (var property in nodes.Properties())
		{
			if (ConfigSchema.FindNode(property.Name) is not { } node)
			{
				_unknownNodes[property.Name] = property.Value.DeepClone();
				continue;
			}

			try
			{
				LoadNode(node, property.Value);
			}
			catch (Exception ex)
			{
				EasyZoomRebornPlugin.PluginLog.Error(ex, $"[Config] Could not load the {node.Key} settings.");
				ResetNode(node);
				RequestWrite();
				kept ??= ConfigFiles.Quarantine(source, true);
				ConfigProblems.Report($"The {node.Key} settings could not be read and are back to their defaults. The file was kept as {kept ?? Path.GetFileName(source)}.");
			}
		}
	}

	private void LoadNode(ConfigNodeInfo node, JToken token)
	{
		if (token is not JObject source
			|| source["Version"] is not { Type: JTokenType.Integer } storedVersion
			|| source["Values"] is not JObject storedValues)
		{
			throw new InvalidDataException("The node has no usable version or values.");
		}

		var version = storedVersion.Value<int>();
		var values = (JObject)storedValues.DeepClone();
		if (version > node.Version)
		{
			_newerNodes[node] = (JObject)source.DeepClone();
			ConfigProblems.Report($"The {node.Key} settings come from a newer version of the plugin and won't be saved this session.");
		}

		for (var step = Math.Max(version, 1); step < node.Version; step++)
		{
			values = node.Migrations[step - 1](values);
		}

		var extras = new JObject();
		foreach (var property in source.Properties())
		{
			if (property.Name is not ("Version" or "Values"))
			{
				extras[property.Name] = property.Value.DeepClone();
			}
		}

		_nodeExtras[node] = extras;

		var unknown = new JObject();
		foreach (var property in values.Properties())
		{
			if (node.Find(property.Name) == null && !node.Retired.Contains(property.Name))
			{
				unknown[property.Name] = property.Value.DeepClone();
			}
		}

		_unknownValues[node] = unknown;

		foreach (var setting in node.Settings)
		{
			var value = values[setting.Key];
			for (var i = 0; value == null && i < setting.FormerKeys.Count; i++)
			{
				value = values[setting.FormerKeys[i]];
			}

			if (value != null)
			{
				LoadValue(setting, value);
			}
		}
	}

	private void LoadValue(ConfigSetting setting, JToken value)
	{
		try
		{
			var validated = ConfigValidation.Validate(setting, ConfigJson.ToValue(value, setting.ValueType), out var valid);
			if (valid)
			{
				setting.SetBoxed(Config, validated);
				_stored.Add(setting);
				return;
			}
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Debug($"[Config] {setting.Path}: {ex.GetType().Name}");
		}

		EasyZoomRebornPlugin.PluginLog.Warning($"[Config] {setting.Path} has an invalid value and uses its default.");
	}

	private void ResetNode(ConfigNodeInfo node)
	{
		foreach (var setting in node.Settings)
		{
			setting.SetBoxed(Config, setting.CreateDefault());
			_stored.Remove(setting);
		}

		_unknownValues.Remove(node);
		_nodeExtras.Remove(node);
		_newerNodes.Remove(node);
	}

	private string Snapshot()
	{
		var nodes = (JObject)_unknownNodes.DeepClone();
		foreach (var node in ConfigSchema.Nodes)
		{
			if (_newerNodes.TryGetValue(node, out var newer))
			{
				nodes[node.Key] = newer.DeepClone();
				continue;
			}

			var values = _unknownValues.TryGetValue(node, out var unknown) ? (JObject)unknown.DeepClone() : [];
			foreach (var setting in node.Settings)
			{
				if (_stored.Contains(setting))
				{
					values[setting.Key] = (_overrides.TryGetValue(setting, out var state) ? state.UserToken : _lastTokens[setting]).DeepClone();
				}
			}

			var content = new JObject
			{
				["Version"] = node.Version,
				["Values"] = ConfigJson.Sorted(values),
			};
			CopyExtras(_nodeExtras.GetValueOrDefault(node), content);
			nodes[node.Key] = content;
		}

		var root = new JObject
		{
			["Format"] = FormatVersion,
			["Nodes"] = ConfigJson.Sorted(nodes),
			["Profiles"] = _profiles.DeepClone(),
		};
		CopyExtras(_rootExtras, root);
		return ConfigJson.Write(root, true);
	}

	private static void CopyExtras(JObject? extras, JObject target)
	{
		if (extras == null)
		{
			return;
		}

		foreach (var property in ConfigJson.Sorted(extras).Properties())
		{
			target[property.Name] = property.Value.DeepClone();
		}
	}

	private sealed class OverrideState(JToken userToken)
	{
		public JToken UserToken { get; } = userToken;
		public List<(string Owner, JToken Value)> Entries { get; } = [];

		public bool Contains(string owner)
		{
			return Entries.Exists(entry => entry.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase));
		}

		public void Remove(string owner)
		{
			Entries.RemoveAll(entry => entry.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase));
		}
	}
}
