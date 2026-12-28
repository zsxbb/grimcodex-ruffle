package grimoire.game
{
   import grimoire.*;
   
   public class House
   {
      public function House()
      {
         super();
      }
      
      public static function GetHouseItems() : String
      {
         return JSON.stringify(Root.Game.world.myAvatar.houseitems);
      }
      
      public static function HouseSlots() : int
      {
         return Root.Game.world.myAvatar.objData.iHouseSlots;
      }
      
      public static function GetItemByName(param1:String) : Object
      {
         if(param1 == null || Root.Game.world.myAvatar.houseitems == null)
         {
            return null;
         }
         var query:String = param1.toLowerCase();
         for each(var item:Object in Root.Game.world.myAvatar.houseitems)
         {
            if(item != null && item.sName != null && String(item.sName).toLowerCase() == query)
            {
               return item;
            }
         }
         return null;
      }
   }
}

