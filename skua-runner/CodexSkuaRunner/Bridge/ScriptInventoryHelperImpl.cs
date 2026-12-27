using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptInventoryHelperImpl(ScriptInterfaceImpl bot) : IScriptInventoryHelper
	{
		public bool Check(string name, int quantity = 1, bool moveToInventory = true)
		{
			if (bot.Inventory.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase) && i.Quantity >= quantity))
			{
				return true;
			}
			if (bot.Bank.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase) && i.Quantity >= quantity))
			{
				if (moveToInventory)
				{
					bot.Bank.EnsureToInventory(name, loadBank: false);
				}
				return true;
			}
			return false;
		}

		public bool Check(int id, int quantity = 1, bool moveToInventory = true)
		{
			if (bot.Inventory.Items.Any((InventoryItem i) => i.ID == id && i.Quantity >= quantity))
			{
				return true;
			}
			if (bot.Bank.Items.Any((InventoryItem i) => i.ID == id && i.Quantity >= quantity))
			{
				if (moveToInventory)
				{
					bot.Bank.EnsureToInventory(id, loadBank: false);
				}
				return true;
			}
			return false;
		}

		public bool HasAll(IEnumerable<string> itemNames, int quantity = 1, bool moveToInventory = true)
		{
			return itemNames.All((string n) => Check(n, quantity, moveToInventory));
		}

		public bool HasAny(IEnumerable<string> itemNames, int quantity = 1, bool moveToInventory = true)
		{
			return itemNames.Any((string n) => Check(n, quantity, moveToInventory));
		}

		public bool HasAll(IEnumerable<int> itemIds, int quantity = 1, bool moveToInventory = true)
		{
			return itemIds.All((int id) => Check(id, quantity, moveToInventory));
		}

		public bool HasAny(IEnumerable<int> itemIds, int quantity = 1, bool moveToInventory = true)
		{
			return itemIds.Any((int id) => Check(id, quantity, moveToInventory));
		}
	}
}
