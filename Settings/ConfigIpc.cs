using System;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using Dalamud.Plugin;
using EasyZoomReborn.Core;

namespace EasyZoomReborn.Settings;

internal sealed class ConfigIpc : IDisposable
{
	private const string Prefix = "EasyZoomReborn.Config.";

	private readonly ConfigStore _store;
	private readonly ICallGateProvider<string, string?> _get;
	private readonly ICallGateProvider<string, string, bool> _set;
	private readonly ICallGateProvider<string, string, string, bool> _setTemporary;
	private readonly ICallGateProvider<string, int> _clearTemporary;
	private readonly ICallGateProvider<string, bool> _reset;
	private readonly ICallGateProvider<string, object> _changed;

	public ConfigIpc(IDalamudPluginInterface pluginInterface, ConfigStore store)
	{
		_store = store;
		_get = pluginInterface.GetIpcProvider<string, string?>($"{Prefix}Get");
		_set = pluginInterface.GetIpcProvider<string, string, bool>($"{Prefix}Set");
		_setTemporary = pluginInterface.GetIpcProvider<string, string, string, bool>($"{Prefix}SetTemporary");
		_clearTemporary = pluginInterface.GetIpcProvider<string, int>($"{Prefix}ClearTemporary");
		_reset = pluginInterface.GetIpcProvider<string, bool>($"{Prefix}Reset");
		_changed = pluginInterface.GetIpcProvider<string, object>($"{Prefix}Changed");

		_get.RegisterFunc(Get);
		_set.RegisterFunc(Set);
		_setTemporary.RegisterFunc(SetTemporary);
		_clearTemporary.RegisterFunc(ClearTemporary);
		_reset.RegisterFunc(Reset);
		_store.Changed += OnChanged;
	}

	public void Dispose()
	{
		_store.Changed -= OnChanged;
		_get.UnregisterFunc();
		_set.UnregisterFunc();
		_setTemporary.UnregisterFunc();
		_clearTemporary.UnregisterFunc();
		_reset.UnregisterFunc();
	}

	private string? Get(string path)
	{
		return ConfigSchema.FindPath(path) is { } setting ? ConfigJson.Format(setting.GetBoxed(_store.Config)) : null;
	}

	private bool Set(string path, string? value)
	{
		return value != null
			&& ConfigSchema.FindPath(path) is { } setting
			&& ConfigJson.TryParse(setting, value, out var parsed, out _)
			&& OnFrameworkThread(() => _store.Set(setting, parsed));
	}

	private bool SetTemporary(string owner, string path, string? value)
	{
		return value != null
			&& ConfigSchema.FindPath(path) is { } setting
			&& ConfigJson.TryParse(setting, value, out var parsed, out _)
			&& OnFrameworkThread(() => _store.SetTemporary(owner, setting, parsed));
	}

	private int ClearTemporary(string owner)
	{
		return OnFrameworkThread(() => _store.ClearTemporary(owner));
	}

	private bool Reset(string path)
	{
		if (ConfigSchema.FindPath(path) is not { } setting)
		{
			return false;
		}

		return OnFrameworkThread(() =>
		{
			_store.Reset(setting);
			return true;
		});
	}

	private static T OnFrameworkThread<T>(Func<T> action)
	{
		return EasyZoomRebornPlugin.Framework.RunOnFrameworkThread(action).GetAwaiter().GetResult();
	}

	private void OnChanged(ConfigSetting setting)
	{
		_changed.SendMessage(setting.Path);
	}
}
