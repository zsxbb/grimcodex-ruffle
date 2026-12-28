package grimoire.game
{
   import grimoire.*;
   
   public class TempInventory
   {
      public function TempInventory()
      {
         super();
      }
      
      public static function GetTempItems() : String
      {
         return JSON.stringify(Root.Game.world.myAvatar.tempitems);
      }
      
      public static function GetTempItemByName(param1:String) : Object
      {
         if(param1 == null || Root.Game.world.myAvatar.tempitems == null)
         {
            return null;
         }
         var query:String = param1.toLowerCase();
         for each(var item:Object in Root.Game.world.myAvatar.tempitems)
         {
            if(item != null && item.sName != null && String(item.sName).toLowerCase() == query)
            {
               return item;
            }
         }
         return null;
      }
      
      public static function ItemIsInTemp(param1:String, param2:String) : String
      {
         var _loc3_:Object = GetTempItemByName(param1);
         if(_loc3_ == null)
         {
            return Root.FalseString;
         }
         return param2 == "*" ? Root.TrueString : (_loc3_.iQty >= parseInt(param2) ? Root.TrueString : Root.FalseString);
      }
   }
}

