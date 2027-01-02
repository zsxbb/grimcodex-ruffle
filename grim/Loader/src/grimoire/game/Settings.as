package grimoire.game
{
   import grimoire.*;

   public class Settings
   {
      public function Settings()
      {
         super();
      }

      public static function SetInfiniteRange() : void
      {
         if(Root.Game == null || Root.Game.world == null || Root.Game.world.actions == null)
         {
            return;
         }
         var active:Array = Root.Game.world.actions.active;
         if(active == null)
         {
            return;
         }
         var len:int = Math.min(6,active.length);
         for(var i:int = 0; i < len; i++)
         {
            if(active[i] != null)
            {
               active[i].range = 20000;
            }
         }
      }

      public static function SetProvokeMonsters() : void
      {
         if(Root.Game != null && Root.Game.world != null)
         {
            Root.Game.world.aggroAllMon();
         }
      }

      public static function SetEnemyMagnet() : void
      {
         if(Root.Game == null || Root.Game.world == null || Root.Game.world.myAvatar == null)
         {
            return;
         }
         var myAv:Object = Root.Game.world.myAvatar;
         if(myAv.target != null && myAv.target.pMC != null && myAv.pMC != null)
         {
            myAv.target.pMC.x = myAv.pMC.x;
            myAv.target.pMC.y = myAv.pMC.y;
         }
      }

      public static var lagKillerActive:Boolean = false;

      public static function SetLagKiller(param1:String) : void
      {
         if(Root.Game == null || Root.Game.world == null)
         {
            return;
         }
         var enable:Boolean = param1 != "False";
         lagKillerActive = enable;
         Root.Game.world.visible = !enable;
         if(Root.Instance != null)
         {
            Root.Instance.SetBackgroundSWFVisibility(enable);
         }
      }

      public static function DestroyPlayers() : void
      {
         if(Root.Game == null || Root.Game.world == null || Root.Game.world.avatars == null)
         {
            return;
         }
         var avatars:Object = Root.Game.world.avatars;
         for(var key:* in avatars)
         {
            var uid:Number = Number(key);
            var av:Object = avatars[uid];
            if(av != null && !av.isMyAvatar)
            {
               Root.Game.world.destroyAvatar(uid);
            }
         }
      }

      public static function SetSkipCutscenes(param1:String = "True") : void
      {
         var enabled:Boolean = param1 == null || param1 == "" || param1.toLowerCase() == "true" || param1 == "1";
         SceneSkipper.setEnabled(enabled);
      }

      public static function SetWalkSpeed(param1:String) : void
      {
         if(Root.Game != null && Root.Game.world != null)
         {
            Root.Game.world.WALKSPEED = parseInt(param1);
         }
      }
   }
}
