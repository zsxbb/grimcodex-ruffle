using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptDropImpl(ScriptInterfaceImpl bot) : IScriptDrop, INotifyPropertyChanged
	{
		private readonly HashSet<string> _toPickup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private readonly HashSet<int> _toPickupIds = new HashSet<int>();

		private readonly object _dropLock = new object();

		public IEnumerable<ItemBase> CurrentDropInfos => JsonHelper.DeserializeList<ItemBase>(bot.Flash.Call("getDrops"));

		public IEnumerable<string> CurrentDrops => CurrentDropInfos.Select((ItemBase d) => d.Name);

		public bool Enabled { get; private set; }

		public int Interval { get; set; }

		public bool RejectElse { get; set; }

		public IEnumerable<string> ToPickup
		{
			get
			{
				lock (_dropLock)
				{
					return _toPickup.ToList();
				}
			}
		}

		public IEnumerable<int> ToPickupIDs
		{
			get
			{
				lock (_dropLock)
				{
					return _toPickupIds.ToList();
				}
			}
		}

		public event PropertyChangedEventHandler? PropertyChanged;

		public void Add(params string[] names)
		{
			lock (_dropLock)
			{
				foreach (string item in names)
				{
					_toPickup.Add(item);
				}
			}
		}

		public void Add(params int[] ids)
		{
			lock (_dropLock)
			{
				foreach (int item in ids)
				{
					_toPickupIds.Add(item);
				}
			}
		}

		public void Remove(params string[] names)
		{
			lock (_dropLock)
			{
				foreach (string item in names)
				{
					_toPickup.Remove(item);
				}
			}
		}

		public void Remove(params int[] ids)
		{
			lock (_dropLock)
			{
				foreach (int item in ids)
				{
					_toPickupIds.Remove(item);
				}
			}
		}

		public void Start()
		{
			Enabled = true;
		}

		public void Stop()
		{
			Enabled = false;
		}

		public ValueTask StopAsync()
		{
			Enabled = false;
			return ValueTask.CompletedTask;
		}

		public void Clear()
		{
			lock (_dropLock)
			{
				_toPickup.Clear();
				_toPickupIds.Clear();
			}
		}

		public bool Exists(string name)
		{
			return CurrentDropInfos.Any((ItemBase d) => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
		}

		public bool Exists(int id)
		{
			return CurrentDropInfos.Any((ItemBase d) => d.ID == id);
		}

		public void Pickup(string name)
		{
			bot.Ipc.TrySendFireAndForget("drops.pickup", new
			{
				names = new string[1] { name }
			});
		}

		public void Pickup(int id)
		{
			bot.Ipc.TrySendFireAndForget("drops.pickup", new
			{
				ids = new int[1] { id }
			});
		}

		public void Pickup(params string[] names)
		{
			bot.Ipc.TrySendFireAndForget("drops.pickup", new { names });
		}

		public void Pickup(params int[] ids)
		{
			bot.Ipc.TrySendFireAndForget("drops.pickup", new { ids });
		}

		public void PickupAll(bool skipWait = false)
		{
			bot.Ipc.TrySendFireAndForget("drops.pickupAll", new { skipWait });
		}

		public void RejectAll(bool skipWait = false)
		{
			bot.Ipc.TrySendFireAndForget("drops.rejectAll", new { skipWait });
		}

		public void RejectExcept(params string[] names)
		{
			bot.Ipc.TrySendFireAndForget("drops.rejectExcept", new { names });
		}

		public void RejectExcept(params int[] ids)
		{
			bot.Ipc.TrySendFireAndForget("drops.rejectExcept", new { ids });
		}
	}
}
