using Dalamud.Plugin.Services;
using EasyZoomReborn.Camera;
using EasyZoomReborn.Settings;
using FFXIVClientStructs.FFXIV.Client.Game;
using System;
using System.Collections.Generic;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace EasyZoomReborn.Presets;

internal sealed unsafe class PresetManager(ConfigStore store, ICondition condition, IClientState clientState)
{
	private const float RadiansPerDegree = MathF.PI / 180f;

	private bool _statesChanged = true;
	private bool _presetsChanged = true;
	private string? _pickedId;
	private float? _returnZoom;
	private float? _returnFov;

	public CameraPreset? Active { get; private set; }

	public bool IsPicked => _pickedId != null;

	public int Revision { get; private set; }

	public void StatesChanged()
	{
		_statesChanged = true;
	}

	public void Invalidate()
	{
		_presetsChanged = true;
		Revision++;
	}

	public void Pick(CameraPreset? preset)
	{
		_pickedId = preset?.Id;
		Invalidate();
	}

	public void Reset()
	{
		_pickedId = null;
		_returnZoom = null;
		_returnFov = null;
		Active = null;
		Invalidate();
	}

	public bool Update(GameCamera* cam)
	{
		if (!_statesChanged && !_presetsChanged)
		{
			return false;
		}

		var apply = _presetsChanged;
		_statesChanged = false;
		_presetsChanged = false;
		var next = Find(store.Config.Presets);
		var switched = next?.Id != Active?.Id;
		Active = next;
		if (switched)
		{
			Revision++;
			if (cam->ZoomMode != CameraZoomMode.FirstPerson)
			{
				SwitchView(cam, next);
			}
			else
			{
				_returnZoom = null;
				_returnFov = null;
			}
		}

		return apply || switched;
	}

	private CameraPreset? Find(List<CameraPreset> presets)
	{
		if (_pickedId != null)
		{
			foreach (var preset in presets)
			{
				if (preset.Id == _pickedId)
				{
					return preset;
				}
			}

			_pickedId = null;
		}

		foreach (var preset in presets)
		{
			if (preset.Automatic && preset.States.Count > 0 && Applies(preset))
			{
				return preset;
			}
		}

		return null;
	}

	private bool Applies(CameraPreset preset)
	{
		foreach (var key in preset.States)
		{
			if (PresetState.Find(key) is not { } state || !state.IsOn(condition, clientState))
			{
				return false;
			}
		}

		return true;
	}

	private void SwitchView(GameCamera* cam, CameraPreset? next)
	{
		cam->Distance = NextView(cam->Distance, next?.StartZoom, ref _returnZoom, CameraValues.ZoomLimits);

		var (min, max) = CameraValues.FovLimits;
		cam->FoV = NextView(cam->FoV, next?.StartFov * RadiansPerDegree, ref _returnFov, (min * RadiansPerDegree, max * RadiansPerDegree));
	}

	private static float NextView(float current, float? start, ref float? back, (float Min, float Max) limits)
	{
		if (start != null)
		{
			back ??= current;
			return Math.Clamp(start.Value, limits.Min, limits.Max);
		}

		var target = back ?? current;
		back = null;
		return Math.Clamp(target, limits.Min, limits.Max);
	}
}
