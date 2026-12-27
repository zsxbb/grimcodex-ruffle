using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptInventoryImpl(ScriptInterfaceImpl bot) : IScriptInventory, ICanEquip, ICheckEquipped, ICanBank, ICheckInventory<InventoryItem>, IItemContainer<InventoryItem>, ILimitedInventory
	{
		private readonly object _cacheLock = new object();

		private List<InventoryItem> _cachedItems = new List<InventoryItem>();

		private long _cacheTick;

		public List<InventoryItem> Items
		{
			get
			{
				lock (_cacheLock)
				{
					if (_cachedItems.Count > 0 && Environment.TickCount64 - _cacheTick < 250)
					{
						return _cachedItems;
					}
				}
				List<InventoryItem> list = JsonHelper.DeserializeList<InventoryItem>(bot.Flash.GetGameObject("world.myAvatar.items"));
				lock (_cacheLock)
				{
					_cachedItems = list;
					_cacheTick = Environment.TickCount64;
					return list;
				}
			}
		}

		public int Slots => bot.Flash.GetGameObject("world.myAvatar.objData.iBagSlots", 0);

		public int UsedSlots => Enumerable.Count(Items, (InventoryItem i) => !i.Temp);

		public int FreeSlots => Math.Max(0, Slots - UsedSlots);

		public bool HasCategories => false;

		public int MiscSlots => Slots;

		public int MiscUsedSlots => UsedSlots;

		public int MiscFreeSlots => FreeSlots;

		internal void InvalidateCache()
		{
			lock (_cacheLock)
			{
				_cacheTick = 0L;
			}
		}

		public string GetPool(ItemBase item)
		{
			return item.Category.ToString();
		}

		public bool HasSpaceFor(ItemBase item, int quantity = 1)
		{
			if (FreeSlots <= 0)
			{
				return Items.Any((InventoryItem i) => i.ID == item.ID && i.Quantity + quantity <= i.MaxStack);
			}
			return true;
		}

		public bool CanBank(InventoryItem item)
		{
			if (!item.Coins)
			{
				return item.Category != ItemCategory.Class;
			}
			return true;
		}

		public bool IsFavorited(int itemId)
		{
			return false;
		}

		public void EquipItem(int id)
		{
			InventoryItem inventoryItem = Items.FirstOrDefault((InventoryItem i) => i.ID == id);
			if (inventoryItem != null && !inventoryItem.Equipped)
			{
				bot.Send.Packet($"%xt%zm%equipItem%{bot.Map.RoomID}%{id}%");
				if (bot.Options.SafeTimings)
				{
					bot.Wait.ForItemEquip(id, 5);
				}
			}
		}

		public void EquipUsableItem(InventoryItem? item)
		{
			if (item != null)
			{
				EquipItem(item.ID);
			}
		}

		public bool ToBank(InventoryItem item)
		{
			bot.Send.Packet($"%xt%zm%bankFromInv%{bot.Map.RoomID}%{item.ID}%{item.CharItemID}%");
			InvalidateCache();
			return true;
		}

		public bool EnsureToBank(string name)
		{
			InventoryItem inventoryItem = Items.FirstOrDefault((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
			if (inventoryItem != null)
			{
				return ToBank(inventoryItem);
			}
			return false;
		}

		public bool EnsureToBank(int id)
		{
			InventoryItem inventoryItem = Items.FirstOrDefault((InventoryItem i) => i.ID == id);
			if (inventoryItem != null)
			{
				return ToBank(inventoryItem);
			}
			return false;
		}
	}
}
