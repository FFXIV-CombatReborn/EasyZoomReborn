using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Dalamud.Plugin;
using RebornMaterial;

namespace EasyZoomReborn.Settings;

internal sealed class ConfigHost : IDisposable
{
	private readonly IDalamudPluginInterface _pluginInterface;
	private readonly IFramework _framework;
	private readonly INotificationManager _notifications;
	private readonly ConfigStore _store;
	private readonly WindowSystem _windowSystem;
	private readonly M3WindowAppearanceStore _appearance = new();
	private readonly Action _save;
	private readonly ConfigIpc _ipc;

	public ConfigHost(IDalamudPluginInterface pluginInterface, IFramework framework, INotificationManager notifications, ConfigStore store, WindowSystem windowSystem)
	{
		_pluginInterface = pluginInterface;
		_framework = framework;
		_notifications = notifications;
		_store = store;
		_windowSystem = windowSystem;
		_save = _store.MarkChanged;
		_ipc = new ConfigIpc(_pluginInterface, _store);
		_store.Changed += OnChanged;
		_framework.Update += OnUpdate;
		_pluginInterface.ActivePluginsChanged += OnActivePluginsChanged;
	}

	public void BeforeDraw()
	{
		_appearance.Update(_windowSystem, _store.Config.WindowOpacities, _store.Config.WindowBlurs, _save);
	}

	public void AfterDraw()
	{
		_store.ReportUi(ImGui.IsAnyItemActive());
	}

	public void Dispose()
	{
		_pluginInterface.ActivePluginsChanged -= OnActivePluginsChanged;
		_framework.Update -= OnUpdate;
		_store.Changed -= OnChanged;
		_ipc.Dispose();
		_appearance.Flush(_windowSystem, _store.Config.WindowOpacities, _store.Config.WindowBlurs, _save);
		_store.Flush();
	}

	private void OnUpdate(IFramework _)
	{
		_store.Update();
		if (ConfigProblems.Take() is { } problems)
		{
			_notifications.AddNotification(new Notification
			{
				Title = "EasyZoom Reborn settings",
				Content = problems,
				MinimizedText = "Some settings need your attention.",
				Type = NotificationType.Warning,
				InitialDuration = TimeSpan.FromSeconds(30),
			});
		}
	}

	private void OnChanged(ConfigSetting setting)
	{
		if (_store.Detecting || setting.Key is not (nameof(Configuration.WindowOpacities) or nameof(Configuration.WindowBlurs)))
		{
			return;
		}

		foreach (var window in _windowSystem.Windows)
		{
			if (window is Window known)
			{
				_appearance.Forget(known);
			}
		}
	}

	private void OnActivePluginsChanged(IActivePluginsChangedEventArgs args)
	{
		if (args.Kind != PluginListInvalidationKind.Unloaded)
		{
			return;
		}

		foreach (var name in args.AffectedInternalNames)
		{
			_ = _framework.RunOnFrameworkThread(() => _store.ClearTemporary(name));
		}
	}
}
