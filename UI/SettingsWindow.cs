using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using EasyZoomReborn.UI.Pages;
using RebornMaterial;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace EasyZoomReborn.UI;

internal sealed class SettingsWindow : M3ShellWindow
{
	private static readonly Vector2 DefaultSize = new(780f, 600f);

	private static readonly WindowSizeConstraints InitialConstraints = new()
	{
		MinimumSize = new Vector2(460f, 380f),
		MaximumSize = new Vector2(4000f, 4000f),
	};

	private static readonly M3WindowAction[] SupportActions = [M3Support.DiscordAction, M3Support.KofiAction];

	private readonly CameraNotices _notices = new();
	private readonly PresetsPage _presetsPage = new();
	private readonly M3SettingsPage _appearancePage;
	private readonly M3SettingsPage[] _settingsPages;
	private readonly List<M3SettingsSearchResult> _searchResults = [];

	public SettingsWindow()
		: base($"{EasyZoomRebornPlugin.DisplayName}###EasyZoomRebornMain", "ezr", EasyZoomRebornPlugin.DisplayName, "EZR - Settings", DefaultSize, InitialConstraints)
	{
		AllowPinning = true;
		AllowClickthrough = true;

		M3SettingsPage[] cameraPages = [ZoomPage.Create(), FieldOfViewPage.Create(), PositionPage.Create(), FreeCamPage.Create()];
		_appearancePage = AppearanceSettings.CreatePage(M3Appearance.PageId, "Magenta", Configuration.DefaultAccent);
		_settingsPages = [.. cameraPages, _appearancePage];

		foreach (var page in cameraPages)
		{
			AddPage(new M3Page(page.Id, page.Label, page.Icon, string.Empty, page.Description, () => DrawCameraPage(page)));
		}

		AddPage(new M3Page(PresetsPage.PageId, "Presets", FontAwesomeIcon.LayerGroup, string.Empty, "Change camera settings automatically based on what you're doing", _presetsPage.Draw));
		AddPage(new M3Page(M3Appearance.PageId, _appearancePage.Label, _appearancePage.Icon, M3Appearance.PageSection, _appearancePage.Description, DrawAppearancePage));
		AddPage(new M3Page(AboutPage.PageId, "About", FontAwesomeIcon.InfoCircle, M3Appearance.PageSection, "Commands and links", AboutPage.Draw));
	}

	protected override M3WindowAction[] WindowActions => SupportActions;

	protected override void OnWindowAction(int index)
	{
		if (index >= 0 && index < SupportActions.Length)
		{
			OpenLink(index == 0 ? M3Support.DiscordInvite : M3Support.KofiUrl);
		}
	}

	protected override bool SupportsSearch => true;

	protected override string SearchHint => "Search settings";

	protected override void OnSearchChanged(string text)
	{
		M3SettingsSearch.Find(_settingsPages, text, _searchResults);
	}

	protected override void DrawSearchResults(string text)
	{
		if (M3SettingsSearch.Draw(_searchResults, text) is { } page)
		{
			_ = ShowPage(page.Id);
		}
	}

	private void DrawCameraPage(M3SettingsPage page)
	{
		if (_notices.Draw(page.Id))
		{
			_ = ShowPage(PresetsPage.PageId);
		}

		page.Draw();
	}

	private void DrawAppearancePage()
	{
		_appearancePage.Draw();
		_ = M3Appearance.WindowCard(this);
	}

	internal static void OpenLink(string url)
	{
		try
		{
			Util.OpenLink(url);
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Warning(ex, $"Failed to open {url}");
		}
	}
}
