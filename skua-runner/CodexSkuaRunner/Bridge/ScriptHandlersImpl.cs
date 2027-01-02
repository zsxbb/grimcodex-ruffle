using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptHandlersImpl(ScriptInterfaceImpl bot) : IScriptHandlers
	{
		private sealed record HandlerEntry(string Name, int Ticks, Func<IScriptInterface, bool> Function) : IHandler;

		private readonly List<HandlerEntry> _handlers = new List<HandlerEntry>();

		private readonly object _lock = new object();

		private long _ticks;

		public IEnumerable<IHandler> CurrentHandlers
		{
			get
			{
				lock (_lock)
				{
					return _handlers.ToList();
				}
			}
		}

		public IHandler RegisterHandler(int ticks, Func<IScriptInterface, bool> function, string name = null)
		{
			HandlerEntry handlerEntry = new HandlerEntry(name ?? $"h_{Guid.NewGuid():N}", Math.Max(1, ticks), function);
			lock (_lock)
			{
				_handlers.Add(handlerEntry);
				return handlerEntry;
			}
		}

		public bool Remove(string name)
		{
			lock (_lock)
			{
				return _handlers.RemoveAll((HandlerEntry h) => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase)) > 0;
			}
		}

		public bool Remove(IHandler handler)
		{
			lock (_lock)
			{
				return _handlers.RemoveAll((HandlerEntry h) => h == handler) > 0;
			}
		}

		public bool Remove(List<IHandler> handlers)
		{
			lock (_lock)
			{
				return _handlers.RemoveAll(handlers.Contains) > 0;
			}
		}

		public void Clear()
		{
			lock (_lock)
			{
				_handlers.Clear();
			}
		}

        private int _running;
        internal void Tick()
        {
            if (Interlocked.Exchange(ref _running, 1) != 0) return;
            try { RunTick(); }
            finally { Volatile.Write(ref _running, 0); }
        }

        private void RunTick()
		{
			long num = Interlocked.Increment(ref _ticks);
			List<HandlerEntry> list;
			lock (_lock)
			{
				list = _handlers.ToList();
			}
			foreach (HandlerEntry item in list)
			{
				if (num % item.Ticks == 0L)
				{
					bool flag = false;
					try
					{
						flag = item.Function(bot);
					}
					catch
					{
					}
					if (!flag)
					{
						Remove(item);
					}
				}
			}
		}
	}
}
