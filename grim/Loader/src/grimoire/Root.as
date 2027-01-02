package grimoire
{
   import flash.display.*;
   import flash.events.*;
   import flash.net.*;
   import flash.system.*;
   import flash.text.*;
   import flash.ui.*;
   import flash.utils.*;
   import grimoire.game.*;
   import grimoire.tools.*;

   [SWF(width="960", height="550", frameRate="24", backgroundColor="#000000")]
   public class Root extends MovieClip
   {
      public static var GameDomain:ApplicationDomain;
      public static var Game:*;
      public static var Username:String;
      public static var Password:String;
      public static var Instance:Root;
      public static const TrueString:String = "\"True\"";
      public static const FalseString:String = "\"False\"";

      private var sTitle:String = "GrimCodex Ruffle";
      private const sURL:String = "https://game.aq.com/game/";
      private var versionURL:String;
      private var LoginURL:String;
      private var urlLoader:URLLoader;
      private var loader:Loader;
      private var loaderVars:Object;
      private var external:Externalizer;
      private var sFile:String;
      private var sBG:String;
      private var isEU:Boolean;
      private var isWeb:Boolean;
      private var doSignup:Boolean;
      private var stg:Stage;
      private var vars:URLVariables;
      private var serversLoader:URLLoader;
      private var bgLoader:Loader;
      private var bgSWF:DisplayObject;
      private var bgLoadStarted:Boolean = false;
      private var bgWantVisible:Boolean = false;
      [Embed(source="../../../Resources/AqwSplashLogo.png")]
      private static const SplashLogoAsset:Class;

      private var _spinOuter:Shape;
      private var _spinInner:Shape;
      private var _spinStartMs:int = 0;

      public var mcLoading:MovieClip;
      private var myTimer:Timer;

      // Cached references to avoid per-frame listener churn in EnterFrame.
      private var _hookedLogin:Object = null;
      private var _hookedCharSelect:Object = null;
      private var _hookedConnDetail:Object = null;

      public function Root()
      {
         this.versionURL = this.sURL + "api/data/gameversion";
         this.LoginURL = this.sURL + "api/login/now";
         this.serversLoader = new URLLoader();
         this.myTimer = new Timer(200);
         super();
         Instance = this;
         this.initLoadingOverlay();
         addEventListener(Event.ADDED_TO_STAGE,this.OnAddedToStage);
      }

      private function initLoadingOverlay() : void
      {
         const cx:Number = 449.7;
         const cy:Number = 274.6;

         var mc:MovieClip = new MovieClip();
         mc.mouseEnabled = false;
         mc.mouseChildren = false;

         var outer:Shape = new Shape();
         outer.x = cx;
         outer.y = cy;
         drawArc(outer.graphics,163.5,49.8,0x990000,0,135.5);
         drawArc(outer.graphics,163.5,49.8,0x990000,180,135.5);
         outer.rotation = -35;
         mc.addChild(outer);
         this._spinOuter = outer;

         var inner:Shape = new Shape();
         inner.x = cx;
         inner.y = cy;
         drawArc(inner.graphics,68.5,16.5,0x990000,0,235);
         inner.rotation = 25;
         mc.addChild(inner);
         this._spinInner = inner;

         try
         {
            var logo:Bitmap = new SplashLogoAsset() as Bitmap;
            if(logo != null)
            {
               logo.smoothing = true;
               logo.width = 258;
               logo.height = 84;
               logo.x = cx - 129 - 1.0;
               logo.y = cy - 73.5;
               mc.addChild(logo);
            }
         }
         catch(e:Error)
         {
         }

         var line:Shape = new Shape();
         line.graphics.lineStyle(1.3,0xB6B024,1);
         line.graphics.moveTo(cx - 127,cy + 10.5);
         line.graphics.lineTo(cx + 127,cy + 10.5);
         mc.addChild(line);

         var tf:TextField = new TextField();
         tf.defaultTextFormat = new TextFormat("Arial",13.5,0xFFFFFF,true,null,null,null,null,TextFormatAlign.CENTER);
         tf.selectable = false;
         tf.mouseEnabled = false;
         tf.width = 250;
         tf.height = 26;
         tf.x = cx - 125;
         tf.y = cy + 19.5;
         tf.text = "Loading 0%";
         mc.strLoad = tf;
         mc.addChild(tf);

         this._spinStartMs = getTimer();
         mc.addEventListener(Event.ENTER_FRAME,this.onSpinnerFrame);
         this.mcLoading = mc;
         addChild(mc);
      }

      private static function drawArc(g:Graphics, radius:Number, thickness:Number, color:uint, startDeg:Number, sweepDeg:Number) : void
      {
         g.lineStyle(thickness,color,1,false,LineScaleMode.NORMAL,CapsStyle.NONE);
         var steps:int = Math.max(12,Math.ceil(Math.abs(sweepDeg) / 6));
         var startRad:Number = startDeg * Math.PI / 180;
         var stepRad:Number = (sweepDeg * Math.PI / 180) / steps;
         g.moveTo(Math.cos(startRad) * radius,Math.sin(startRad) * radius);
         for(var i:int = 1; i <= steps; i++)
         {
            var a:Number = startRad + stepRad * i;
            g.lineTo(Math.cos(a) * radius,Math.sin(a) * radius);
         }
      }

      private function onSpinnerFrame(e:Event) : void
      {
         var elapsed:Number = (getTimer() - this._spinStartMs) / 1000.0;
         if(this._spinOuter != null)
         {
            this._spinOuter.rotation = (-35 + elapsed * 620) % 360;
         }
         if(this._spinInner != null)
         {
            this._spinInner.rotation = (25 - (elapsed * 780) % 360 + 360) % 360;
         }
      }

      private function OnAddedToStage(param1:Event) : void
      {
         removeEventListener(Event.ADDED_TO_STAGE,this.OnAddedToStage);
         Security.allowDomain("*");
         this.urlLoader = new URLLoader();
         this.urlLoader.addEventListener(Event.COMPLETE,this.OnDataComplete);
         this.urlLoader.addEventListener(IOErrorEvent.IO_ERROR,this.OnLoadError);
         this.urlLoader.load(new URLRequest(this.versionURL));
      }

      private function OnLoadError(param1:IOErrorEvent) : void
      {
         if(this.external != null)
         {
            this.external.call("progress",100);
         }
      }

      private function OnDataComplete(param1:Event) : void
      {
         this.urlLoader.removeEventListener(Event.COMPLETE,this.OnDataComplete);
         this.urlLoader.removeEventListener(IOErrorEvent.IO_ERROR,this.OnLoadError);
         var data:Object = JSON.parse(param1.target.data);
         this.sFile = data.sFile + "?ver=" + data.sVersion;
         this.sTitle = data.sTitle;
         this.isEU = data.isEU == "true";
         this.isWeb = false;
         this.doSignup = false;
         this.sBG = data.sBG;
         this.loaderVars = data;
         this.LoadGame();
      }

      private function LoadGame() : void
      {
         this.external = new Externalizer();
         this.external.init(this);
         this.loader = new Loader();
         this.loader.contentLoaderInfo.addEventListener(ProgressEvent.PROGRESS,this.OnProgress);
         this.loader.contentLoaderInfo.addEventListener(Event.COMPLETE,this.OnComplete);
         this.loader.contentLoaderInfo.addEventListener(IOErrorEvent.IO_ERROR,this.OnLoadError);
         this.loader.load(new URLRequest(this.sURL + "gamefiles/" + this.sFile));
      }

      private function OnProgress(param1:ProgressEvent) : void
      {
         var total:Number = Number(param1.currentTarget.bytesTotal);
         var pct:int = total > 0 ? Math.round(Number(param1.currentTarget.bytesLoaded) / total * 100) : 0;
         if(pct > 100)
         {
            pct = 100;
         }
         if(this.mcLoading != null && this.mcLoading.strLoad != null)
         {
            this.mcLoading.strLoad.text = "Loading " + pct + "%";
         }
         this.external.call("progress",pct >= 100 ? 99 : pct);
      }

      private function OnComplete(param1:Event) : void
      {
         this.loader.contentLoaderInfo.removeEventListener(ProgressEvent.PROGRESS,this.OnProgress);
         this.loader.contentLoaderInfo.removeEventListener(Event.COMPLETE,this.OnComplete);
         this.loader.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR,this.OnLoadError);
         if(this.mcLoading != null)
         {
            this.mcLoading.removeEventListener(Event.ENTER_FRAME,this.onSpinnerFrame);
            if(this.mcLoading.strLoad != null)
            {
               this.mcLoading.strLoad.text = "Loading 100%";
            }
         }
         this.stg = stage;
         if(this.stg.numChildren > 0)
         {
            this.stg.removeChildAt(0);
         }
         Game = this.stg.addChildAt(param1.currentTarget.content,0);
         for(var key:String in root.loaderInfo.parameters)
         {
            Game.params[key] = root.loaderInfo.parameters[key];
         }
         Game.params.vars = this.loaderVars;
         Game.params.sURL = this.sURL;
         Game.params.sBG = this.sBG;
         Game.params.sTitle = this.sTitle;
         Game.params.loginURL = this.LoginURL;
         Game.params.isEU = this.isEU;
         Game.params.isWeb = this.isWeb;
         Game.params.doSignup = this.doSignup;
         Game.params.test = false;
         Game.addEventListener(MouseEvent.CLICK,this.onGameClick);
         Game.sfc.addEventListener(SFSEvent.onExtensionResponse,this.OnExtensionResponse);
         GameDomain = LoaderInfo(param1.target).applicationDomain;
         Game.sfc.addEventListener(SFSEvent.onConnectionLost,this.OnConnectionLost);
         Game.sfc.addEventListener(SFSEvent.onConnection,this.OnConnection);
         Game.sfc.addEventListener(SFSEvent.onJoinRoomError,this.OnJoinRoomError);
         Game.sfc.addEventListener(SFSEvent.onDebugMessage,this.PacketReceived);
         Game.sfc.debug = true;
         Game.loginLoader.addEventListener(Event.COMPLETE,this.OnLoginComplete);
         addEventListener(Event.ENTER_FRAME,this.EnterFrame);
         this.external.call("progress",100);
      }

      private function onGameClick(event:MouseEvent) : void
      {
         if(event == null || event.target == null || event.target.parent == null)
         {
            return;
         }
         var targetObj:Object = event.target;
         var parentObj:Object = targetObj.parent;
         var tName:String = targetObj.name;
         if(parentObj.name == "monsterDropsPanel")
         {
            var panel:DisplayObjectContainer = Game.ui.getChildByName("monsterDropsPanel") as DisplayObjectContainer;
            if(panel != null && panel.numChildren > 4)
            {
               this.external.call("openWebsite","https://aqwwiki.wikidot.com/" + Object(panel.getChildAt(4)).text);
            }
            return;
         }
         if(tName == "btCharPage")
         {
            if(parentObj.txtUserName != null)
            {
               this.external.call("openWebsite","https://account.aq.com/CharPage?id=" + parentObj.txtUserName.text);
            }
            return;
         }
         if(tName == "btnWiki")
         {
            if(parentObj.parent != null && parentObj.parent.parent != null && parentObj.parent.parent.name == "qRewardPrev")
            {
               this.external.call("openWebsite","https://aqwwiki.wikidot.com/" + Game.ui.getChildByName("qRewardPrev").cnt.strTitle.text);
            }
            else
            {
               var className:String = getQualifiedClassName(parentObj);
               if(className.indexOf("LPFFrameItemPreview") > -1)
               {
                  this.external.call("openWebsite","https://aqwwiki.wikidot.com/" + parentObj.tInfo.getLineText(0));
               }
               else if(className.indexOf("LPFFrameHousePreview") > -1)
               {
                  this.external.call("openWebsite","https://aqwwiki.wikidot.com/" + Game.ui.mcPopup.getChildByName("mcInventory").previewPanel.frames[3].mc.tInfo.getLineText(0));
               }
               else if(className.indexOf("mcQFrame") > -1)
               {
                  this.external.call("openWebsite","https://cse.google.com/cse?oe=utf8&ie=utf8&source=uds&safe=active&sort=&cx=015511893259151479029:wctfduricyy&start=0#gsc.tab=0&gsc.q=" + Game.getInstanceFromModalStack("QFrameMC").qData.sName);
               }
            }
            return;
         }
         if(tName == "hit")
         {
            var hitClass:String = getQualifiedClassName(parentObj);
            if(hitClass.indexOf("cProto") > -1 && parentObj.ti != null && String(parentObj.ti.text).toLowerCase() == "wiki monster")
            {
               var monName:String = Game.world.myAvatar.target != null ? Game.world.myAvatar.target.objData.strMonName : "monsters";
               this.external.call("openWebsite","https://aqwwiki.wikidot.com/" + (monName || "monsters"));
            }
         }
      }

      private function ensureBgLoaded() : void
      {
         if(this.bgLoadStarted)
         {
            return;
         }
         this.bgLoadStarted = true;
         this.bgLoader = new Loader();
         this.bgLoader.contentLoaderInfo.addEventListener(Event.COMPLETE,this.OnBgComplete);
         this.bgLoader.contentLoaderInfo.addEventListener(IOErrorEvent.IO_ERROR,this.OnBgError);
         this.bgLoader.load(new URLRequest("Loader/bg.jpg"));
      }

      private function OnBgComplete(param1:Event) : void
      {
         this.bgLoader.contentLoaderInfo.removeEventListener(Event.COMPLETE,this.OnBgComplete);
         this.bgLoader.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR,this.OnBgError);
         this.bgSWF = this.bgLoader.content;
         if(this.bgWantVisible && this.bgSWF != null && Game)
         {
            if(!Game.contains(this.bgSWF))
            {
               Game.addChildAt(this.bgSWF,0);
            }
         }
      }

      private function OnBgError(param1:IOErrorEvent) : void
      {
         this.bgLoader.contentLoaderInfo.removeEventListener(Event.COMPLETE,this.OnBgComplete);
         this.bgLoader.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR,this.OnBgError);
      }

      private function getServers() : void
      {
         var request:URLRequest = new URLRequest("https://game.aq.com/game/api/data/servers");
         request.method = URLRequestMethod.GET;
         this.serversLoader.addEventListener(Event.COMPLETE,this.OnServersLoaded);
         try
         {
            this.serversLoader.load(request);
         }
         catch(e:*)
         {
         }
      }

      private function OnServersLoaded(param1:Event) : void
      {
         this.serversLoader.removeEventListener(Event.COMPLETE,this.OnServersLoaded);
         var data:Object = JSON.parse(param1.target.data);
         this.external.call("getServers2",JSON.stringify(data));
      }

      private function OnConnectionLost(param1:*) : void
      {
         this.external.call("connection","OnConnectionLost");
         Game.gotoAndPlay(Boolean(Game.litePreference.data.bCharSelect) ? "Select" : "Login");
      }

      private function OnConnection(param1:*) : void
      {
         this.external.call("connection","OnConnection");
         this.RemoveCharSelectUI();
      }

      private function OnJoinRoomError(param1:*) : void
      {
         this.external.debug("OnJoinRoomError");
      }

      private function OnLoginComplete(param1:Event) : void
      {
         var data:Object = JSON.parse(param1.target.data);
         this.external.call("getServers",JSON.stringify(data));
         data.login.iUpg = 10;
         data.login.iUpgDays = 999;
         param1.target.data = JSON.stringify(data);
         if(Game.mcCharSelect)
         {
            Game.mcCharSelect.Game.objLogin = data;
         }
      }

      private function EnterFrame(param1:Event) : void
      {
         if(Game == null)
         {
            return;
         }
         var mcLogin:Object = Game.mcLogin;
         if(mcLogin != null && mcLogin !== this._hookedLogin && mcLogin.ni != null && mcLogin.pi != null && mcLogin.btnLogin != null)
         {
            this._hookedLogin = mcLogin;
            mcLogin.btnLogin.addEventListener(MouseEvent.CLICK,this.onLoginClick);
            mcLogin.addEventListener(KeyboardEvent.KEY_DOWN,this.onLoginKeyEnter);
         }
         else if(mcLogin == null)
         {
            this._hookedLogin = null;
         }

         var mcCharSelect:Object = Game.mcCharSelect;
         if(mcCharSelect != null && mcCharSelect !== this._hookedCharSelect)
         {
            this._hookedCharSelect = mcCharSelect;
            if(mcCharSelect.btnLogin != null)
            {
               mcCharSelect.btnLogin.removeEventListener(MouseEvent.CLICK,mcCharSelect.onBtnLogin);
               mcCharSelect.btnLogin.addEventListener(MouseEvent.CLICK,this.onBtnLogin);
            }
            if(mcCharSelect.btnServer != null)
            {
               mcCharSelect.btnServer.removeEventListener(MouseEvent.CLICK,mcCharSelect.onBtnServer);
               mcCharSelect.btnServer.addEventListener(MouseEvent.CLICK,this.onBtnServer);
            }
            if(mcCharSelect.passwordui != null && mcCharSelect.passwordui.txtPassword != null)
            {
               mcCharSelect.passwordui.txtPassword.removeEventListener(KeyboardEvent.KEY_DOWN,mcCharSelect.passwordui.onPasswordEnter);
               mcCharSelect.passwordui.txtPassword.addEventListener(KeyboardEvent.KEY_DOWN,this.onPasswordEnter);
            }
         }
         else if(mcCharSelect == null)
         {
            this._hookedCharSelect = null;
         }

         var mcConn:Object = Game.mcConnDetail;
         if(mcConn != null)
         {
            if(mcConn !== this._hookedConnDetail)
            {
               this._hookedConnDetail = mcConn;
               mcConn.addEventListener(Event.ADDED_TO_STAGE,this.AddedStageConnDetail);
            }
            if(mcConn.stage != null && mcConn.txtDetail != null)
            {
               var detailText:String = mcConn.txtDetail.text;
               if(detailText.indexOf("Error loading bank") >= 0 || detailText.indexOf("Communication with server has been lost") >= 0)
               {
                  mcConn.hideConn();
               }
            }
         }
         else
         {
            this._hookedConnDetail = null;
         }
      }

      private function AddedStageConnDetail(param1:Event) : void
      {
         var mcConn:Object = Game.mcConnDetail;
         if(mcConn == null)
         {
            return;
         }
         var payload:Object = {
            "text":mcConn.txtDetail != null ? mcConn.txtDetail.text : "",
            "btnBack":mcConn.btnBack != null ? Boolean(mcConn.btnBack.visible) : false
         };
         this.external.call("currentConnDetail",JSON.stringify(payload));
         if(payload.btnBack)
         {
            this.HideConnMC();
         }
      }

      private function onLoginClick(param1:MouseEvent) : void
      {
         Username = Game.mcLogin.ni.text;
         Password = Game.mcLogin.pi.text;
      }

      private function onLoginKeyEnter(param1:KeyboardEvent) : void
      {
         if(param1.keyCode == Keyboard.ENTER)
         {
            Username = Game.mcLogin.ni.text;
            Password = Game.mcLogin.pi.text;
         }
      }

      public function onBtnServer(param1:MouseEvent) : void
      {
         Game.mcCharSelect.skipServers = false;
         var info:* = Game.mcCharSelect.mngr.displayAvts[Game.mcCharSelect.pos].loginInfo;
         if(info.bAsk)
         {
            Game.mcCharSelect.utl.close(1);
            Game.mcCharSelect.passwordui.pos = Game.mcCharSelect.pos;
            Game.mcCharSelect.passwordui.bCharOpts = false;
            Game.mcCharSelect.passwordui.visible = true;
         }
         else
         {
            this.Login();
            this.RemoveCharSelectUI();
         }
      }

      private function onBtnLogin(param1:MouseEvent) : void
      {
         Game.mcCharSelect.skipServers = true;
         this.Login();
         this.myTimer.reset();
         this.myTimer.addEventListener(TimerEvent.TIMER,this.WaitServersLoad);
         this.myTimer.start();
         this.RemoveCharSelectUI();
      }

      private function onPasswordEnter(param1:KeyboardEvent) : void
      {
         if(param1.keyCode == Keyboard.ENTER)
         {
            var info:* = Game.mcCharSelect.mngr.displayAvts[Game.mcCharSelect.pos].loginInfo;
            if(info.strPassword != Game.mcCharSelect.passwordui.txtPassword.text)
            {
               Game.mcCharSelect.passwordui.txtWarning.visible = true;
            }
            else if(Game.mcCharSelect.passwordui.bCharOpts)
            {
               Game.mcCharSelect.charoptionsui.setOff();
            }
            else
            {
               this.Login();
               this.RemoveCharSelectUI();
            }
         }
      }

      private function WaitServersLoad(param1:TimerEvent) : void
      {
         if(this.myTimer.currentCount >= 150)
         {
            this.myTimer.stop();
            this.myTimer.removeEventListener(TimerEvent.TIMER,this.WaitServersLoad);
            return;
         }
         if(AutoRelogin.AreServersLoaded() == Root.TrueString)
         {
            this.myTimer.removeEventListener(TimerEvent.TIMER,this.WaitServersLoad);
            this.myTimer.stop();
            var serverName:String = Game.mcCharSelect.mngr.displayAvts[Game.mcCharSelect.pos].server;
            AutoRelogin.Connect(serverName);
         }
      }

      private function RemoveCharSelectUI() : void
      {
         if(Game.mcCharSelect != null && Game.mcCharSelect.parent != null)
         {
            MovieClip(Game.mcCharSelect.parent).removeChild(Game.mcCharSelect);
         }
      }

      private function Login() : void
      {
         Username = Game.mcCharSelect.mngr.displayAvts[Game.mcCharSelect.pos].loginInfo.strUsername;
         Password = Game.mcCharSelect.mngr.displayAvts[Game.mcCharSelect.pos].loginInfo.strPassword;
         AutoRelogin.Login();
      }

      private function OnExtensionResponse(param1:*) : void
      {
         // SmartFox debug already delivers the complete wire packet in normal mode.
         if(Game.sfc.debug || param1 == null || param1.params == null) return;
         var data:* = param1.params.dataObj;
         if(param1.params.type == "json" && data != null)
         {
            this.external.call("serverPacketV2",JSON.stringify({b:{o:data}}));
         }
         else if(param1.params.type == "str" && data is Array)
         {
            this.external.call("serverPacketV2","%xt%" + data.join("%") + "%");
         }
      }

      private function PacketReceived(param1:*) : void
      {
         var msg:String = param1.params.message;
         if(!msg) return;
         if(msg.indexOf("[Sending") == 0 || msg.indexOf("%xt%zm%") == 0)
         {
            this.external.call("packetFromClient",this.ProcessPacket(msg).replace(/^\s+|\s+$/g,""));
         }
         else
         {
            this.external.call("serverPacketV2",this.ProcessPacket(msg));
         }
      }

      private function ProcessPacket(param1:String) : String
      {
         if(param1.indexOf("[Sending - STR]: ") > -1)
         {
            param1 = param1.replace("[Sending - STR]: ","");
         }
         if(param1.indexOf("[ RECEIVED ]: ") > -1)
         {
            param1 = param1.replace("[ RECEIVED ]: ","");
         }
         if(param1.indexOf("[Sending]: ") > -1)
         {
            param1 = param1.replace("[Sending]: ","");
         }
         var idx:int = param1.indexOf(", (len: ");
         if(idx > -1)
         {
            param1 = param1.slice(0,idx);
         }
         return param1;
      }

      public function ServerName() : String
      {
         return "\"" + Game.objServerInfo.sName + "\"";
      }

      public function RealAddress() : String
      {
         return "\"" + Game.objServerInfo.RealAddress + "\"";
      }

      public function RealPort() : String
      {
         return "\"" + Game.objServerInfo.RealPort + "\"";
      }

      public function GetUsername() : String
      {
         return "\"" + Username + "\"";
      }

      public function GetPassword() : String
      {
         return "\"" + Password + "\"";
      }

      public function SetFPS(param1:String) : void
      {
         if(this.stg != null)
         {
            this.stg.frameRate = parseInt(param1);
         }
      }

      public function SetTitle(param1:String) : void
      {
         // Preserve AQW's official "New Release" login banner unmodified.
      }

      public function SendMessage(param1:String) : void
      {
         if(Game != null && Game.chatF != null)
         {
            Game.chatF.pushMsg("server",param1,"SERVER","",0);
         }
      }

      public function IsConnMCBackButtonVisible() : String
      {
         if(Game == null || Game.mcConnDetail == null || Game.mcConnDetail.btnBack == null)
         {
            return FalseString;
         }
         return Boolean(Game.mcConnDetail.btnBack.visible) && Game.mcConnDetail.stage != null ? TrueString : FalseString;
      }

      public function GetConnMC() : String
      {
         if(Game == null || Game.mcConnDetail == null || Game.mcConnDetail.stage == null || Game.mcConnDetail.txtDetail == null)
         {
            return "";
         }
         return Game.mcConnDetail.txtDetail.text;
      }

      public function HideConnMC() : void
      {
         if(Game != null && Game.mcConnDetail != null)
         {
            Game.mcConnDetail.hideConn();
         }
      }

      public function SetBackgroundSWFVisibility(param1:Boolean) : void
      {
         this.bgWantVisible = param1;
         if(!Game)
         {
            return;
         }
         if(param1)
         {
            if(this.bgSWF == null)
            {
               this.ensureBgLoaded();
            }
            else if(!Game.contains(this.bgSWF))
            {
               Game.addChildAt(this.bgSWF,0);
            }
         }
         else if(this.bgSWF != null && Game.numChildren > 0 && Game.getChildAt(0) == this.bgSWF)
         {
            Game.removeChildAt(0);
         }
      }
   }
}
