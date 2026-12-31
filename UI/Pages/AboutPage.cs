using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EasyZoomReborn.Core;
using RebornMaterial;
using System.Numerics;

namespace EasyZoomReborn.UI.Pages;

internal static class AboutPage
{
	public const string PageId = "about";

	private const string RepoUrl = "https://github.com/FFXIV-CombatReborn/EasyZoomReborn";
	private const float HeroLogoSize = 56f;

	public static void Draw()
	{
		using (M3Card.Begin("about_hero", style: M3CardStyle.Elevated))
		{
			DrawHeroTitle();
			ImGui.Dummy(new Vector2(0f, M3.Space2));
			M3Text.Draw("EasyZoom Reborn changes the game's limits on zoom and field of view. It can also move the camera off center, switch settings automatically with presets and fly the camera freely.", M3TextStyle.Muted, true);
			ImGui.Dummy(new Vector2(0f, M3.Space2));

			var flow = new M3Flow();
			flow.Next(M3Widgets.ButtonWidth(FontAwesomeIcon.CodeBranch, "Source code"));
			if (M3Widgets.Button("##about_repo", "Source code", M3ButtonStyle.Tonal, FontAwesomeIcon.CodeBranch))
			{
				SettingsWindow.OpenLink(RepoUrl);
			}

			flow.Next(M3Widgets.ButtonWidth(FontAwesomeIcon.Comments, "Discord"));
			_ = M3Support.DiscordButton();
			flow.Next(M3Support.KofiButtonWidth);
			_ = M3Support.KofiButton();
		}

		using (M3Card.Begin("about_commands", "Commands", FontAwesomeIcon.Terminal, M3.Scheme.Tertiary))
		{
			CommandRow(EasyZoomRebornPlugin.Command, "Opens this window.");
			CommandRow($"{EasyZoomRebornPlugin.Command} zoom 15", "Moves the camera to that distance, within the limits you've set. Leave out the number to see the current zoom.");
			CommandRow($"{EasyZoomRebornPlugin.Command} fov 44", "Sets the field of view in degrees, within the limits you've set.");
			CommandRow($"{EasyZoomRebornPlugin.Command} collision", "Switches camera collision on or off. You can also type /ez collision on or /ez collision off.");
			CommandRow($"{EasyZoomRebornPlugin.Command} freecam", "Starts or stops free cam. It also stops by itself, for example when you enter combat or change zones.");
			CommandRow($"{EasyZoomRebornPlugin.Command} preset Raid", "Turns on the preset with that name and keeps it on. Leave out the name to list your presets.");
			CommandRow($"{EasyZoomRebornPlugin.Command} preset auto", "Goes back to switching presets automatically.");
			CommandRow($"{EasyZoomRebornPlugin.Command} cfg list", "Lists the setting groups. Add a group name, such as zoom, to see its settings.");
			CommandRow($"{EasyZoomRebornPlugin.Command} cfg get ZoomMax", "Shows a setting's value.");
			CommandRow($"{EasyZoomRebornPlugin.Command} cfg set ZoomMax 50", "Changes a setting. Add --temp to keep it only until you close the game or reload the plugin.");
			CommandRow($"{EasyZoomRebornPlugin.Command} cfg reset ZoomMax", "Resets a setting or a whole group to its default.");
			CommandRow($"{EasyZoomRebornPlugin.Command} cfg clear-temp", "Clears every value set with --temp.");
		}
	}

	private static void CommandRow(string command, string supporting)
	{
		M3RowInfo row;
		using (ImRaii.PushFont(M3.Mono))
		{
			row = M3SettingRow.Begin(command, supporting, Vector2.Zero);
		}

		M3SettingRow.End(row);
	}

	private static void DrawHeroTitle()
	{
		var logoSize = HeroLogoSize * M3.Scale;
		var origin = ImGui.GetCursorScreenPos();
		M3Brand.DrawLogo(ImGui.GetWindowDrawList(), origin, logoSize);

		using (ImRaii.PushFont(M3.TitleLarge))
		using (ImRaii.PushColor(ImGuiCol.Text, M3.TextColor(M3.Scheme.Primary)))
		{
			ImGui.SetCursorScreenPos(new Vector2(origin.X + logoSize + M3.Space3, origin.Y + ((logoSize - ImGui.GetTextLineHeight()) * 0.5f)));
			ImGui.TextUnformatted(EasyZoomRebornPlugin.DisplayName);
		}

		ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + logoSize));
		ImGui.Dummy(Vector2.Zero);
	}
}
