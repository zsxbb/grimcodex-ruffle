using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models;

namespace CodexSkuaRunner.Runtime
{
	public sealed class RunnerLogService : ILogService
	{
		private const int MaxLines = 500;

		private readonly Action<string> _emit;

		private readonly object _lock = new object();

		private readonly Queue<string> _scriptLogs = new Queue<string>();

		private readonly Queue<string> _debugLogs = new Queue<string>();

		private readonly Queue<string> _flashLogs = new Queue<string>();

		public RunnerLogService(Action<string> emit)
		{
			_emit = emit;
		}

		private static void Push(Queue<string> q, string msg)
		{
			if (q.Count >= 500)
			{
				q.Dequeue();
			}
			q.Enqueue(msg);
		}

		public void DebugLog(string message)
		{
			lock (_lock)
			{
				Push(_debugLogs, message);
			}
		}

		public void ScriptLog(string message)
		{
			lock (_lock)
			{
				Push(_scriptLogs, message);
			}
			_emit(message);
		}

		public void FlashLog(string message)
		{
			lock (_lock)
			{
				Push(_flashLogs, message);
			}
		}

		public void ClearLog(LogType logType)
		{
			lock (_lock)
			{
				switch (logType)
				{
				case LogType.Script:
					_scriptLogs.Clear();
					break;
				case LogType.Debug:
					_debugLogs.Clear();
					break;
				case LogType.Flash:
					_flashLogs.Clear();
					break;
				}
			}
		}

		public List<string> GetLogs(LogType logType)
		{
			lock (_lock)
			{
				return logType switch
				{
					LogType.Script => _scriptLogs.ToList(), 
					LogType.Debug => _debugLogs.ToList(), 
					LogType.Flash => _flashLogs.ToList(), 
					_ => new List<string>(), 
				};
			}
		}
	}
}
