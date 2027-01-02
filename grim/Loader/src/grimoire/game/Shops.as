package grimoire.game
{
   import grimoire.*;
   
   public class Shops
   {
      public static var LoadedShops:Array = [];
      
      public function Shops()
      {
         super();
      }
      
      public static function OnShopLoaded(param1:Object) : void
      {
         var _loc2_:Object = new Object();
         _loc2_.Location = param1.Location;
         _loc2_.sName = param1.sName;
         _loc2_.ShopID = param1.ShopID;
         _loc2_.items = [];
         var _loc3_:int = 0;
         while(_loc3_ < param1.items.length)
         {
            _loc2_.items.push(param1.items[_loc3_]);
            _loc3_++;
         }
         for(var i:int = 0; i < LoadedShops.length; ++i)
         {
            if(LoadedShops[i].ShopID == _loc2_.ShopID)
            {
               LoadedShops[i] = _loc2_;
               return;
            }
         }
         LoadedShops.push(_loc2_);
      }
      
      public static function ResetShopInfo() : void
      {
         Root.Game.world.shopinfo = null;
      }
      
      public static function IsShopLoaded() : String
      {
         return Root.Game.world.shopinfo != null && Root.Game.world.shopinfo.items != null && Root.Game.world.shopinfo.items.length > 0 ? Root.TrueString : Root.FalseString;
      }
      
      public static function BuyItem(param1:String) : void
      {
         var _loc2_:Object = GetShopItem(param1.toLowerCase());
         if(_loc2_ != null)
         {
            Root.Game.world.sendBuyItemRequest(_loc2_);
         }
      }
      
      public static function BuyItemQty(param1:String, param2:int) : void
      {
         var _loc4_:Object = null;
         var _loc3_:Object = GetShopItem(param1.toLowerCase());
         if(_loc3_ != null)
         {
            _loc4_ = new Object();
            _loc4_.accept = 1;
            _loc4_.iQty = param2;
            _loc4_.iSel = _loc3_;
            Root.Game.world.sendBuyItemRequestWithQuantity(_loc4_);
         }
      }
      
      public static function BuyItemQtyById(param1:int, param2:int, param3:int) : void
      {
         var _loc5_:Object = null;
         var _loc4_:Object = GetShopItemById(param2,param3);
         if(_loc4_ != null)
         {
            _loc5_ = new Object();
            _loc5_.accept = 1;
            _loc5_.iQty = param1;
            _loc5_.iSel = _loc4_;
            Root.Game.world.sendBuyItemRequestWithQuantity(_loc5_);
         }
      }
      
      public static function GetShopItem(param1:String) : Object
      {
         if(param1 == null || Root.Game.world.shopinfo == null || Root.Game.world.shopinfo.items == null)
         {
            return null;
         }
         var items:Array = Root.Game.world.shopinfo.items;
         for(var i:int = 0; i < items.length; i++)
         {
            var item:Object = items[i];
            if(item != null && item.sName != null && String(item.sName).toLowerCase() == param1)
            {
               return item;
            }
         }
         return null;
      }

      public static function GetShopItemById(param1:int, param2:int) : Object
      {
         if(Root.Game.world.shopinfo == null || Root.Game.world.shopinfo.items == null)
         {
            return null;
         }
         var items:Array = Root.Game.world.shopinfo.items;
         for(var i:int = 0; i < items.length; i++)
         {
            var item:Object = items[i];
            if(item != null && item.ItemID == param1 && item.ShopItemID == param2)
            {
               return item;
            }
         }
         return null;
      }
      
      public static function GetShops() : String
      {
         if(Root.Game != null && Root.Game.world != null && Root.Game.world.shopinfo != null &&
            Root.Game.world.shopinfo.items != null) OnShopLoaded(Root.Game.world.shopinfo);
         return JSON.stringify(LoadedShops);
      }
      
      public static function Load(param1:String) : void
      {
         Root.Game.world.sendLoadShopRequest(parseInt(param1));
      }
      
      public static function LoadHairShop(param1:String) : void
      {
         Root.Game.world.sendLoadHairShopRequest(parseInt(param1));
      }
      
      public static function LoadArmorCustomizer() : void
      {
         Root.Game.openArmorCustomize();
      }
      
      public static function SellItem(param1:String) : void
      {
         var _loc2_:Object = Inventory.GetItemByName(param1);
         Root.Game.world.sendSellItemRequest(_loc2_);
      }
   }
}

