using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using EasyZoomReborn.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using System;
using System.Numerics;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace EasyZoomReborn.Camera;

internal sealed unsafe class CameraOffset : IDisposable
{
	private const string LookAtPositionSignature = "48 8B C4 44 88 48 20 55 56 57 41 55 48 8D A8 ?? ?? ?? ?? 48 81 EC ?? ?? ?? ?? 0F 29 70 A8 48 8B F1";
	private const float EaseRate = 10f;
	private const float SettledDistance = 0.001f;

	private delegate void GetLookAtPositionDelegate(GameCamera* camera, nint target, Vector3* position, byte swapPerson);

	private readonly IGameInteropProvider _interop;
	private readonly IPluginLog _log;
	private readonly nint _address;
	private Hook<GetLookAtPositionDelegate>? _hook;
	private float _side;
	private float _height;

	public CameraOffset(ISigScanner sigScanner, IGameInteropProvider interop, IPluginLog log)
	{
		_interop = interop;
		_log = log;
		Available = sigScanner.TryScanText(LookAtPositionSignature, out _address);
		if (!Available)
		{
			log.Error("Camera position signature not found, the camera offset is unavailable");
		}
	}

	public bool Available { get; private set; }

	public void Update(GameCamera* cam, float seconds)
	{
		if (!Available)
		{
			return;
		}

		var thirdPerson = cam->ZoomMode != CameraZoomMode.FirstPerson;
		_side = Ease(_side, thirdPerson ? CameraValues.SideOffset : 0f, seconds);
		_height = Ease(_height, thirdPerson ? CameraValues.HeightOffset : 0f, seconds);

		var freeCam = EasyZoomRebornPlugin.FreeCam;
		var needed = _side != 0f || _height != 0f || freeCam.Active || freeCam.Returning;
		if (needed == (_hook?.IsEnabled ?? false))
		{
			return;
		}

		try
		{
			if (needed)
			{
				_hook ??= _interop.HookFromAddress<GetLookAtPositionDelegate>(_address, GetLookAtPositionDetour);
				_hook.Enable();
			}
			else
			{
				_hook?.Disable();
			}
		}
		catch (Exception ex)
		{
			Available = false;
			_log.Error(ex, "Camera offset hook failed");
		}
	}

	public void Dispose()
	{
		_hook?.Dispose();
		_hook = null;
	}

	private void GetLookAtPositionDetour(GameCamera* camera, nint target, Vector3* position, byte swapPerson)
	{
		_hook!.Original(camera, target, position, swapPerson);
		if (camera != CameraController.Current)
		{
			return;
		}

		var freeCam = EasyZoomRebornPlugin.FreeCam;
		if (freeCam.Active)
		{
			*position = freeCam.Aim(camera);
			return;
		}

		var (sin, cos) = MathF.SinCos(camera->DirH);
		position->X += _side * cos;
		position->Y += _height;
		position->Z -= _side * sin;
		if (freeCam.Returning)
		{
			freeCam.FinishReturn(camera, *position);
		}
	}

	private static float Ease(float current, float target, float seconds)
	{
		var next = current + ((target - current) * Math.Clamp(seconds * EaseRate, 0f, 1f));
		return MathF.Abs(target - next) < SettledDistance ? target : next;
	}
}
