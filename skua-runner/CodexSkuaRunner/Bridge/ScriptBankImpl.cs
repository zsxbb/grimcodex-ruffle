using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptBankImpl(ScriptInterfaceImpl bot) : IScriptBank, ICheckInventory<InventoryItem>, IItemContainer<InventoryItem>, ILimitedInventory
	{
        private readonly object _sync = new();
        private string? _itemsJson;
        private long _expires;
        private int _revision;
        private volatile bool _loaded;

        private void Invalidate()
        {
            lock (_sync)
            {
                _revision++;
                _itemsJson = null;
                _expires = 0;
            }
        }

        private string? ReadItems()
        {
            int revision;
            lock (_sync)
            {
                if (Environment.TickCount64 < _expires) return _itemsJson;
                revision = _revision;
            }
            var json = bot.Flash.GetGameObject("world.bankinfo.items");
            if (json?.TrimStart().StartsWith("[", StringComparison.Ordinal) != true) return null;
            lock (_sync)
            {
                if (_revision != revision) return null;
                _expires = Environment.TickCount64 + 250;
                _loaded = true;
                return _itemsJson = json;
            }
        }

        public List<InventoryItem> Items => JsonHelper.DeserializeList<InventoryItem>(ReadItems() ?? "[]");

		public int Slots => bot.Flash.GetGameObject("world.myAvatar.objData.iBankSlots", 0);

		public int UsedSlots => Enumerable.Count(Items, (InventoryItem i) => !i.Coins);

		public int FreeSlots => Math.Max(0, Slots - UsedSlots);

		public bool Loaded
        {
            get => _loaded || ReadItems() != null;
            set { if (!value) Invalidate(); _loaded = value; }
        }

		public void Open()
		{
			bot.Flash.CallGameFunction("world.toggleBank");
		}

		public void Load(bool waitForLoad = true)
		{
			Loaded = false;
			bot.Send.Packet($"%xt%zm%loadBank%{bot.Map.RoomID}%All%");
			if (waitForLoad)
			{
				bot.Wait.ForBankLoad(10);
			}
		}

		public bool Swap(string invItem, string bankItem)
		{
			InventoryItem inventoryItem = bot.Inventory.Items.FirstOrDefault((InventoryItem i) => string.Equals(i.Name, invItem, StringComparison.OrdinalIgnoreCase));
			InventoryItem inventoryItem2 = Items.FirstOrDefault((InventoryItem i) => string.Equals(i.Name, bankItem, StringComparison.OrdinalIgnoreCase));
			if (inventoryItem != null && inventoryItem2 != null)
			{
				return Swap(inventoryItem, inventoryItem2);
			}
			return false;
		}

		public bool Swap(int invItem, int bankItem)
		{
			InventoryItem inventoryItem = bot.Inventory.Items.FirstOrDefault((InventoryItem i) => i.ID == invItem);
			InventoryItem inventoryItem2 = Items.FirstOrDefault((InventoryItem i) => i.ID == bankItem);
			if (inventoryItem != null && inventoryItem2 != null)
			{
				return Swap(inventoryItem, inventoryItem2);
			}
			return false;
		}

		public bool Swap(InventoryItem invItem, InventoryItem bankItem)
		{
			bot.Send.Packet($"%xt%zm%bankSwapInv%{bot.Map.RoomID}%{invItem.ID}%{invItem.CharItemID}%{bankItem.ID}%{bankItem.CharItemID}%");
			Invalidate();
			return true;
		}

		public bool EnsureSwap(string invItem, string bankItem, bool loadBank = true)
		{
			if (loadBank && !Loaded)
			{
				Load();
			}
			return Swap(invItem, bankItem);
		}

		public bool EnsureSwap(int invItem, int bankItem, bool loadBank = true)
		{
			if (loadBank && !Loaded)
			{
				Load();
			}
			return Swap(invItem, bankItem);
		}

		public bool ToInventory(InventoryItem item)
		{
			bot.Send.Packet($"%xt%zm%bankToInv%{bot.Map.RoomID}%{item.ID}%{item.CharItemID}%");
			Invalidate();
			return true;
		}

		public bool EnsureToInventory(string name, bool loadBank = true)
		{
			if (loadBank && !Loaded)
			{
				Load();
			}
			InventoryItem inventoryItem = Items.FirstOrDefault((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
			if (inventoryItem != null)
			{
				return ToInventory(inventoryItem);
			}
			return false;
		}

		public bool EnsureToInventory(int id, bool loadBank = true)
		{
			if (loadBank && !Loaded)
			{
				Load();
			}
			InventoryItem inventoryItem = Items.FirstOrDefault((InventoryItem i) => i.ID == id);
			if (inventoryItem != null)
			{
				return ToInventory(inventoryItem);
			}
			return false;
		}
	}
}
