using EasyZoomReborn.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EasyZoomReborn.Settings;

internal sealed class ConfigFileWriter(string path)
{
	private const int MaxAttempts = 4;
	private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(250);

	private readonly Lock _gate = new();
	private string? _pending;
	private Task _task = Task.CompletedTask;
	private bool _running;

	public string Path { get; } = path;

	public void Enqueue(string text)
	{
		lock (_gate)
		{
			_pending = text;
			if (!_running)
			{
				_running = true;
				_task = Task.Run(WriteLoop);
			}
		}
	}

	public void WaitIdle(TimeSpan timeout)
	{
		Task current;
		lock (_gate)
		{
			current = _task;
		}

		if (!current.Wait(timeout))
		{
			EasyZoomRebornPlugin.PluginLog.Error($"[Config] {System.IO.Path.GetFileName(Path)} was not written in time.");
		}
	}

	private void WriteLoop()
	{
		var attempts = 0;
		string? text = null;
		while (true)
		{
			lock (_gate)
			{
				if (_pending != null)
				{
					text = _pending;
					_pending = null;
					attempts = 0;
				}

				if (text == null)
				{
					_running = false;
					return;
				}
			}

			try
			{
				ConfigFiles.WriteAtomic(Path, text);
				text = null;
			}
			catch (Exception ex)
			{
				attempts++;
				if (attempts < MaxAttempts)
				{
					Thread.Sleep(RetryDelay);
					continue;
				}

				text = null;
				EasyZoomRebornPlugin.PluginLog.Error(ex, "[Config] A settings file could not be written.");
				ConfigProblems.Report($"{System.IO.Path.GetFileName(Path)} could not be saved. See /xllog for details.");
			}
		}
	}
}
