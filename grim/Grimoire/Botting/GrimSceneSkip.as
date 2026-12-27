package {
    import flash.display.*;
    import flash.events.*;
    import flash.system.ApplicationDomain;
    import flash.utils.*;

    public final class GrimSceneSkip extends Sprite {
        private var game:Object;
        private var timer:Timer = new Timer(125);
        private var handled:Dictionary = new Dictionary(true);
        private var rootClip:DisplayObject;
        private var budget:int;
        private var count:int;
        private var tries:int;
        private var owner:String;

        public function GrimSceneSkip() {
            visible = mouseEnabled = mouseChildren = false;
            timer.addEventListener(TimerEvent.TIMER, tick);
            timer.start();
            tick(null);
        }

        private function attach():Boolean {
            for (var domain:ApplicationDomain = ApplicationDomain.currentDomain; domain; domain = domain.parentDomain) {
                if (!domain.hasDefinition("Game")) continue;
                var cls:Object = domain.getDefinition("Game");
                var candidate:Object = cls["root"];
                if (!candidate || !candidate.params) continue;
                game = candidate;
                owner = String(getTimer()) + "_" + String(Math.random());
                game.params.__grimSceneOwner = owner;
                return true;
            }
            return false;
        }

        private function tick(e:TimerEvent):void {
            try {
                if (!game && !attach()) {
                    if (++tries > 40) timer.stop();
                    return;
                }
                if (!game.params || game.params.__grimSceneOwner !== owner) {
                    timer.stop();
                    return;
                }
                if (String(game.params.__grimSceneOn) != "1") {
                    delete game.params.__grimSceneOwner;
                    timer.stop();
                    return;
                }
                var layer:DisplayObjectContainer = game.mcExtSWF as DisplayObjectContainer;
                if (!layer || !layer.visible || layer.numChildren != 1) {
                    rootClip = null;
                    return;
                }
                var child:DisplayObject = layer.getChildAt(0);
                if (child is Loader) child = Loader(child).content;
                if (!child || !child.visible || child.stage == null) return;
                if (child != rootClip) {
                    rootClip = child;
                    count = 0;
                    return; // Allow the first frame and game transfer target to initialize.
                }
                if (handled[child] || !game.world || game.world.mapLoadInProgress) return;
                if (++count > 24 && count % 6 != 0) return;
                var kind:String = getQualifiedClassName(child).toLowerCase();
                var url:String = child.loaderInfo ? child.loaderInfo.url.split("?")[0].toLowerCase() : "";
                if (kind.indexOf("cutscene_fla::") != 0 && !/\/cutscenes?\//.test(url)) return;
                budget = 96;
                skip(child, 0);
            } catch (ignored:Error) {
                // A loader may disappear during a map transition. Never remove it here.
            }
        }

        private function skip(node:DisplayObject, depth:int):Boolean {
            if (--budget < 0 || depth > 6 || !node.visible) return false;
            var clip:MovieClip = node as MovieClip;
            if (clip && clip.totalFrames > 1) {
                for each (var label:FrameLabel in clip.currentLabels) {
                    var name:String = label.name.toLowerCase();
                    if (name != "skip" && name != "skipped") continue;
                    if (label.frame <= clip.currentFrame || label.frame > clip.framesLoaded) continue;
                    // Use the scene's own exit sequence, including sound and transfer callbacks.
                    handled[rootClip] = true;
                    try { clip.gotoAndPlay(label.name); }
                    catch (err:Error) { delete handled[rootClip]; }
                    return true;
                }
            }
            var container:DisplayObjectContainer = node as DisplayObjectContainer;
            if (container && depth < 6) {
                for (var i:int = 0; i < container.numChildren && budget > 0; i++)
                    if (skip(container.getChildAt(i), depth + 1)) return true;
            }
            return false;
        }
    }
}
