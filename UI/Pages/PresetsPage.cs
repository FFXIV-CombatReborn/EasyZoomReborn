using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EasyZoomReborn.Core;
using EasyZoomReborn.Presets;
using EasyZoomReborn.Settings;
using RebornMaterial;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace EasyZoomReborn.UI.Pages;

internal sealed class PresetsPage
{
	public const string PageId = "presets";

	private static readonly string[] ValueLabels = Array.ConvertAll(PresetValues.All, static value => value.Label);

	private readonly HashSet<string> _expanded = [];
	private readonly HashSet<int> _selected = [];
	private PresetAction _pending;
	private CameraPreset? _pendingPreset;
	private string _status = string.Empty;
	private int _statusRevision = -1;

	private static PresetManager Manager => EasyZoomRebornPlugin.Presets;

	private static List<CameraPreset> Presets => EasyZoomRebornPlugin.Configuration.Presets;

	public void Draw()
	{
		DrawStatus();
		foreach (var preset in Presets)
		{
			using (ImRaii.PushId(preset.Id))
			{
				DrawPreset(preset);
			}
		}

		if (_pending != PresetAction.None)
		{
			RunPending(Presets);
			_pending = PresetAction.None;
			_pendingPreset = null;
			MarkChanged();
		}
	}

	private void RunPending(List<CameraPreset> presets)
	{
		if (_pendingPreset is not { } preset)
		{
			var added = new CameraPreset();
			presets.Add(added);
			_expanded.Add(added.Id);
			return;
		}

		switch (_pending)
		{
			case PresetAction.MoveUp:
				Move(presets, preset, -1);
				break;
			case PresetAction.MoveDown:
				Move(presets, preset, 1);
				break;
			case PresetAction.Duplicate:
				presets.Insert(presets.IndexOf(preset) + 1, preset.Duplicate());
				break;
			case PresetAction.Delete:
				Delete(presets, preset);
				break;
		}
	}

	private void DrawStatus()
	{
		if (_statusRevision != Manager.Revision)
		{
			_statusRevision = Manager.Revision;
			_status = Manager.Active is not { } active ? "No preset is active, so your normal settings apply."
				: Manager.IsPicked ? $"\"{active.DisplayName}\" is active until you choose Back to automatic."
				: $"\"{active.DisplayName}\" is active.";
		}

		using (M3Card.Begin("presets_status", "Presets", FontAwesomeIcon.LayerGroup, subtitle: "A preset changes only the settings you add to it. If several apply, the one highest in the list is used."))
		{
			M3Text.Draw(_status, wrap: true);
			ImGui.Dummy(new Vector2(0f, M3.Space2));

			var flow = new M3Flow();
			flow.Next(M3Widgets.ButtonWidth(FontAwesomeIcon.Plus, "New preset"));
			if (M3Widgets.Button("##new_preset", "New preset", M3ButtonStyle.Filled, FontAwesomeIcon.Plus))
			{
				_pending = PresetAction.Add;
			}

			if (Manager.IsPicked)
			{
				flow.Next(M3Widgets.ButtonWidth(FontAwesomeIcon.Sync, "Back to automatic"));
				if (M3Widgets.Button("##preset_automatic", "Back to automatic", M3ButtonStyle.Tonal, FontAwesomeIcon.Sync))
				{
					Manager.Pick(null);
				}
			}
		}
	}

	private void DrawPreset(CameraPreset preset)
	{
		var active = Manager.Active?.Id == preset.Id;
		var expanded = _expanded.Contains(preset.Id);
		using (var card = M3ExpandableCard.Begin("preset", preset.DisplayName, ref expanded, FontAwesomeIcon.Camera, active ? M3.Scheme.Tertiary : M3.Scheme.Primary,
			active ? "Active" : null, M3.Scheme.Tertiary, preset.StatesText))
		{
			if (card.Expanded)
			{
				DrawEditor(preset, active);
			}
		}

		if (expanded)
		{
			_expanded.Add(preset.Id);
		}
		else
		{
			_expanded.Remove(preset.Id);
		}
	}

	private void DrawEditor(CameraPreset preset, bool active)
	{
		var name = preset.Name;
		if (M3Widgets.RowText("Name", ref name, "Preset name", maxLength: CameraPreset.MaxNameLength))
		{
			preset.Name = name;
			MarkChanged();
		}

		var automatic = preset.Automatic;
		if (M3Widgets.RowSwitch("Switch automatically", ref automatic, "Turns the preset on while all the states you pick below are true."))
		{
			preset.SetAutomatic(automatic);
			MarkChanged();
		}

		DrawStates(preset);
		DrawValuePicker(preset);
		foreach (var value in PresetValues.All)
		{
			if (value.IsSet(preset) && value.Draw(preset))
			{
				MarkChanged();
			}
		}

		ImGui.Dummy(new Vector2(0f, M3.Space1));
		DrawActions(preset, active);
	}

	private static void DrawStates(CameraPreset preset)
	{
		ImGui.Dummy(new Vector2(0f, M3.Space1));
		var flow = new M3Flow();
		foreach (var state in PresetState.All)
		{
			flow.Next(M3Widgets.ChipWidth(state.Label, state.Icon));
			if (M3Widgets.Chip(state.Key, state.Label, preset.States.Contains(state.Key), state.Icon, enabled: preset.Automatic))
			{
				preset.ToggleState(state.Key);
				MarkChanged();
			}
		}

		if (preset.States.Count == 0 || !preset.Automatic)
		{
			ImGui.Dummy(new Vector2(0f, M3.Space1));
			M3Text.Draw("This preset doesn't turn on by itself. Choose Use now, or type /ez preset and its name.", M3TextStyle.Muted, true);
		}

		ImGui.Dummy(new Vector2(0f, M3.Space1));
	}

	private void DrawValuePicker(CameraPreset preset)
	{
		_selected.Clear();
		for (var i = 0; i < PresetValues.All.Length; i++)
		{
			if (PresetValues.All[i].IsSet(preset))
			{
				_selected.Add(i);
			}
		}

		var width = MathF.Min(310f * M3.Scale, M3SettingRow.MaxControlWidth() * 0.6f);
		var row = M3SettingRow.Begin("Settings to change", "Everything else keeps your normal setting.", new Vector2(width, ImGui.GetFrameHeight()));
		ImGui.SetCursorScreenPos(row.ControlPosition);
		var changed = M3Widgets.MultiCombo("##preset_values", ValueLabels, _selected, width, "Choose settings");
		M3SettingRow.End(row);
		if (!changed)
		{
			return;
		}

		for (var i = 0; i < PresetValues.All.Length; i++)
		{
			var value = PresetValues.All[i];
			var include = _selected.Contains(i);
			if (include && !value.IsSet(preset))
			{
				value.Include(preset);
			}
			else if (!include)
			{
				value.Clear(preset);
			}
		}

		MarkChanged();
	}

	private void DrawActions(CameraPreset preset, bool active)
	{
		var flow = new M3Flow();
		if (active && Manager.IsPicked)
		{
			if (Action(ref flow, "##stop", "Stop using", FontAwesomeIcon.Stop, M3ButtonStyle.Tonal))
			{
				Manager.Pick(null);
			}
		}
		else if (Action(ref flow, "##use", "Use now", FontAwesomeIcon.Play, M3ButtonStyle.Tonal))
		{
			Manager.Pick(preset);
		}

		var presets = Presets;
		var index = presets.IndexOf(preset);
		if (Action(ref flow, "##up", "Move up", FontAwesomeIcon.ArrowUp, M3ButtonStyle.Text, index > 0))
		{
			Queue(PresetAction.MoveUp, preset);
		}

		if (Action(ref flow, "##down", "Move down", FontAwesomeIcon.ArrowDown, M3ButtonStyle.Text, index < presets.Count - 1))
		{
			Queue(PresetAction.MoveDown, preset);
		}

		if (Action(ref flow, "##duplicate", "Duplicate", FontAwesomeIcon.Copy, M3ButtonStyle.Text))
		{
			Queue(PresetAction.Duplicate, preset);
		}

		if (Action(ref flow, "##delete", "Delete", FontAwesomeIcon.Trash, M3ButtonStyle.Text))
		{
			Queue(PresetAction.Delete, preset);
		}
	}

	private static bool Action(ref M3Flow flow, string id, string label, FontAwesomeIcon icon, M3ButtonStyle style, bool enabled = true)
	{
		flow.Next(M3Widgets.ButtonWidth(icon, label));
		return M3Widgets.Button(id, label, style, icon, enabled: enabled);
	}

	private void Queue(PresetAction action, CameraPreset preset)
	{
		_pending = action;
		_pendingPreset = preset;
	}

	private static void Move(List<CameraPreset> presets, CameraPreset preset, int offset)
	{
		var index = presets.IndexOf(preset);
		var target = index + offset;
		if (index >= 0 && target >= 0 && target < presets.Count)
		{
			presets.RemoveAt(index);
			presets.Insert(target, preset);
		}
	}

	private static void Delete(List<CameraPreset> presets, CameraPreset preset)
	{
		var index = presets.IndexOf(preset);
		if (index < 0)
		{
			return;
		}

		presets.RemoveAt(index);
		M3Snackbar.Show($"Deleted \"{preset.DisplayName}\".", "Undo", () =>
		{
			var current = Presets;
			current.Insert(Math.Min(index, current.Count), preset);
			MarkChanged();
		});
	}

	private static void MarkChanged()
	{
		ConfigStore.Instance.MarkChanged();
		Manager.Invalidate();
	}

	private enum PresetAction
	{
		None,
		Add,
		MoveUp,
		MoveDown,
		Duplicate,
		Delete,
	}
}
