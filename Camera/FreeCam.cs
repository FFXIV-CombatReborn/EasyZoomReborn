using Dalamud.Game.ClientState.Conditions;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using EasyZoomReborn.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using System;
using System.Numerics;
using System.Runtime.InteropServices;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace EasyZoomReborn.Camera;

internal sealed unsafe class FreeCam : IDisposable
{
	public const float Distance = 1.5f;

	private const string WalkSignature = "E8 ?? ?? ?? ?? 80 7B 3E 00 48 8D 3D";
	private const string FlySignature = "E8 ?? ?? ?? ?? 0F B6 0D ?? ?? ?? ?? B8";
	private const string RotationModeSignature = "48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 57 41 56 41 57 48 83 EC 30 48 8B F1 4C 8B FA";
	private const string JumpKeybind = "JUMP";
	private const string PadJumpKeybind = "PAD_JUMPANDCANCELCAST";
	private const int NoKeybind = -1;
	private const int ManualRotation = 4;
	private const float SpeedPerNotch = 1.2f;
	private const float MinSpeed = 0.5f;
	private const float MaxSpeed = 200f;
	private const long InputTimeout = 1000;

	[StructLayout(LayoutKind.Explicit, Size = 0x18)]
	private struct FlyInput
	{
		[FieldOffset(0x0)] public float Forward;
		[FieldOffset(0x4)] public float Left;
		[FieldOffset(0x8)] public float Up;
		[FieldOffset(0xC)] public float Turn;
		[FieldOffset(0x15)] public byte HaveBackwardOrStrafe;
	}

	private delegate void WalkDelegate(void* self, float* sumLeft, float* sumForward, float* sumTurnLeft, byte* haveBackwardOrStrafe, byte* unknown, byte additive);
	private delegate void FlyDelegate(void* self, FlyInput* result);
	private delegate int RotationModeDelegate(GameCamera* camera, nint framework);
	private delegate byte InputQueryDelegate(InputData* input, int inputId);

	private readonly IGameInteropProvider _interop;
	private readonly IPluginLog _log;
	private readonly ICondition _condition;
	private readonly IClientState _clientState;
	private readonly nint _walkAddress;
	private readonly nint _flyAddress;
	private readonly nint _rotationModeAddress;
	private readonly nint _inputPressedAddress;
	private readonly nint _inputDownAddress;
	private Hook<WalkDelegate>? _walkHook;
	private Hook<FlyDelegate>? _flyHook;
	private Hook<RotationModeDelegate>? _rotationModeHook;
	private Hook<InputQueryDelegate>? _inputPressedHook;
	private Hook<InputQueryDelegate>? _inputDownHook;
	private int _jumpId = NoKeybind;
	private int _padJumpId = NoKeybind;
	private bool _available;
	private Vector3 _eye;
	private Vector3 _input;
	private float _speed;
	private long _lastUpdate;
	private float _savedZoom;
	private float _savedHRotation;
	private float _savedVRotation;

	public FreeCam(ISigScanner sigScanner, IGameInteropProvider interop, IPluginLog log, ICondition condition, IClientState clientState)
	{
		_interop = interop;
		_log = log;
		_condition = condition;
		_clientState = clientState;
		_inputPressedAddress = InputData.Addresses.IsInputIdPressed.Value;
		_inputDownAddress = InputData.Addresses.IsInputIdDownIgnoreGamepadModifier.Value;
		_available = CameraExtras.Available
			& sigScanner.TryScanText(WalkSignature, out _walkAddress)
			& sigScanner.TryScanText(FlySignature, out _flyAddress)
			& sigScanner.TryScanText(RotationModeSignature, out _rotationModeAddress)
			& _inputPressedAddress != 0
			& _inputDownAddress != 0;
		if (!_available)
		{
			log.Error("Movement, input or camera functions not found, free cam is unavailable");
		}
	}

	public bool Active { get; private set; }

	public bool Returning { get; private set; }

	private bool HoldsMovement => Active && Environment.TickCount64 - _lastUpdate < InputTimeout;

	public string? Obstacle(GameCamera* cam)
	{
		return !_available || !EasyZoomRebornPlugin.Offset.Available ? "the plugin needs an update for this game version"
			: cam == null || EasyZoomRebornPlugin.ObjectTable.LocalPlayer == null ? "your character isn't loaded"
			: _condition[ConditionFlag.BetweenAreas] || _condition[ConditionFlag.BetweenAreas51] ? "you're changing zones"
			: _clientState.IsPvP ? "it isn't allowed in PvP areas"
			: _condition[ConditionFlag.InCombat] ? "you're in combat"
			: _condition[ConditionFlag.Unconscious] ? "you're knocked out"
			: _condition[ConditionFlag.OccupiedInCutSceneEvent] || _condition[ConditionFlag.WatchingCutscene] || _condition[ConditionFlag.WatchingCutscene78] ? "a cutscene is playing"
			: _condition[ConditionFlag.OccupiedInEvent] || _condition[ConditionFlag.OccupiedInQuestEvent] ? "you're interacting with something"
			: _clientState.IsGPosing ? "you're in group pose"
			: cam->ZoomMode == CameraZoomMode.FirstPerson ? "you're in first person"
			: null;
	}

	public (string Message, bool Failed) Toggle()
	{
		return Active ? Stop() : Start();
	}

	public (string Message, bool Failed) Start()
	{
		var cam = CameraController.Current;
		if (Active)
		{
			return ("Free cam is already on.", false);
		}

		if (Obstacle(cam) is { } reason)
		{
			return ($"Free cam can't start because {reason}.", true);
		}

		_eye = cam->SceneCamera.Position;
		_input = default;
		_speed = EasyZoomRebornPlugin.Configuration.FreeCamSpeed;
		_savedZoom = cam->Distance;
		_savedHRotation = cam->DirH;
		_savedVRotation = cam->DirV;
		_lastUpdate = Environment.TickCount64;
		Active = true;
		Returning = false;
		EasyZoomRebornPlugin.Offset.Update(cam, 0f);
		if (!EasyZoomRebornPlugin.Offset.Available || !EnableHooks())
		{
			Active = false;
			DisableHooks();
			return ("Free cam couldn't start. Type /xllog to see what went wrong.", true);
		}

		cam->Distance = cam->InterpDistance = Distance;
		EasyZoomRebornPlugin.Camera.Refresh(cam);
		return ($"Free cam is on. Movement keys fly in the direction you're looking, jump goes straight up and the mouse wheel changes speed. {EasyZoomRebornPlugin.Command} freecam turns it off.", false);
	}

	public (string Message, bool Failed) Stop()
	{
		if (!Active)
		{
			return ("Free cam is already off.", false);
		}

		Active = false;
		DisableHooks();
		var cam = CameraController.Current;
		EasyZoomRebornPlugin.Camera.Refresh(cam);
		if (cam != null)
		{
			var (min, max) = CameraValues.ZoomLimits;
			cam->Distance = Math.Clamp(_savedZoom, min, max);
			if (cam->ZoomMode != CameraZoomMode.FirstPerson)
			{
				cam->InterpDistance = cam->Distance;
				cam->DirH = _savedHRotation;
				cam->DirV = _savedVRotation;
				Returning = true;
			}
		}

		return ("Free cam is off.", false);
	}

	public void Update(GameCamera* cam, float seconds)
	{
		if (!Active)
		{
			return;
		}

		if (Obstacle(cam) is { } reason)
		{
			_ = Stop();
			EasyZoomRebornPlugin.Announce($"Free cam stopped because {reason}.");
			return;
		}

		try
		{
			Fly(cam, seconds);
			_lastUpdate = Environment.TickCount64;
		}
		catch (Exception ex)
		{
			_available = false;
			_log.Error(ex, "Free cam failed");
			_ = Stop();
			EasyZoomRebornPlugin.Announce("Free cam stopped because of an error. Type /xllog to see what went wrong.");
		}
	}

	private void Fly(GameCamera* cam, float seconds)
	{
		var notches = ReadWheel();
		if (notches != 0)
		{
			_speed = Math.Clamp(_speed * MathF.Pow(SpeedPerNotch, notches), MinSpeed, MaxSpeed);
		}

		var input = _input;
		_input = default;
		if (JumpHeld())
		{
			input.Y = MathF.Min(input.Y + 1f, 1f);
		}

		if (input != default)
		{
			if (input.LengthSquared() > 1f)
			{
				input = Vector3.Normalize(input);
			}

			var (sin, cos) = MathF.SinCos(cam->DirH);
			var left = new Vector3(-cos, 0f, sin);
			_eye += ((left * input.X) + (Vector3.UnitY * input.Y) + (Forward(cam) * input.Z)) * (_speed * seconds);
		}

		cam->Distance = Distance;
		CameraExtras.Of(cam)->LookAtHeight = 0f;
		CameraExtras.Of(cam)->InterpolatedLookAtHeight = 0f;
	}

	public Vector3 Aim(GameCamera* cam)
	{
		CameraExtras.Of(cam)->StoredEye = _eye;
		return _eye + (Forward(cam) * Distance);
	}

	public void FinishReturn(GameCamera* cam, Vector3 lookAt)
	{
		Returning = false;
		CameraExtras.Of(cam)->StoredEye = lookAt - (Forward(cam) * cam->Distance);
	}

	public void Dispose()
	{
		_ = Stop();
		Returning = false;
		_walkHook?.Dispose();
		_flyHook?.Dispose();
		_rotationModeHook?.Dispose();
		_inputPressedHook?.Dispose();
		_inputDownHook?.Dispose();
	}

	private static Vector3 Forward(GameCamera* cam)
	{
		var (sinH, cosH) = MathF.SinCos(cam->DirH);
		var (sinV, cosV) = MathF.SinCos(cam->DirV);
		return new Vector3(-sinH * cosV, sinV, -cosH * cosV);
	}

	private static int ReadWheel()
	{
		var input = UIInputData.Instance();
		return input == null ? 0 : input->UIFilteredCursorInputs.MouseWheel;
	}

	private static int FindKeybind(string name)
	{
		var input = UIInputData.Instance();
		if (input == null)
		{
			return NoKeybind;
		}

		var keybind = new Keybind();
		var text = Utf8String.FromString(name);
		var id = (int)input->GetKeybindByName(text, &keybind);
		text->Dtor(true);
		return id;
	}

	private bool JumpHeld()
	{
		var input = (InputData*)UIInputData.Instance();
		return input != null && (IsDown(input, _jumpId) || IsDown(input, _padJumpId));
	}

	private bool IsDown(InputData* input, int inputId)
	{
		return inputId >= 0 && _inputDownHook!.Original(input, inputId) != 0;
	}

	private bool HoldsJump(int inputId)
	{
		return inputId >= 0 && (inputId == _jumpId || inputId == _padJumpId) && HoldsMovement;
	}

	private bool EnableHooks()
	{
		try
		{
			if (_jumpId < 0)
			{
				_jumpId = FindKeybind(JumpKeybind);
				_padJumpId = FindKeybind(PadJumpKeybind);
				if (_jumpId < 0)
				{
					_log.Warning("The jump keybind was not found, so it won't raise the free cam");
				}
			}

			_walkHook ??= _interop.HookFromAddress<WalkDelegate>(_walkAddress, WalkDetour);
			_flyHook ??= _interop.HookFromAddress<FlyDelegate>(_flyAddress, FlyDetour);
			_rotationModeHook ??= _interop.HookFromAddress<RotationModeDelegate>(_rotationModeAddress, RotationModeDetour);
			_inputPressedHook ??= _interop.HookFromAddress<InputQueryDelegate>(_inputPressedAddress, InputPressedDetour);
			_inputDownHook ??= _interop.HookFromAddress<InputQueryDelegate>(_inputDownAddress, InputDownDetour);
			_walkHook.Enable();
			_flyHook.Enable();
			_rotationModeHook.Enable();
			_inputPressedHook.Enable();
			_inputDownHook.Enable();
			return true;
		}
		catch (Exception ex)
		{
			_available = false;
			_log.Error(ex, "Free cam hooks failed");
			return false;
		}
	}

	private void DisableHooks()
	{
		_walkHook?.Disable();
		_flyHook?.Disable();
		_rotationModeHook?.Disable();
		_inputPressedHook?.Disable();
		_inputDownHook?.Disable();
	}

	private void WalkDetour(void* self, float* sumLeft, float* sumForward, float* sumTurnLeft, byte* haveBackwardOrStrafe, byte* unknown, byte additive)
	{
		_walkHook!.Original(self, sumLeft, sumForward, sumTurnLeft, haveBackwardOrStrafe, unknown, additive);
		if (!HoldsMovement || sumLeft == null || sumForward == null || sumTurnLeft == null)
		{
			return;
		}

		if (additive == 0)
		{
			_input = new Vector3(Math.Clamp(*sumLeft + *sumTurnLeft, -1f, 1f), 0f, *sumForward);
		}

		*sumLeft = 0f;
		*sumForward = 0f;
		*sumTurnLeft = 0f;
		if (haveBackwardOrStrafe != null)
		{
			*haveBackwardOrStrafe = 0;
		}
	}

	private void FlyDetour(void* self, FlyInput* result)
	{
		_flyHook!.Original(self, result);
		if (!HoldsMovement || result == null)
		{
			return;
		}

		_input = new Vector3(Math.Clamp(result->Left + result->Turn, -1f, 1f), result->Up, result->Forward);
		result->Forward = 0f;
		result->Left = 0f;
		result->Up = 0f;
		result->Turn = 0f;
		result->HaveBackwardOrStrafe = 0;
	}

	private byte InputPressedDetour(InputData* input, int inputId)
	{
		return HoldsJump(inputId) ? (byte)0 : _inputPressedHook!.Original(input, inputId);
	}

	private byte InputDownDetour(InputData* input, int inputId)
	{
		return HoldsJump(inputId) ? (byte)0 : _inputDownHook!.Original(input, inputId);
	}

	private int RotationModeDetour(GameCamera* camera, nint framework)
	{
		return Active && camera == CameraController.Current ? ManualRotation : _rotationModeHook!.Original(camera, framework);
	}
}
