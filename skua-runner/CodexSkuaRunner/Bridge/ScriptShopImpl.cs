using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;
using Skua.Core.Models.Shops;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptShopImpl(ScriptInterfaceImpl bot) : IScriptShop
	{
		public bool IsLoaded => ID > 0;

		public int ID => bot.Flash.GetGameObject("world.shopinfo.ShopID", 0);

		public List<ShopItem> Items => JsonHelper.DeserializeList<ShopItem>(bot.Flash.GetGameObject("world.shopinfo.items"));

		public List<ShopInfo> LoadedCache { get; set; } = new List<ShopInfo>();

		public string Name => bot.Flash.GetGameObject<string>("world.shopinfo.sName") ?? string.Empty;

		public bool ProtectFavorites { get; set; } = true;

		public List<string> GetUnmetPurchaseRequirements(ShopItem item, int quantity = -1)
		{
			return new List<string>();
		}

		public void Load(int id)
		{
			bot.Send.Packet($"%xt%zm%loadShop%{bot.Map.RoomID}%{id}%");
		}

		public void LoadArmourCustomizer()
		{
			bot.Flash.CallGameFunction("world.openArmorCustomize");
		}

		public void LoadHairShop(int id)
		{
			bot.Send.Packet($"%xt%zm%loadHairShop%{bot.Map.RoomID}%{id}%");
		}

		public void BuyItem(string name, int quantity = -1)
		{
			ShopItem shopItem = Items.FirstOrDefault((ShopItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
			if (shopItem != null)
			{
				BuyItem(shopItem.ID, shopItem.ShopItemID, quantity);
			}
		}

		public void BuyItem(int id, int shopItemId = -1, int quantity = -1)
		{
			if (shopItemId <= 0)
			{
				shopItemId = Items.FirstOrDefault((ShopItem i) => i.ID == id)?.ShopItemID ?? 0;
			}
			if (quantity <= 0)
			{
				bot.Send.Packet($"%xt%zm%buyItem%{bot.Map.RoomID}%{id}%{ID}%{shopItemId}%");
			}
			else
			{
				bot.Send.Packet($"%xt%zm%buyItem%{bot.Map.RoomID}%{id}%{ID}%{shopItemId}%{quantity}%");
			}
		}

		public void EnsureLoadAndBuyItem(int shopId, string itemName, int quantity = -1)
		{
			if (ID != shopId)
			{
				Load(shopId);
			}
			bot.Sleep(500);
			BuyItem(itemName, quantity);
		}

		public void EnsureLoadAndBuyItem(int shopId, int itemId, int shopItemId = -1, int quantity = -1)
		{
			if (ID != shopId)
			{
				Load(shopId);
			}
			bot.Sleep(500);
			BuyItem(itemId, shopItemId, quantity);
		}

		public void SellItem(string name, int quantity = -1)
		{
			InventoryItem inventoryItem = bot.Inventory.Items.FirstOrDefault((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
			if (inventoryItem != null)
			{
				SellItem(inventoryItem.ID, (quantity <= 0) ? inventoryItem.Quantity : quantity);
			}
		}

		public void SellItem(int id, int quantity = -1)
		{
			InventoryItem inventoryItem = bot.Inventory.Items.FirstOrDefault((InventoryItem i) => i.ID == id);
			if (inventoryItem != null)
			{
				bot.Send.Packet($"%xt%zm%sellItem%{bot.Map.RoomID}%{inventoryItem.ID}%{((quantity <= 0) ? inventoryItem.Quantity : quantity)}%{inventoryItem.CharItemID}%");
			}
		}
	}
}
