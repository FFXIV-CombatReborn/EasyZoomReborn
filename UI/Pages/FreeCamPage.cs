using Dalamud.Interface;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using RebornMaterial;

namespace EasyZoomReborn.UI.Pages;

internal static unsafe class FreeCamPage
{
	public const string PageId = "freecam";

	private static (string Reason, string Text) _obstacle = (string.Empty, string.Empty);

	public static M3SettingsPage Create()
	{
		return new M3SettingsPage(PageId, "Free cam", FontAwesomeIcon.PaperPlane, "Look around without moving your character",
			new M3SettingsGroup("flight", "Flight", FontAwesomeIcon.PaperPlane, null,
				new M3SettingsEntry("Free cam freecam fly", DrawFly),
				SettingRows.SliderEntry(nameof(Configuration.FreeCamSpeed))));
	}

	private static void DrawFly()
	{
		var freeCam = EasyZoomRebornPlugin.FreeCam;
		var active = freeCam.Active;
		var obstacle = active ? null : freeCam.Obstacle(CameraController.Current);
		var supporting = obstacle == null ? "Flies the camera while your character stays put. Movement keys fly in the direction you're looking, and jump goes straight up."
			: _obstacle.Reason == obstacle ? _obstacle.Text
			: (_obstacle = (obstacle, $"Free cam can't start because {obstacle}.")).Text;
		if (!M3Widgets.RowButton("Fly the camera", active ? "Stop" : "Start", supporting, icon: active ? FontAwesomeIcon.Stop : FontAwesomeIcon.Play, enabled: obstacle == null))
		{
			return;
		}

		var (message, failed) = freeCam.Toggle();
		M3Snackbar.Show(message, severity: failed ? M3Severity.Error : M3Severity.Neutral);
	}
}
