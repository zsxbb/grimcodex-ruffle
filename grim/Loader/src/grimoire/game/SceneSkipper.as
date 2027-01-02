package grimoire.game
{
   import flash.display.*;
   import flash.events.*;
   import flash.text.StaticText;
   import flash.text.TextField;
   import flash.utils.*;
   import grimoire.*;

   public final class SceneSkipper
   {
      private static const SKIP_LABELS:Object = {
         "skip":true,
         "skipped":true,
         "skipcutscene":true,
         "skip_cutscene":true,
         "skipscene":true,
         "skip_scene":true
      };

      private static const END_LABELS:Object = {
         "end":true,
         "endscene":true,
         "end_scene":true,
         "endcutscene":true,
         "end_cutscene":true,
         "cutsceneend":true,
         "done":true,
         "finish":true,
         "finished":true,
         "complete":true,
         "completed":true,
         "exit":true,
         "close":true
      };

      private static const SKIP_BTN_NAMES:Object = {
         "btnskip":true,
         "mcskip":true,
         "skipbtn":true,
         "skip_btn":true,
         "btn_skip":true,
         "mc_skip":true,
         "skipmc":true,
         "skipbutton":true,
         "skip_button":true,
         "skipcutscene":true,
         "skip_cutscene":true,
         "btnskipcutscene":true,
         "mcskipcutscene":true,
         "cutsceneskip":true,
         "skipscene":true,
         "skip_scene":true
      };

      private static var _enabled:Boolean = false;
      private static var _timer:Timer;
      private static var _states:Dictionary = new Dictionary(true);
      private static var _mapCellKey:String = "";
      private static var _mapCellTicks:int = 0;
      private static var _mapStage:int = 0;
      private static var _mapStageTick:int = 0;
      private static var _mapLastClip:MovieClip = null;
      private static var _budget:int = 0;

      public static function setEnabled(enabled:Boolean) : void
      {
         _enabled = enabled;
         if(_enabled)
         {
            if(_timer == null)
            {
               _timer = new Timer(250);
               _timer.addEventListener(TimerEvent.TIMER,onTick);
            }
            if(!_timer.running)
            {
               _timer.start();
            }
            onTick(null);
         }
         else
         {
            if(_timer != null && _timer.running)
            {
               _timer.stop();
            }
            resetMapState();
         }
      }

      public static function get isEnabled() : Boolean
      {
         return _enabled;
      }

      private static function resetMapState() : void
      {
         _mapCellKey = "";
         _mapCellTicks = 0;
         _mapStage = 0;
         _mapStageTick = 0;
         _mapLastClip = null;
      }

      private static function onTick(e:TimerEvent) : void
      {
         if(!_enabled)
         {
            return;
         }
         try
         {
            var game:Object = Root.Game;
            if(!game || !game.world || game.world.mapLoadInProgress)
            {
               resetMapState();
               return;
            }

            var uiHidden:Boolean = game.ui != null && game.ui.visible === false;
            var worldHidden:Boolean = !Settings.lagKillerActive && game.world.visible === false;

            var handledExt:Boolean = false;
            if(game.mcExtSWF is DisplayObjectContainer)
            {
               if(processExternalLayer(game,game.mcExtSWF as DisplayObjectContainer,uiHidden,worldHidden,false))
               {
                  handledExt = true;
               }
            }
            if("mcCutscene" in game && game.mcCutscene is DisplayObjectContainer)
            {
               if(processExternalLayer(game,game.mcCutscene as DisplayObjectContainer,uiHidden,worldHidden,true))
               {
                  handledExt = true;
               }
            }
            if("mcCutscene" in game.world && game.world.mcCutscene is DisplayObjectContainer)
            {
               if(processExternalLayer(game,game.world.mcCutscene as DisplayObjectContainer,uiHidden,worldHidden,true))
               {
                  handledExt = true;
               }
            }

            if(!handledExt)
            {
               processMapCutscene(game,uiHidden);
            }

            if(!handledExt && uiHidden)
            {
               processDirectGameSkipButton(game);
            }
         }
         catch(ignored:Error)
         {
         }
      }

      private static function processExternalLayer(
         game:Object,
         layer:DisplayObjectContainer,
         uiHidden:Boolean,
         worldHidden:Boolean,
         forceCutsceneLayer:Boolean
      ) : Boolean
      {
         if(!layer || !layer.visible || layer.numChildren <= 0)
         {
            return false;
         }
         var foundAny:Boolean = false;

         for(var i:int = layer.numChildren - 1; i >= 0; i--)
         {
            if(i >= layer.numChildren)
            {
               continue;
            }
            var raw:DisplayObject = layer.getChildAt(i);
            var child:DisplayObject = raw is Loader ? Loader(raw).content : raw;
            if(!child || !child.visible || child.stage == null)
            {
               continue;
            }

            var st:Object = _states[child];
            if(!st)
            {
               var initKind:String = getQualifiedClassName(child).toLowerCase();
               var initUrl:String = child.loaderInfo && child.loaderInfo.url
                  ? child.loaderInfo.url.split("?")[0].toLowerCase()
                  : "";
               st = {
                  "kind":initKind,
                  "url":initUrl,
                  "excluded":!forceCutsceneLayer && isExcludedExtSwf(initKind,initUrl),
                  "ticks":0,
                  "stage":0,
                  "stageTick":0,
                  "lastFrame":-1,
                  "advanced":false,
                  "confirmed":false
               };
               _states[child] = st;
            }
            if(st.excluded)
            {
               continue;
            }
            // Stop scanning non-cutscene external SWFs (e.g. shops/UI panels) after initial checks.
            if(!st.confirmed && st.ticks > 8 && !uiHidden && !worldHidden)
            {
               continue;
            }
            st.ticks++;

            var longest:MovieClip = st.stage < 3 ? findLongestMovieClip(game,child,false,false) : null;
            if(longest && longest.totalFrames >= 10)
            {
               if(st.lastFrame > 0 && longest.currentFrame != st.lastFrame)
               {
                  st.advanced = true;
               }
               st.lastFrame = longest.currentFrame;
            }

            if(!st.confirmed)
            {
               if(forceCutsceneLayer || isCutsceneExtSwf(game,child,st.kind,st.url,uiHidden,worldHidden,longest,st))
               {
                  st.confirmed = true;
               }
               else
               {
                  continue;
               }
            }

            foundAny = true;

            // Allow frame 1 initialization and transfer targets to settle first.
            if(st.ticks < 2)
            {
               continue;
            }

            // Stage 1: native skip label or native Skip Cutscene button.
            if(st.stage == 0)
            {
               st.stage = 1;
               st.stageTick = st.ticks;
               var didSkip:Boolean = tryJumpLabel(game,child,SKIP_LABELS,true,false);
               var btn:InteractiveObject = findSkipButton(game,child,true,false);
               if(btn && clickButton(btn))
               {
                  didSkip = true;
               }
               if(didSkip)
               {
                  continue;
               }
               st.stageTick = st.ticks - 3;
            }

            // Stage 2: end/exit frame label + retry skip button.
            if(st.stage == 1 && st.ticks - st.stageTick >= 3)
            {
               st.stage = 2;
               st.stageTick = st.ticks;
               var btnRetry:InteractiveObject = findSkipButton(game,child,true,false);
               var didEnd:Boolean = btnRetry != null && clickButton(btnRetry);
               if(tryJumpLabel(game,child,END_LABELS,true,false))
               {
                  didEnd = true;
               }
               if(didEnd)
               {
                  continue;
               }
               st.stageTick = st.ticks - 3;
            }

            // Stage 3: jump cutscene MovieClip timeline(s) to totalFrames (handles no-button cutscenes).
            if(st.stage == 2 && st.ticks - st.stageTick >= 3)
            {
               if(longest && longest.totalFrames > 1 && longest.framesLoaded < longest.totalFrames && st.ticks < 60)
               {
                  continue;
               }
               st.stage = 3;
               st.stageTick = st.ticks;
               if(jumpTimelinesToEnd(game,child,false,false,0))
               {
                  continue;
               }
            }

            // Stage 4: try totalFrames - 1 if exit script is on N-1 and N is stop().
            if(st.stage == 3 && st.ticks - st.stageTick >= 4)
            {
               st.stage = 4;
               st.stageTick = st.ticks;
               if(jumpTimelinesToEnd(game,child,false,false,1))
               {
                  continue;
               }
            }

            // Stage 5: last-resort native cleanup if external cutscene SWF still stayed open.
            if(st.stage == 4 && st.ticks - st.stageTick >= 6)
            {
               st.stage = 5;
               st.stageTick = st.ticks;
               closeExternalCutsceneFallback(game,layer,raw);
            }
         }

         return foundAny;
      }

      private static function processMapCutscene(game:Object, uiHidden:Boolean) : void
      {
         var map:DisplayObjectContainer = game.world.map as DisplayObjectContainer;
         if(!map)
         {
            resetMapState();
            return;
         }

         var mapName:String = "strMapName" in game.world && game.world.strMapName
            ? String(game.world.strMapName)
            : "";
         var strFrame:String = "strFrame" in game.world && game.world.strFrame
            ? String(game.world.strFrame)
            : "";
         var key:String = mapName + "|" + strFrame;
         if(key != _mapCellKey)
         {
            _mapCellKey = key;
            _mapCellTicks = 0;
            _mapStage = 0;
            _mapStageTick = 0;
            _mapLastClip = null;
         }
         _mapCellTicks++;

         var isCutCell:Boolean = isCutsceneCellName(strFrame);
         var strictBtn:InteractiveObject = null;

         if(!uiHidden && !isCutCell)
         {
            // Only probe normal gameplay cells once right after entry (avoid continuous
            // deep display-list scans in Ruffle during combat/farming).
            if(_mapCellTicks >= 2 && _mapCellTicks <= 3)
            {
               strictBtn = findSkipButton(game,map,false,true);
            }
            if(!strictBtn)
            {
               return;
            }
         }

         if(_mapCellTicks < 2)
         {
            return;
         }

         var activeClip:MovieClip = findLongestMovieClip(game,map,true,true);
         if(activeClip && activeClip !== _mapLastClip && _mapStage >= 3)
         {
            _mapLastClip = activeClip;
            _mapStage = 0;
            _mapStageTick = _mapCellTicks;
         }

         // Stage 1: try skip label on child clip(s) and click Skip Cutscene button.
         if(_mapStage == 0)
         {
            _mapStage = 1;
            _mapStageTick = _mapCellTicks;
            var acted:Boolean = tryJumpLabel(game,map,SKIP_LABELS,false,true);
            var skipBtn:InteractiveObject = strictBtn ? strictBtn : findSkipButton(game,map,uiHidden || isCutCell,true);
            if(skipBtn && clickButton(skipBtn))
            {
               acted = true;
            }
            if(acted)
            {
               return;
            }
            _mapStageTick = _mapCellTicks - 3;
         }

         // Stage 2: try end/exit label on child clip(s) + retry skip button.
         if(_mapStage == 1 && _mapCellTicks - _mapStageTick >= 3)
         {
            _mapStage = 2;
            _mapStageTick = _mapCellTicks;
            var btn2:InteractiveObject = findSkipButton(game,map,uiHidden || isCutCell,true);
            var acted2:Boolean = btn2 != null && clickButton(btn2);
            if(tryJumpLabel(game,map,END_LABELS,false,true))
            {
               acted2 = true;
            }
            if(acted2)
            {
               return;
            }
            _mapStageTick = _mapCellTicks - 3;
         }

         // Stage 3: jump in-map cutscene child MovieClip (NEVER world.map itself!) to totalFrames.
         if(_mapStage == 2 && _mapCellTicks - _mapStageTick >= 3)
         {
            _mapStage = 3;
            _mapStageTick = _mapCellTicks;
            _mapLastClip = activeClip;
            if(jumpMapCutsceneClip(game,map,activeClip,0))
            {
               return;
            }
         }

         // Stage 4: try totalFrames - 1 + retry skip button.
         if(_mapStage == 3 && _mapCellTicks - _mapStageTick >= 4)
         {
            _mapStage = 4;
            _mapStageTick = _mapCellTicks;
            jumpMapCutsceneClip(game,map,activeClip,1);
            var btn3:InteractiveObject = findSkipButton(game,map,uiHidden || isCutCell,true);
            if(btn3)
            {
               clickButton(btn3);
            }
         }

         // Stage 5: continue advancing multi-part sequential cutscene clips periodically.
         if(_mapStage >= 4 && _mapCellTicks - _mapStageTick >= 8)
         {
            _mapStageTick = _mapCellTicks;
            var btn4:InteractiveObject = findSkipButton(game,map,uiHidden || isCutCell,true);
            if(btn4)
            {
               clickButton(btn4);
            }
            var nextClip:MovieClip = findLongestMovieClip(game,map,true,true);
            if(nextClip && nextClip.totalFrames >= 15 && nextClip.currentFrame < nextClip.totalFrames && nextClip.framesLoaded >= nextClip.totalFrames)
            {
               try
               {
                  nextClip.gotoAndPlay(nextClip.totalFrames);
               }
               catch(eNext:Error)
               {
               }
            }
         }
      }

      private static function processDirectGameSkipButton(game:Object) : void
      {
         var rootDoc:DisplayObjectContainer = game as DisplayObjectContainer;
         if(!rootDoc)
         {
            return;
         }
         for(var i:int = 0; i < rootDoc.numChildren; i++)
         {
            var ch:DisplayObject = rootDoc.getChildAt(i);
            if(!ch || !ch.visible)
            {
               continue;
            }
            if(ch === game.ui || ch === game.world || ch === game.mcPopup || ch === game.mcLogin)
            {
               continue;
            }
            var btn:InteractiveObject = findSkipButton(game,ch,false,false);
            if(btn)
            {
               clickButton(btn);
               return;
            }
         }
      }

      private static function isExcludedExtSwf(kind:String, url:String) : Boolean
      {
         if(kind.indexOf("grimsceneskip") >= 0 || kind.indexOf("codexinterfacedriver") >= 0) return true;
         if(url.indexOf("grim_scene_skip") >= 0 || url.indexOf("codex_interface") >= 0) return true;
         if(url.indexOf("/interface/") >= 0 || url.indexOf("/menus/") >= 0 || url.indexOf("/shops/") >= 0) return true;
         if(url.indexOf("/items/") >= 0 || url.indexOf("/classes/") >= 0 || url.indexOf("/mon/") >= 0) return true;
         if(url.indexOf("/monsters/") >= 0 || url.indexOf("/npcs/") >= 0 || url.indexOf("/houses/") >= 0) return true;
         if(url.indexOf("bookoflore") >= 0 || url.indexOf("wheelofdoom") >= 0 || url.indexOf("/wheel/") >= 0) return true;
         if(url.indexOf("minigame") >= 0 || url.indexOf("charpage") >= 0 || url.indexOf("heromart") >= 0) return true;
         if(url.indexOf("calendar") >= 0 || url.indexOf("newspopup") >= 0 || url.indexOf("eventhub") >= 0) return true;
         if(kind.indexOf("bookoflore") >= 0 || kind.indexOf("wheel") >= 0 || kind.indexOf("minigame") >= 0) return true;
         return false;
      }

      private static function isCutsceneExtSwf(
         game:Object,
         child:DisplayObject,
         kind:String,
         url:String,
         uiHidden:Boolean,
         worldHidden:Boolean,
         longest:MovieClip,
         st:Object
      ) : Boolean
      {
         if(kind.indexOf("cutscene") >= 0 || kind.indexOf("cinema") >= 0 || kind.indexOf("_cut") >= 0 || /^cut\d*_fla::/.test(kind))
         {
            return true;
         }
         if(/\/(cutscenes?|cinemas?|movies?|scenes?)\//.test(url) || url.indexOf("cutscene") >= 0)
         {
            return true;
         }
         if(findSkipButton(game,child,true,false) != null)
         {
            return true;
         }
         if(findLabelTarget(game,child,SKIP_LABELS,true,false) != null)
         {
            return true;
         }
         if((uiHidden || worldHidden) && longest != null && longest.totalFrames >= 2)
         {
            return true;
         }
         if(st.advanced && longest != null && longest.totalFrames >= 20)
         {
            return true;
         }
         return false;
      }

      private static function isCutsceneCellName(strFrame:String) : Boolean
      {
         if(!strFrame) return false;
         var s:String = strFrame.toLowerCase();
         if(s.indexOf("cutscene") >= 0) return true;
         if(/^(cut|scene|cine|cinema|intro|outro)\d*$/.test(s)) return true;
         if(/^cut\d/.test(s)) return true;
         return false;
      }

      private static function isExcludedMapNode(game:Object, node:DisplayObject) : Boolean
      {
         if(!node || !game || !game.world) return false;
         var w:Object = game.world;
         if(node === w.chars || node === w.avatars || node === w.monsters) return true;
         if(w.myAvatar && node === w.myAvatar.pMC) return true;
         var nm:String = node.name;
         if(nm)
         {
            if(nm == "chars" || nm == "avatars" || nm == "monsters" || nm == "shadows" || nm == "pads") return true;
            var low:String = nm.toLowerCase();
            if(low == "chars" || low == "avatars" || low == "monsters" || low == "shadows" || low == "pads") return true;
         }
         return false;
      }

      private static function tryJumpLabel(
         game:Object,
         root:DisplayObject,
         labels:Object,
         includeRoot:Boolean,
         excludeMapEntities:Boolean
      ) : Boolean
      {
         var hit:Object = findLabelTarget(game,root,labels,includeRoot,excludeMapEntities);
         if(!hit) return false;
         try
         {
            MovieClip(hit.clip).gotoAndPlay(String(hit.label));
            return true;
         }
         catch(err:Error)
         {
         }
         return false;
      }

      private static function findLabelTarget(
         game:Object,
         root:DisplayObject,
         labels:Object,
         includeRoot:Boolean,
         excludeMapEntities:Boolean
      ) : Object
      {
         _budget = 256;
         return scanLabelTarget(game,root,labels,0,includeRoot,excludeMapEntities);
      }

      private static function scanLabelTarget(
         game:Object,
         node:DisplayObject,
         labels:Object,
         depth:int,
         includeSelf:Boolean,
         excludeMapEntities:Boolean
      ) : Object
      {
         if(!node || --_budget < 0 || depth > 10) return null;
         if(depth > 0 && !node.visible) return null;
         if(excludeMapEntities && depth > 0 && isExcludedMapNode(game,node)) return null;

         if(includeSelf)
         {
            var clip:MovieClip = node as MovieClip;
            if(clip && clip.totalFrames > 1)
            {
               var list:Array = clip.currentLabels;
               if(list)
               {
                  for(var j:int = 0; j < list.length; j++)
                  {
                     var fl:FrameLabel = list[j] as FrameLabel;
                     if(!fl || !fl.name) continue;
                     var lname:String = fl.name.toLowerCase();
                     if(!labels[lname]) continue;
                     if(fl.frame <= clip.currentFrame || fl.frame > clip.framesLoaded) continue;
                     return {"clip":clip,"label":fl.name};
                  }
               }
            }
         }

         var container:DisplayObjectContainer = node as DisplayObjectContainer;
         if(container && depth < 10)
         {
            for(var i:int = 0; i < container.numChildren && _budget > 0; i++)
            {
               var found:Object = scanLabelTarget(game,container.getChildAt(i),labels,depth + 1,true,excludeMapEntities);
               if(found) return found;
            }
         }
         return null;
      }

      private static function findSkipButton(
         game:Object,
         root:DisplayObject,
         allowLooseSkip:Boolean,
         excludeMapEntities:Boolean
      ) : InteractiveObject
      {
         _budget = 256;
         return scanSkipButton(game,root,0,allowLooseSkip,excludeMapEntities);
      }

      private static function scanSkipButton(
         game:Object,
         node:DisplayObject,
         depth:int,
         allowLooseSkip:Boolean,
         excludeMapEntities:Boolean
      ) : InteractiveObject
      {
         if(!node || --_budget < 0 || depth > 10) return null;
         if(depth > 0 && !node.visible) return null;
         if(excludeMapEntities && depth > 0 && isExcludedMapNode(game,node)) return null;

         var nm:String = node.name ? node.name.toLowerCase() : "";
         if(SKIP_BTN_NAMES[nm] || (allowLooseSkip && nm == "skip"))
         {
            var namedTarget:InteractiveObject = resolveClickableAncestor(node);
            if(namedTarget) return namedTarget;
         }

         if(node is SimpleButton)
         {
            var sb:SimpleButton = SimpleButton(node);
            if(stateHasSkipText(sb.upState,allowLooseSkip) || stateHasSkipText(sb.overState,allowLooseSkip))
            {
               return sb;
            }
            return null;
         }

         if(node is TextField)
         {
            if(isSkipText(TextField(node).text,allowLooseSkip))
            {
               return resolveClickableAncestor(node);
            }
            return null;
         }

         if(node is StaticText)
         {
            if(isSkipText(StaticText(node).text,allowLooseSkip))
            {
               return resolveClickableAncestor(node);
            }
            return null;
         }

         var container:DisplayObjectContainer = node as DisplayObjectContainer;
         if(container && depth < 10)
         {
            for(var i:int = 0; i < container.numChildren && _budget > 0; i++)
            {
               var found:InteractiveObject = scanSkipButton(game,container.getChildAt(i),depth + 1,allowLooseSkip,excludeMapEntities);
               if(found) return found;
            }
         }
         return null;
      }

      private static function stateHasSkipText(stateObj:DisplayObject, allowLooseSkip:Boolean) : Boolean
      {
         if(!stateObj) return false;
         if(stateObj is TextField) return isSkipText(TextField(stateObj).text,allowLooseSkip);
         if(stateObj is StaticText) return isSkipText(StaticText(stateObj).text,allowLooseSkip);
         var c:DisplayObjectContainer = stateObj as DisplayObjectContainer;
         if(!c) return false;
         for(var i:int = 0; i < c.numChildren; i++)
         {
            if(stateHasSkipText(c.getChildAt(i),allowLooseSkip)) return true;
         }
         return false;
      }

      private static function isSkipText(raw:String, allowLooseSkip:Boolean) : Boolean
      {
         if(!raw) return false;
         var t:String = raw.replace(/^\s+|\s+$/g,"").replace(/\s+/g," ").toLowerCase();
         if(t.length == 0 || t.length > 32) return false;
         if(t == "skip cutscene" || t == "skip scene" || t == "skip intro" ||
            t == "skip movie" || t == "skip video" || t == "skip cinematic" ||
            t.indexOf("skip cutscene") >= 0 || t.indexOf("skip scene") >= 0)
         {
            return true;
         }
         if(allowLooseSkip && (t == "skip" || t == "skip >>" || t == ">> skip" || t == "skip >" || t == "> skip"))
         {
            return true;
         }
         return false;
      }

      private static function resolveClickableAncestor(node:DisplayObject) : InteractiveObject
      {
         var best:InteractiveObject = node as InteractiveObject;
         var cur:DisplayObject = node;
         for(var up:int = 0; up < 4 && cur; up++)
         {
            if(cur is SimpleButton) return SimpleButton(cur);
            var io:InteractiveObject = cur as InteractiveObject;
            if(io)
            {
               if(io.hasEventListener(MouseEvent.CLICK) ||
                  io.hasEventListener(MouseEvent.MOUSE_UP) ||
                  io.hasEventListener(MouseEvent.MOUSE_DOWN))
               {
                  return io;
               }
               var sp:Sprite = cur as Sprite;
               if(sp && sp.buttonMode)
               {
                  best = sp;
               }
               else if(!best)
               {
                  best = io;
               }
            }
            cur = cur.parent;
         }
         return best;
      }

      private static function clickButton(btn:InteractiveObject) : Boolean
      {
         if(!btn || btn.stage == null) return false;
         try
         {
            btn.dispatchEvent(new MouseEvent(MouseEvent.MOUSE_DOWN,true,false));
            btn.dispatchEvent(new MouseEvent(MouseEvent.MOUSE_UP,true,false));
            btn.dispatchEvent(new MouseEvent(MouseEvent.CLICK,true,false));
            return true;
         }
         catch(err:Error)
         {
         }
         return false;
      }

      private static function findLongestMovieClip(
         game:Object,
         root:DisplayObject,
         skipRoot:Boolean,
         excludeMapEntities:Boolean
      ) : MovieClip
      {
         _budget = 256;
         return scanLongestMovieClip(game,root,0,skipRoot,excludeMapEntities,null);
      }

      private static function scanLongestMovieClip(
         game:Object,
         node:DisplayObject,
         depth:int,
         skipRoot:Boolean,
         excludeMapEntities:Boolean,
         best:MovieClip
      ) : MovieClip
      {
         if(!node || --_budget < 0 || depth > 10) return best;
         if(depth > 0 && !node.visible) return best;
         if(excludeMapEntities && depth > 0 && isExcludedMapNode(game,node)) return best;

         if(!(skipRoot && depth == 0))
         {
            var clip:MovieClip = node as MovieClip;
            if(clip && clip.totalFrames > 1)
            {
               if(!best || clip.totalFrames > best.totalFrames)
               {
                  best = clip;
               }
            }
         }

         var container:DisplayObjectContainer = node as DisplayObjectContainer;
         if(container && depth < 10)
         {
            for(var i:int = 0; i < container.numChildren && _budget > 0; i++)
            {
               best = scanLongestMovieClip(game,container.getChildAt(i),depth + 1,skipRoot,excludeMapEntities,best);
            }
         }
         return best;
      }

      private static function jumpTimelinesToEnd(
         game:Object,
         root:DisplayObject,
         skipRoot:Boolean,
         excludeMapEntities:Boolean,
         offsetFromEnd:int
      ) : Boolean
      {
         var jumped:Boolean = false;
         if(!skipRoot)
         {
            var rootMc:MovieClip = root as MovieClip;
            if(rootMc && rootMc.totalFrames > 1)
            {
               var rootTarget:int = rootMc.totalFrames - offsetFromEnd;
               if(rootTarget < 1) rootTarget = 1;
               if(rootTarget <= rootMc.framesLoaded && (offsetFromEnd > 0 || rootMc.currentFrame < rootTarget))
               {
                  try
                  {
                     rootMc.gotoAndPlay(rootTarget);
                     jumped = true;
                  }
                  catch(errRoot:Error)
                  {
                  }
               }
            }
         }

         var longest:MovieClip = findLongestMovieClip(game,root,true,excludeMapEntities);
         if(longest && longest.totalFrames >= 15)
         {
            var target:int = longest.totalFrames - offsetFromEnd;
            if(target < 1) target = 1;
            if(target <= longest.framesLoaded && (offsetFromEnd > 0 || longest.currentFrame < target))
            {
               try
               {
                  longest.gotoAndPlay(target);
                  jumped = true;
               }
               catch(errLong:Error)
               {
               }
            }
         }
         return jumped;
      }

      private static function jumpMapCutsceneClip(
         game:Object,
         map:DisplayObjectContainer,
         preferred:MovieClip,
         offsetFromEnd:int
      ) : Boolean
      {
         var clip:MovieClip = preferred ? preferred : findLongestMovieClip(game,map,true,true);
         if(!clip || clip === map || clip.totalFrames < 15) return false;
         var target:int = clip.totalFrames - offsetFromEnd;
         if(target < 1) target = 1;
         if(target > clip.framesLoaded) return false;
         try
         {
            clip.gotoAndPlay(target);
            return true;
         }
         catch(err:Error)
         {
         }
         return false;
      }

      private static function closeExternalCutsceneFallback(
         game:Object,
         layer:DisplayObjectContainer,
         raw:DisplayObject
      ) : void
      {
         try
         {
            if("clearExternamSWF" in game && game.clearExternamSWF is Function)
            {
               game.clearExternamSWF();
            }
            else if("clearExternalSWF" in game && game.clearExternalSWF is Function)
            {
               game.clearExternalSWF();
            }
            else if("removeExtSWF" in game && game.removeExtSWF is Function)
            {
               game.removeExtSWF();
            }
            else if(raw && raw.parent === layer)
            {
               layer.removeChild(raw);
            }
         }
         catch(err:Error)
         {
            try
            {
               if(raw && raw.parent === layer)
               {
                  layer.removeChild(raw);
               }
            }
            catch(err2:Error)
            {
            }
         }

         try
         {
            if("showInterface" in game && game.showInterface is Function)
            {
               game.showInterface();
            }
         }
         catch(err3:Error)
         {
         }
         try
         {
            if(game.ui) game.ui.visible = true;
            if(game.world) game.world.visible = !Settings.lagKillerActive;
         }
         catch(err4:Error)
         {
         }
      }
   }
}
