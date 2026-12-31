using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace EasyZoomReborn.Camera;

[StructLayout(LayoutKind.Explicit)]
internal unsafe struct CameraExtras
{
	private const int SkeletonIdOffset = 0x23C;
	private const int DefaultYAngleOffset = 0x290;

	[FieldOffset(0x234)] public float LookAtHeight;
	[FieldOffset(0x238)] public byte ResetLookAtHeight;
	[FieldOffset(0x240)] public float InterpolatedLookAtHeight;
	[FieldOffset(0x270)] public Vector3 StoredEye;

	public static bool Available { get; } = CheckLayout();

	public static CameraExtras* Of(GameCamera* cam)
	{
		return (CameraExtras*)cam;
	}

	public static void ApplyHeight(GameCamera* cam, float? height)
	{
		if (!Available)
		{
			return;
		}

		if (height is { } value)
		{
			Of(cam)->LookAtHeight = value;
		}
		else
		{
			Of(cam)->ResetLookAtHeight = 1;
		}
	}

	private static bool CheckLayout()
	{
		try
		{
			return HasKnownLayout();
		}
		catch (MissingFieldException)
		{
			return false;
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static bool HasKnownLayout()
	{
		GameCamera cam = default;
		var start = (byte*)&cam;
		return (byte*)&cam.SavedModelSkeletonId - start == SkeletonIdOffset
			&& (byte*)&cam.ConfigOption_ThirdPersonDefaultYAngle - start == DefaultYAngleOffset;
	}
}
