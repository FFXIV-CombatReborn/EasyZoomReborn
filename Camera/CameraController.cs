using Dalamud.Game.ClientState.Conditions;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using EasyZoomReborn.Core;
using EasyZoomReborn.Settings;
using System;
using CameraManager = FFXIVClientStructs.FFXIV.Client.Game.Control.CameraManager;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace EasyZoomReborn.Camera;

internal sealed unsafe class CameraController : IDisposable
{
	private const string CollisionSignature = "84 C0 0F 84 ?? ?? ?? ?? F3 0F 10 44 24 58 41 B7 01 F3 0F 10 4C 24 50";
	private const float StockWheelStep = 0.75f;
	private const float WheelStepPerDistance = 0.075f;
	private const float MinWheelStep = 0.05f;
	private const float VerticalAngleLimit = 1.569f;
	private const float RadiansPerDegree = MathF.PI / 180f;
	private const float StockFovMin = 0.6899999976f;
	private const float StockFovMax = 0.7799999714f;
	private const float StockZoomMin = 1.5f;
	private const float StockZoomMax = 20f;
	private const float StockAngleMin = -1.483529806f;
	private const float StockAngleMax = 0.7853981853f;

	private delegate float GetWheelStepDelegate(GameCamera* camera);
	private delegate void ResetAnglesDelegate(GameCamera* camera);

	private static readonly CameraManager* Cameras = CameraManager.Instance();

	private readonly IGameInteropProvider _interop;
	private readonly IPluginLog _log;
	private readonly ICondition _condition;
	private readonly IObjectTable _objectTable;
	private readonly nint _collisionJump;
	private Hook<GetWheelStepDelegate>? _wheelStepHook;
	private Hook<ResetAnglesDelegate>? _resetAnglesHook;
	private GameCamera* _appliedCamera;
	private bool _loginViewPending;
	private bool _noCollisionApplied;

	public CameraController(ISigScanner sigScanner, IGameInteropProvider interop, IPluginLog log, ICondition condition, IObjectTable objectTable)
	{
		_interop = interop;
		_log = log;
		_condition = condition;
		_objectTable = objectTable;
		if (sigScanner.TryScanText(CollisionSignature, out var collision))
		{
			_collisionJump = collision + 0x2;
		}
		else
		{
			log.Error("Camera collision signature not found, collision control is unavailable");
		}

		if (!CameraExtras.Available)
		{
			log.Error("Camera layout changed, look-at height and free cam are unavailable");
		}
	}

	public static GameCamera* Current => Cameras == null ? null : Cameras->Camera;

	public bool CollisionAvailable => _collisionJump != 0;

	public bool HoldsMaximumZoom => Current == null || _resetAnglesHook != null;

	public void Update(float seconds)
	{
		var cam = Current;
		EasyZoomRebornPlugin.FreeCam.Update(cam, seconds);
		if (cam == null)
		{
			return;
		}

		if (cam != _appliedCamera)
		{
			_appliedCamera = cam;
			ApplySettings(cam);
			CreateHooks(cam);
			return;
		}

		if (!_condition[ConditionFlag.BetweenAreas] && !_condition[ConditionFlag.BetweenAreas51])
		{
			if (_loginViewPending && _objectTable.LocalPlayer != null)
			{
				_loginViewPending = false;
				ApplyLoginView(cam);
			}

			if (!_loginViewPending && !EasyZoomRebornPlugin.FreeCam.Active && EasyZoomRebornPlugin.Presets.Update(cam))
			{
				ApplySettings(cam);
				ApplyCollision();
			}
		}

		if (!EasyZoomRebornPlugin.FreeCam.Active && CameraValues.Height is { } height)
		{
			CameraExtras.ApplyHeight(cam, height);
		}

		EasyZoomRebornPlugin.Offset.Update(cam, seconds);
	}

	public void Refresh(GameCamera* cam)
	{
		ApplyCollision();
		if (cam != null)
		{
			ApplySettings(cam);
		}
	}

	public void ApplyCollision()
	{
		if (_noCollisionApplied != (EasyZoomRebornPlugin.FreeCam.Active || CameraValues.NoCollision))
		{
			SetNoCollision(!_noCollisionApplied);
		}
	}

	public void OnSettingChanged(ConfigSetting setting)
	{
		switch (setting.Key)
		{
			case nameof(Configuration.NoCollision):
				ApplyCollision();
				break;
			case nameof(Configuration.ZoomMin) or nameof(Configuration.ZoomMax) or nameof(Configuration.FovMin) or nameof(Configuration.FovMax)
				or nameof(Configuration.LookDownLimit) or nameof(Configuration.LookUpLimit) when Current != null:
				ApplyLimits(Current);
				break;
			case nameof(Configuration.OverrideLookAtHeightOffset) when Current != null && !EasyZoomRebornPlugin.FreeCam.Active && CameraValues.Height == null:
				CameraExtras.ApplyHeight(Current, null);
				break;
			case nameof(Configuration.Presets):
				EasyZoomRebornPlugin.Presets.Invalidate();
				break;
		}
	}

	public void OnLogin()
	{
		_appliedCamera = null;
		_loginViewPending = true;
	}

	public void OnZoneLoaded()
	{
		_appliedCamera = null;
	}

	public void Dispose()
	{
		_wheelStepHook?.Dispose();
		_wheelStepHook = null;
		_resetAnglesHook?.Dispose();
		_resetAnglesHook = null;
		SetNoCollision(false);
		if (Current != null)
		{
			RestoreDefaults(Current);
		}
	}

	private float GetWheelStepDetour(GameCamera* camera)
	{
		if (camera != Current)
		{
			return _wheelStepHook!.Original(camera);
		}

		if (EasyZoomRebornPlugin.FreeCam.Active)
		{
			return 0f;
		}

		var step = CameraValues.ScaleZoomSpeed ? MathF.Max(camera->Distance * WheelStepPerDistance, MinWheelStep) : StockWheelStep;
		return step * CameraValues.ZoomSpeed;
	}

	private void ResetAnglesDetour(GameCamera* camera)
	{
		if (camera != Current)
		{
			_resetAnglesHook!.Original(camera);
			return;
		}

		var distance = camera->Distance;
		var maxDistance = camera->MaxDistance;
		camera->MaxDistance = StockZoomMax;
		_resetAnglesHook!.Original(camera);
		camera->MaxDistance = maxDistance;
		if (camera->Distance != distance)
		{
			camera->Distance = camera->InterpDistance = distance;
		}
	}

	private static void ApplySettings(GameCamera* cam)
	{
		ApplyLimits(cam);
		if (EasyZoomRebornPlugin.FreeCam.Active)
		{
			return;
		}

		CameraExtras.ApplyHeight(cam, CameraValues.Height);
	}

	private static void ApplyLimits(GameCamera* cam)
	{
		(cam->MinDistance, cam->MaxDistance) = EasyZoomRebornPlugin.FreeCam.Active ? (FreeCam.Distance, FreeCam.Distance) : CameraValues.ZoomLimits;

		var (fovMin, fovMax) = CameraValues.FovLimits;
		cam->MinFoV = fovMin * RadiansPerDegree;
		cam->MaxFoV = fovMax * RadiansPerDegree;

		cam->DirVMin = EasyZoomRebornPlugin.FreeCam.Active ? -VerticalAngleLimit : -MathF.Min(CameraValues.LookDownLimit * RadiansPerDegree, VerticalAngleLimit);
		cam->DirVMax = EasyZoomRebornPlugin.FreeCam.Active ? VerticalAngleLimit : MathF.Min(CameraValues.LookUpLimit * RadiansPerDegree, VerticalAngleLimit);
	}

	private static void ApplyLoginView(GameCamera* cam)
	{
		if (EasyZoomRebornPlugin.Configuration.SetFovAtLogin)
		{
			var (min, max) = CameraValues.FovLimits;
			cam->FoV = Math.Clamp(EasyZoomRebornPlugin.Configuration.LoginFov, min, max) * RadiansPerDegree;
		}

		if (EasyZoomRebornPlugin.Configuration.SetZoomAtLogin)
		{
			var (min, max) = CameraValues.ZoomLimits;
			cam->Distance = Math.Clamp(EasyZoomRebornPlugin.Configuration.LoginZoom, min, max);
		}
	}

	private static void RestoreDefaults(GameCamera* cam)
	{
		cam->DirVMin = StockAngleMin;
		cam->DirVMax = StockAngleMax;
		cam->MinFoV = StockFovMin;
		cam->MaxFoV = StockFovMax;
		cam->FoV = StockFovMax;
		cam->MinDistance = StockZoomMin;
		cam->MaxDistance = StockZoomMax;
		CameraExtras.ApplyHeight(cam, null);
	}

	private void CreateHooks(GameCamera* cam)
	{
		_wheelStepHook ??= CreateHook<GetWheelStepDelegate>((nint)cam->VirtualTable->GetZoomModeToggleSpeedMultiplier, GetWheelStepDetour, "Wheel step");
		_resetAnglesHook ??= CreateHook<ResetAnglesDelegate>((nint)cam->VirtualTable->ResetAngles, ResetAnglesDetour, "Angle reset");
	}

	private Hook<T>? CreateHook<T>(nint address, T detour, string name) where T : Delegate
	{
		try
		{
			var hook = _interop.HookFromAddress(address, detour);
			hook.Enable();
			return hook;
		}
		catch (Exception ex)
		{
			_log.Error(ex, $"{name} hook creation failed");
			return null;
		}
	}

	private void SetNoCollision(bool on)
	{
		_noCollisionApplied = on;
		WritePatch(_collisionJump, on ? [0x90, 0xE9] : [0x0f, 0x84], "camera collision");
	}

	private void WritePatch(nint address, byte[] bytes, string name)
	{
		if (address != 0 && !Dalamud.SafeMemory.WriteBytes(address, bytes))
		{
			_log.Error($"Failed to write the {name} patch");
		}
	}
}
