using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;
using Dalamud.Plugin.Services;
using System;

namespace EasyZoomReborn.Presets;

internal sealed record PresetState(string Key, string Label, FontAwesomeIcon Icon, Func<ICondition, IClientState, bool> IsOn)
{
	public static readonly PresetState[] All =
	[
		new("Duty", "In a duty", FontAwesomeIcon.Dungeon, static (condition, _) => condition[ConditionFlag.BoundByDuty] || condition[ConditionFlag.BoundByDuty56] || condition[ConditionFlag.BoundByDuty95]),
		new("Combat", "In combat", FontAwesomeIcon.Fire, static (condition, _) => condition[ConditionFlag.InCombat]),
		new("Pvp", "PvP", FontAwesomeIcon.Trophy, static (_, clientState) => clientState.IsPvPExcludingDen),
		new("Mounted", "Mounted", FontAwesomeIcon.Horse, static (condition, _) => condition[ConditionFlag.Mounted] || condition[ConditionFlag.RidingPillion]),
		new("Flying", "Flying", FontAwesomeIcon.Feather, static (condition, _) => condition[ConditionFlag.InFlight]),
		new("Diving", "Diving", FontAwesomeIcon.Water, static (condition, _) => condition[ConditionFlag.Diving]),
		new("Crafting", "Crafting", FontAwesomeIcon.Hammer, static (condition, _) => condition[ConditionFlag.Crafting]),
		new("Gathering", "Gathering", FontAwesomeIcon.Leaf, static (condition, _) => condition[ConditionFlag.Gathering]),
		new("Dead", "Knocked out", FontAwesomeIcon.Skull, static (condition, _) => condition[ConditionFlag.Unconscious]),
	];

	public static PresetState? Find(string key)
	{
		foreach (var state in All)
		{
			if (state.Key == key)
			{
				return state;
			}
		}

		return null;
	}
}
