using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptBankImpl(ScriptInterfaceImpl bot) : IScriptBank, ICheckInventory<InventoryItem>, IItemContainer<InventoryItem>, ILimitedInventory
	{
		public List<InventoryItem> Items => JsonHelper.DeserializeList<InventoryItem>(bot.Flash.GetGameObject("world.bankinfo.items"));

		public int Slots => bot.Flash.GetGameObject("world.myAvatar.objData.iBankSlots", 0);

		public int UsedSlots => Enumerable.Count(Items, (InventoryItem i) => !i.Coins);

		public int FreeSlots => Math.Max(0, Slots - UsedSlots);

		public bool Loaded { get; set; }

		public void Open()
		{
			bot.Flash.CallGameFunction("world.toggleBank");
		}

		public void Load(bool waitForLoad = true)
		{
			bot.Send.Packet($"%xt%zm%loadBank%{bot.Map.RoomID}%");
			if (waitForLoad)
			{
				bot.Wait.ForBankLoad(10);
			}
			Loaded = true;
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
