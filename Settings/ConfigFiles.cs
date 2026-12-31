using EasyZoomReborn.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EasyZoomReborn.Settings;

internal static class ConfigFiles
{
	private static readonly UTF8Encoding Utf8 = new(false);

	public static string BackupPath(string path)
	{
		return Path.ChangeExtension(path, ".bak");
	}

	public static string PreStandardPath(string path)
	{
		return SiblingPath(path, "pre-standard");
	}

	public static string StandardCopyPath(string path)
	{
		return SiblingPath(path, "standard");
	}

	public static List<string> LoadCandidates(string path)
	{
		var candidates = new List<string>(2);
		var interrupted = RemoveTemporaryFiles(path);
		if (File.Exists(path))
		{
			candidates.Add(path);
		}

		if ((candidates.Count > 0 || interrupted) && File.Exists(BackupPath(path)))
		{
			candidates.Add(BackupPath(path));
		}

		return candidates;
	}

	public static string? RecoverFromDowngrade(string path, Func<string, bool> isStandard)
	{
		var copy = StandardCopyPath(path);
		if (!File.Exists(path) || !File.Exists(copy))
		{
			return null;
		}

		try
		{
			if (isStandard(File.ReadAllText(path)) || !isStandard(File.ReadAllText(copy)))
			{
				return null;
			}
		}
		catch (Exception)
		{
			return null;
		}

		var target = SiblingPath(path, $"downgrade-{DateTime.Now:yyyyMMdd-HHmmss}");
		try
		{
			File.Copy(path, target, true);
			File.Copy(copy, path, true);
			return target;
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Error(ex, $"[Config] Could not restore {Path.GetFileName(path)}.");
			return null;
		}
	}

	public static void WriteAtomic(string path, string text)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
		try
		{
			File.WriteAllText(temporary, text, Utf8);
			if (File.Exists(path))
			{
				File.Replace(temporary, path, BackupPath(path), true);
			}
			else
			{
				File.Move(temporary, path);
			}
		}
		catch (Exception)
		{
			if (File.Exists(path))
			{
				TryDelete(temporary);
			}

			throw;
		}

		WriteStandardCopy(path, text);
	}

	public static string? Quarantine(string path, bool keepOriginal = false)
	{
		var target = SiblingPath(path, $"broken-{DateTime.Now:yyyyMMdd-HHmmss}");
		try
		{
			if (keepOriginal)
			{
				File.Copy(path, target, true);
			}
			else
			{
				File.Move(path, target, true);
			}

			return Path.GetFileName(target);
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Error(ex, $"[Config] Could not keep a copy of {Path.GetFileName(path)}.");
			return null;
		}
	}

	public static bool KeepPreStandardCopy(string path)
	{
		var target = PreStandardPath(path);
		if (File.Exists(target))
		{
			return true;
		}

		try
		{
			File.Copy(path, target);
			return true;
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Error(ex, $"[Config] Could not keep a copy of {Path.GetFileName(path)}.");
			return false;
		}
	}

	private static void WriteStandardCopy(string path, string text)
	{
		var copy = StandardCopyPath(path);
		var temporary = $"{copy}.{Guid.NewGuid():N}.tmp";
		try
		{
			File.WriteAllText(temporary, text, Utf8);
			File.Move(temporary, copy, true);
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Warning(ex, $"[Config] Could not write {Path.GetFileName(copy)}.");
			TryDelete(temporary);
		}
	}

	private static bool RemoveTemporaryFiles(string path)
	{
		var directory = Path.GetDirectoryName(path)!;
		if (!Directory.Exists(directory))
		{
			return false;
		}

		var found = false;
		foreach (var temporary in Directory.GetFiles(directory, $"{Path.GetFileName(path)}.*.tmp"))
		{
			found = true;
			TryDelete(temporary);
		}

		foreach (var temporary in Directory.GetFiles(directory, $"{Path.GetFileName(StandardCopyPath(path))}.*.tmp"))
		{
			TryDelete(temporary);
		}

		return found;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception ex)
		{
			EasyZoomRebornPlugin.PluginLog.Debug($"[Config] Could not delete {Path.GetFileName(path)}: {ex.Message}");
		}
	}

	private static string SiblingPath(string path, string suffix)
	{
		return Path.Combine(Path.GetDirectoryName(path)!, $"{Path.GetFileNameWithoutExtension(path)}.{suffix}.json");
	}
}
