using Dalamud.Game.Command;
using Dalamud.Plugin.Services;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using System;

namespace EasyZoomReborn.Commands;

internal sealed class CommandHandler : IDisposable
{
	private readonly ICommandManager _commands;
	private readonly IChatGui _chat;
	private readonly ConfigStore _store;
	private readonly Action _openSettings;

	public CommandHandler(ICommandManager commands, IChatGui chat, ConfigStore store, Action openSettings)
	{
		_commands = commands;
		_chat = chat;
		_store = store;
		_openSettings = openSettings;
		_ = commands.AddHandler(EasyZoomRebornPlugin.Command, new CommandInfo(Handle)
		{
			HelpMessage = "Opens the EasyZoom Reborn settings. To control the camera from chat, type /ez followed by zoom, fov, collision, preset, freecam or cfg.",
			ShowInHelp = true,
		});
	}

	public void Dispose()
	{
		_ = _commands.RemoveHandler(EasyZoomRebornPlugin.Command);
	}

	private void Handle(string command, string args)
	{
		var argument = args.Trim();
		if (argument.Length == 0)
		{
			_openSettings();
			return;
		}

		var space = argument.IndexOf(' ');
		var verb = (space < 0 ? argument : argument[..space]).ToLowerInvariant();
		var value = space < 0 ? string.Empty : argument[(space + 1)..].Trim();
		if (verb == "cfg")
		{
			foreach (var line in ConfigCommand.Run(_store, value))
			{
				_chat.Print(line, EasyZoomRebornPlugin.ChatTag);
			}

			return;
		}

		var (message, failed) = QuickCommands.Run(_store, verb, value);
		if (failed)
		{
			_chat.PrintError(message, EasyZoomRebornPlugin.ChatTag);
		}
		else if (message.Length > 0)
		{
			_chat.Print(message, EasyZoomRebornPlugin.ChatTag);
		}
	}
}
