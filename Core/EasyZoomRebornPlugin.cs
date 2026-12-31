using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Commands;
using EasyZoomReborn.Presets;
using EasyZoomReborn.Settings;
using EasyZoomReborn.UI;
using RebornMaterial;

namespace EasyZoomReborn.Core;

public sealed class EasyZoomRebornPlugin : IDalamudPlugin
{
	public const string DisplayName = "EasyZoom Reborn";
	public const string Command = "/ez";
	internal const string ChatTag = "EasyZoom";
	private const string LogoResource = "EasyZoomReborn.Resources.EZR_Icon.png";

	private static IChatGui _chat = null!;

	private readonly IClientState _clientState;
	private readonly ICondition _condition;
	private readonly ConfigStore _store;
	private readonly ConfigHost _configHost;
	private readonly CommandHandler _commandHandler;
	private readonly SettingsWindow _settingsWindow;
	private readonly WindowSystem _windowSystem = new("EasyZoomReborn_Windows");

	public EasyZoomRebornPlugin(
		IClientState clientState,
		ICommandManager commandManager,
		IDalamudPluginInterface pluginInterface,
		ISigScanner sigScanner,
		IGameInteropProvider gameInteropProvider,
		IPluginLog pluginLog,
		IObjectTable objectTable,
		IFramework framework,
		IChatGui chatGui,
		INotificationManager notificationManager,
		ICondition condition)
	{
		PluginInterface = pluginInterface;
		PluginLog = pluginLog;
		ObjectTable = objectTable;
		Framework = framework;
		_chat = chatGui;
		_clientState = clientState;
		_condition = condition;

		_store = ConfigStore.Load(pluginInterface.ConfigFile.FullName);
		Presets = new PresetManager(_store, condition, clientState);
		Camera = new CameraController(sigScanner, gameInteropProvider, pluginLog, condition, objectTable);
		Offset = new CameraOffset(sigScanner, gameInteropProvider, pluginLog);
		FreeCam = new FreeCam(sigScanner, gameInteropProvider, pluginLog, condition, clientState);

		InitializeTheme();
		_settingsWindow = new SettingsWindow();
		_windowSystem.AddWindow(_settingsWindow);
		_configHost = new ConfigHost(pluginInterface, framework, notificationManager, _store, _windowSystem);
		_commandHandler = new CommandHandler(commandManager, chatGui, _store, OpenSettings);

		Camera.ApplyCollision();

		pluginInterface.UiBuilder.Draw += Draw;
		pluginInterface.UiBuilder.OpenMainUi += OpenSettings;
		pluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
		clientState.Login += OnLogin;
		condition.ConditionChange += OnConditionChange;
		_store.Changed += Camera.OnSettingChanged;
		framework.Update += OnFrameworkUpdate;
	}

	public static string Version { get; } = typeof(EasyZoomRebornPlugin).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";

	public static Configuration Configuration => ConfigStore.Instance.Config;

	internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
	internal static IPluginLog PluginLog { get; private set; } = null!;
	internal static IObjectTable ObjectTable { get; private set; } = null!;
	internal static IFramework Framework { get; private set; } = null!;
	internal static PresetManager Presets { get; private set; } = null!;
	internal static CameraController Camera { get; private set; } = null!;
	internal static CameraOffset Offset { get; private set; } = null!;
	internal static FreeCam FreeCam { get; private set; } = null!;

	public void Dispose()
	{
		Framework.Update -= OnFrameworkUpdate;
		_store.Changed -= Camera.OnSettingChanged;
		_condition.ConditionChange -= OnConditionChange;
		_clientState.Login -= OnLogin;
		PluginInterface.UiBuilder.Draw -= Draw;
		PluginInterface.UiBuilder.OpenMainUi -= OpenSettings;
		PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;

		_commandHandler.Dispose();
		_configHost.Dispose();
		_windowSystem.RemoveAllWindows();
		FreeCam.Dispose();
		Offset.Dispose();
		Camera.Dispose();
		M3.Dispose();
	}

	internal static void Announce(string message)
	{
		_chat.Print(message, ChatTag);
	}

	private static void InitializeTheme()
	{
		M3.ElementBaseline = M3Appearance.StandardElementBaseline;
		M3.Initialize(PluginInterface, Configuration);
		M3Brand.Name = DisplayName;
		M3Brand.Version = Version;
		M3Brand.FallbackIcon = FontAwesomeIcon.SearchPlus;
		M3Brand.LogoCornerFraction = 0.047f;
		M3Brand.SetLogoResource(typeof(EasyZoomRebornPlugin).Assembly, LogoResource);
	}

	private static void OnFrameworkUpdate(IFramework framework)
	{
		Camera.Update((float)Framework.UpdateDelta.TotalSeconds);
	}

	private static void OnLogin()
	{
		Camera.OnLogin();
		Presets.Reset();
	}

	private static void OnConditionChange(ConditionFlag flag, bool value)
	{
		Presets.StatesChanged();
		if (!value && flag is ConditionFlag.BetweenAreas or ConditionFlag.BetweenAreas51)
		{
			Camera.OnZoneLoaded();
		}
	}

	private void OpenSettings()
	{
		_settingsWindow.OpenAndRestore();
	}

	private void Draw()
	{
		M3Appearance.ApplyDensity();
		M3.BeginFrame();
		_configHost.BeforeDraw();
		_windowSystem.Draw();
		_configHost.AfterDraw();
	}
}
