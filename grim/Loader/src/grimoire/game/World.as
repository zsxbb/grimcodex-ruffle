package grimoire.game
{
   import flash.events.*;
   import flash.utils.*;
   import grimoire.*;

   public class World
   {
      public function World()
      {
         super();
      }

      public static function MapLoadComplete() : String
      {
         if(Root.Game == null || Root.Game.world == null || Root.Game.world.mapLoadInProgress)
         {
            return Root.FalseString;
         }
         try
         {
            return Root.Game.getChildAt(Root.Game.numChildren - 1) != Root.Game.mcConnDetail ? Root.TrueString : Root.FalseString;
         }
         catch(e:*)
         {
            return Root.FalseString;
         }
         return Root.FalseString;
      }

      public static function PlayersInMap() : String
      {
         return JSON.stringify(Root.Game.world.areaUsers);
      }

      public static function IsActionAvailable(param1:String) : String
      {
         var lockObj:* = Root.Game.world.lock[param1];
         if(lockObj == null)
         {
            return Root.TrueString;
         }
         var elapsed:Number = new Date().getTime() - lockObj.ts;
         return elapsed < lockObj.cd ? Root.FalseString : Root.TrueString;
      }

      public static function GetMonstersInCell(param1:String) : String
      {
         var mons:Array = Root.Game.world.getMonstersByCell(param1);
         var result:Array = [];
         for each(var m:Object in mons)
         {
            if(m == null || m.objData == null || m.dataLeaf == null)
            {
               continue;
            }
            var item:Object = {};
            item.sRace = m.objData.sRace;
            item.strMonName = m.objData.strMonName;
            item.MonID = m.dataLeaf.MonID;
            item.MonMapID = m.dataLeaf.MonMapID;
            item.iLvl = m.dataLeaf.iLvl;
            item.intState = m.dataLeaf.intState;
            item.intHP = m.dataLeaf.intHP;
            item.intHPMax = m.dataLeaf.intHPMax;
            item.Cell = param1;
            result.push(item);
         }
         return JSON.stringify(result);
      }

      public static function GetVisibleMonstersInCell() : String
      {
         var mons:Array = Root.Game.world.getMonstersByCell(Root.Game.world.strFrame);
         var result:Array = [];
         for each(var m:Object in mons)
         {
            if(m == null || m.pMC == null || !m.pMC.visible || m.dataLeaf == null || m.dataLeaf.intState <= 0)
            {
               continue;
            }
            var item:Object = {};
            item.sRace = m.objData.sRace;
            item.strMonName = m.objData.strMonName;
            item.MonID = m.dataLeaf.MonID;
            item.MonMapID = m.dataLeaf.MonMapID;
            item.iLvl = m.dataLeaf.iLvl;
            item.intState = m.dataLeaf.intState;
            item.intHP = m.dataLeaf.intHP;
            item.intHPMax = m.dataLeaf.intHPMax;
            result.push(item);
         }
         return JSON.stringify(result);
      }

      public static function GetMonsterHealth(param1:String) : String
      {
         var m:Object = World.GetMonsterByName(param1);
         return m != null && m.dataLeaf != null ? m.dataLeaf.intHP.toString() : "0";
      }

      public static function SetSpawnPoint() : void
      {
         Root.Game.world.setSpawnPoint(Root.Game.world.strFrame,Root.Game.world.strPad);
      }

      public static function IsMonsterAvailable(param1:String) : String
      {
         return GetMonsterByName(param1) != null ? Root.TrueString : Root.FalseString;
      }

      public static function IsMonsterAvailableByMonMapID(param1:String) : String
      {
         return GetMonsterByMonMapId(param1) != null ? Root.TrueString : Root.FalseString;
      }

      public static function GetSkillName(param1:String) : String
      {
         var idx:int = int(parseInt(param1));
         return "\"" + Root.Game.world.actions.active[idx].nam + "\"";
      }

      public static function GetMonsterByName(param1:String) : Object
      {
         var isWild:Boolean = param1 == "*";
         var query:String = isWild ? "" : param1.toLowerCase();
         for each(var m:Object in Root.Game.world.getMonstersByCell(Root.Game.world.strFrame))
         {
            if(m != null && m.pMC != null && m.dataLeaf != null && m.dataLeaf.intState > 0)
            {
               if(isWild || String(m.pMC.pname.ti.text).toLowerCase().indexOf(query) > -1)
               {
                  return m;
               }
            }
         }
         return null;
      }

      public static function GetMonsterByMonMapId(param1:String) : Object
      {
         var isWild:Boolean = param1 == "*";
         for each(var m:Object in Root.Game.world.getMonstersByCell(Root.Game.world.strFrame))
         {
            if(m != null && m.pMC != null && m.dataLeaf != null && m.dataLeaf.intState > 0)
            {
               if(isWild || String(m.dataLeaf.MonMapID).indexOf(param1) > -1)
               {
                  return m;
               }
            }
         }
         return null;
      }

      public static function GetCells() : String
      {
         var cells:Array = [];
         for each(var lbl:Object in Root.Game.world.map.currentScene.labels)
         {
            cells.push(lbl.name);
         }
         return JSON.stringify(cells);
      }

      public static function GetItemTree() : String
      {
         var items:Array = [];
         for(var key:* in Root.Game.world.invTree)
         {
            items.push(Root.Game.world.invTree[key]);
         }
         return JSON.stringify(items);
      }

      public static function RoomId() : String
      {
         return Root.Game.world.curRoom.toString();
      }

      public static function RoomNumber() : String
      {
         return Root.Game.world.strAreaName.split("-")[1];
      }

      public static function Players() : String
      {
         return JSON.stringify(Root.Game.world.uoTree);
      }

      public static function PlayerByName(param1:String) : String
      {
         if(param1 == null)
         {
            return "";
         }
         var query:String = param1.toLowerCase();
         var tree:Object = Root.Game.world.uoTree;
         for(var key:* in tree)
         {
            var u:Object = tree[key];
            if(u != null && u.strUsername != null && String(u.strUsername).toLowerCase() == query)
            {
               return JSON.stringify(u);
            }
         }
         return "";
      }

      public static function GetCellPlayers(param1:*) : *
      {
         if(param1 == null)
         {
            return Root.FalseString;
         }
         var query:String = String(param1).toLowerCase();
         var curFrame:String = String(Root.Game.world.strFrame).toLowerCase();
         var tree:Object = Root.Game.world.uoTree;
         for(var key:* in tree)
         {
            var u:Object = tree[key];
            if(u != null && u.strUsername != null && String(u.strUsername).toLowerCase() == query)
            {
               if(u.strFrame != null && String(u.strFrame).toLowerCase() == curFrame)
               {
                  return Root.TrueString;
               }
            }
         }
         return Root.FalseString;
      }

      public static function CheckCellPlayer(param1:*, param2:*) : *
      {
         if(param1 == null || param2 == null)
         {
            return Root.FalseString;
         }
         var query:String = String(param1).toLowerCase();
         var targetFrame:String = String(param2).toLowerCase();
         var tree:Object = Root.Game.world.uoTree;
         for(var key:* in tree)
         {
            var u:Object = tree[key];
            if(u != null && u.strUsername != null && String(u.strUsername).toLowerCase() == query)
            {
               if(u.strFrame != null && String(u.strFrame).toLowerCase() == targetFrame)
               {
                  return Root.TrueString;
               }
            }
         }
         return Root.FalseString;
      }

      public static function GetPlayerHealth(param1:String) : String
      {
         if(param1 == null)
         {
            return "100";
         }
         var query:String = param1.toLowerCase();
         var hp:int = 100;
         var tree:Object = Root.Game.world.uoTree;
         for(var key:* in tree)
         {
            var u:Object = tree[key];
            if(u != null && u.strUsername != null && String(u.strUsername).toLowerCase() == query)
            {
               hp = int(u.intHP);
               break;
            }
         }
         return String(hp);
      }

      public static function SpeakerStatus() : String
      {
         if(Player.IsLoggedIn() != Root.TrueString) return JSON.stringify({loggedIn:false});
         var w:* = Root.Game.world;
         var status:Object = {loggedIn:true, alive:Player.Health() > 0, boss:false};
         if(!status.alive || String(w.strMapName).toLowerCase() != "ultraspeaker" ||
            String(w.strFrame).toLowerCase() != "boss") return JSON.stringify(status);
         status.boss = true;
         status.x = String(w.myAvatar.pMC.x);
         status.attack = Player.HasTarget() != Root.TrueString && IsMonsterAvailable("*") == Root.TrueString;
         status.heal = false;
         var present:Object = {};
         for each(var name:String in w.areaUsers) present[name.toLowerCase()] = true;
         for each(var u:Object in w.uoTree)
         {
            if(u != null && u.strUsername != null && present[String(u.strUsername).toLowerCase()] === true &&
               int(u.intHPMax) > 0 && Number(u.intHP) / Number(u.intHPMax) < 0.7)
            {
               status.heal = true;
               break;
            }
         }
         return JSON.stringify(status);
      }

      public static function GetPlayerHealthPercentage(param1:String) : String
      {
         if(param1 == null)
         {
            return "100";
         }
         var query:String = param1.toLowerCase();
         var pct:int = 100;
         var tree:Object = Root.Game.world.uoTree;
         for(var key:* in tree)
         {
            var u:Object = tree[key];
            if(u != null && u.strUsername != null && String(u.strUsername).toLowerCase() == query)
            {
               var curHp:int = int(u.intHP);
               var maxHp:int = int(u.intHPMax);
               pct = maxHp > 0 ? int(curHp / maxHp * 100) : 100;
               break;
            }
         }
         return String(pct);
      }

      public static function RejectDropR(param1:String) : void
      {
         if(param1 == null)
         {
            return;
         }
         var query:String = param1.toLowerCase();
         if(Root.Game.litePreference.data.bCustomDrops)
         {
            var menu:* = Boolean(Root.Game.cDropsUI.mcDraggable) ? Root.Game.cDropsUI.mcDraggable.menu : Root.Game.cDropsUI;
            for(var i:int = menu.numChildren - 1; i >= 0; i--)
            {
               var child:* = menu.getChildAt(i);
               if(child.itemObj && String(child.itemObj.sName).toLowerCase() == query)
               {
                  child.btNo.dispatchEvent(new MouseEvent(MouseEvent.CLICK));
               }
            }
         }
         else
         {
            var stack:* = Root.Game.ui.dropStack;
            for(var j:int = stack.numChildren - 1; j >= 0; j--)
            {
               var drop:* = stack.getChildAt(j);
               if(getQualifiedClassName(drop).indexOf("DFrame2MC") != -1)
               {
                  if(String(drop.cnt.strName.text).toLowerCase().indexOf(query) == 0)
                  {
                     drop.cnt.nbtn.dispatchEvent(new MouseEvent(MouseEvent.CLICK));
                  }
               }
            }
         }
      }

      public static function RejectDrop(param1:String, param2:String) : void
      {
         if(Root.Game.litePreference.data.bCustomDrops)
         {
            Root.Game.cDropsUI.onBtNo(Root.Game.world.invTree[param2]);
         }
         else if(param1 != null)
         {
            var query:String = param1.toLowerCase();
            var stack:* = Root.Game.ui.dropStack;
            for(var i:int = stack.numChildren - 1; i >= 0; i--)
            {
               var drop:* = stack.getChildAt(i);
               if(drop.cnt != null && drop.cnt.strName != null && String(drop.cnt.strName.text).toLowerCase().indexOf(query) == 0)
               {
                  stack.removeChild(drop);
               }
            }
         }
      }

      public static function ReloadMap() : void
      {
         Root.Game.world.reloadCurrentMap();
      }

      public static function LoadMap(param1:String) : void
      {
         Root.Game.world.loadMap(param1);
      }

      public static function SetMapQuestVal() : void
      {
         Root.Game.world.map.questVal = 30;
      }
   }
}
