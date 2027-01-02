package grimoire.game
{
   import flash.utils.*;
   import grimoire.*;
   
   public class Quests
   {
      public function Quests()
      {
         super();
      }
      
      public static function IsInProgress(param1:String) : String
      {
         return !!Root.Game.world.isQuestInProgress(parseInt(param1)) ? Root.TrueString : Root.FalseString;
      }
      
      public static function Complete(param1:String, param2:int = 1, param3:String = "-1", param4:String = "False") : void
      {
         Root.Game.world.tryQuestComplete(parseInt(param1),parseInt(param3),param4 == "True",param2);
      }
      
      public static function Accept(param1:String) : void
      {
         Root.Game.world.acceptQuest(parseInt(param1));
      }
      
      public static function Load(param1:String) : void
      {
         Root.Game.world.showQuests([param1],"q");
      }
      
      public static function LoadMultiple(param1:String) : void
      {
         Root.Game.world.showQuests(param1.split(","),"q");
      }
      
      public static function GetQuests(param1:String) : void
      {
         Root.Game.world.getQuests(param1.split(","));
      }
      
      public static function IsAvailable(param1:String) : String
      {
         return GetQuestValidationString(parseInt(param1)) == "" ? Root.TrueString : Root.FalseString;
      }
      
      public static function CanComplete(param1:String) : String
      {
         var _loc2_:String = GetQuestValidationString(parseInt(param1));
         return Boolean(Root.Game.world.canTurnInQuest(parseInt(param1))) && _loc2_ == "" ? Root.TrueString : Root.FalseString;
      }
      
      private static function CloneObject(param1:Object) : Object
      {
         var copy:Object = {};
         for(var key:String in param1)
         {
            copy[key] = param1[key];
         }
         return copy;
      }

      public static function GetQuestTree() : String
      {
         var result:Array = [];
         for each(var q:Object in Root.Game.world.questTree)
         {
            if(q == null)
            {
               continue;
            }
            var cloned:Object = CloneObject(q);
            var reqItems:Array = [];
            var rewards:Array = [];
            if(q.turnin != null && q.oItems != null)
            {
               for each(var turn:Object in q.turnin)
               {
                  var itemObj:* = q.oItems[turn.ItemID];
                  if(itemObj == null)
                  {
                     continue;
                  }
                  var req:Object = {};
                  req.sName = itemObj.sName;
                  req.ItemID = itemObj.ItemID;
                  req.bTemp = itemObj.bTemp;
                  req.iQty = turn.iQty;
                  reqItems.push(req);
               }
            }
            cloned.RequiredItems = reqItems;
            if(q.reward != null && q.oRewards != null)
            {
               for each(var rew:Object in q.reward)
               {
                  for each(var rewGroup:* in q.oRewards)
                  {
                     for each(var rewObj:Object in rewGroup)
                     {
                        if(rewObj != null && rewObj.ItemID != null && rewObj.ItemID == rew.ItemID)
                        {
                           var r:Object = {};
                           r.sName = rewObj.sName;
                           r.ItemID = rew.ItemID;
                           r.iQty = rew.iQty;
                           r.DropChance = String(rew.iRate) + "%";
                           rewards.push(r);
                        }
                     }
                  }
               }
            }
            cloned.Rewards = rewards;
            result.push(cloned);
         }
         return JSON.stringify(result);
      }

      public static function GetActiveQuests() : String
      {
         var result:Array = [];
         if(Root.Game == null || Root.Game.world == null || Root.Game.world.questTree == null)
         {
            return "[]";
         }
         var invQty:Object = {};
         var tempQty:Object = {};
         var av:Object = Root.Game.world.myAvatar;
         if(av != null)
         {
            if(av.items != null)
            {
               for each(var ii:Object in av.items)
               {
                  if(ii != null && ii.ItemID != null)
                  {
                     invQty[ii.ItemID] = int(ii.iQty);
                  }
               }
            }
            if(av.tempitems != null)
            {
               for each(var ti:Object in av.tempitems)
               {
                  if(ti != null && ti.ItemID != null)
                  {
                     tempQty[ti.ItemID] = int(ti.iQty);
                  }
               }
            }
         }
         var qt:Object = Root.Game.world.questTree;
         for each(var q:Object in qt)
         {
            if(q == null || q.QuestID == null)
            {
               continue;
            }
            var qid:int = int(q.QuestID);
            if(!Root.Game.world.isQuestInProgress(qid))
            {
               continue;
            }
            var entry:Object = {};
            entry.QuestID = qid;
            entry.sName = q.sName != null ? String(q.sName) : ("Quest " + qid);
            entry.canComplete = Boolean(Root.Game.world.canTurnInQuest(qid));
            var reqs:Array = [];
            if(q.turnin != null && q.oItems != null)
            {
               for each(var turn:Object in q.turnin)
               {
                  if(turn == null || turn.ItemID == null)
                  {
                     continue;
                  }
                  var itemObj:* = q.oItems[turn.ItemID];
                  if(itemObj == null)
                  {
                     continue;
                  }
                  var isTemp:Boolean = itemObj.bTemp == 1 || itemObj.bTemp == "1" || itemObj.bTemp == true;
                  var owned:int = isTemp ? (tempQty[turn.ItemID] != null ? int(tempQty[turn.ItemID]) : 0) : (invQty[turn.ItemID] != null ? int(invQty[turn.ItemID]) : 0);
                  reqs.push({
                     ItemID:int(turn.ItemID),
                     sName:itemObj.sName != null ? String(itemObj.sName) : ("Item " + turn.ItemID),
                     bTemp:isTemp,
                     iQty:int(turn.iQty),
                     owned:owned
                  });
               }
            }
            entry.RequiredItems = reqs;
            result.push(entry);
         }
         result.sortOn("QuestID", Array.NUMERIC);
         return JSON.stringify(result);
      }
      
      public static function HasRequiredItemsForQuest(param1:Object) : Boolean
      {
         var _loc2_:* = null;
         var _loc3_:* = 0;
         var _loc4_:* = 0;
         var _loc5_:* = null;
         if(param1.reqd != null && param1.reqd.length > 0)
         {
            for each(_loc2_ in param1.reqd)
            {
               _loc3_ = _loc2_.ItemID;
               _loc4_ = int(_loc2_.iQty);
               _loc5_ = Root.Game.world.invTree[_loc3_];
               if(_loc5_ == null || _loc5_.iQty < _loc4_)
               {
                  return false;
               }
            }
         }
         return true;
      }
      
      public static function GetQuestValidationString(param1:int) : String
      {
         var _loc10_:Object = null;
         var _loc2_:int = 0;
         var _loc3_:int = 0;
         var _loc4_:int = 0;
         var _loc5_:Object = null;
         var _loc6_:int = 0;
         var _loc7_:int = 0;
         var _loc8_:Object = null;
         var _loc9_:* = null;
         _loc10_ = Root.Game.world.questTree[param1];
         if(_loc10_ == null)
         {
            return "Quest not loaded.";
         }
         if(_loc10_.sField != null && Root.Game.world.getAchievement(_loc10_.sField,_loc10_.iIndex) != 0)
         {
            if(_loc10_.sField == "im0")
            {
               return "Monthly Quests are only available once per month.";
            }
            return "Daily Quests are only available once per day.";
         }
         if(_loc10_.bUpg == 1 && !Root.Game.world.myAvatar.isUpgraded())
         {
            return "Upgrade is required for this quest!";
         }
         if(_loc10_.iSlot >= 0 && Root.Game.world.getQuestValue(_loc10_.iSlot) < _loc10_.iValue - 1)
         {
            return "Quest has not been unlocked!";
         }
         if(_loc10_.iLvl > Root.Game.world.myAvatar.objData.intLevel)
         {
            return "Unlocks at Level " + _loc10_.iLvl + ".";
         }
         if(_loc10_.iClass > 0 && Root.Game.world.myAvatar.getCPByID(_loc10_.iClass) < _loc10_.iReqCP)
         {
            _loc2_ = int(Root.Game.getRankFromPoints(_loc10_.iReqCP));
            _loc3_ = _loc10_.iReqCP - Root.Game.arrRanks[_loc2_ - 1];
            if(_loc3_ > 0)
            {
               return "Requires " + _loc3_ + " Class Points on " + _loc10_.sClass + ", Rank " + _loc2_ + ".";
            }
            return "Requires " + _loc10_.sClass + ", Rank " + _loc2_ + ".";
         }
         if(_loc10_.FactionID > 1 && Root.Game.world.myAvatar.getRep(_loc10_.FactionID) < _loc10_.iReqRep)
         {
            _loc2_ = int(Root.Game.getRankFromPoints(_loc10_.iReqRep));
            _loc4_ = _loc10_.iReqRep - Root.Game.arrRanks[_loc2_ - 1];
            if(_loc4_ > 0)
            {
               return "Requires " + _loc4_ + " Reputation for " + _loc10_.sFaction + ", Rank " + _loc2_ + ".";
            }
            return "Requires " + _loc10_.sFaction + ", Rank " + _loc2_ + ".";
         }
         if(_loc10_.reqd != null && !HasRequiredItemsForQuest(_loc10_))
         {
            _loc9_ = "Required Item(s): ";
            for each(_loc5_ in _loc10_.reqd)
            {
               _loc6_ = int(_loc5_.ItemID);
               _loc7_ = int(_loc5_.iQty);
               _loc8_ = Root.Game.world.invTree[_loc6_];
               if(_loc8_.sES == "ar")
               {
                  _loc2_ = int(Root.Game.getRankFromPoints(_loc7_));
                  _loc3_ = _loc7_ - Root.Game.arrRanks[_loc2_ - 1];
                  if(_loc3_ > 0)
                  {
                     _loc9_ = _loc9_ + _loc3_ + " Class Points on ";
                  }
                  _loc9_ = _loc9_ + _loc8_.sName + ", Rank " + _loc2_;
               }
               else
               {
                  _loc9_ += _loc8_.sName;
                  if(_loc7_ > 1)
                  {
                     _loc9_ = _loc9_ + "x" + _loc7_;
                  }
               }
               _loc9_ += ", ";
            }
            return _loc9_.substr(0,_loc9_.length - 2) + ".";
         }
         return "";
      }
   }
}

