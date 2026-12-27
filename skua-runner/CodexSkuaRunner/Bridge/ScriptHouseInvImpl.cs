using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptHouseInvImpl(ScriptInterfaceImpl bot) : IScriptHouseInv, ICheckEquipped, ICanBank, ICheckInventory<InventoryItem>, IItemContainer<InventoryItem>, ILimitedInventory
	{
		public List<InventoryItem> Items => JsonHelper.DeserializeList<InventoryItem>(bot.Flash.GetGameObject("world.myAvatar.houseitems"));

		public int Slots => bot.Flash.GetGameObject("world.myAvatar.objData.iHouseSlots", 0);

		public int UsedSlots => Items.Count;

		public int FreeSlots => Math.Max(0, Slots - UsedSlots);

		public bool ToBank(InventoryItem item)
		{
			bot.Send.Packet($"%xt%zm%bankFromInv%{bot.Map.RoomID}%{item.ID}%{item.CharItemID}%");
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

		public void EquipItem(int id)
		{
			bot.Inventory.EquipItem(id);
		}

		public void EquipUsableItem(InventoryItem? item)
		{
			bot.Inventory.EquipUsableItem(item);
		}
	}
}
