package grimoire.game
{
   import flash.filters.*;
   import grimoire.*;
   
   public class Player
   {
      public function Player()
      {
         super();
      }
      
      public static function IsLoggedIn() : String
      {
         return Root.Game != null && Root.Game.sfc != null && Root.Game.sfc.isConnected == true ? Root.TrueString : Root.FalseString;
      }
      
      public static function Cell() : String
      {
         return "\"" + Root.Game.world.strFrame + "\"";
      }
      
      public static function CheckPlayerInMyCell(param1:String) : String
      {
         return World.GetCellPlayers(param1);
      }
      
      public static function GetFactions() : String
      {
         return JSON.stringify(Root.Game.world.myAvatar.factions);
      }
      
      public static function Pad() : String
      {
         return "\"" + Root.Game.world.strPad + "\"";
      }
      
      public static function State() : int
      {
         return Root.Game.world.myAvatar.dataLeaf.intState;
      }
      
      public static function Health() : int
      {
         return Root.Game.world.myAvatar.dataLeaf.intHP;
      }
      
      public static function HealthMax() : int
      {
         return Root.Game.world.myAvatar.dataLeaf.intHPMax;
      }
      
      public static function Mana() : int
      {
         return Root.Game.world.myAvatar.dataLeaf.intMP;
      }
      
      public static function ManaMax() : int
      {
         return Root.Game.world.myAvatar.dataLeaf.intMPMax;
      }
      
      public static function Map() : String
      {
         return "\"" + Root.Game.world.strMapName + "\"";
      }
      
      public static function Level() : int
      {
         return Root.Game.world.myAvatar.dataLeaf.intLevel;
      }
      
      public static function IsMember() : String
      {
         return Root.Game.world.myAvatar.objData.iUpgDays >= 0 ? Root.TrueString : Root.FalseString;
      }
      
      public static function Gold() : int
      {
         return Root.Game.world.myAvatar.objData.intGold;
      }
      
      public static function CastTimes(index:String) : String
      {
         var w:* = Root.Game.world;
         var skill:* = w.actions.active[int(index)];
         return JSON.stringify([skill == null || skill.ts == null ? -1 : Number(skill.ts),
            w.GCDTS == null ? -1 : Number(w.GCDTS)]);
      }

      public static function CombatStatus() : String
      {
         if(IsLoggedIn() != Root.TrueString) return JSON.stringify({loggedIn:false});
         var w:* = Root.Game.world;
         var av:* = w.myAvatar;
         if(av == null || av.dataLeaf == null) return JSON.stringify({loggedIn:true, loading:true, hp:0});
         var obj:* = av.target == null ? null : av.target.objData;
         return JSON.stringify({loggedIn:true, loading:World.MapLoadComplete() != Root.TrueString, hp:Health(), maxHp:HealthMax(),
            target:obj == null ? null : obj.strMonName, targetHp:obj == null ? null : obj.intHP,
            targetMax:obj == null ? null : obj.intHPMax});
      }

      public static function SkuaState() : String
      {
         if(IsLoggedIn() != Root.TrueString) return JSON.stringify({loggedIn:false});
         var w:* = Root.Game.world;
         var target:* = w.myAvatar.target;
         var active:Boolean = target != null && target.dataLeaf != null && target.dataLeaf.intHP > 0;
         return JSON.stringify({loggedIn:true, hp:Health(), maxHp:HealthMax(), mp:Mana(), maxMp:ManaMax(),
            state:State(), cell:w.strFrame, pad:w.strPad, map:w.strMapName, hasTarget:active,
            targetId:active && target.objData != null ? int(target.objData.MonMapID) : 0});
      }

      public static function RuntimeSnapshot() : String
      {
         var w:* = Root.Game.world;
         var av:* = w.myAvatar;
         var target:* = av.target;
         var leaf:* = target == null ? null : target.dataLeaf;
         var user:* = Root.Username == null ? null : w.uoTree[Root.Username.toLowerCase()];
         var result:Object = {self:combatLeaf(av.dataLeaf), selfHud:user == null ? null : user.hudAuras,
            hasTarget:leaf != null && leaf.intHP > 0, target:combatLeaf(leaf),
            targetHud:leaf == null ? null : leaf.hudAuras, actions:[]};
         if(target != null && target.objData != null)
         {
            var data:* = target.objData;
            result.info = {MonMapID:data.MonMapID, entID:data.entID, strMonName:data.strMonName, strUsername:data.strUsername};
         }
         for(var i:int = 0; i < 6; ++i)
         {
            var sk:* = w.actions.active[i];
            if(sk == null) result.actions.push(null);
            else result.actions.push({nam:sk.nam, tgt:sk.tgt, mp:sk.mp, isOK:sk.isOK,
               skillLock:sk.skillLock, remaining:IsSkillReady(sk)});
         }
         return JSON.stringify(result);
      }

      private static function combatLeaf(leaf:*) : Object
      {
         if(leaf == null) return null;
         return {intHP:leaf.intHP, intHPMax:leaf.intHPMax, intMP:leaf.intMP, intMPMax:leaf.intMPMax,
            intState:leaf.intState, auras:leaf.auras, MonMapID:leaf.MonMapID, entID:leaf.entID};
      }

      public static function HasTarget() : String
      {
         return Root.Game.world.myAvatar.target != null && Root.Game.world.myAvatar.target.dataLeaf.intHP > 0 ? Root.TrueString : Root.FalseString;
      }
      
      public static function IsAfk() : String
      {
         return !!Root.Game.world.myAvatar.dataLeaf.afk ? Root.TrueString : Root.FalseString;
      }
      
      public static function AllSkillsAvailable() : int
      {
         return Math.max(Math.max(IsSkillReady(Root.Game.world.actions.active[1]),IsSkillReady(Root.Game.world.actions.active[2])),Math.max(IsSkillReady(Root.Game.world.actions.active[3]),IsSkillReady(Root.Game.world.actions.active[4])));
      }
      
      public static function SkillAvailable(param1:String) : int
      {
         var skill:* = Root.Game.world.actions.active[parseInt(param1)];
         return skill != null ? IsSkillReady(skill) : 0;
      }

      public static function IsSkillReadyCallback(param1:String) : String
      {
         return SkillAvailable(param1) == 0 ? Root.TrueString : Root.FalseString;
      }
      
      private static function IsSkillReady(param1:*) : int
      {
         var _loc2_:* = NaN;
         var _loc3_:* = new Date().getTime();
         var _loc4_:* = 1 - Math.min(Math.max(Root.Game.world.myAvatar.dataLeaf.sta.$tha,-1),0.5);
         if(param1.OldCD != null)
         {
            _loc2_ = Math.round(param1.OldCD * _loc4_);
            delete param1.OldCD;
         }
         else
         {
            _loc2_ = Math.round(param1.cd * _loc4_);
         }
         var _loc5_:* = Root.Game.world.GCD - (_loc3_ - Root.Game.world.GCDTS);
         if(_loc5_ < 0)
         {
            _loc5_ = 0;
         }
         var _loc6_:* = _loc2_ - (_loc3_ - param1.ts);
         if(_loc6_ < 0)
         {
            _loc6_ = 0;
         }
         return Math.max(_loc5_,_loc6_);
      }
      
      public static function Position() : String
      {
         return JSON.stringify([Root.Game.world.myAvatar.pMC.x,Root.Game.world.myAvatar.pMC.y]);
      }
      
      public static function WalkToPoint(param1:String, param2:String) : void
      {
         var _loc3_:int = int(parseInt(param1));
         var _loc4_:int = int(parseInt(param2));
         Root.Game.world.myAvatar.pMC.walkTo(_loc3_,_loc4_,Root.Game.world.WALKSPEED);
         Root.Game.world.moveRequest({
            "mc":Root.Game.world.myAvatar.pMC,
            "tx":_loc3_,
            "ty":_loc4_,
            "sp":Root.Game.world.WALKSPEED
         });
      }
      
      public static function CancelAutoAttack() : void
      {
         Root.Game.world.cancelAutoAttack();
      }
      
      public static function CancelTarget() : void
      {
         Root.Game.world.cancelTarget();
      }
      
      public static function CancelTargetSelf() : void
      {
         var _loc1_:* = Root.Game.world.myAvatar.target;
         if(_loc1_)
         {
         }
         if(_loc1_ == Root.Game.world.myAvatar)
         {
            Root.Game.world.cancelTarget();
         }
      }
      
      public static function SetTargetPlayer(param1:String) : void
      {
         var _loc2_:* = Root.Game.world.getAvatarByUserName(param1);
         Root.Game.world.setTarget(_loc2_);
      }
      
      public static function GetAvatars() : String
      {
         return JSON.stringify(Root.Game.world.avatars);
      }
      
      public static function SetTargetPvP(param1:String) : void
      {
         var lowerTarget:String = param1 != null ? param1.toLowerCase() : null;
         var avatars:* = Root.Game.world.avatars;
         var curFrame:String = Root.Game.world.strFrame;
         var myTeam:* = Root.Game.world.myAvatar.dataLeaf.pvpTeam;
         for(var key:* in avatars)
         {
            var av:* = avatars[key];
            if(av.dataLeaf.strFrame == curFrame && av.dataLeaf.pvpTeam != myTeam && !av.isMyAvatar && av.dataLeaf.intState > 0)
            {
               if(!Root.Game.world.myAvatar.target)
               {
                  Root.Game.world.setTarget(av);
               }
               if(lowerTarget != null)
               {
                  if(av.dataLeaf.strUsername.toLowerCase() == lowerTarget && Root.Game.world.myAvatar.target.dataLeaf.strUsername.toLowerCase() != lowerTarget)
                  {
                     Root.Game.world.setTarget(av);
                  }
               }
            }
         }
      }
      
      public static function GetSkillCooldown(param1:String) : String
      {
         return Root.Game.world.actions.active[parseInt(param1)].cd;
      }
      
      public static function SetSkillCooldown(param1:String, param2:String) : void
      {
         Root.Game.world.actions.active[parseInt(param1)].cd = param2;
      }
      
      public static function SetSkillRange(param1:String, param2:String) : void
      {
         Root.Game.world.actions.active[parseInt(param1)].range = param2;
      }
      
      public static function SetSkillMana(param1:String, param2:String) : void
      {
         Root.Game.world.actions.active[parseInt(param1)].mp = param2;
      }
      
      public static function MuteToggle(param1:Boolean) : void
      {
         if(param1)
         {
            Root.Game.chatF.unmuteMe();
         }
         else
         {
            Root.Game.chatF.muteMe(300000);
         }
      }
      
      public static function AttackMonster(param1:String) : void
      {
         var monsterName:String = param1;
         var monster:* = World.GetMonsterByName(monsterName);
         if(monster != null)
         {
            try
            {
               Root.Game.world.setTarget(monster);
               Root.Game.world.approachTarget();
            }
            catch(e:*)
            {
               return;
            }
         }
      }
      
      public static function AttackMonsterByMonMapId(param1:String) : void
      {
         var monMapID:String = param1;
         var monster:* = World.GetMonsterByMonMapId(monMapID);
         if(monster != null)
         {
            try
            {
               Root.Game.world.setTarget(monster);
               Root.Game.world.approachTarget();
            }
            catch(e:*)
            {
               return;
            }
         }
      }
      
      public static function Jump(param1:String, param2:String = "Spawn") : void
      {
         Root.Game.world.moveToCell(param1,param2);
      }
      
      public static function Rest() : void
      {
         Root.Game.world.rest();
      }
      
      public static function Join(param1:String, param2:String = "Enter", param3:String = "Spawn") : void
      {
         Root.Game.world.gotoTown(param1,param2,param3);
      }
      
      public static function Equip(param1:String) : void
      {
         Root.Game.world.sendEquipItemRequest({"ItemID":parseInt(param1)});
      }
      
      public static function EquipPotion(param1:String, param2:String, param3:String, param4:String) : void
      {
         Root.Game.world.equipUseableItem({
            "ItemID":parseInt(param1),
            "sDesc":param2,
            "sFile":param3,
            "sName":param4
         });
      }
      
      public static function Buff() : void
      {
         Root.Game.world.myAvatar.dataLeaf.sta.$tha = 0.5;
         Root.Game.world.myAvatar.objData.intMP = 100;
         Root.Game.world.myAvatar.dataLeaf.intMP = 100;
         Root.Game.world.myAvatar.objData.intLevel = 100;
         Root.Game.world.actions.active[0].mp = 0;
         Root.Game.world.actions.active[1].mp = 0;
         Root.Game.world.actions.active[2].mp = 0;
         Root.Game.world.actions.active[3].mp = 0;
         Root.Game.world.actions.active[4].mp = 0;
         Root.Game.world.actions.active[5].mp = 0;
      }
      
      public static function GoTo(param1:String) : void
      {
         Root.Game.world.myAvatar.dataLeaf.intState = 1;
         Root.Game.world.goto(param1);
      }
      
      public static function UseBoost(param1:String) : void
      {
         var _loc2_:Object = Inventory.GetItemByID(parseInt(param1));
         if(_loc2_ != null)
         {
            Root.Game.world.sendUseItemRequest(_loc2_);
         }
      }
      
      public static function ForceUseSkill(param1:String) : void
      {
         var _loc2_:Object = Root.Game.world.actions.active[parseInt(param1)];
         if(IsSkillReady(_loc2_) == 0)
         {
            if(Boolean(_loc2_.isOK) && !_loc2_.skillLock)
            {
               Root.Game.world.testAction(_loc2_);
            }
         }
      }
      
      public static function UseSkill(param1:String) : void
      {
         var _loc2_:Object = Root.Game.world.actions.active[parseInt(param1)];
         if(_loc2_.tgt == "s" || _loc2_.tgt == "f")
         {
            ForceUseSkill(param1);
            return;
         }
         if(Root.Game.world.myAvatar.target == Root.Game.world.myAvatar)
         {
            Root.Game.world.myAvatar.target = null;
            return;
         }
         if(Root.Game.world.myAvatar.target != null && Root.Game.world.myAvatar.target.dataLeaf.intHP > 0)
         {
            Root.Game.world.approachTarget();
            ForceUseSkill(param1);
         }
      }
      
      public static function GetMapItem(param1:String) : void
      {
         Root.Game.world.getMapItem(parseInt(param1));
      }
      
      public static function Logout() : void
      {
         Root.Game.logout();
      }
      
      public static function HasActiveBoost(param1:String) : String
      {
         param1 = param1.toLowerCase();
         if(param1.indexOf("gold") > -1)
         {
            return Root.Game.world.myAvatar.objData.iBoostG > 0 ? Root.TrueString : Root.FalseString;
         }
         if(param1.indexOf("xp") > -1)
         {
            return Root.Game.world.myAvatar.objData.iBoostXP > 0 ? Root.TrueString : Root.FalseString;
         }
         if(param1.indexOf("rep") > -1)
         {
            return Root.Game.world.myAvatar.objData.iBoostRep > 0 ? Root.TrueString : Root.FalseString;
         }
         if(param1.indexOf("class") > -1)
         {
            return Root.Game.world.myAvatar.objData.iBoostCP > 0 ? Root.TrueString : Root.FalseString;
         }
         return Root.FalseString;
      }
      
      public static function PlayerClass() : String
      {
         return "\"" + Root.Game.world.myAvatar.objData.strClassName.toUpperCase() + "\"";
      }
      
      public static function UserID() : int
      {
         return Root.Game.world.myAvatar.uid;
      }
      
      public static function CharID() : int
      {
         return Root.Game.world.myAvatar.objData.CharID;
      }
      
      public static function Gender() : String
      {
         return "\"" + Root.Game.world.myAvatar.objData.strGender.toUpperCase() + "\"";
      }
      
      public static function PlayerData() : Object
      {
         return Root.Game.world.myAvatar.objData;
      }
      
      public static function SetEquip(param1:String, param2:Object) : void
      {
         if(Root.Game.world.myAvatar.pMC.pAV.objData.eqp.Weapon == null)
         {
            return;
         }
         var _loc3_:* = param1;
         var _loc4_:* = param2;
         if(param1 == "Off")
         {
            Root.Game.world.myAvatar.pMC.pAV.objData.eqp.Weapon.sLink = _loc4_.sLink;
            Root.Game.world.myAvatar.pMC.loadWeaponOff(_loc4_.sFile,_loc4_.sLink);
            Root.Game.world.myAvatar.pMC.pAV.getItemByEquipSlot("Weapon").sType = "Dagger";
         }
         else
         {
            Root.Game.world.myAvatar.objData.eqp[_loc3_] = _loc4_;
            Root.Game.world.myAvatar.loadMovieAtES(_loc3_,_loc4_.sFile,_loc4_.sLink);
         }
      }
      
      public static function GetEquip(param1:int) : String
      {
         return JSON.stringify(Root.Game.world.avatars[param1].objData.eqp);
      }
      
      public static function ChangeName(param1:String) : void
      {
         Root.Game.world.myAvatar.pMC.pname.ti.text = param1.toUpperCase();
         Root.Game.ui.mcPortrait.strName.text = param1.toUpperCase();
         Root.Game.world.myAvatar.objData.strUsername = param1.toUpperCase();
         Root.Game.world.myAvatar.pMC.pAV.objData.strUsername = param1.toUpperCase();
      }
      
      public static function ChangeGuild(param1:String) : void
      {
         if(Root.Game.world.myAvatar.objData.guild != null)
         {
            Root.Game.world.myAvatar.pMC.pname.tg.text = param1.toUpperCase();
            Root.Game.world.myAvatar.objData.guild.Name = param1.toUpperCase();
            Root.Game.world.myAvatar.pMC.pAV.objData.guild.Name = param1.toUpperCase();
         }
      }
      
      public static function SetWalkSpeed(param1:String) : void
      {
         Root.Game.world.WALKSPEED = parseInt(param1);
      }
      
      public static function ChangeAccessLevel(param1:String) : void
      {
         if(param1 == "Non Member")
         {
            Root.Game.world.myAvatar.pMC.pname.ti.textColor = 16777215;
            Root.Game.world.myAvatar.pMC.pname.filters = [new GlowFilter(0,1,3,3,64,1)];
            Root.Game.world.myAvatar.objData.iUpgDays = -1;
            Root.Game.world.myAvatar.objData.iUpg = 0;
         }
         else if(param1 == "Member")
         {
            Root.Game.world.myAvatar.pMC.pname.ti.textColor = 9229823;
            Root.Game.world.myAvatar.pMC.pname.filters = [new GlowFilter(0,1,3,3,64,1)];
            Root.Game.world.myAvatar.objData.iUpgDays = 30;
            Root.Game.world.myAvatar.objData.iUpg = 1;
         }
         else if(param1 == "Moderator" || param1 == "60")
         {
            Root.Game.world.myAvatar.pMC.pname.ti.textColor = 16698168;
            Root.Game.world.myAvatar.pMC.pname.filters = [new GlowFilter(0,1,3,3,64,1)];
            Root.Game.world.myAvatar.objData.intAccessLevel = 60;
         }
         else if(param1 == "30")
         {
            Root.Game.world.myAvatar.pMC.pname.ti.textColor = 52881;
            Root.Game.world.myAvatar.pMC.pname.filters = [new GlowFilter(0,1,3,3,64,1)];
            Root.Game.world.myAvatar.objData.intAccessLevel = 30;
         }
         else if(param1 == "40")
         {
            Root.Game.world.myAvatar.pMC.pname.ti.textColor = 5308200;
            Root.Game.world.myAvatar.pMC.pname.filters = [new GlowFilter(0,1,3,3,64,1)];
            Root.Game.world.myAvatar.objData.intAccessLevel = 40;
         }
         else if(param1 == "50")
         {
            Root.Game.world.myAvatar.pMC.pname.ti.textColor = 12283391;
            Root.Game.world.myAvatar.pMC.pname.filters = [new GlowFilter(0,1,3,3,64,1)];
            Root.Game.world.myAvatar.objData.intAccessLevel = 50;
         }
      }
      
      public static function ChangeColorName(param1:int) : *
      {
         Root.Game.world.myAvatar.pMC.pname.ti.textColor = param1;
      }
      
      public static function GetTargetHealth() : int
      {
         return Root.Game.world.myAvatar.target.dataLeaf.intHP;
      }
      
      public static function GetAurasValue(param1:String, param2:String) : int
      {
         var result:int = 0;
         var isSelf:Boolean = param1 == "True";
         var hasTarget:Boolean = Root.Game.world.myAvatar.target != null && Root.Game.world.myAvatar.target.dataLeaf.intHP > 0;
         if(!isSelf && !hasTarget)
         {
            return result;
         }
         var needle:String = param2.toLowerCase().replace(" ","");
         try
         {
            var auras:* = isSelf ? Root.Game.world.myAvatar.dataLeaf.auras : Root.Game.world.myAvatar.target.dataLeaf.auras;
            for each(var aura:* in auras)
            {
               if(aura != null && aura.nam != null && String(aura.nam).toLowerCase().replace(" ","") == needle)
               {
                  var val:Number = Number(parseFloat(aura.val));
                  result = !isNaN(val) && val > 0 ? int(Math.ceil(val)) : 1;
               }
            }
         }
         catch(e:Error)
         {
            if(isSelf)
            {
               ResetAura();
            }
         }
         return result;
      }

      public static function GetAurasDuration(param1:String, param2:String) : String
      {
         var selfTarget:Boolean = param1 == "True";
         var hasTarget:Boolean = Root.Game.world.myAvatar.target != null && Root.Game.world.myAvatar.target.dataLeaf.intHP > 0;
         if(!selfTarget && !hasTarget)
         {
            return "Invalid Target";
         }
         var auras:* = selfTarget ? Root.Game.world.myAvatar.dataLeaf.auras : Root.Game.world.myAvatar.target.dataLeaf.auras;
         var needle:String = param2.toLowerCase().replace(" ","");
         try
         {
            for each(var aura:* in auras)
            {
               if(aura != null && aura.nam != null && String(aura.nam).toLowerCase().replace(" ","") == needle)
               {
                  var dur:int = int(aura.dur) * 1000;
                  var ts:Number = Number(aura.ts);
                  var now:Number = new Date().getTime() - 1000;
                  return dur + "/" + int(now - ts);
               }
            }
         }
         catch(e:Error)
         {
            return "Samting wong" + e;
         }
         return "Aura Not Found";
      }

      public static function ResetAura() : void
      {
         Root.Game.world.myAvatar.dataLeaf.auras = [];
         Externalizer.debugS("Player Aura gets reset due to Packet Loss");
      }

      public static function GetAccessLevel(param1:String) : int
      {
         if(param1 == null)
         {
            return 0;
         }
         var query:String = param1.toLowerCase();
         var avatars:* = Root.Game.world.avatars;
         for(var key:* in avatars)
         {
            var av:* = avatars[key];
            if(av != null && av.dataLeaf != null && av.dataLeaf.strUsername != null && String(av.dataLeaf.strUsername).toLowerCase() == query)
            {
               if(av.objData != null)
               {
                  return int(av.objData.intAccessLevel);
               }
               var byId:* = Root.Game.world.getAvatarByUserID(av.uid);
               if(byId != null && byId.objData != null)
               {
                  return int(byId.objData.intAccessLevel);
               }
            }
         }
         return 0;
      }
   }
}

