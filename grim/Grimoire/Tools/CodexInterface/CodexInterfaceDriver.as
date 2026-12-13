package {
    import flash.display.Bitmap;
    import flash.display.CapsStyle;
    import flash.display.DisplayObject;
    import flash.display.DisplayObjectContainer;
    import flash.display.GradientType;
    import flash.display.Graphics;
    import flash.display.InteractiveObject;
    import flash.display.JointStyle;
    import flash.display.Loader;
    import flash.display.MovieClip;
    import flash.display.Shape;
    import flash.display.Sprite;
    import flash.display.Stage;
    import flash.events.Event;
    import flash.events.FocusEvent;
    import flash.events.IOErrorEvent;
    import flash.events.KeyboardEvent;
    import flash.events.MouseEvent;
    import flash.events.SecurityErrorEvent;
    import flash.filters.GlowFilter;
    import flash.geom.ColorTransform;
    import flash.geom.Matrix;
    import flash.geom.Point;
    import flash.geom.Rectangle;
    import flash.net.SharedObject;
    import flash.net.URLRequest;
    import flash.system.ApplicationDomain;
    import flash.system.LoaderContext;
    import flash.text.TextField;
    import flash.text.TextFieldType;
    import flash.text.TextFormat;
    import flash.utils.Dictionary;
    import flash.utils.getQualifiedClassName;
    import flash.utils.getTimer;

    public class CodexInterfaceDriver extends MovieClip {
        private static const BTN_SIZE:int = 25;
        private static const DEFAULT_PITCH:int = 26;
        private static const PREVIEW_GLOW:GlowFilter = new GlowFilter(0xFFFFFF, 0.45, 6, 6, 1.3, 1, false, false);
        private static const DESC_MARKER_SQ:String = "</b></font><br><font size='10' color='#FFFFFF'>";
        private static const DESC_MARKER_DQ:String = "</b></font><br><font size=\"10\" color=\"#FFFFFF\">";

        private var _gameRoot:Object = null;
        private var _store:Object = null;
        private var _activeSingleton:Boolean = false;
        private var _frameCounter:int = 0;

        // Synced toggle state (persisted via SharedObject + synced with C# ClientConfig)
        private var _enabled:Boolean = false;
        private var _lastCsRev:int = -1;
        private var _asRev:int = 0;

        // Tracked live preview panels (weak keys -> PanelState)
        private var _panels:Dictionary = new Dictionary(true);
        private var _panelList:Array = [];
        // Strong button -> PanelState map so named MouseEvent handlers can never be GC'd
        private var _btnToState:Dictionary = new Dictionary(false);

        // --- Consumable (Potion/Elixir/Tonic/Scroll) Row Icon Cache (Zero-Leak, O(1) steady-state) ---
        private var _consumableByName:Object = {};
        private var _consumableNames:Array = [];
        private var _lastConsumableSig:String = "";
        private var _iconClsCache:Object = {};
        private var _rowIconState:Dictionary = new Dictionary(true);
        private var _scanListFrames:Array = [];

        // --- Inventory UI (Hide top "Class" tab + Vertical Class Filter Rail above Armor + All/Potion Sort & Multi-Use) ---
        private static const INV_TAB_CYCLE:Array = [0, 1, 3, 4];
        private static const INV_GRAD_MTX:Matrix = new Matrix();
        private static const INV_ALL_SORT_ORDER:Array = [
            "Sword", "Axe", "Gauntlet", "Dagger", "HandGun", "Rifle", "Gun", "Whip", "Bow", "Mace", "Polearm", "Staff", "Wand",
            "Class", "Armor", "Helm", "Cape", "Pet",
            "Misc", "Earring", "Amulet", "Necklace", "Belt", "Ring",
            "Enhancement", "Item", "Note", "Resource", "Quest Item", "ServerUse",
            "House", "Wall Item", "Floor Item", "Guild"
        ];
        private static var _invAllRankMap:Object = null;
        private static const POTION_ROW_H:int = 30;
        private static const POTION_LIST_H:int = 336;
        private static const POTION_POOL_MAX:int = 16;
        private static const MULTI_USE_DELAY_MS:int = 750;
        private static const MULTI_EQUIP_DELAY_MS:int = 950;
        private static const MULTI_EQUIP_TO_EQUIP_MS:int = 1600;
        private static const MULTI_LOCKDOWN_MAX_MS:int = 2500;
        private static const KB_REPEAT_MS:int = 55;
        private var _invFrames:Dictionary = new Dictionary(true);
        private var _invFrameList:Array = [];
        private var _invUiMap:Dictionary = new Dictionary(false);
        private var _foundPanels:Array = [];
        private var _foundInvFrames:Array = [];
        private var _lastPopupChildCount:int = -1;
        private var _hookedPopup:DisplayObjectContainer = null;
        private var _popupDirty:Boolean = true;
        private var _inPopupUpdate:Boolean = false;
        private var _cachedOutfitSig:String = "";
        private var _lastOutfitSigFrame:int = -999;

        // --- Decoupled Sequential Potion Multi-Use Queue (survives Inventory close, zero idle cost) ---
        private var _multiQueue:Array = [];
        private var _multiNextAt:int = 0;
        private var _multiQueueRoom:int = -1;
        private var _multiWaitLockdown:Boolean = false;
        private var _multiLockdownStartAt:int = 0;
        private var _rowBadgeByRow:Dictionary = new Dictionary(true);
        private var _favStoreCls:Class = null;

        // --- Safe Arrow & Space Keyboard Navigation (blocks character arrow walk while popups are open) ---
        private var _kbStage:Stage = null;
        private var _kbSwallowed:Object = {};
        private var _kbArmedFrame:DisplayObject = null;
        private var _kbBankSide:String = "bank";
        private var _kbCursorItem:Object = null;
        private var _kbCursorRowY:int = -1;
        private var _kbHoverRow:Sprite = null;
        private var _kbLastMoveAt:int = 0;
        private var _kbLastSpaceAt:int = 0;
        private var _kbTmpRows:Array = [];

        // --- Compact Dual-Independent Bank UI (Virtualized, Persistent Multi-Select) ---
        private static const BANK_ROW_H:int = 30;
        private static const BANK_LIST_H:int = 326;
        private static const BANK_POOL_MAX:int = 16;
        private static const BANK_TRANSFER_DELAY_MS:int = 250;
        private static const BANK_SEARCH_DEBOUNCE_MS:int = 90;
        private static const BANK_RARITY_ROW_H:int = 22;
        private static const BANK_RARITY_MAX_H:int = 220;
        private static const BANK_RARITY_MIN_W:int = 190;
        private static const BANK_CATS:Array = [
            { id: "*",      label: "All",         icon: "iipack" },
            { id: "Weapon", label: "Weapons",     icon: "iwsword" },
            { id: "ar",     label: "Armor",       icon: "iwarmor" },
            { id: "he",     label: "Helms",       icon: "iihelm" },
            { id: "ba",     label: "Capes",       icon: "iicape" },
            { id: "pe",     label: "Pets",        icon: "iipet" },
            { id: "am",     label: "Accessories", icon: "iin1" },
            { id: "it",     label: "Items",       icon: "iibag" },
            { id: "enh",    label: "Enhance",     icon: "iidesign" },
            { id: "ho",     label: "Houses",      icon: "ihhouse" }
        ];
        private static const BANK_SORT_ORDER:Array = [
            "Note","Resource","Item","Quest Item","ServerUse","Enhancement",
            "Sword","Axe","Gauntlet","Dagger","HandGun","Rifle","Gun","Whip","Bow","Mace","Polearm","Staff","Wand",
            "Class","Armor","Helm","Cape","Misc","Earring","Amulet","Necklace","Belt","Ring","Pet",
            "House","Wall Item","Floor Item"
        ];
        private static var _bankSortRank:Object = null;
        private var _bankFrames:Dictionary = new Dictionary(true);
        private var _bankFrameList:Array = [];
        private var _foundBankFrames:Array = [];
        private var _bankUiMap:Dictionary = new Dictionary(false);
        private var _bankTransferQueue:Array = [];
        private var _bankTransferNextAt:int = 0;
        private var _bankTransferDir:String = "";
        private var _bankPendingSwap:Object = null;

        // --- Built-in "Focus" Aura Icon Replacement (Clean Single-Ring, 12/3/6/9 Clock) ---
        private static const FOCUS_DIM_CT:ColorTransform = new ColorTransform(0.18, 0.18, 0.18, 1, -24, -24, -24, 0);
        private static const FOCUS_OV_NAME:String = "__grimCodexFocusIcon";
        private var _focusOverlayByClip:Dictionary = new Dictionary(true);
        private var _focusHiddenByClip:Dictionary = new Dictionary(true);
        private var _focusDimSynced:Dictionary = new Dictionary(true);
        private var _focusHookedContainers:Dictionary = new Dictionary(true);
        private var _focusHookedList:Array = [];
        private var _focusCachedContainers:Array = [];
        private var _focusLastContainerScan:int = -999;
        private var _focusExitStage:DisplayObjectContainer = null;
        private var _focusDirty:Boolean = true;
        private var _focusResyncDim:Boolean = false;

        public function CodexInterfaceDriver() {
            super();
            this.visible = false;
            this.mouseEnabled = false;
            this.mouseChildren = false;
            loadLocalPref();
            tryAttachImmediately();
            if (!_activeSingleton && stage == null) {
                addEventListener(Event.ADDED_TO_STAGE, onAddedToStage);
            }
        }

        private function loadLocalPref():void {
            try {
                var so:SharedObject = SharedObject.getLocal("grimcodex_outfit_preview");
                if (so != null && so.data != null && ("enabled" in so.data)) {
                    _enabled = Boolean(so.data.enabled);
                }
            } catch (e:*) {}
        }

        private function saveLocalPref():void {
            try {
                var so:SharedObject = SharedObject.getLocal("grimcodex_outfit_preview");
                if (so != null && so.data != null) {
                    so.data.enabled = _enabled;
                    so.flush();
                }
            } catch (e:*) {}
        }

        private function resolveStore(rootObj:Object):Object {
            if (rootObj == null) return null;
            try {
                if ("params" in rootObj) {
                    if (rootObj["params"] == null) rootObj["params"] = {};
                    return rootObj["params"];
                }
            } catch (e1:*) {}
            try {
                if ("uoPref" in rootObj && rootObj["uoPref"] != null) return rootObj["uoPref"];
            } catch (e2:*) {}
            return rootObj;
        }

        private function claimSingleton(forceReclaim:Boolean):Boolean {
            if (_gameRoot == null) return false;
            var liveStore:Object = resolveStore(_gameRoot);
            if (liveStore == null) return false;
            try {
                if (!forceReclaim && !_activeSingleton && liveStore["__grimCodexUiOwner"] != null && liveStore["__grimCodexUiOwner"] != this) {
                    var lastBeat:int = int(liveStore["__grimCodexUiBeat"]);
                    if (lastBeat > 0 && (getTimer() - lastBeat) < 2500) return false;
                }
                _store = liveStore;
                _store["__grimCodexUiOwner"] = this;
                _store["__grimCodexUiReady"] = true;
                _store["__grimCodexUiBeat"] = getTimer();
                if ("__grimCodexUiCsRev" in _store && int(_store["__grimCodexUiCsRev"]) > 0) {
                    _lastCsRev = int(_store["__grimCodexUiCsRev"]);
                    _enabled = parseBool(_store["__grimCodexUiPrevEnabled"]);
                    saveLocalPref();
                } else {
                    _store["__grimCodexUiPrevEnabled"] = _enabled ? "1" : "0";
                }
                _store["__grimCodexUiAsRev"] = _asRev;
                _activeSingleton = true;
                return true;
            } catch (e:*) {}
            return false;
        }

        private function parseBool(v:*):Boolean {
            if (v is Boolean) return Boolean(v);
            if (v is Number || v is int) return Number(v) != 0;
            var s:String = String(v).toLowerCase();
            return s == "true" || s == "1";
        }

        private function tryAttachImmediately():void {
            try {
                var dom:ApplicationDomain = ApplicationDomain.currentDomain;
                while (dom != null) {
                    if (dom.hasDefinition("Game")) {
                        var gameCls:Class = dom.getDefinition("Game") as Class;
                        if (gameCls != null && gameCls["root"] != null) {
                            var rootDisp:DisplayObject = gameCls["root"] as DisplayObject;
                            _gameRoot = gameCls["root"];
                            if (!claimSingleton(false)) return;
                            if (rootDisp != null && rootDisp.stage != null) {
                                rootDisp.stage.addChild(this);
                                startStageLoop();
                                return;
                            }
                        }
                    }
                    dom = dom.parentDomain;
                }
            } catch (e:*) {}
        }

        private function onAddedToStage(e:Event):void {
            removeEventListener(Event.ADDED_TO_STAGE, onAddedToStage);
            try {
                if (_gameRoot == null && stage != null && stage.numChildren > 0) {
                    _gameRoot = stage.getChildAt(0);
                }
            } catch (e1:*) {}
            if (!_activeSingleton && !claimSingleton(false)) return;
            startStageLoop();
        }

        private function startStageLoop():void {
            if (!hasEventListener(Event.ENTER_FRAME)) {
                addEventListener(Event.ENTER_FRAME, onEnterFrame, false, 0, false);
            }
            if (stage != null && _focusExitStage != stage) {
                try {
                    if (_focusExitStage != null) {
                        _focusExitStage.removeEventListener(Event.EXIT_FRAME, onFocusExitFrame);
                        _focusExitStage.removeEventListener(Event.RENDER, onStageRender);
                    }
                } catch (e0:*) {}
                _focusExitStage = stage;
                stage.addEventListener(Event.EXIT_FRAME, onFocusExitFrame, false, -100, false);
                stage.addEventListener(Event.RENDER, onStageRender, false, -100, false);
            }
        }

        private function onEnterFrame(e:Event):void {
            _frameCounter++;
            if (_gameRoot == null) {
                tryAttachImmediately();
                if (_gameRoot == null) return;
            }
            if (_store != null) {
                if ((_frameCounter % 15) == 0) {
                    try {
                        if (_store["__grimCodexUiOwner"] != this) {
                            clearMultiPotionQueue();
                            cleanupAllPanels();
                            cleanupPopupHook();
                            cleanupFocusHooks();
                            removeEventListener(Event.ENTER_FRAME, onEnterFrame);
                            return;
                        }
                        _store["__grimCodexUiBeat"] = getTimer();
                        _store["__grimCodexUiReady"] = true;
                        syncFromCsStore();
                    } catch (e0:*) {}
                }
            }

            // O(1) fast-path: only runs when a multi-potion sequence is actively queued
            if (_multiQueue.length > 0) {
                tickMultiPotionQueue();
            }
            if (_bankTransferQueue.length > 0) {
                tickBankTransferQueue();
            }
            if (_bankPendingSwap != null) {
                tickBankPendingSwap();
            }

            // Ensure EXIT_FRAME hook is live (zero-frame seamless pre-render updates for popups & Focus)
            if (stage != null && _focusExitStage != stage) {
                startStageLoop();
            }
            ensurePopupHook();
        }

        private function ensurePopupHook():void {
            if (_gameRoot == null) return;
            try {
                var ui:Object = _gameRoot.ui;
                var popup:DisplayObjectContainer = (ui != null) ? (ui.mcPopup as DisplayObjectContainer) : null;
                if (popup == _hookedPopup) return;
                cleanupPopupHook();
                if (popup != null) {
                    _hookedPopup = popup;
                    popup.addEventListener(Event.ADDED, onPopupTreeMutated, false, 0, false);
                    popup.addEventListener(Event.REMOVED, onPopupTreeMutated, false, 0, false);
                    _popupDirty = true;
                }
            } catch (e:*) {}
        }

        private function cleanupPopupHook():void {
            if (_hookedPopup != null) {
                try {
                    _hookedPopup.removeEventListener(Event.ADDED, onPopupTreeMutated);
                    _hookedPopup.removeEventListener(Event.REMOVED, onPopupTreeMutated);
                } catch (e:*) {}
                _hookedPopup = null;
            }
        }

        private function getActiveStage():Stage {
            if (stage != null) return stage;
            if (_focusExitStage is Stage) return _focusExitStage as Stage;
            if (_gameRoot is DisplayObject) return DisplayObject(_gameRoot).stage;
            return null;
        }

        private function isInsidePreviewSubtree(obj:DisplayObject):Boolean {
            var cur:DisplayObject = obj;
            for (var d:int = 0; d < 8 && cur != null && cur != _hookedPopup; d++) {
                var nm:String = cur.name;
                if (nm != null && (nm == "mcPreview" || nm.indexOf("__grim") == 0)) {
                    return true;
                }
                cur = cur.parent;
            }
            return false;
        }

        private function onPopupTreeMutated(e:Event):void {
            var tgt:DisplayObject = e.target as DisplayObject;

            // O(1) immediate intercept when LPFFrameInvAQ attaches its 5-tab strip:
            // hide tab "2" ("Class") the exact microsecond it enters mcPopup (before drawTabs/render).
            // Never triggers for Shops (LPFFrameShopAQ only has 2 tabs).
            if (e.type == Event.ADDED && tgt is Sprite) {
                var sp:Sprite = tgt as Sprite;
                if (sp.numChildren == 5 && sp.y == 70 && sp.x == 38) {
                    var t2:DisplayObject = sp.getChildByName("2");
                    if (t2 != null && sp.getChildByName("4") != null && sp.getChildByName("5") == null) {
                        t2.visible = false;
                        if (t2 is InteractiveObject) InteractiveObject(t2).mouseEnabled = false;
                    }
                }
            }

            if (_inPopupUpdate || _popupDirty) return;
            if (tgt != null && isInsidePreviewSubtree(tgt)) return;

            _popupDirty = true;
            try {
                var stg:Stage = getActiveStage();
                if (stg != null) stg.invalidate();
            } catch (eInv:*) {}
        }

        private function onStageRender(e:Event):void {
            if (_gameRoot == null || _inPopupUpdate) return;
            if (_popupDirty) {
                updatePopupsBeforeRender();
            } else if (_invFrameList.length > 0 || _scanListFrames.length > 0) {
                _inPopupUpdate = true;
                try {
                    for (var k:int = 0; k < _invFrameList.length; k++) {
                        updateInvState(_invFrameList[k]);
                    }
                    syncAllListConsumableIcons();
                } finally {
                    _inPopupUpdate = false;
                }
            }
        }

        private function updatePopupsBeforeRender():void {
            if (_gameRoot == null || _inPopupUpdate) return;
            _inPopupUpdate = true;
            try {
                ensurePopupHook();

                var popup:DisplayObjectContainer = _hookedPopup;
                var popupChildren:int = (popup != null) ? popup.numChildren : 0;

                // Zero-allocation battle fast path when no popup is open and nothing is tracked
                if (popupChildren == 0 && !_popupDirty && _panelList.length == 0 && _invFrameList.length == 0 && _bankFrameList.length == 0) {
                    _lastPopupChildCount = 0;
                    _scanListFrames.length = 0;
                    if (_kbStage != null) cleanupKbNavHooks();
                    return;
                }

                // Scan mcPopup immediately whenever ANY descendant is added/removed (0-frame seamless!)
                // or on periodic 15-frame safety sync while a popup is open
                var didScanPopup:Boolean = _popupDirty || (popupChildren != _lastPopupChildCount) || ((_frameCounter % 15) == 0);
                _popupDirty = false;

                if (didScanPopup) {
                    _lastPopupChildCount = popupChildren;
                    _foundPanels.length = 0;
                    _foundInvFrames.length = 0;
                    _foundBankFrames.length = 0;
                    _scanListFrames.length = 0;
                    if (popupChildren > 0 && popup != null) {
                        try {
                            scanPopupTree(popup, 0);
                        } catch (eScan:*) {}
                    }

                    // Prune closed or detached preview panels
                    for (var i:int = _panelList.length - 1; i >= 0; i--) {
                        var st:Object = _panelList[i];
                        var pnl:DisplayObject = st.panel as DisplayObject;
                        if (pnl == null || pnl.stage == null || _foundPanels.indexOf(pnl) < 0) {
                            disposePanelState(st);
                            if (pnl != null) delete _panels[pnl];
                            _panelList.splice(i, 1);
                        }
                    }

                    // Prune closed or detached LPFFrameInvAQ frames
                    for (var ii:int = _invFrameList.length - 1; ii >= 0; ii--) {
                        var invSt:Object = _invFrameList[ii];
                        var invFrm:DisplayObject = invSt.frame as DisplayObject;
                        if (invFrm == null || invFrm.stage == null || _foundInvFrames.indexOf(invFrm) < 0) {
                            disposeInvState(invSt);
                            if (invFrm != null) delete _invFrames[invFrm];
                            _invFrameList.splice(ii, 1);
                        }
                    }

                    // Prune closed or detached LPFFrameBankAQ frames
                    for (var bi:int = _bankFrameList.length - 1; bi >= 0; bi--) {
                        var bSt:Object = _bankFrameList[bi];
                        var bFrm:DisplayObject = bSt.frame as DisplayObject;
                        if (bFrm == null || bFrm.stage == null || _foundBankFrames.indexOf(bFrm) < 0) {
                            disposeBankState(bSt);
                            if (bFrm != null) delete _bankFrames[bFrm];
                            _bankFrameList.splice(bi, 1);
                        }
                    }
                }

                // Update active preview panels
                if (_panelList.length > 0) {
                    if (_enabled && (didScanPopup || (_frameCounter - _lastOutfitSigFrame) >= 15 || _cachedOutfitSig.length == 0)) {
                        _cachedOutfitSig = buildPlayerOutfitSig();
                        _lastOutfitSigFrame = _frameCounter;
                    }
                    var outfitSig:String = _enabled ? _cachedOutfitSig : "";
                    for (var j:int = 0; j < _panelList.length; j++) {
                        updatePanelState(_panelList[j], outfitSig);
                    }
                }

                // Update Inventory tab + vertical Class filter rail right before render (0-frame glitch)
                for (var k:int = 0; k < _invFrameList.length; k++) {
                    updateInvState(_invFrameList[k]);
                }

                // Update Compact Dual-Independent Bank UI
                for (var bk:int = 0; bk < _bankFrameList.length; bk++) {
                    updateBankState(_bankFrameList[bk]);
                }

                // Update Potion/Elixir/Tonic/Scroll icons on visible pooled rows (at most ~12-16 rows, O(1) steady-state)
                syncAllListConsumableIcons();

                // Attach/detach safe Arrow & Space keyboard nav hooks only while a list frame is open
                syncKbNavHooks();
            } finally {
                _inPopupUpdate = false;
            }
        }

        private function syncFromCsStore():void {
            if (_store == null) return;
            if ("__grimCodexUiCsRev" in _store) {
                var csRev:int = int(_store["__grimCodexUiCsRev"]);
                if (csRev > 0 && csRev != _lastCsRev) {
                    _lastCsRev = csRev;
                    var nextVal:Boolean = parseBool(_store["__grimCodexUiPrevEnabled"]);
                    if (nextVal != _enabled) {
                        _enabled = nextVal;
                        saveLocalPref();
                        refreshAllButtonsAndPreviews();
                    }
                }
            }
        }

        private function setToggleEnabled(nextVal:Boolean):void {
            if (_enabled == nextVal) return;
            _enabled = nextVal;
            saveLocalPref();
            _asRev++;
            if (_store != null) {
                try {
                    _store["__grimCodexUiPrevEnabled"] = _enabled ? "1" : "0";
                    _store["__grimCodexUiAsRev"] = _asRev;
                } catch (e:*) {}
            }
            refreshAllButtonsAndPreviews();
        }

        private function refreshAllButtonsAndPreviews():void {
            _cachedOutfitSig = _enabled ? buildPlayerOutfitSig() : "";
            _lastOutfitSigFrame = _frameCounter;
            for (var i:int = 0; i < _panelList.length; i++) {
                var st:Object = _panelList[i];
                drawHangerButton(st.btn as Sprite, _enabled, Boolean(st.hover));
                st.lastRenderSig = "";
                st.lastCompactItem = null;
                updatePanelState(st, _cachedOutfitSig);
            }
        }

        private function scanPopupTree(container:DisplayObjectContainer, depth:int):void {
            if (container == null || depth > 5) return;
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var child:DisplayObject = container.getChildAt(i);
                if (child == null) continue;
                var clsName:String = getQualifiedClassName(child);
                if (clsName == "LPFFrameItemPreview" || clsName == "BankPreview") {
                    _foundPanels.push(child);
                    if (_panels[child] == null) {
                        var st:Object = createPanelState(child as MovieClip, clsName == "BankPreview");
                        _panels[child] = st;
                        _panelList.push(st);
                    }
                    continue;
                }
                if (clsName == "LPFFrameInvAQ") {
                    _foundInvFrames.push(child);
                    _scanListFrames.push(child);
                    if (_invFrames[child] == null) {
                        var invSt:Object = createInvState(child as MovieClip);
                        _invFrames[child] = invSt;
                        _invFrameList.push(invSt);
                    }
                    continue;
                }
                if (clsName == "LPFFrameBankAQ") {
                    _foundBankFrames.push(child);
                    _scanListFrames.push(child);
                    if (_bankFrames[child] == null) {
                        var bSt:Object = createBankState(child as MovieClip);
                        _bankFrames[child] = bSt;
                        _bankFrameList.push(bSt);
                    }
                    continue;
                }
                if (clsName == "LPFFrameShopAQ" || clsName == "LPFFrameMergeListAQ") {
                    _scanListFrames.push(child);
                    continue;
                }
                if (child is DisplayObjectContainer) {
                    scanPopupTree(child as DisplayObjectContainer, depth + 1);
                }
            }
        }

        // Named strong event handlers (prevents Ruffle GC from collecting weak closures!)
        private function onBtnClick(ev:MouseEvent):void {
            var btn:Sprite = ev.currentTarget as Sprite;
            var st:Object = (btn != null) ? _btnToState[btn] : null;
            if (st == null) return;
            ev.stopPropagation();
            try {
                if (_gameRoot != null && _gameRoot.mixer != null) {
                    _gameRoot.mixer.playSound("Click");
                }
            } catch (e0:*) {}
            setToggleEnabled(!_enabled);
            showButtonTooltip(st);
        }

        private function onBtnOver(ev:MouseEvent):void {
            var btn:Sprite = ev.currentTarget as Sprite;
            var st:Object = (btn != null) ? _btnToState[btn] : null;
            if (st == null) return;
            st.hover = true;
            drawHangerButton(btn, _enabled, true);
            showButtonTooltip(st);
        }

        private function onBtnOut(ev:MouseEvent):void {
            var btn:Sprite = ev.currentTarget as Sprite;
            var st:Object = (btn != null) ? _btnToState[btn] : null;
            if (st == null) return;
            st.hover = false;
            drawHangerButton(btn, _enabled, false);
            hideTooltip();
        }

        private function createPanelState(panel:MovieClip, isBank:Boolean):Object {
            var st:Object = {
                panel: panel,
                isBank: isBank,
                btn: null,
                btnParent: null,
                hover: false,
                overlay: null,
                outfitHolder: null,
                maskShape: null,
                avMC: null,
                petHolder: null,
                petLoader: null,
                petDoneFn: null,
                petErrFn: null,
                petLink: "",
                buildGen: 0,
                lastRenderSig: "",
                lastLoadState: "",
                settleFrames: 0,
                wantGround: false,
                wantHelm: false,
                wantCape: false,
                wantPet: false,
                previewSlot: "",
                isPreviewingPet: false,
                compactActive: false,
                lastCompactItem: null,
                origInfoHeight: 0,
                favBtn: null,
                bankCachedSig: "",
                bankCachedItem: null,
                boxW: isBank ? 256 : 284,
                boxH: isBank ? 234 : 200
            };

            try {
                var ti:TextField = panel["tInfo"] as TextField;
                if (ti != null) st.origInfoHeight = ti.height;
            } catch (eTi:*) {}

            // Create clothes-hanger toggle button with STRONG named listeners
            var btn:Sprite = new Sprite();
            btn.name = "__grimHangerBtn";
            btn.mouseEnabled = true;
            btn.mouseChildren = false;
            btn.buttonMode = true;
            btn.visible = false;
            drawHangerButton(btn, _enabled, false);

            _btnToState[btn] = st;
            btn.addEventListener(MouseEvent.CLICK, onBtnClick, false, 0, false);
            btn.addEventListener(MouseEvent.MOUSE_OVER, onBtnOver, false, 0, false);
            btn.addEventListener(MouseEvent.MOUSE_OUT, onBtnOut, false, 0, false);

            st.btn = btn;

            // BankPreview has mouseChildren=false set by LPFLayoutBank, so attach to panel.parent (same as AQW's FavButton!)
            var host:DisplayObjectContainer = isBank ? panel.parent : panel;
            if (host != null) {
                host.addChild(btn);
                st.btnParent = host;
            }

            // Create non-destructive overlay layer for custom avatar preview inside panel
            var overlay:Sprite = new Sprite();
            overlay.name = "__grimOutfitPreviewLayer";
            overlay.mouseEnabled = false;
            overlay.mouseChildren = false;
            overlay.visible = false;

            var holder:Sprite = new Sprite();
            holder.mouseEnabled = false;
            holder.mouseChildren = false;
            overlay.addChild(holder);

            var maskShape:Shape = new Shape();
            overlay.addChild(maskShape);
            holder.mask = maskShape;

            st.overlay = overlay;
            st.outfitHolder = holder;
            st.maskShape = maskShape;

            // Insert overlay right after mcPreview so tInfo, mcCoin, mcUpgrade, and side buttons stay ABOVE it
            try {
                var mcPrev:DisplayObject = panel["mcPreview"] as DisplayObject;
                if (mcPrev != null && mcPrev.parent == panel) {
                    var idx:int = panel.getChildIndex(mcPrev);
                    panel.addChildAt(overlay, idx + 1);
                } else {
                    panel.addChildAt(overlay, 1);
                }
            } catch (eAdd:*) {
                try { panel.addChild(overlay); } catch (eAdd2:*) {}
            }

            return st;
        }

        private function showButtonTooltip(st:Object):void {
            try {
                if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                    var txt:String = _enabled ? "Preview Set: ON" : "Preview Set: OFF";
                    _gameRoot.ui.ToolTip.openWith({"str": txt});
                }
            } catch (e:*) {}
        }

        private function hideTooltip():void {
            try {
                if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                    _gameRoot.ui.ToolTip.close();
                }
            } catch (e:*) {}
        }

        private function drawPlate(g:Graphics, size:Number, pad:Number, color:uint):void {
            var w:Number = size - pad * 2;
            var r:Number = w * 0.46;
            g.beginFill(color);
            g.drawRoundRect(pad, pad, w, w, r, r);
            g.endFill();
        }

        private function drawHangerButton(btn:Sprite, active:Boolean, hover:Boolean):void {
            if (btn == null) return;
            var g:Graphics = btn.graphics;
            var s:Number = BTN_SIZE;
            g.clear();

            // Always use AQW's native dark bevel plate (same as FavButton); only the hanger icon turns gold when ON
            drawPlate(g, s, 0, 0x000000);
            drawPlate(g, s, s * 0.07, 0x1D2022);
            drawPlate(g, s, s * 0.14, 0x0B0C0D);
            drawPlate(g, s, s * 0.21, 0x18191B);

            var iconColor:uint;
            var strokeW:Number;
            if (active) {
                iconColor = hover ? 0xFFE680 : 0xFFD24D;
                strokeW = 1.75;
            } else {
                iconColor = hover ? 0xFFFFFF : 0xDDDDDD;
                strokeW = 1.55;
            }

            var cx:Number = s * 0.5;
            g.lineStyle(strokeW, iconColor, 1.0, true, "normal", CapsStyle.ROUND, JointStyle.ROUND);

            // Top hook
            g.moveTo(cx - 2.1, 7.6);
            g.curveTo(cx - 2.1, 5.1, cx + 0.1, 5.1);
            g.curveTo(cx + 2.4, 5.1, cx + 2.3, 7.3);
            g.curveTo(cx + 2.2, 8.8, cx, 9.8);
            g.lineTo(cx, 11.4);

            // Triangular rounded hanger body
            g.moveTo(cx, 11.4);
            g.lineTo(cx + 6.4, 15.6);
            g.curveTo(cx + 7.5, 16.3, cx + 7.1, 17.3);
            g.curveTo(cx + 6.8, 18.0, cx + 5.6, 18.0);
            g.lineTo(cx - 5.6, 18.0);
            g.curveTo(cx - 6.8, 18.0, cx - 7.1, 17.3);
            g.curveTo(cx - 7.5, 16.3, cx - 6.4, 15.6);
            g.lineTo(cx, 11.4);
        }

        private function matchItemInList(list:Array, targetName:String, wantCoin:Boolean, wantUpg:Boolean):Object {
            if (list == null || targetName.length == 0) return null;
            var fallback:Object = null;
            for (var i:int = 0; i < list.length; i++) {
                var it:Object = list[i];
                if (it == null || it.sName == null) continue;
                if (String(it.sName) == targetName) {
                    var isCoin:Boolean = (int(it.bCoins) == 1);
                    var isUpg:Boolean = (!isCoin && int(it.bUpg) == 1);
                    if (isCoin == wantCoin && isUpg == wantUpg) {
                        return it;
                    }
                    if (fallback == null) fallback = it;
                }
            }
            return fallback;
        }

        private function findSelectedItem(st:Object):Object {
            var panel:MovieClip = st.panel as MovieClip;
            if (panel == null) return null;

            if (st.isBank) {
                if (!panel.visible) {
                    st.bankCachedSig = "";
                    st.bankCachedItem = null;
                    return null;
                }
                var bankLayout:Object = panel.parent;
                if (bankLayout == null) return null;

                // Extract line 1 (exact item sName) and line 2 (type/level) from BankPreview.tInfo
                var infoTxt:String = "";
                try {
                    if (panel["tInfo"] != null) infoTxt = String(panel["tInfo"].text);
                } catch (eT:*) {}

                var lines:Array = infoTxt.split("\r");
                var firstLine:String = (lines.length > 0) ? String(lines[0]) : "";
                if (firstLine.indexOf("\n") >= 0) {
                    lines = firstLine.split("\n");
                    firstLine = String(lines[0]);
                }
                var secondLine:String = (lines.length > 1) ? String(lines[1]) : "";

                // Fast-path: legacy LPFLayoutBank.iSel / bSel if populated
                var iSel:Object = ("iSel" in bankLayout) ? bankLayout.iSel : null;
                var bSel:Object = ("bSel" in bankLayout) ? bankLayout.bSel : null;
                if (bSel != null && bSel.sName != null && String(bSel.sName) == firstLine) {
                    return bSel;
                }
                if (iSel != null && iSel.sName != null && String(iSel.sName) == firstLine) {
                    return iSel;
                }

                if (firstLine.length == 0) return null;

                var wantCoin:Boolean = false;
                var wantUpg:Boolean = false;
                try { wantCoin = Boolean(panel["mcCoin"] && panel["mcCoin"].visible); } catch (eC1:*) {}
                try { wantUpg = Boolean(panel["mcUpgrade"] && panel["mcUpgrade"].visible); } catch (eC2:*) {}

                var bankSig:String = firstLine + "|" + secondLine + "|" + (wantCoin ? "1" : "0") + "|" + (wantUpg ? "1" : "0");
                if (bankSig == st.bankCachedSig && st.bankCachedItem != null) {
                    return st.bankCachedItem;
                }

                // Resolve from LPFFrameBankAQ's LPFLayoutBank itemsI / itemsB (and avatar lists as fallback)
                var resolved:Object = null;
                try {
                    if ("itemsI" in bankLayout && bankLayout.itemsI is Array) {
                        resolved = matchItemInList(bankLayout.itemsI as Array, firstLine, wantCoin, wantUpg);
                    }
                    if (resolved == null && "itemsB" in bankLayout && bankLayout.itemsB is Array) {
                        resolved = matchItemInList(bankLayout.itemsB as Array, firstLine, wantCoin, wantUpg);
                    }
                    if (resolved == null && _gameRoot != null && _gameRoot.world != null && _gameRoot.world.myAvatar != null) {
                        var myAv:Object = _gameRoot.world.myAvatar;
                        if (myAv.items is Array) resolved = matchItemInList(myAv.items as Array, firstLine, wantCoin, wantUpg);
                        if (resolved == null && myAv.bank is Array) resolved = matchItemInList(myAv.bank as Array, firstLine, wantCoin, wantUpg);
                        if (resolved == null && myAv.houseitems is Array) resolved = matchItemInList(myAv.houseitems as Array, firstLine, wantCoin, wantUpg);
                    }
                } catch (eLook:*) {}

                st.bankCachedSig = bankSig;
                st.bankCachedItem = resolved;
                return resolved;
            }

            var cur:DisplayObject = panel.parent;
            var hops:int = 0;
            while (cur != null && hops < 6) {
                if (("iSel" in cur) || ("eSel" in cur)) {
                    var lay:Object = cur;
                    var item:Object = null;
                    if ("eSel" in lay && lay.eSel != null) item = lay.eSel;
                    if ("iSel" in lay && lay.iSel != null) item = lay.iSel;
                    return item;
                }
                cur = cur.parent;
                hops++;
            }
            return null;
        }

        private function isOutfitPreviewable(item:Object):Boolean {
            if (item == null) return false;
            var sType:String = ("sType" in item && item.sType != null) ? String(item.sType).toLowerCase() : "";
            if (sType == "enhancement" || sType == "house" || sType == "wall item" || sType == "floor item") {
                return false;
            }
            var sES:String = ("sES" in item && item.sES != null) ? String(item.sES) : "";
            switch (sES) {
                case "Weapon":
                case "ar":
                case "co":
                case "he":
                case "ba":
                case "pe":
                case "mi":
                    return true;
                default:
                    return false;
            }
        }

        private function findChildByClassSubstr(container:DisplayObjectContainer, substr:String):DisplayObject {
            if (container == null) return null;
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = container.getChildAt(i);
                if (c != null && getQualifiedClassName(c).indexOf(substr) >= 0) {
                    return c;
                }
            }
            return null;
        }

        private function positionHangerButton(st:Object, item:Object):void {
            var btn:Sprite = st.btn as Sprite;
            var panel:MovieClip = st.panel as MovieClip;
            if (btn == null || panel == null) return;

            if (st.isBank) {
                var bpParent:DisplayObjectContainer = panel.parent;
                if (bpParent != null && btn.parent != bpParent) {
                    bpParent.addChild(btn);
                    st.btnParent = bpParent;
                }
                var showBankBtn:Boolean = panel.visible && item != null;
                btn.visible = showBankBtn;
                if (!showBankBtn) return;

                var bankFav:DisplayObject = st.favBtn as DisplayObject;
                if (bankFav == null || bankFav.parent != bpParent) {
                    bankFav = findChildByClassSubstr(bpParent, "FavButton");
                    st.favBtn = bankFav;
                }
                if (bankFav != null) {
                    btn.x = Math.round(bankFav.x);
                    btn.y = Math.round(bankFav.y - DEFAULT_PITCH);
                } else {
                    btn.x = Math.round(panel.x + st.boxW - BTN_SIZE - 6);
                    btn.y = Math.round(panel.y + st.boxH - BTN_SIZE - 6 - DEFAULT_PITCH);
                }
                if (bpParent != null && bpParent.getChildIndex(btn) < bpParent.numChildren - 1) {
                    bpParent.setChildIndex(btn, bpParent.numChildren - 1);
                }
                return;
            }

            var wikiBtn:DisplayObject = ("btnWiki" in panel) ? (panel["btnWiki"] as DisplayObject) : null;
            var showFrameBtn:Boolean = item != null && panel.visible && (wikiBtn == null || wikiBtn.visible);
            btn.visible = showFrameBtn;
            if (!showFrameBtn) return;

            var pitch:Number = DEFAULT_PITCH;
            try {
                var delBtn:DisplayObject = panel["btnDelete"] as DisplayObject;
                var mGenBtn:DisplayObject = panel["btnMGender"] as DisplayObject;
                if (delBtn != null && mGenBtn != null) {
                    var computed:Number = delBtn.y - mGenBtn.y;
                    if (computed >= 22 && computed <= 34) pitch = computed;
                }
            } catch (eP:*) {}

            var favBtn:DisplayObject = st.favBtn as DisplayObject;
            if (favBtn == null || favBtn.parent != panel) {
                favBtn = findChildByClassSubstr(panel, "FavButton");
                st.favBtn = favBtn;
            }
            if (favBtn != null && favBtn.visible) {
                btn.x = Math.round(favBtn.x);
                btn.y = Math.round(favBtn.y - pitch);
            } else if (wikiBtn != null && wikiBtn.visible) {
                btn.x = Math.round(wikiBtn.x);
                btn.y = Math.round(wikiBtn.y - pitch);
            }

            if (btn.parent == panel && panel.getChildIndex(btn) < panel.numChildren - 1) {
                panel.setChildIndex(btn, panel.numChildren - 1);
            }
        }

        private function applyCompactInfoText(st:Object, item:Object, compact:Boolean):void {
            var panel:MovieClip = st.panel as MovieClip;
            if (panel == null || !("tInfo" in panel)) return;
            var ti:TextField = panel["tInfo"] as TextField;
            if (ti == null) return;

            if (!compact) {
                if (st.compactActive) {
                    st.compactActive = false;
                    st.lastCompactItem = null;
                    if (item != null && _gameRoot != null) {
                        try {
                            var origHtml:String = _gameRoot.getItemInfoStringB(item);
                            ti.htmlText = origHtml;
                            if (st.isBank) {
                                measureBox(st);
                                ti.height = ti.textHeight + 4;
                                ti.y = int(Math.max(6, st.boxH - 8 - ti.textHeight));
                            } else {
                                if (st.origInfoHeight > 20) ti.height = st.origInfoHeight;
                                var delBtn:DisplayObject = panel["btnDelete"] as DisplayObject;
                                if (delBtn != null) {
                                    ti.y = (ti.textHeight >= 109.8)
                                        ? int(delBtn.y + delBtn.height - ti.height + 10)
                                        : int(delBtn.y + delBtn.height - ti.textHeight - 3);
                                }
                            }
                        } catch (eR:*) {}
                    }
                }
                return;
            }

            // Compact mode ON: strip description, keep only Name + Tag(s) pinned flush to bottom
            if (item == null || _gameRoot == null) return;
            try {
                // Fast-path: avoid rebuilding full HTML description string every frame when already compact
                var needsUpdate:Boolean = (!st.compactActive) || (st.lastCompactItem != item);
                if (!needsUpdate) {
                    var descSample:String = ("sDesc" in item && item.sDesc != null) ? String(item.sDesc) : "";
                    if (descSample.length >= 12) {
                        var probe:String = descSample.substring(0, 12);
                        if (ti.text.indexOf(probe) >= 0) needsUpdate = true;
                    } else if (ti.text.length > 90 && descSample.length > 0) {
                        needsUpdate = true;
                    }
                }

                if (needsUpdate) {
                    var fullHtml:String = _gameRoot.getItemInfoStringB(item);
                    var cutIdx:int = fullHtml.indexOf(DESC_MARKER_SQ);
                    if (cutIdx < 0) cutIdx = fullHtml.indexOf(DESC_MARKER_DQ);
                    var compactHtml:String = (cutIdx > 0) ? (fullHtml.substring(0, cutIdx) + "</b></font>") : fullHtml;
                    ti.htmlText = compactHtml;
                    st.compactActive = true;
                    st.lastCompactItem = item;
                }

                // Always keep pinned flush to bottom edge
                measureBox(st);
                var bottomY:Number;
                if (st.isBank) {
                    bottomY = st.boxH - 4;
                } else {
                    var delB:DisplayObject = panel["btnDelete"] as DisplayObject;
                    bottomY = (delB != null && delB.y > 100) ? (delB.y + delB.height + 2) : (st.boxH - 2);
                }
                var desiredH:Number = Math.ceil(ti.textHeight + 6);
                if (Math.abs(ti.height - desiredH) > 1) ti.height = desiredH;
                var desiredY:int = int(bottomY - ti.textHeight - 2);
                if (ti.y != desiredY) ti.y = desiredY;
            } catch (eC:*) {}
        }

        private function resolvePreviewGender(st:Object, myAv:Object):String {
            var baseGender:String = (myAv != null && myAv.objData != null && myAv.objData.strGender == "F") ? "F" : "M";
            if (!st.isBank) {
                try {
                    var panel:MovieClip = st.panel as MovieClip;
                    var btnM:DisplayObject = panel["btnMGender"] as DisplayObject;
                    var btnF:DisplayObject = panel["btnFGender"] as DisplayObject;
                    if ((btnM != null && btnM.visible) || (btnF != null && btnF.visible)) {
                        return (btnM != null && btnM.visible) ? "M" : "F";
                    }
                } catch (e:*) {}
            }
            return baseGender;
        }

        private function isGroundVisibleBySetting():Boolean {
            try {
                var lp:Object = _gameRoot.litePreference;
                if (lp != null && lp.data != null) {
                    if (Boolean(lp.data.bDisGround)) {
                        if (lp.data.dOptions != null && Boolean(lp.data.dOptions["groundSelf"])) {
                            return true;
                        }
                        return false;
                    }
                }
            } catch (e:*) {}
            return true;
        }

        private function isPetVisibleBySetting(myAv:Object):Boolean {
            try {
                if (_gameRoot != null && _gameRoot.world != null && ("doLoadPet" in _gameRoot.world)) {
                    return Boolean(_gameRoot.world.doLoadPet(myAv));
                }
            } catch (e:*) {}
            try {
                var lp:Object = _gameRoot.litePreference;
                if (lp != null && lp.data != null && Boolean(lp.data.bHidePets)) {
                    if (lp.data.dOptions != null && Boolean(lp.data.dOptions["petSelf"])) {
                        return true;
                    }
                    return false;
                }
            } catch (e2:*) {}
            return true;
        }

        private function buildPlayerOutfitSig():String {
            try {
                var myAv:Object = _gameRoot.world.myAvatar;
                if (myAv == null || myAv.objData == null) return "";
                var od:Object = myAv.objData;
                var dl:Object = myAv.dataLeaf;
                var eqp:Object = od.eqp;
                var parts:Array = [
                    String(od.strGender),
                    String(od.strHairName),
                    String(od.strHairFilename),
                    String(od.intColorHair),
                    String(od.intColorSkin),
                    String(od.intColorEye),
                    String(od.intColorBase),
                    String(od.intColorTrim),
                    String(od.intColorAccessory),
                    (dl != null && dl.showHelm) ? "H1" : "H0",
                    (dl != null && dl.showCloak) ? "C1" : "C0",
                    isGroundVisibleBySetting() ? "G1" : "G0",
                    isPetVisibleBySetting(myAv) ? "P1" : "P0"
                ];
                var slots:Array = ["Weapon", "he", "ba", "ar", "co", "pe", "mi"];
                for (var i:int = 0; i < slots.length; i++) {
                    var k:String = slots[i];
                    var it:Object = (eqp != null) ? eqp[k] : null;
                    if (it != null) {
                        parts.push(k + ":" + String(it.sFile) + ":" + String(it.sLink) + ":" + String(it.sType));
                    } else {
                        parts.push(k + ":-");
                    }
                }
                return parts.join("|");
            } catch (e:*) {}
            return "";
        }

        private function updatePanelState(st:Object, outfitSig:String):void {
            var panel:MovieClip = st.panel as MovieClip;
            if (panel == null) return;

            var item:Object = findSelectedItem(st);
            positionHangerButton(st, item);

            var mcPrev:DisplayObject = null;
            try { mcPrev = panel["mcPreview"] as DisplayObject; } catch (e0:*) {}

            var useOutfit:Boolean = _enabled && panel.visible && item != null && isOutfitPreviewable(item);
            applyCompactInfoText(st, item, useOutfit);

            if (!useOutfit) {
                var wasShowingOutfit:Boolean = (st.overlay != null && st.overlay.visible) || st.avMC != null || st.petLoader != null;
                if (st.avMC != null || st.petLoader != null) {
                    clearPreviewAvatar(st);
                }
                if (st.maskShape != null) {
                    (st.maskShape as Shape).graphics.clear();
                }
                if (st.overlay != null && st.overlay.visible) {
                    st.overlay.visible = false;
                }
                if (mcPrev != null && !mcPrev.visible) {
                    mcPrev.visible = true;
                }
                if (wasShowingOutfit) {
                    recenterNativePreview(st);
                }
                st.lastRenderSig = "";
                return;
            }

            if (mcPrev != null) {
                mcPrev.visible = false;
                try {
                    st.overlay.transform.colorTransform = mcPrev.transform.colorTransform;
                } catch (eCT:*) {}
            }
            st.overlay.visible = true;

            var myAv:Object = null;
            try { myAv = _gameRoot.world.myAvatar; } catch (eAv:*) {}
            if (myAv == null || myAv.objData == null) return;

            var gender:String = resolvePreviewGender(st, myAv);
            var itemKey:String = String(item.ItemID) + "|" + String(item.sES) + "|" + String(item.sFile) + "|" + String(item.sLink) + "|" + String(item.sType);
            var renderSig:String = itemKey + "||" + gender + "||" + outfitSig;

            if (renderSig != st.lastRenderSig) {
                st.lastRenderSig = renderSig;
                rebuildPreviewAvatar(st, myAv, item, gender);
            } else if (st.avMC != null) {
                maintainPreviewAvatar(st);
            }
        }

        private function recenterNativePreview(st:Object):void {
            // Only LPFFrameItemPreview centers via `this.width / 2`; BankPreview uses fixed `this.pw / 2`
            if (st.isBank) return;
            var panel:MovieClip = st.panel as MovieClip;
            if (panel == null) return;
            try {
                if (!("repositionPreview" in panel) || !("mcPreview" in panel)) return;
                var mcPrev:DisplayObjectContainer = panel["mcPreview"] as DisplayObjectContainer;
                if (mcPrev == null || mcPrev.numChildren == 0) return;
                for (var i:int = 0; i < mcPrev.numChildren; i++) {
                    var ch:MovieClip = mcPrev.getChildAt(i) as MovieClip;
                    if (ch == null) continue;
                    if (ch.name == "previewMCB") {
                        if (("mcChar" in ch) && ch["mcChar"] is MovieClip) {
                            panel["repositionPreview"](ch["mcChar"] as MovieClip);
                        }
                    } else {
                        panel["repositionPreview"](ch);
                    }
                }
            } catch (e:*) {}
        }

        private function clearPreviewAvatar(st:Object):void {
            st.buildGen++;
            if (st.petLoader != null) {
                try {
                    if (st.petDoneFn != null) st.petLoader.contentLoaderInfo.removeEventListener(Event.COMPLETE, st.petDoneFn);
                    if (st.petErrFn != null) {
                        st.petLoader.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, st.petErrFn);
                        st.petLoader.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, st.petErrFn);
                    }
                } catch (e0:*) {}
                try { st.petLoader.close(); } catch (e1:*) {}
                try { st.petLoader.unloadAndStop(true); } catch (e2:*) {}
                st.petLoader = null;
                st.petDoneFn = null;
                st.petErrFn = null;
            }
            if (st.petHolder != null) {
                while (st.petHolder.numChildren > 0) {
                    st.petHolder.removeChildAt(0);
                }
                if (st.petHolder.parent != null) st.petHolder.parent.removeChild(st.petHolder);
                st.petHolder = null;
            }
            if (st.avMC != null) {
                try {
                    if ("fClose" in st.avMC) st.avMC.fClose();
                } catch (e3:*) {}
                try {
                    if (st.avMC.parent != null) st.avMC.parent.removeChild(st.avMC);
                } catch (e4:*) {}
                st.avMC = null;
            }
            if (st.outfitHolder != null) {
                while (st.outfitHolder.numChildren > 0) {
                    st.outfitHolder.removeChildAt(0);
                }
            }
            st.settleFrames = 0;
            st.lastLoadState = "";
        }

        private function cloneSlot(src:Object):Object {
            if (src == null) return null;
            var o:Object = {};
            if ("sFile" in src) o.sFile = src.sFile;
            if ("sLink" in src) o.sLink = src.sLink;
            if ("sType" in src) o.sType = src.sType;
            if ("ItemID" in src) o.ItemID = src.ItemID;
            if ("sMeta" in src) o.sMeta = src.sMeta;
            return o;
        }

        private function rebuildPreviewAvatar(st:Object, myAv:Object, item:Object, gender:String):void {
            clearPreviewAvatar(st);
            var gen:int = st.buildGen;

            try {
                var world:Object = _gameRoot.world;
                var avCls:Class = world.getClass("Avatar") as Class;
                var avMcCls:Class = world.getClass("AvatarMC") as Class;
                if (avCls == null || avMcCls == null) return;

                var fakeAv:Object = new avCls(_gameRoot);
                fakeAv.isCharPage = true;
                fakeAv.isMyAvatar = false;
                fakeAv.pnm = myAv.pnm;
                fakeAv.objData = _gameRoot.copyObj(myAv.objData);

                var newEqp:Object = {};
                if (myAv.objData.eqp != null) {
                    var copySlots:Array = ["Weapon", "he", "ba", "ar", "co", "pe", "mi"];
                    for (var s:int = 0; s < copySlots.length; s++) {
                        var slotKey:String = copySlots[s];
                        if (myAv.objData.eqp[slotKey] != null) {
                            newEqp[slotKey] = cloneSlot(myAv.objData.eqp[slotKey]);
                        }
                    }
                }

                var baseShowHelm:Boolean = (myAv.dataLeaf != null) ? Boolean(myAv.dataLeaf.showHelm) : true;
                var baseShowCloak:Boolean = (myAv.dataLeaf != null) ? Boolean(myAv.dataLeaf.showCloak) : true;
                var baseShowGround:Boolean = isGroundVisibleBySetting();
                var baseShowPet:Boolean = isPetVisibleBySetting(myAv);

                var previewES:String = String(item.sES);
                var ov:Object = cloneSlot(item);

                var wantHelm:Boolean = baseShowHelm;
                var wantCape:Boolean = baseShowCloak;
                var wantGround:Boolean = baseShowGround && (newEqp["mi"] != null);
                var wantPet:Boolean = baseShowPet && (newEqp["pe"] != null);

                switch (previewES) {
                    case "ar":
                    case "co":
                        newEqp["co"] = ov;
                        delete newEqp["ar"];
                        break;
                    case "Weapon":
                        newEqp["Weapon"] = ov;
                        break;
                    case "he":
                        newEqp["he"] = ov;
                        wantHelm = true;
                        break;
                    case "ba":
                        newEqp["ba"] = ov;
                        wantCape = true;
                        break;
                    case "mi":
                        newEqp["mi"] = ov;
                        wantGround = true;
                        break;
                    case "pe":
                        newEqp["pe"] = ov;
                        wantPet = true;
                        break;
                }

                fakeAv.objData.eqp = newEqp;
                fakeAv.objData.strGender = gender;
                if (fakeAv.objData.strHairFilename != null) {
                    var hf:String = String(fakeAv.objData.strHairFilename);
                    if (gender == "F" && hf.indexOf("hair/M/") >= 0) {
                        fakeAv.objData.strHairFilename = hf.split("hair/M/").join("hair/F/");
                    } else if (gender == "M" && hf.indexOf("hair/F/") >= 0) {
                        fakeAv.objData.strHairFilename = hf.split("hair/F/").join("hair/M/");
                    }
                }

                fakeAv.dataLeaf = {};
                fakeAv.dataLeaf.showHelm = wantHelm;
                fakeAv.dataLeaf.showCloak = wantCape;

                var avMC:MovieClip = new avMcCls(false) as MovieClip;
                avMC.name = "grimOutfitPreviewMC";
                avMC.mouseEnabled = false;
                avMC.mouseChildren = false;
                avMC.world = world;
                avMC.pAV = fakeAv;
                fakeAv.pMC = avMC;
                avMC.strGender = gender;

                try { avMC.hideHPBar(); } catch (eH:*) {}
                try { avMC.pname.visible = false; } catch (e1:*) {}
                try { avMC.hpBar.visible = false; } catch (e2:*) {}
                try { avMC.bubble.visible = false; } catch (e3:*) {}
                try { avMC.ignore.visible = false; } catch (e4:*) {}
                try { avMC.shadow.visible = false; } catch (e5:*) {}
                try { avMC.cShadow.visible = false; } catch (e6:*) {}

                try {
                    var mcChar:Object = avMC.mcChar;
                    if (mcChar != null) {
                        var hideParts:Array = ["cape", "backhair", "robe", "backrobe"];
                        for (var h:int = 0; h < hideParts.length; h++) {
                            if (hideParts[h] in mcChar && mcChar[hideParts[h]] != null) {
                                mcChar[hideParts[h]].visible = false;
                            }
                        }
                        if (newEqp["Weapon"] == null) {
                            if ("weapon" in mcChar && mcChar.weapon != null) mcChar.weapon.visible = false;
                            if ("weaponOff" in mcChar && mcChar.weaponOff != null) mcChar.weaponOff.visible = false;
                        }
                        mcChar.filters = [PREVIEW_GLOW];
                    }
                } catch (eInit:*) {}

                var petHolder:Sprite = new Sprite();
                petHolder.mouseEnabled = false;
                petHolder.mouseChildren = false;
                st.outfitHolder.addChild(petHolder);
                st.petHolder = petHolder;

                st.outfitHolder.addChild(avMC);
                st.avMC = avMC;
                st.wantHelm = wantHelm;
                st.wantCape = wantCape;
                st.wantGround = wantGround;
                st.wantPet = wantPet;
                st.previewSlot = previewES;
                st.isPreviewingPet = (previewES == "pe");

                if (newEqp["co"] != null && newEqp["co"].sFile != null && String(newEqp["co"].sFile) != "none") {
                    avMC.loadArmor(String(newEqp["co"].sFile), String(newEqp["co"].sLink));
                } else if (newEqp["ar"] != null && newEqp["ar"].sFile != null && String(newEqp["ar"].sFile) != "none") {
                    avMC.loadClass(String(newEqp["ar"].sFile), String(newEqp["ar"].sLink));
                }

                if (!wantHelm || newEqp["he"] == null || newEqp["he"].sFile == null || String(newEqp["he"].sFile) == "none") {
                    try { avMC.loadHair(); } catch (eHair:*) {}
                }

                if (wantHelm && newEqp["he"] != null && newEqp["he"].sFile != null && String(newEqp["he"].sFile) != "none") {
                    avMC.loadHelm(String(newEqp["he"].sFile), String(newEqp["he"].sLink));
                }

                if (wantCape && newEqp["ba"] != null && newEqp["ba"].sFile != null && String(newEqp["ba"].sFile) != "none") {
                    avMC.loadCape(String(newEqp["ba"].sFile), String(newEqp["ba"].sLink));
                }

                if (newEqp["Weapon"] != null && newEqp["Weapon"].sFile != null && String(newEqp["Weapon"].sFile) != "none") {
                    avMC.loadWeapon(String(newEqp["Weapon"].sFile), String(newEqp["Weapon"].sLink));
                }

                if (wantGround && newEqp["mi"] != null && newEqp["mi"].sFile != null && String(newEqp["mi"].sFile) != "none") {
                    avMC.loadMisc(String(newEqp["mi"].sFile), String(newEqp["mi"].sLink));
                }

                if (wantPet && newEqp["pe"] != null && newEqp["pe"].sFile != null && String(newEqp["pe"].sFile) != "none") {
                    loadPreviewPet(st, String(newEqp["pe"].sFile), String(newEqp["pe"].sLink), gen);
                }

                st.settleFrames = 45;
                applyPreviewVisibility(st);
                layoutPreviewAvatar(st);
            } catch (err:*) {}
        }

        private function loadPreviewPet(st:Object, sFile:String, sLink:String, gen:int):void {
            if (sFile == null || sFile.length == 0 || sLink == null || sLink.length == 0) return;
            st.petLink = sLink;

            try {
                var existingCls:Class = _gameRoot.world.getClass(sLink) as Class;
                if (existingCls != null) {
                    attachPetInstance(st, existingCls, gen);
                    return;
                }
            } catch (eFast:*) {}

            try {
                var ldr:Loader = new Loader();
                st.petLoader = ldr;
                var url:String = _gameRoot.getFilePath() + sFile;
                try {
                    if ("vswf" in _gameRoot) url = _gameRoot.vswf(url);
                } catch (eV:*) {}

                var onDone:Function = function(ev:Event):void {
                    try {
                        ldr.contentLoaderInfo.removeEventListener(Event.COMPLETE, onDone);
                        ldr.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, onErr);
                        ldr.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr);
                    } catch (eR:*) {}
                    if (st.buildGen != gen || st.petHolder == null) return;
                    var cls:Class = null;
                    try {
                        if (ldr.contentLoaderInfo != null && ldr.contentLoaderInfo.applicationDomain != null && ldr.contentLoaderInfo.applicationDomain.hasDefinition(sLink)) {
                            cls = ldr.contentLoaderInfo.applicationDomain.getDefinition(sLink) as Class;
                        }
                    } catch (eD:*) {}
                    if (cls == null) {
                        try { cls = _gameRoot.world.getClass(sLink) as Class; } catch (eW:*) {}
                    }
                    if (cls != null) {
                        attachPetInstance(st, cls, gen);
                    } else if (ldr.content != null) {
                        attachPetDisplay(st, ldr.content, gen);
                    }
                };
                var onErr:Function = function(ev:Event):void {
                    try {
                        ldr.contentLoaderInfo.removeEventListener(Event.COMPLETE, onDone);
                        ldr.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, onErr);
                        ldr.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr);
                    } catch (eR2:*) {}
                };
                // Hold strong references on st until disposed so GC never drops pet load callbacks
                st.petDoneFn = onDone;
                st.petErrFn = onErr;
                ldr.contentLoaderInfo.addEventListener(Event.COMPLETE, onDone, false, 0, false);
                ldr.contentLoaderInfo.addEventListener(IOErrorEvent.IO_ERROR, onErr, false, 0, false);
                ldr.contentLoaderInfo.addEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr, false, 0, false);

                var ctx:LoaderContext = new LoaderContext(false, new ApplicationDomain(ApplicationDomain.currentDomain));
                ldr.load(new URLRequest(url), ctx);
            } catch (eL:*) {}
        }

        private function attachPetInstance(st:Object, cls:Class, gen:int):void {
            if (st.buildGen != gen || st.petHolder == null) return;
            try {
                var mc:DisplayObject = new cls() as DisplayObject;
                if (mc != null) {
                    attachPetDisplay(st, mc, gen);
                }
            } catch (e:*) {}
        }

        private function attachPetDisplay(st:Object, disp:DisplayObject, gen:int):void {
            if (st.buildGen != gen || st.petHolder == null) return;
            try {
                while (st.petHolder.numChildren > 0) {
                    st.petHolder.removeChildAt(0);
                }
                disp.filters = [PREVIEW_GLOW];
                st.petHolder.addChild(disp);

                // Normalize pet size once and face RIGHT, positioned neatly behind right-facing character
                var b:Rectangle = disp.getBounds(st.petHolder);
                var targetH:Number = st.isPreviewingPet ? 62 : 42;
                var sc:Number = 1.0;
                if (b.height > 1) {
                    sc = targetH / b.height;
                    if (sc > 1.35) sc = 1.35;
                    if (sc < 0.25) sc = 0.25;
                }
                disp.scaleX = sc;
                disp.scaleY = sc;

                var b2:Rectangle = disp.getBounds(st.petHolder);
                // Place pet to the left (behind) of character's feet in character-local units
                disp.x -= (b2.right + (st.isPreviewingPet ? 24 : 28));
                disp.y -= (b2.bottom + 2);

                layoutPreviewAvatar(st);
            } catch (e:*) {}
        }

        private function maintainPreviewAvatar(st:Object):void {
            applyPreviewVisibility(st);
            // Fixed-scale layout never shrinks or jitters on animated items; only ensure transform stays locked
            var avMC:MovieClip = st.avMC as MovieClip;
            if (avMC != null && st.settleFrames > 0) {
                st.settleFrames--;
                if (st.settleFrames == 0) {
                    layoutPreviewAvatar(st);
                }
            }
        }

        private function applyPreviewVisibility(st:Object):void {
            var avMC:MovieClip = st.avMC as MovieClip;
            if (avMC == null) return;
            try {
                avMC.visible = true;
                if (avMC.mcChar != null) {
                    avMC.mcChar.visible = true;
                    if (avMC.mcChar.cape != null) {
                        if (!st.wantCape) avMC.mcChar.cape.visible = false;
                    }
                    if (avMC.mcChar.head != null) {
                        if (!st.wantHelm) {
                            if (avMC.mcChar.head.helm != null) avMC.mcChar.head.helm.visible = false;
                            if (avMC.mcChar.head.hair != null) avMC.mcChar.head.hair.visible = true;
                        } else if (avMC.mcChar.head.helm != null && avMC.mcChar.head.helm.numChildren > 0) {
                            avMC.mcChar.head.helm.visible = true;
                            if (avMC.mcChar.head.hair != null) avMC.mcChar.head.hair.visible = false;
                        }
                    }
                }
                if (avMC.pname != null) avMC.pname.visible = false;
                if (avMC.hpBar != null) avMC.hpBar.visible = false;
                if (avMC.bubble != null) avMC.bubble.visible = false;
                if (avMC.ignore != null) avMC.ignore.visible = false;
                if (avMC.shadow != null) avMC.shadow.visible = false;
                if (avMC.cShadow != null) {
                    if (st.wantGround && avMC.cShadow.numChildren > 0) {
                        avMC.cShadow.visible = true;
                        avMC.cShadow.mouseEnabled = false;
                        avMC.cShadow.mouseChildren = false;
                    } else {
                        avMC.cShadow.visible = false;
                    }
                }
            } catch (e:*) {}
        }

        private function measureBox(st:Object):void {
            var panel:MovieClip = st.panel as MovieClip;
            if (panel == null) return;
            if (st.isBank) {
                try {
                    var bg:DisplayObject = panel.getChildAt(0);
                    if (bg != null && bg.width > 120 && bg.height > 120) {
                        st.boxW = bg.width;
                        st.boxH = bg.height;
                    }
                } catch (eB:*) {}
            } else {
                st.boxW = 282;
                st.boxH = 196;
                try {
                    var wiki:DisplayObject = panel["btnWiki"] as DisplayObject;
                    if (wiki != null && wiki.x > 180) {
                        st.boxW = Math.max(270, Math.round(wiki.x + BTN_SIZE + 8));
                    }
                    var del:DisplayObject = panel["btnDelete"] as DisplayObject;
                    if (del != null && del.y > 120) {
                        st.boxH = Math.max(190, Math.round(del.y + del.height + 4));
                    }
                } catch (eF:*) {}
            }
        }

        // Fixed-scale heroic layout anchored to AvatarMC's skeleton feet pivot (0, 0).
        // Never uses dynamic animated getBounds() for scaling, so animated weapons/capes/auras NEVER shrink or drift!
        private function layoutPreviewAvatar(st:Object):void {
            var holder:Sprite = st.outfitHolder as Sprite;
            var avMC:MovieClip = st.avMC as MovieClip;
            var panel:MovieClip = st.panel as MovieClip;
            if (holder == null || avMC == null || panel == null) return;

            measureBox(st);
            var bw:Number = st.boxW;
            var bh:Number = st.boxH;

            // Update clean clip mask matching the preview backdrop
            if (st.maskShape != null) {
                var mg:Graphics = (st.maskShape as Shape).graphics;
                mg.clear();
                mg.beginFill(0x000000);
                if (st.isBank) {
                    mg.drawRoundRect(2, 2, bw - 4, bh - 4, 8, 8);
                } else {
                    mg.drawRect(-4, -4, bw + 6, bh + 4);
                }
                mg.endFill();
            }

            // Large, rock-solid fixed scale (AVATAR_H ~ 115-120px at scale 1.0 -> ~190-205px at 1.65-1.75)
            var scale:Number;
            var anchorX:Number;
            var anchorY:Number;

            if (st.isBank) {
                if (st.isPreviewingPet) {
                    scale = 1.36;
                    anchorX = bw * 0.56;
                    anchorY = bh - 20;
                } else if (st.wantGround) {
                    scale = 1.48;
                    anchorX = bw * 0.45;
                    anchorY = bh - 26;
                } else {
                    scale = 1.58;
                    anchorX = bw * 0.45;
                    anchorY = bh - 16;
                }
            } else {
                if (st.isPreviewingPet) {
                    scale = 1.28;
                    anchorX = bw * 0.56;
                    anchorY = bh - 16;
                } else if (st.wantGround) {
                    scale = 1.38;
                    anchorX = bw * 0.44;
                    anchorY = bh - 22;
                } else {
                    scale = 1.48;
                    anchorX = bw * 0.44;
                    anchorY = bh - 14;
                }
            }

            holder.scaleX = scale;
            holder.scaleY = scale;
            holder.x = Math.round(anchorX);
            holder.y = Math.round(anchorY);

            // Face RIGHT (positive X scale)
            avMC.scaleX = 1.0;
            avMC.scaleY = 1.0;
            avMC.x = 0;
            avMC.y = 0;

            if (st.petHolder != null) {
                st.petHolder.scaleX = 1.0;
                st.petHolder.scaleY = 1.0;
                st.petHolder.x = 0;
                st.petHolder.y = 0;
            }
        }

        private function disposePanelState(st:Object):void {
            if (st == null) return;
            applyCompactInfoText(st, null, false);
            clearPreviewAvatar(st);
            try {
                var panel:MovieClip = st.panel as MovieClip;
                if (panel != null && ("mcPreview" in panel) && panel["mcPreview"] != null) {
                    panel["mcPreview"].visible = true;
                }
            } catch (e0:*) {}
            try {
                var btn:Sprite = st.btn as Sprite;
                if (btn != null) {
                    btn.removeEventListener(MouseEvent.CLICK, onBtnClick);
                    btn.removeEventListener(MouseEvent.MOUSE_OVER, onBtnOver);
                    btn.removeEventListener(MouseEvent.MOUSE_OUT, onBtnOut);
                    delete _btnToState[btn];
                    if (btn.parent != null) btn.parent.removeChild(btn);
                }
            } catch (e1:*) {}
            try {
                if (st.overlay != null && st.overlay.parent != null) {
                    st.overlay.parent.removeChild(st.overlay);
                }
            } catch (e2:*) {}
            st.btn = null;
            st.overlay = null;
            st.outfitHolder = null;
            st.maskShape = null;
            st.panel = null;
        }

        private function cleanupAllPanels():void {
            cleanupKbNavHooks();
            for (var i:int = _panelList.length - 1; i >= 0; i--) {
                var st:Object = _panelList[i];
                if (st.panel != null) delete _panels[st.panel];
                disposePanelState(st);
            }
            _panelList.length = 0;
            for (var j:int = _invFrameList.length - 1; j >= 0; j--) {
                var invSt:Object = _invFrameList[j];
                if (invSt.frame != null) delete _invFrames[invSt.frame];
                disposeInvState(invSt);
            }
            _invFrameList.length = 0;
            for (var b:int = _bankFrameList.length - 1; b >= 0; b--) {
                var bSt:Object = _bankFrameList[b];
                if (bSt.frame != null) delete _bankFrames[bSt.frame];
                disposeBankState(bSt);
            }
            _bankFrameList.length = 0;
            _bankTransferQueue.length = 0;
            _bankPendingSwap = null;
        }

        // =========================================================================
        // FEATURE 1: Real Icons for Potion / Elixir / Tonic / Scroll in List Rows
        // =========================================================================

        private function isConsumableItem(it:Object):Boolean {
            if (it == null || it.sLink == null) return false;
            var lk:String = String(it.sLink).toLowerCase();
            return lk == "potion" || lk == "elixir" || lk == "tonic" || lk == "scroll";
        }

        private function getIconClassCached(linkage:String):Class {
            if (linkage == null || linkage.length == 0) return null;
            if (linkage in _iconClsCache) {
                return _iconClsCache[linkage] as Class;
            }
            var cls:Class = null;
            var worldReady:Boolean = (_gameRoot != null && _gameRoot.world != null);
            if (worldReady) {
                try {
                    cls = _gameRoot.world.getClass(linkage) as Class;
                } catch (e1:*) {}
            }
            if (cls == null) {
                try {
                    var dom:ApplicationDomain = ApplicationDomain.currentDomain;
                    while (dom != null) {
                        if (dom.hasDefinition(linkage)) {
                            cls = dom.getDefinition(linkage) as Class;
                            break;
                        }
                        dom = dom.parentDomain;
                    }
                } catch (e2:*) {}
            }
            if (cls != null || worldReady) {
                _iconClsCache[linkage] = cls;
            }
            return cls;
        }

        private function collectConsumablesFromArray(arr:Array):void {
            if (arr == null) return;
            for (var i:int = 0; i < arr.length; i++) {
                var it:Object = arr[i];
                if (it == null || it.sName == null || !isConsumableItem(it)) continue;
                var sf:String = (it.sFile != null) ? String(it.sFile) : "";
                if (sf.length == 0 || sf == "none" || sf == "iibag") continue;
                var cls:Class = getIconClassCached(sf);
                if (cls == null) continue;
                var nm:String = String(it.sName);
                if (!(nm in _consumableByName)) {
                    _consumableByName[nm] = sf;
                    _consumableNames.push(nm);
                }
            }
        }

        private function refreshConsumableMapIfNeeded():void {
            try {
                var world:Object = (_gameRoot != null) ? _gameRoot.world : null;
                if (world == null) return;
                var myAv:Object = world.myAvatar;
                var invArr:Array = (myAv != null && myAv.items is Array) ? (myAv.items as Array) : null;
                var bankArr:Array = (myAv != null && myAv.bank is Array) ? (myAv.bank as Array) : null;
                var shopInfo:Object = world.shopinfo;
                var shopArr:Array = (shopInfo != null && shopInfo.items is Array) ? (shopInfo.items as Array) : null;
                var shopId:String = (shopInfo != null && shopInfo.ShopID != null) ? String(shopInfo.ShopID) : "0";

                var sig:String = (invArr != null ? invArr.length : 0)
                    + "|" + (bankArr != null ? bankArr.length : 0)
                    + "|" + shopId
                    + "|" + (shopArr != null ? shopArr.length : 0);
                if (sig == _lastConsumableSig) return;

                _lastConsumableSig = sig;
                _consumableByName = {};
                _consumableNames.length = 0;
                collectConsumablesFromArray(invArr);
                collectConsumablesFromArray(bankArr);
                collectConsumablesFromArray(shopArr);
            } catch (e:*) {}
        }

        private function lookupConsumableFile(rawRowText:String):String {
            if (rawRowText == null || rawRowText.length == 0) return null;
            // Strip trailing stack suffix like " x299"
            var clean:String = rawRowText;
            var xIdx:int = clean.lastIndexOf(" x");
            if (xIdx > 0 && xIdx + 2 < clean.length) {
                var afterX:String = clean.substring(xIdx + 2);
                var allDigits:Boolean = true;
                for (var d:int = 0; d < afterX.length; d++) {
                    var ch:int = afterX.charCodeAt(d);
                    if (ch < 48 || ch > 57) {
                        allDigits = false;
                        break;
                    }
                }
                if (allDigits) {
                    clean = clean.substring(0, xIdx);
                }
            }

            if (clean in _consumableByName) {
                return String(_consumableByName[clean]);
            }

            // Handle ellipsized long names ("Potent Destruction Eli...")
            var len:int = clean.length;
            if (len > 4 && clean.substring(len - 3) == "...") {
                var prefix:String = clean.substring(0, len - 3);
                for (var i:int = 0; i < _consumableNames.length; i++) {
                    var cand:String = String(_consumableNames[i]);
                    if (cand.indexOf(prefix) == 0) {
                        return String(_consumableByName[cand]);
                    }
                }
            }
            return null;
        }

        private function syncAllListConsumableIcons():void {
            if (_scanListFrames.length == 0) return;
            refreshConsumableMapIfNeeded();
            if (_consumableNames.length == 0) return;
            for (var m:int = 0; m < _scanListFrames.length; m++) {
                updateListFrameConsumableIcons(_scanListFrames[m] as DisplayObjectContainer);
            }
        }

        private function syncConsumableIconsForFrame(frame:DisplayObjectContainer):void {
            if (frame == null) return;
            refreshConsumableMapIfNeeded();
            if (_consumableNames.length == 0) return;
            updateListFrameConsumableIcons(frame);
        }

        private function updateListFrameConsumableIcons(frame:DisplayObjectContainer):void {
            if (frame == null || !frame.visible) return;
            scanRowsInContainer(frame, 0);
        }

        private function scanRowsInContainer(container:DisplayObjectContainer, depth:int):void {
            if (container == null || !container.visible || depth > 3) return;
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = container.getChildAt(i);
                if (c == null || !c.visible || !(c is DisplayObjectContainer)) continue;
                var doc:DisplayObjectContainer = c as DisplayObjectContainer;
                if (_rowIconState[doc] != null || getQualifiedClassName(doc) == "LPFElementInvAQRow") {
                    syncConsumableIconOnRow(doc);
                    continue;
                }
                if (depth < 3) {
                    scanRowsInContainer(doc, depth + 1);
                }
            }
        }

        private function syncConsumableIconOnRow(row:DisplayObjectContainer):void {
            if (row == null) return;
            var rSt:Object = _rowIconState[row];
            var tfName:TextField = null;
            var iconHolder:Sprite = null;

            if (rSt != null) {
                tfName = rSt.tfName as TextField;
                iconHolder = rSt.iconHolder as Sprite;
            }
            if (tfName == null || iconHolder == null || tfName.parent != row || iconHolder.parent != row) {
                var rc:int = row.numChildren;
                for (var i:int = 1; i < rc; i++) {
                    var child:DisplayObject = row.getChildAt(i);
                    if (child is TextField && Math.round(child.x) == 38) {
                        tfName = child as TextField;
                        iconHolder = row.getChildAt(i - 1) as Sprite;
                        break;
                    }
                }
                if (tfName == null || iconHolder == null) return;
                rSt = {
                    tfName: tfName,
                    iconHolder: iconHolder,
                    lastText: "",
                    lastFile: "",
                    customIcon: null
                };
                _rowIconState[row] = rSt;
            }

            var rawText:String = tfName.text;
            var existingCustom:DisplayObject = rSt.customIcon as DisplayObject;
            var customAttached:Boolean = (existingCustom != null && existingCustom.parent == iconHolder);
            if (rawText == rSt.lastText && (rSt.lastFile == "" || customAttached)) {
                return;
            }

            var sFile:String = lookupConsumableFile(rawText);
            rSt.lastText = rawText;

            if (sFile == null) {
                // Non-consumable row (or recycled from consumable -> regular item): restore AQW's native icon!
                if (existingCustom != null) {
                    try {
                        if (existingCustom.parent != null) existingCustom.parent.removeChild(existingCustom);
                    } catch (eRm:*) {}
                    rSt.customIcon = null;
                }
                for (var u:int = 0; u < iconHolder.numChildren; u++) {
                    iconHolder.getChildAt(u).visible = true;
                }
                rSt.lastFile = "";
                return;
            }

            if (sFile == rSt.lastFile && customAttached) {
                return;
            }

            // Swap to consumable's real vector icon (non-destructively hiding AQW's iibag child)
            if (existingCustom != null) {
                try {
                    if (existingCustom.parent != null) existingCustom.parent.removeChild(existingCustom);
                } catch (eRm2:*) {}
                rSt.customIcon = null;
            }

            var cls:Class = getIconClassCached(sFile);
            if (cls == null) {
                for (var u2:int = 0; u2 < iconHolder.numChildren; u2++) {
                    iconHolder.getChildAt(u2).visible = true;
                }
                rSt.lastFile = "";
                return;
            }

            try {
                for (var h:int = 0; h < iconHolder.numChildren; h++) {
                    iconHolder.getChildAt(h).visible = false;
                }
                var iconDisp:DisplayObject = new cls() as DisplayObject;
                if (iconDisp != null) {
                    iconDisp.name = "__grimConsIcon";
                    iconHolder.addChild(iconDisp);
                    var b:Rectangle = iconDisp.getBounds(iconHolder);
                    if (b.width > 0 && b.height > 0) {
                        var sc:Number = Math.min(23 / b.width, 19 / b.height);
                        iconDisp.scaleX = sc;
                        iconDisp.scaleY = sc;
                        var b2:Rectangle = iconDisp.getBounds(iconHolder);
                        iconDisp.x += (18 - (b2.x + b2.width * 0.5));
                        iconDisp.y += (15 - (b2.y + b2.height * 0.5));
                    }
                    rSt.customIcon = iconDisp;
                    rSt.lastFile = sFile;
                }
            } catch (eIcon:*) {
                for (var u3:int = 0; u3 < iconHolder.numChildren; u3++) {
                    iconHolder.getChildAt(u3).visible = true;
                }
                rSt.customIcon = null;
                rSt.lastFile = "";
            }
        }

        // =========================================================================
        // FEATURE 2: Hide Top "Class" Tab & Add Vertical Class Filter Above Armor
        // =========================================================================

        private function createInvState(frame:MovieClip):Object {
            var invSt:Object = {
                frame: frame,
                tabClip: null,
                tabs: null,
                btnQ: null,
                btnE: null,
                subStrip: null,
                nativeListArea: null,
                tfSearch: null,
                classFilterActive: false,
                armorFromAll: false,
                armorSubSet: null,
                potionSubActive: false,
                potionSubSet: null,
                activeSubIdx: 0,
                customListMode: "",
                suppressHooks: false,
                lastVisibleTab: 0,
                allSubEnabled: [true, true, true, true, true, true, true, true, true, true, true],
                cachedClassCount: 0,
                lastInvStatsSig: "",
                lastClassDrawSig: "",
                classBtns: new Dictionary(false),
                hookedSubSets: new Dictionary(false),
                hookedSubBtns: [],
                keyStage: null,
                multiBtn: null,
                multiBtnTf: null,
                multiMode: false,
                multiOrder: [],
                multiBtnSig: "",
                potionListArea: null,
                potionListHolder: null,
                potionSbTrack: null,
                potionSbThumb: null,
                potionTfEmpty: null,
                potionView: [],
                potionActiveRows: {},
                potionRowPool: [],
                potionScrollY: 0,
                potionScrollRect: new Rectangle(0, 0, 322, POTION_LIST_H),
                potionRowW: 322,
                potionListW: 334,
                potionThumbH: 0,
                potionDragOff: 0,
                potionDragStage: null,
                potionWheelStage: null,
                potionSelItem: null,
                lastPotionViewSig: "",
                lastPotionCheckFrame: -999,
                lastPotionSearchQ: "",
                lastPotionInvLen: -1,
                lastPotionFavVer: -1,
                tmpPotionView: [],
                tmpRelKeys: [],
                tmpSigParts: [],
                hookedPreviewBtns: [],
                multiPreviewActive: false
            };

            locateInvParts(invSt);
            bindInvControls(invSt);
            return invSt;
        }

        private function locateInvParts(invSt:Object):void {
            var frame:MovieClip = invSt.frame as MovieClip;
            if (frame == null) return;
            var n:int = frame.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = frame.getChildAt(i);
                if (!(c is Sprite)) continue;
                var sp:Sprite = c as Sprite;
                if (sp.name != null && sp.name.indexOf("__grim") == 0) continue;
                var rx:int = Math.round(sp.x);
                var ry:int = Math.round(sp.y);

                if (invSt.tabClip == null && sp.numChildren >= 5 && sp.getChildByName("5") == null) {
                    var t0:DisplayObject = sp.getChildByName("0");
                    var t1:DisplayObject = sp.getChildByName("1");
                    var t2:DisplayObject = sp.getChildByName("2");
                    var t3:DisplayObject = sp.getChildByName("3");
                    var t4:DisplayObject = sp.getChildByName("4");
                    if (t0 != null && t1 != null && t2 != null && t3 != null && t4 != null) {
                        invSt.tabClip = sp;
                        invSt.tabs = [
                            t0 as Sprite,
                            t1 as Sprite,
                            t2 as Sprite,
                            t3 as Sprite,
                            t4 as Sprite
                        ];
                    }
                } else if (invSt.btnQ == null && rx == 14 && ry == 71 && sp.numChildren == 1) {
                    invSt.btnQ = sp;
                } else if (invSt.btnE == null && rx > 200 && ry == 71 && sp.numChildren == 1) {
                    invSt.btnE = sp;
                } else if (invSt.subStrip == null && rx == 14 && ry == 100) {
                    invSt.subStrip = sp;
                } else if (invSt.nativeListArea == null && rx == 50 && ry == 100) {
                    invSt.nativeListArea = sp;
                } else if (invSt.tfSearch == null && rx == 14 && ry == 40) {
                    for (var s:int = 0; s < sp.numChildren; s++) {
                        var sc:DisplayObject = sp.getChildAt(s);
                        if (sc is TextField && TextField(sc).type == TextFieldType.INPUT) {
                            invSt.tfSearch = sc as TextField;
                            break;
                        }
                    }
                }
            }
        }

        private function bindInvControls(invSt:Object):void {
            var tabs:Array = invSt.tabs as Array;
            if (tabs != null) {
                for (var i:int = 0; i < tabs.length; i++) {
                    var tb:Sprite = tabs[i] as Sprite;
                    if (tb != null && i != 2) {
                        _invUiMap[tb] = { kind: "tab", invSt: invSt, idx: i };
                        tb.addEventListener(MouseEvent.CLICK, onInvTopTabClick, false, 10, false);
                    }
                }
            }
            if (invSt.btnQ != null) {
                _invUiMap[invSt.btnQ] = { kind: "qe", invSt: invSt, dir: -1 };
                (invSt.btnQ as Sprite).addEventListener(MouseEvent.CLICK, onInvQEClick, false, 10, false);
            }
            if (invSt.btnE != null) {
                _invUiMap[invSt.btnE] = { kind: "qe", invSt: invSt, dir: 1 };
                (invSt.btnE as Sprite).addEventListener(MouseEvent.CLICK, onInvQEClick, false, 10, false);
            }
            var frm:DisplayObject = invSt.frame as DisplayObject;
            if (frm != null) {
                _invUiMap[frm] = { kind: "frame", invSt: invSt };
                frm.addEventListener(MouseEvent.CLICK, onInvFramePostClick, false, -100, false);
                if (frm.stage != null && invSt.keyStage == null) {
                    invSt.keyStage = frm.stage;
                    frm.stage.addEventListener(KeyboardEvent.KEY_DOWN, onInvStageKeyDown, true, 200, false);
                    frm.stage.addEventListener(KeyboardEvent.KEY_DOWN, onInvStageKeyDown, false, 200, false);
                }
            }
        }

        private function isTabLabelWhite(tb:Sprite):Boolean {
            if (tb == null || tb.numChildren == 0) return false;
            var tf:TextField = tb.getChildAt(0) as TextField;
            if (tf == null || tf.length == 0) return false;
            var fmt:TextFormat = tf.getTextFormat(0, 1);
            return fmt != null && uint(fmt.color) == 0xFFFFFF;
        }

        private function detectNativeTabIdx(invSt:Object):int {
            var tabs:Array = invSt.tabs as Array;
            if (tabs == null) return 0;
            // Check hidden tab2 FIRST because we never repaint tab2 (immune to visual tab0 highlight!)
            if (isTabLabelWhite(tabs[2] as Sprite)) return 2;
            // When armorFromAll is active, tab0 is visually painted white while AQW is actually on tab1
            if (invSt.armorFromAll) {
                if (isTabLabelWhite(tabs[3] as Sprite)) return 3;
                if (isTabLabelWhite(tabs[4] as Sprite)) return 4;
                if (invSt.armorSubSet != null && getVisibleSubSet(invSt) == invSt.armorSubSet) return 1;
            }
            for (var i:int = 0; i < tabs.length; i++) {
                if (i == 2) continue;
                if (isTabLabelWhite(tabs[i] as Sprite)) return i;
            }
            return 0;
        }

        private function getLogicalVisibleTab(invSt:Object, nativeTab:int):int {
            if (invSt.classFilterActive || invSt.armorFromAll) return 0;
            if (nativeTab == 2) return 0;
            return nativeTab;
        }

        private function clickNativeTab(invSt:Object, idx:int):void {
            var tabs:Array = invSt.tabs as Array;
            if (tabs == null || idx < 0 || idx >= tabs.length) return;
            var tb:Sprite = tabs[idx] as Sprite;
            if (tb == null) return;
            var prev:Boolean = invSt.suppressHooks;
            invSt.suppressHooks = true;
            try {
                tb.dispatchEvent(new MouseEvent(MouseEvent.CLICK, true, false));
            } catch (e:*) {}
            invSt.suppressHooks = prev;
        }

        private function clickActiveSubBtn(invSt:Object, subIdx:int):void {
            var subSet:Sprite = getVisibleSubSet(invSt);
            if (subSet == null) return;
            var sb:Sprite = subSet.getChildByName(String(subIdx)) as Sprite;
            if (sb == null) return;
            var prev:Boolean = invSt.suppressHooks;
            invSt.suppressHooks = true;
            try {
                sb.dispatchEvent(new MouseEvent(MouseEvent.CLICK, true, false));
            } catch (e:*) {}
            invSt.suppressHooks = prev;
        }

        private function getVisibleSubSet(invSt:Object):Sprite {
            var strip:Sprite = invSt.subStrip as Sprite;
            if (strip == null) return null;
            for (var i:int = 0; i < strip.numChildren; i++) {
                var c:Sprite = strip.getChildAt(i) as Sprite;
                if (c != null && c.visible) return c;
            }
            return null;
        }

        private function cycleVisibleTab(invSt:Object, dir:int):void {
            var nativeTab:int = detectNativeTabIdx(invSt);
            var logical:int = getLogicalVisibleTab(invSt, nativeTab);
            var pos:int = INV_TAB_CYCLE.indexOf(logical);
            if (pos < 0) pos = 0;
            var nextPos:int = (pos + dir + INV_TAB_CYCLE.length) % INV_TAB_CYCLE.length;
            var nextTab:int = int(INV_TAB_CYCLE[nextPos]);
            exitPotionTab(invSt);
            invSt.activeSubIdx = 0;
            invSt.classFilterActive = false;
            invSt.armorFromAll = false;
            invSt.lastVisibleTab = nextTab;
            clickNativeTab(invSt, nextTab);
            collapseInvTopTabs(invSt);
            updatePotionTabUi(invSt);
            syncConsumableIconsForFrame(invSt.frame as DisplayObjectContainer);
        }

        private function onInvFramePostClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null) return;
            var invSt:Object = info.invSt;
            if (invSt == null || invSt.suppressHooks) return;
            // Runs at priority -100 right after LPFFrameInvAQ.onTabClick/onSubClick/onQClick/onEClick/onRowClick
            // finishes rebuild() -> drawTabs()/layoutRows(), preventing any 1-frame gap or brown-bag icon flash.
            collapseInvTopTabs(invSt);
            updatePotionTabUi(invSt);
            syncConsumableIconsForFrame(invSt.frame as DisplayObjectContainer);
        }

        private function onInvTopTabClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null) return;
            var invSt:Object = info.invSt;
            if (invSt == null || invSt.suppressHooks) return;

            var clickedIdx:int = int(info.idx);
            var wasArmorFromAll:Boolean = Boolean(invSt.armorFromAll);
            exitPotionTab(invSt);
            invSt.activeSubIdx = 0;
            invSt.classFilterActive = false;
            invSt.armorFromAll = false;
            invSt.lastVisibleTab = clickedIdx;

            // If user clicked "Items" while we secretly used Items+Armor for Armor-from-All, reset to Items Show All
            if (clickedIdx == 1 && wasArmorFromAll) {
                ev.stopImmediatePropagation();
                clickActiveSubBtn(invSt, 0);
                collapseInvTopTabs(invSt);
                updatePotionTabUi(invSt);
                syncConsumableIconsForFrame(invSt.frame as DisplayObjectContainer);
            }
        }

        private function onInvQEClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null) return;
            var invSt:Object = info.invSt;
            if (invSt == null || invSt.suppressHooks) return;
            ev.stopImmediatePropagation();
            cycleVisibleTab(invSt, int(info.dir));
        }

        private function onInvStageKeyDown(ev:KeyboardEvent):void {
            if (ev.keyCode != 81 && ev.keyCode != 69) return;
            if (_invFrameList.length == 0) return;
            var invSt:Object = _invFrameList[_invFrameList.length - 1];
            var frm:DisplayObject = invSt.frame as DisplayObject;
            if (frm == null || !frm.visible || frm.stage == null) return;
            // Respect search input focus (matches LPFFrameInvAQ.isTypingFocus)
            try {
                var foc:Object = frm.stage.focus;
                if (foc is TextField && TextField(foc).type == TextFieldType.INPUT) return;
            } catch (eF:*) {}
            ev.stopImmediatePropagation();
            cycleVisibleTab(invSt, ev.keyCode == 81 ? -1 : 1);
        }

        private function onInvClassBtnClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null) return;
            var invSt:Object = info.invSt;
            if (invSt == null || invSt.suppressHooks) return;
            ev.stopImmediatePropagation();
            if (countPlayerClasses() <= 0) return;
            if (invSt.classFilterActive) return;

            try {
                if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click");
            } catch (e0:*) {}

            exitPotionTab(invSt);
            invSt.activeSubIdx = 0;
            invSt.classFilterActive = true;
            invSt.armorFromAll = false;
            invSt.armorSubSet = null;
            invSt.lastClassDrawSig = "";
            clickNativeTab(invSt, 2); // Native hidden Class tab -> shows ONLY Classes + "N Classes" footer!
            updateInvState(invSt);
        }

        private function onInvClassBtnOver(ev:MouseEvent):void {
            try {
                if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                    _gameRoot.ui.ToolTip.openWith({"str": "Show only classes"});
                }
            } catch (e:*) {}
        }

        private function onInvClassBtnOut(ev:MouseEvent):void {
            hideTooltip();
        }

        private function onInvSubBtnClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null) return;
            var invSt:Object = info.invSt;
            if (invSt == null || invSt.suppressHooks) return;

            var k:int = int(info.idx);
            var nativeTab:int = detectNativeTabIdx(invSt);

            // Case 1: Clicked Armor ("3") while on All (0) or while Class filter is active -> show ONLY Armors (no Classes!)
            if (k == 3 && (nativeTab == 0 || invSt.classFilterActive)) {
                if (!Boolean(invSt.allSubEnabled[3])) return;
                ev.stopImmediatePropagation();
                exitPotionTab(invSt);
                invSt.activeSubIdx = 3;
                invSt.classFilterActive = false;
                invSt.armorFromAll = true;
                clickNativeTab(invSt, 1);     // Items pool excludes Classes, includes 100% of Armors
                invSt.armorSubSet = getVisibleSubSet(invSt);
                clickActiveSubBtn(invSt, 3);  // Filter to Armor
                invSt.lastClassDrawSig = "";
                updateInvState(invSt);
                syncConsumableIconsForFrame(invSt.frame as DisplayObjectContainer);
                return;
            }

            // Case 2: Clicked any other vertical icon while Class filter OR Armor-from-All is active -> jump smoothly to All + icon k
            if (invSt.classFilterActive || invSt.armorFromAll) {
                if (k > 0 && !Boolean(invSt.allSubEnabled[k])) {
                    ev.stopImmediatePropagation();
                    return;
                }
                ev.stopImmediatePropagation();
                invSt.activeSubIdx = k;
                invSt.classFilterActive = false;
                invSt.armorFromAll = false;
                invSt.armorSubSet = null;
                clickNativeTab(invSt, 0); // Back to All
                if (k > 0) {
                    clickActiveSubBtn(invSt, k);
                }
                if (k == 9) {
                    enterPotionTab(invSt);
                } else {
                    exitPotionTab(invSt);
                }
                invSt.lastClassDrawSig = "";
                updateInvState(invSt);
                syncConsumableIconsForFrame(invSt.frame as DisplayObjectContainer);
                return;
            }

            // Case 3: Normal vertical subfilter click on All / Items / Misc
            var sbClicked:Sprite = ev.currentTarget as Sprite;
            if (k == 0 || (sbClicked != null && sbClicked.buttonMode)) {
                invSt.activeSubIdx = k;
                if (k == 9) {
                    if (!invSt.potionSubActive) {
                        enterPotionTab(invSt);
                    }
                } else if (invSt.potionSubActive) {
                    exitPotionTab(invSt);
                }
            }
        }

        private function countPlayerClasses():int {
            try {
                var arr:Array = _gameRoot.world.myAvatar.items as Array;
                if (arr == null) return 0;
                var cnt:int = 0;
                for (var i:int = 0; i < arr.length; i++) {
                    if (arr[i] != null && arr[i].sType == "Class") cnt++;
                }
                return cnt;
            } catch (e:*) {}
            return 0;
        }

        private function computeAllSubEnabled(invSt:Object):void {
            var en:Array = invSt.allSubEnabled as Array;
            en[0] = true;
            for (var z:int = 1; z < 11; z++) en[z] = false;
            try {
                var myAv:Object = _gameRoot.world.myAvatar;
                if (myAv == null) return;
                var arr:Array = myAv.items as Array;
                if (arr != null) {
                    for (var i:int = 0; i < arr.length; i++) {
                        var it:Object = arr[i];
                        if (it == null) continue;
                        if (it.bEquip == 1 || it.bWear == 1) en[1] = true;
                        var st:String = String(it.sType);
                        var es:String = String(it.sES);
                        if (es == "Weapon" || st == "Sword" || st == "Axe" || st == "Gauntlet" || st == "Dagger" || st == "HandGun" || st == "Rifle" || st == "Gun" || st == "Whip" || st == "Bow" || st == "Mace" || st == "Polearm" || st == "Staff" || st == "Wand") en[2] = true;
                        else if (st == "Armor") en[3] = true;
                        else if (st == "Helm") en[4] = true;
                        else if (st == "Cape") en[5] = true;
                        else if (st == "Pet") en[6] = true;
                        else if (st == "Misc" || st == "Earring" || st == "Amulet" || st == "Necklace" || st == "Belt" || st == "Ring") en[7] = true;
                        else if (st == "Note" || st == "Resource" || st == "Quest Item" || st == "ServerUse" || (st == "Item" && !isConsumableItem(it))) en[8] = true;
                        if (isConsumableItem(it)) en[9] = true;
                        if (!en[10] && isItemFavorite(it.ItemID)) en[10] = true;
                    }
                }
            } catch (e:*) {}
        }

        private function paintInvTabVisual(tb:Sprite, selected:Boolean):void {
            if (tb == null || tb.numChildren == 0) return;
            var tf:TextField = tb.getChildAt(0) as TextField;
            if (tf == null) return;
            var tw:Number = Math.round(tf.textWidth) + 16;
            var th:Number = 24;
            var g:Graphics = tb.graphics;
            g.clear();
            INV_GRAD_MTX.createGradientBox(tw, th, Math.PI / 2, 0, 0);
            g.beginGradientFill(GradientType.LINEAR, selected ? [7030051, 3021836] : [1776411, 986895], [1, 1], [0, 255], INV_GRAD_MTX);
            g.moveTo(0, th);
            g.lineTo(0, 5);
            g.curveTo(0, 0, 5, 0);
            g.lineTo(tw - 5, 0);
            g.curveTo(tw, 0, tw, 5);
            g.lineTo(tw, th);
            g.lineTo(0, th);
            g.endFill();
            g.lineStyle(1, selected ? 13145646 : 4473924, 1, true);
            g.moveTo(0.5, th);
            g.lineTo(0.5, 5);
            g.curveTo(0.5, 0.5, 5, 0.5);
            g.lineTo(tw - 5, 0.5);
            g.curveTo(tw - 0.5, 0.5, tw - 0.5, 5);
            g.lineTo(tw - 0.5, th);

            var txt:String = tf.text;
            var pIdx:int = txt.indexOf(" (");
            var baseFmt:TextFormat = tf.getTextFormat(0, 1);
            var fName:TextFormat = new TextFormat(baseFmt.font, baseFmt.size, selected ? 0xFFFFFF : 0xBBBBBB, selected);
            var fCnt:TextFormat = new TextFormat(baseFmt.font, baseFmt.size, selected ? 0xE0B000 : 0xBBBBBB, selected);
            if (pIdx > 0) {
                tf.setTextFormat(fName, 0, pIdx);
                tf.setTextFormat(fCnt, pIdx, txt.length);
            } else if (txt.length > 0) {
                tf.setTextFormat(fName, 0, txt.length);
            }
        }

        private function drawSubButtonBox(btn:Sprite, size:Number, selected:Boolean):void {
            var g:Graphics = btn.graphics;
            g.clear();
            if (selected) {
                g.beginFill(4862488);
                g.lineStyle(1, 13145646, 1, true);
                g.drawRoundRect(0.5, 0.5, size - 1, size - 1, 10, 10);
                g.endFill();
            } else {
                INV_GRAD_MTX.createGradientBox(size, size, Math.PI / 2, 0, 0);
                g.beginGradientFill(GradientType.LINEAR, [1973790, 1118481], [1, 1], [0, 255], INV_GRAD_MTX);
                g.lineStyle(1, 3815994, 1, true);
                g.drawRoundRect(0.5, 0.5, size - 1, size - 1, 10, 10);
                g.endFill();
            }
        }

        private function ensureClassSubButton(invSt:Object, subSet:Sprite):Sprite {
            var clsBtn:Sprite = invSt.classBtns[subSet] as Sprite;
            if (clsBtn != null && clsBtn.parent == subSet) return clsBtn;

            clsBtn = new Sprite();
            clsBtn.name = "__grimClassSubBtn";
            clsBtn.buttonMode = true;
            clsBtn.mouseChildren = false;

            var cls:Class = getIconClassCached("iiclass");
            if (cls != null) {
                try {
                    var d:DisplayObject = new cls() as DisplayObject;
                    if (d != null) {
                        clsBtn.addChild(d);
                        var b:Rectangle = d.getBounds(clsBtn);
                        if (b.height > 0 && b.width > 0) {
                            var sc:Number = 19 / b.height;
                            if (b.width * sc > 22) sc = 22 / b.width;
                            d.scaleX = sc;
                            d.scaleY = sc;
                            var b2:Rectangle = d.getBounds(clsBtn);
                            d.x += (13 - (b2.x + b2.width * 0.5));
                            d.y += (13 - (b2.y + b2.height * 0.5));
                        }
                    }
                } catch (e:*) {}
            }

            _invUiMap[clsBtn] = { kind: "class", invSt: invSt };
            clsBtn.addEventListener(MouseEvent.CLICK, onInvClassBtnClick, false, 10, false);
            clsBtn.addEventListener(MouseEvent.ROLL_OVER, onInvClassBtnOver, false, 0, false);
            clsBtn.addEventListener(MouseEvent.ROLL_OUT, onInvClassBtnOut, false, 0, false);

            subSet.addChild(clsBtn);
            invSt.classBtns[subSet] = clsBtn;
            return clsBtn;
        }

        private function ensureSubSetHooks(invSt:Object, subSet:Sprite):void {
            if (invSt.hookedSubSets[subSet] != null) return;
            invSt.hookedSubSets[subSet] = true;
            for (var i:int = 0; i < 11; i++) {
                var sb:Sprite = subSet.getChildByName(String(i)) as Sprite;
                if (sb == null) continue;
                _invUiMap[sb] = { kind: "sub", invSt: invSt, idx: i };
                sb.addEventListener(MouseEvent.CLICK, onInvSubBtnClick, false, 10, false);
                invSt.hookedSubBtns.push(sb);
            }
        }

        private function refreshInvStatsIfNeeded(invSt:Object):void {
            try {
                var myAv:Object = _gameRoot.world.myAvatar;
                if (myAv == null) return;
                var arr:Array = myAv.items as Array;
                var len:int = (arr != null) ? arr.length : 0;
                var sig:String = String(len) + "|" + String(int(_frameCounter / 45));
                if (sig == invSt.lastInvStatsSig) return;
                invSt.lastInvStatsSig = sig;
                computeAllSubEnabled(invSt);
                invSt.cachedClassCount = countPlayerClasses();
            } catch (e:*) {}
        }

        private function detachInvTabs(invSt:Object):void {
            var tabs:Array = invSt.tabs as Array;
            if (tabs != null) {
                for (var i:int = 0; i < tabs.length; i++) {
                    var tb:Sprite = tabs[i] as Sprite;
                    if (tb != null) {
                        try { tb.removeEventListener(MouseEvent.CLICK, onInvTopTabClick); } catch (e:*) {}
                        delete _invUiMap[tb];
                    }
                }
            }
            invSt.tabClip = null;
            invSt.tabs = null;
        }

        private function collapseInvTopTabs(invSt:Object):void {
            var tabs:Array = invSt.tabs as Array;
            if (tabs == null || tabs.length < 5) return;
            var tab1:Sprite = tabs[1] as Sprite;
            var tab2:Sprite = tabs[2] as Sprite;
            var tab3:Sprite = tabs[3] as Sprite;
            var tab4:Sprite = tabs[4] as Sprite;
            if (tab2 != null && tab2.visible) {
                tab2.visible = false;
                tab2.mouseEnabled = false;
            }
            if (tab1 != null && tab3 != null && tab4 != null) {
                var w1:Number = (tab1.numChildren > 0 && tab1.getChildAt(0) is TextField) ? (int(TextField(tab1.getChildAt(0)).textWidth) + 16) : Math.round(tab1.width);
                var w3:Number = (tab3.numChildren > 0 && tab3.getChildAt(0) is TextField) ? (int(TextField(tab3.getChildAt(0)).textWidth) + 16) : Math.round(tab3.width);
                var x3:int = Math.round(tab1.x + w1 + 3);
                var x4:int = Math.round(x3 + w3 + 3);
                if (tab3.x != x3) tab3.x = x3;
                if (tab4.x != x4) tab4.x = x4;
            }
            var tc:Sprite = invSt.tabClip as Sprite;
            if (tc != null && tc.scrollRect != null && tc.scrollRect.x != 0) {
                var sr:Rectangle = tc.scrollRect;
                tc.scrollRect = new Rectangle(0, sr.y, sr.width, sr.height);
            }
        }

        private function updateInvState(invSt:Object):void {
            var frame:MovieClip = invSt.frame as MovieClip;
            if (frame == null) return;

            // Validate tabClip/tabs and subStrip independently so a rebuilt tabClip is NEVER missed
            // while subStrip is still null during frame 1 construction.
            if (invSt.tabClip != null) {
                var chkTc:DisplayObjectContainer = invSt.tabClip as DisplayObjectContainer;
                var chkTabs:Array = invSt.tabs as Array;
                if (chkTc.parent != frame || chkTabs == null || chkTabs.length < 5
                    || (chkTabs[0] as DisplayObject) == null || (chkTabs[0] as DisplayObject).parent != chkTc
                    || (chkTabs[2] as DisplayObject) == null || (chkTabs[2] as DisplayObject).parent != chkTc
                    || (chkTabs[4] as DisplayObject) == null || (chkTabs[4] as DisplayObject).parent != chkTc) {
                    detachInvTabs(invSt);
                }
            }
            if (invSt.subStrip != null && (invSt.subStrip as DisplayObject).parent != frame) {
                invSt.subStrip = null;
            }
            if (invSt.tabClip == null || invSt.subStrip == null || invSt.nativeListArea == null || invSt.tfSearch == null) {
                var hadTabs:Boolean = (invSt.tabClip != null);
                locateInvParts(invSt);
                if (!hadTabs) bindInvControls(invSt);
                if (invSt.tabClip == null) return;
            }
            if (invSt.keyStage == null && frame.stage != null) {
                invSt.keyStage = frame.stage;
                frame.stage.addEventListener(KeyboardEvent.KEY_DOWN, onInvStageKeyDown, true, 200, false);
                frame.stage.addEventListener(KeyboardEvent.KEY_DOWN, onInvStageKeyDown, false, 200, false);
            }

            var tabs:Array = invSt.tabs as Array;
            if (tabs == null || tabs.length < 5) return;

            var nativeTab:int = detectNativeTabIdx(invSt);

            // If nativeTab landed on hidden Class tab (2) without user clicking vertical Class icon, redirect cleanly
            if (nativeTab == 2 && !invSt.classFilterActive) {
                var targetTab:int = (invSt.lastVisibleTab == 1) ? 3 : ((invSt.lastVisibleTab == 3) ? 1 : 0);
                invSt.lastVisibleTab = targetTab;
                clickNativeTab(invSt, targetTab);
                nativeTab = detectNativeTabIdx(invSt);
            }

            // Keep classFilterActive / armorFromAll consistent if AQW changed tab internally
            if (invSt.classFilterActive && nativeTab != 2) {
                invSt.classFilterActive = false;
            }
            if (invSt.armorFromAll && nativeTab != 1) {
                invSt.armorFromAll = false;
                invSt.armorSubSet = null;
            }
            if (!invSt.classFilterActive && !invSt.armorFromAll && nativeTab != 2) {
                invSt.lastVisibleTab = nativeTab;
            }

            // 1. Hide top "Class" tab (index 2) and collapse Misc (3) + House (4) seamlessly to the left
            collapseInvTopTabs(invSt);
            var tab0:Sprite = tabs[0] as Sprite;
            var tab1:Sprite = tabs[1] as Sprite;
            var tab3:Sprite = tabs[3] as Sprite;
            var tab4:Sprite = tabs[4] as Sprite;

            // When Class vertical filter OR Armor-from-All is active, keep "All" top tab visually selected (zero redraw when already synced!)
            if (invSt.classFilterActive || invSt.armorFromAll) {
                if (!isTabLabelWhite(tab0)) paintInvTabVisual(tab0, true);
                if (isTabLabelWhite(tab1)) paintInvTabVisual(tab1, false);
                if (isTabLabelWhite(tab3)) paintInvTabVisual(tab3, false);
                if (isTabLabelWhite(tab4)) paintInvTabVisual(tab4, false);
            }

            // 2. Update active vertical subfilter rail (insert Class icon above Armor on 11-icon inventory rails)
            var subSet:Sprite = getVisibleSubSet(invSt);
            if (subSet == null || subSet.getChildByName("10") == null) {
                exitPotionTab(invSt);
                updatePotionTabUi(invSt);
                return;
            }

            if (invSt.potionSubActive) {
                if (nativeTab == 2 || nativeTab == 4 || invSt.classFilterActive || invSt.armorFromAll
                    || (invSt.potionSubSet != null && invSt.potionSubSet != subSet)) {
                    exitPotionTab(invSt);
                }
            }

            ensureSubSetHooks(invSt, subSet);
            var clsBtn:Sprite = ensureClassSubButton(invSt, subSet);
            refreshInvStatsIfNeeded(invSt);

            var hasClasses:Boolean = int(invSt.cachedClassCount) > 0;
            var pitch:int = 28;
            var btnScale:Number = 26.0 / 28.0; // Fit 12 icons cleanly in 336px height (11*28 + 26 = 334px)

            // Position native buttons 0, 1, 2 -> Class -> 3..10 (zero graphics redraw in steady state!)
            for (var b:int = 0; b < 11; b++) {
                var sb:Sprite = subSet.getChildByName(String(b)) as Sprite;
                if (sb == null) continue;
                var slotIdx:int = (b < 3) ? b : (b + 1);
                var targetY:int = slotIdx * pitch;
                if (sb.y != targetY) sb.y = targetY;
                if (Math.abs(sb.scaleX - btnScale) > 0.002) {
                    sb.scaleX = btnScale;
                    sb.scaleY = btnScale;
                }

                if (invSt.classFilterActive) {
                    var enabledInAll:Boolean = Boolean(invSt.allSubEnabled[b]);
                    if (sb.buttonMode != enabledInAll) sb.buttonMode = enabledInAll;
                    if (sb.numChildren > 0) {
                        var wantAlpha:Number = enabledInAll ? 1.0 : 0.3;
                        if (sb.getChildAt(0).alpha != wantAlpha) sb.getChildAt(0).alpha = wantAlpha;
                    }
                } else if (invSt.armorFromAll && b != 3) {
                    var enAll:Boolean = Boolean(invSt.allSubEnabled[b]);
                    if (sb.buttonMode != enAll) sb.buttonMode = enAll;
                    if (sb.numChildren > 0) {
                        var wantAlpha2:Number = enAll ? 1.0 : 0.3;
                        if (sb.getChildAt(0).alpha != wantAlpha2) sb.getChildAt(0).alpha = wantAlpha2;
                    }
                }
            }

            // Position and redraw our vertical Class button (+ unselect Show All on tab2) ONLY when state changes!
            if (clsBtn.x != 0) clsBtn.x = 0;
            if (clsBtn.y != 3 * pitch) clsBtn.y = 3 * pitch;
            if (clsBtn.buttonMode != hasClasses) clsBtn.buttonMode = hasClasses;

            var drawSig:String = String(nativeTab) + "|" + (invSt.classFilterActive ? "C1" : "C0") + "|" + (hasClasses ? "H1" : "H0");
            if (drawSig != invSt.lastClassDrawSig || clsBtn.graphics == null) {
                invSt.lastClassDrawSig = drawSig;
                drawSubButtonBox(clsBtn, 26, Boolean(invSt.classFilterActive));
                if (clsBtn.numChildren > 0) {
                    clsBtn.getChildAt(0).alpha = hasClasses ? 1.0 : 0.3;
                }
                if (invSt.classFilterActive) {
                    var sb0:Sprite = subSet.getChildByName("0") as Sprite;
                    if (sb0 != null) drawSubButtonBox(sb0, 28, false);
                }
            }

            // 3. Update Potion Tab auto-sorted virtual list + Multi toggle button + Preview Use(N) hook
            updatePotionTabUi(invSt);
        }

        private function disposeInvState(invSt:Object):void {
            if (invSt == null) return;
            disposePotionTabState(invSt);
            try {
                var frm:DisplayObject = invSt.frame as DisplayObject;
                if (frm != null) {
                    frm.removeEventListener(MouseEvent.CLICK, onInvFramePostClick);
                    delete _invUiMap[frm];
                }
            } catch (eFrm:*) {}
            try {
                if (invSt.keyStage != null) {
                    invSt.keyStage.removeEventListener(KeyboardEvent.KEY_DOWN, onInvStageKeyDown, true);
                    invSt.keyStage.removeEventListener(KeyboardEvent.KEY_DOWN, onInvStageKeyDown, false);
                    invSt.keyStage = null;
                }
            } catch (eK:*) {}
            detachInvTabs(invSt);
            try {
                if (invSt.btnQ != null) {
                    (invSt.btnQ as Sprite).removeEventListener(MouseEvent.CLICK, onInvQEClick);
                    delete _invUiMap[invSt.btnQ];
                }
                if (invSt.btnE != null) {
                    (invSt.btnE as Sprite).removeEventListener(MouseEvent.CLICK, onInvQEClick);
                    delete _invUiMap[invSt.btnE];
                }
            } catch (eQE:*) {}
            try {
                var hooked:Array = invSt.hookedSubBtns as Array;
                if (hooked != null) {
                    for (var h:int = 0; h < hooked.length; h++) {
                        var sb:Sprite = hooked[h] as Sprite;
                        if (sb != null) {
                            sb.removeEventListener(MouseEvent.CLICK, onInvSubBtnClick);
                            delete _invUiMap[sb];
                        }
                    }
                    hooked.length = 0;
                }
            } catch (eS:*) {}
            try {
                for (var key:* in invSt.classBtns) {
                    var cb:Sprite = invSt.classBtns[key] as Sprite;
                    if (cb != null) {
                        cb.removeEventListener(MouseEvent.CLICK, onInvClassBtnClick);
                        cb.removeEventListener(MouseEvent.ROLL_OVER, onInvClassBtnOver);
                        cb.removeEventListener(MouseEvent.ROLL_OUT, onInvClassBtnOut);
                        delete _invUiMap[cb];
                        if (cb.parent != null) cb.parent.removeChild(cb);
                    }
                }
            } catch (eC:*) {}
            invSt.frame = null;
            invSt.tabClip = null;
            invSt.tabs = null;
            invSt.btnQ = null;
            invSt.btnE = null;
            invSt.subStrip = null;
            invSt.nativeListArea = null;
            invSt.tfSearch = null;
        }

        // =========================================================================
        // FEATURE 3: Potion Tab Auto-Sort (Fav -> Tonic/Elixir/Potion/Etc -> A-Z)
        //          + "Multi" Toggle Button Next to "House" & Smart Delayed Use
        // =========================================================================

        private function getFavStoreClass():Class {
            if (_favStoreCls != null) return _favStoreCls;
            var cls:Class = getIconClassCached("liteAssets.draw.FavStore");
            if (cls == null) cls = getIconClassCached("FavStore");
            if (cls != null) _favStoreCls = cls;
            return cls;
        }

        private function getFavStoreVersion():int {
            var favCls:Class = getFavStoreClass();
            if (favCls == null) return -1;
            try {
                return int(favCls["version"]);
            } catch (e:*) {}
            return -1;
        }

        private function makeNativeTF(size:int, color:uint, bold:Boolean = false):TextField {
            try {
                var rowCls:Class = getIconClassCached("LPFElementInvAQRow");
                if (rowCls != null) {
                    var ntf:TextField = rowCls["makeTF"](size, color, bold) as TextField;
                    if (ntf != null) return ntf;
                }
            } catch (e:*) {}
            var tf:TextField = new TextField();
            tf.selectable = false;
            tf.mouseEnabled = false;
            tf.autoSize = "left";
            tf.defaultTextFormat = new TextFormat("Arial", size, color, bold);
            return tf;
        }

        private function isItemFavorite(itemId:*):Boolean {
            var favCls:Class = getFavStoreClass();
            if (favCls == null) return false;
            try {
                return Boolean(favCls["has"](itemId));
            } catch (e:*) {}
            return false;
        }

        private function getPotionSortRank(it:Object):int {
            if (it == null || it.sLink == null) return 3;
            var lk:String = String(it.sLink).toLowerCase();
            if (lk == "tonic") return 0;
            if (lk == "elixir") return 1;
            if (lk == "potion") return 2;
            return 3;
        }

        private function compareInvAllItems(a:Object, b:Object):int {
            if (_invAllRankMap == null) {
                _invAllRankMap = {};
                for (var r:int = 0; r < INV_ALL_SORT_ORDER.length; r++) {
                    _invAllRankMap[INV_ALL_SORT_ORDER[r]] = r;
                }
            }
            // 1. All Favorites (star) at the very top
            var fa:Boolean = isItemFavorite(a.ItemID);
            var fb:Boolean = isItemFavorite(b.ItemID);
            if (fa != fb) return fa ? -1 : 1;

            // 2. Type order with Weapons (Sword..) first, then Gear, then Misc/Potions, then House
            var rka:* = _invAllRankMap[a.sType];
            var rkb:* = _invAllRankMap[b.sType];
            var ra:int = (rka == null) ? 10000 : int(rka);
            var rb:int = (rkb == null) ? 10000 : int(rkb);
            if (ra != rb) return (ra < rb) ? -1 : 1;
            if (ra == 10000) {
                var ta:String = String(a.sType);
                var tb:String = String(b.sType);
                if (ta != tb) return (ta < tb) ? -1 : 1;
            }

            // 3. Alphabetical by sName (A-Z), Level desc, ItemID asc
            var sa:String = (a.sName != null) ? String(a.sName) : "";
            var sb:String = (b.sName != null) ? String(b.sName) : "";
            if (sa != sb) return (sa < sb) ? -1 : 1;

            var la:int = int(a.iLvl);
            var lb:int = int(b.iLvl);
            if (la != lb) return (la > lb) ? -1 : 1;

            var ia:int = int(a.ItemID);
            var ib:int = int(b.ItemID);
            if (ia != ib) return (ia < ib) ? -1 : 1;
            return 0;
        }

        private function comparePotionItems(a:Object, b:Object):int {
            // 1. All Favorites (star) at the very top (Option B), then sorted by category within Fav and non-Fav
            var fa:Boolean = isItemFavorite(a.ItemID);
            var fb:Boolean = isItemFavorite(b.ItemID);
            if (fa != fb) return fa ? -1 : 1;

            // 2. Category rank: Tonic (0) -> Elixir (1) -> Potion (2) -> Etc (3)
            var ra:int = getPotionSortRank(a);
            var rb:int = getPotionSortRank(b);
            if (ra != rb) return (ra < rb) ? -1 : 1;

            // 3. Alphabetical by sName (A-Z)
            var na:String = (a.sName != null) ? String(a.sName).toLowerCase() : "";
            var nb:String = (b.sName != null) ? String(b.sName).toLowerCase() : "";
            if (na != nb) return (na < nb) ? -1 : 1;

            var sa:String = (a.sName != null) ? String(a.sName) : "";
            var sb:String = (b.sName != null) ? String(b.sName) : "";
            if (sa != sb) return (sa < sb) ? -1 : 1;

            // 4. Level desc, then ItemID asc (matches LPFFrameInvAQ.compareItems)
            var la:int = int(a.iLvl);
            var lb:int = int(b.iLvl);
            if (la != lb) return (la > lb) ? -1 : 1;

            var ia:int = int(a.ItemID);
            var ib:int = int(b.ItemID);
            if (ia != ib) return (ia < ib) ? -1 : 1;
            return 0;
        }

        private function potionPoolAllowsItem(tabIdx:int, it:Object):Boolean {
            if (tabIdx == 0) return true;
            if (tabIdx == 2 || tabIdx == 4) return false;
            var isCls:Boolean = false;
            var isMisc:Boolean = false;
            var isHouse:Boolean = false;
            try {
                var invCatCls:Class = getIconClassCached("InvCat");
                if (invCatCls != null) {
                    isCls = Boolean(invCatCls["isClass"](it));
                    isMisc = !isCls && Boolean(invCatCls["isMisc"](it));
                    isHouse = Boolean(invCatCls["isHouse"](it));
                } else {
                    isCls = (it.sType == "Class");
                    isMisc = !isCls && (it.sType == "Item" || it.sType == "Note" || it.sType == "Quest Item" || it.sType == "Resource");
                    isHouse = (int(it.bHouse) == 1);
                }
            } catch (e:*) {
                isMisc = true;
            }
            var isBag:Boolean = !isCls && !isMisc && !isHouse;
            if (tabIdx == 1) return isBag;
            if (tabIdx == 3) return isMisc;
            return false;
        }

        private function enterPotionTab(invSt:Object):void {
            invSt.potionSubActive = true;
            invSt.potionSubSet = getVisibleSubSet(invSt);
            invSt.potionScrollY = 0;
            invSt.lastPotionViewSig = "";
            invSt.lastPotionCheckFrame = -999;
            invSt.lastPotionSearchQ = "";
            invSt.lastPotionInvLen = -1;
            invSt.lastPotionFavVer = -1;
            invSt.multiBtnSig = "";
        }

        private function exitPotionTab(invSt:Object):void {
            if (!invSt.potionSubActive && !invSt.multiMode && invSt.multiOrder.length == 0) return;
            var wasMultiPreview:Boolean = Boolean(invSt.multiPreviewActive);
            invSt.potionSubActive = false;
            invSt.potionSubSet = null;
            invSt.activeSubIdx = 0;
            invSt.customListMode = "";
            invSt.multiMode = false;
            invSt.multiOrder.length = 0;
            invSt.multiBtnSig = "";
            invSt.lastPotionViewSig = "";
            invSt.potionSelItem = null;
            invSt.multiPreviewActive = false;
            removePotionDragListeners(invSt);
            if (invSt.multiBtn != null) {
                (invSt.multiBtn as Sprite).visible = false;
            }
            if (invSt.potionListArea != null) {
                (invSt.potionListArea as Sprite).visible = false;
            }
            if (invSt.nativeListArea != null) {
                (invSt.nativeListArea as Sprite).visible = true;
            }
            if (wasMultiPreview) {
                hidePreviewPanelForInv(invSt);
            }
        }

        private function findInvLayout(invSt:Object):Object {
            var cur:DisplayObject = invSt.frame as DisplayObject;
            for (var i:int = 0; i < 6 && cur != null; i++) {
                if ("previewPanel" in cur && "iSel" in cur) {
                    return cur;
                }
                cur = cur.parent;
            }
            return null;
        }

        private function hidePreviewPanelForInv(invSt:Object):void {
            try {
                var lay:Object = findInvLayout(invSt);
                if (lay != null && lay.previewPanel != null) {
                    lay.previewPanel.fHide();
                }
            } catch (e:*) {}
        }

        private function ensureMultiButton(invSt:Object):Sprite {
            var btn:Sprite = invSt.multiBtn as Sprite;
            var frame:MovieClip = invSt.frame as MovieClip;
            if (frame == null) return null;
            if (btn != null && btn.parent == frame) return btn;

            btn = new Sprite();
            btn.name = "__grimMultiBtn";
            btn.buttonMode = true;
            btn.mouseChildren = false;
            btn.visible = false;

            var tf:TextField = makeNativeTF(11, 0xBBBBBB, false);
            tf.text = "Multi";
            btn.addChild(tf);

            _invUiMap[btn] = { kind: "multi", invSt: invSt };
            btn.addEventListener(MouseEvent.CLICK, onMultiBtnClick, false, 10, false);
            btn.addEventListener(MouseEvent.ROLL_OVER, onMultiBtnOver, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OUT, onMultiBtnOut, false, 0, false);

            frame.addChild(btn);
            invSt.multiBtn = btn;
            invSt.multiBtnTf = tf;
            return btn;
        }

        private function syncMultiButton(invSt:Object):void {
            var btn:Sprite = ensureMultiButton(invSt);
            if (btn == null) return;

            if (!invSt.potionSubActive) {
                if (btn.visible) btn.visible = false;
                return;
            }

            var tabs:Array = invSt.tabs as Array;
            var tabClip:Sprite = invSt.tabClip as Sprite;
            var btnE:Sprite = invSt.btnE as Sprite;
            if (tabs == null || tabs.length < 5 || tabClip == null) return;

            var tab4:Sprite = tabs[4] as Sprite;
            if (tab4 == null) return;

            var w4:Number = (tab4.numChildren > 0 && tab4.getChildAt(0) is TextField)
                ? (int(TextField(tab4.getChildAt(0)).textWidth) + 16)
                : Math.round(tab4.width);

            var startX:int = Math.round(tabClip.x + tab4.x + w4 + 4);
            var maxRight:int = (btnE != null) ? Math.round(btnE.x - 4) : 360;
            var availW:int = maxRight - startX;
            if (availW < 28) {
                startX = Math.max(tabClip.x + 2, maxRight - 36);
                availW = maxRight - startX;
            }

            var isOn:Boolean = Boolean(invSt.multiMode);
            var selCount:int = (invSt.multiOrder != null) ? invSt.multiOrder.length : 0;
            var labelStr:String = (isOn && selCount > 0) ? ("Multi " + selCount) : "Multi";
            var sig:String = startX + "|" + availW + "|" + (isOn ? "1" : "0") + "|" + labelStr;

            if (!btn.visible) btn.visible = true;
            if (sig == invSt.multiBtnSig) return;
            invSt.multiBtnSig = sig;

            var tf:TextField = invSt.multiBtnTf as TextField;
            tf.scaleX = 1.0;
            tf.scaleY = 1.0;
            tf.text = labelStr;
            var fmt:TextFormat = tf.getTextFormat(0, tf.length);
            if (fmt != null) {
                fmt.color = isOn ? 0xFFFFFF : 0xBBBBBB;
                fmt.bold = isOn;
                tf.setTextFormat(fmt);
            } else {
                tf.textColor = isOn ? 0xFFFFFF : 0xBBBBBB;
            }

            var desiredW:int = Math.round(tf.textWidth) + 12;
            var btnW:int = Math.min(availW, Math.max(38, desiredW));
            if (btnW < 28) btnW = 28;
            if (tf.textWidth + 6 > btnW && tf.textWidth > 0) {
                var sc:Number = Math.max(0.76, (btnW - 6) / tf.textWidth);
                tf.scaleX = sc;
                tf.scaleY = sc;
            }

            var btnH:int = 22;
            btn.x = startX;
            btn.y = 71;

            var g:Graphics = btn.graphics;
            g.clear();
            if (isOn) {
                g.lineStyle(1, 13145646, 1, true);
                g.beginFill(4862488);
                g.drawRoundRect(0, 0, btnW, btnH, 10, 10);
                g.endFill();
            } else {
                INV_GRAD_MTX.createGradientBox(btnW, btnH, Math.PI / 2, 0, 0);
                g.lineStyle(1, 3815994, 1, true);
                g.beginGradientFill(GradientType.LINEAR, [1776411, 986895], [1, 1], [0, 255], INV_GRAD_MTX);
                g.drawRoundRect(0, 0, btnW, btnH, 10, 10);
                g.endFill();
            }

            tf.x = Math.round((btnW - tf.width) * 0.5);
            tf.y = Math.round((btnH - tf.height) * 0.5);

            var frame:MovieClip = invSt.frame as MovieClip;
            if (frame != null && btn.parent == frame && frame.getChildIndex(btn) < frame.numChildren - 1) {
                frame.setChildIndex(btn, frame.numChildren - 1);
            }
        }

        private function onMultiBtnClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null) return;
            var invSt:Object = info.invSt;
            if (invSt == null || !invSt.potionSubActive) return;
            ev.stopImmediatePropagation();

            try {
                if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click");
            } catch (e0:*) {}

            invSt.multiMode = !Boolean(invSt.multiMode);
            invSt.multiOrder.length = 0;
            invSt.multiBtnSig = "";

            if (!invSt.multiMode && invSt.multiPreviewActive) {
                invSt.multiPreviewActive = false;
                hidePreviewPanelForInv(invSt);
            } else if (invSt.multiMode) {
                hidePreviewPanelForInv(invSt);
            }

            syncMultiButton(invSt);
            refreshPotionActiveRows(invSt);
            showMultiBtnTooltip(invSt);
        }

        private function showMultiBtnTooltip(invSt:Object):void {
            try {
                if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                    var txt:String = invSt.multiMode
                        ? ("Multi-select: ON (" + invSt.multiOrder.length + " selected)")
                        : "Multi-select potions (use sequentially)";
                    _gameRoot.ui.ToolTip.openWith({"str": txt});
                }
            } catch (e:*) {}
        }

        private function onMultiBtnOver(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null || info.invSt == null) return;
            showMultiBtnTooltip(info.invSt);
        }

        private function onMultiBtnOut(ev:MouseEvent):void {
            hideTooltip();
        }

        private function ensurePotionListArea(invSt:Object):Sprite {
            var area:Sprite = invSt.potionListArea as Sprite;
            var frame:MovieClip = invSt.frame as MovieClip;
            if (frame == null) return null;
            if (area != null && area.parent == frame) return area;

            var listW:int = 334;
            try {
                if (("w" in frame) && Number(frame["w"]) > 200) {
                    listW = int(Number(frame["w"]) - 14 - 50);
                } else if (invSt.nativeListArea != null && (invSt.nativeListArea as DisplayObject).width > 200) {
                    listW = Math.round((invSt.nativeListArea as DisplayObject).width);
                }
            } catch (eW:*) {}
            invSt.potionListW = listW;
            invSt.potionRowW = listW - 12;

            area = new Sprite();
            area.name = "__grimPotionListArea";
            area.x = 50;
            area.y = 100;
            area.visible = false;

            var bg:Shape = new Shape();
            var g:Graphics = bg.graphics;
            g.beginFill(657930);
            g.drawRoundRect(0, 0, listW, POTION_LIST_H, 8, 8);
            g.endFill();

            var holder:Sprite = new Sprite();
            holder.name = "__grimPotionListHolder";

            var border:Shape = new Shape();
            g = border.graphics;
            g.lineStyle(1, 2763306, 1, true);
            g.drawRoundRect(0, 0, listW, POTION_LIST_H, 8, 8);

            var sbTrack:Sprite = new Sprite();
            sbTrack.name = "__grimPotionSbTrack";
            sbTrack.x = listW - 10;
            sbTrack.y = 2;
            g = sbTrack.graphics;
            g.beginFill(1710618);
            g.drawRoundRect(0, 0, 8, POTION_LIST_H - 4, 8, 8);
            g.endFill();

            var sbThumb:Sprite = new Sprite();
            sbThumb.name = "__grimPotionSbThumb";
            sbTrack.addChild(sbThumb);

            _invUiMap[sbTrack] = { kind: "potSbTrack", invSt: invSt };
            sbTrack.addEventListener(MouseEvent.MOUSE_DOWN, onPotionTrackDown, false, 0, false);

            var tfEmpty:TextField = makeNativeTF(12, 7829367, false);
            tfEmpty.visible = false;

            area.addChild(bg);
            area.addChild(holder);
            area.addChild(border);
            area.addChild(sbTrack);
            area.addChild(tfEmpty);

            frame.addChild(area);
            invSt.potionListArea = area;
            invSt.potionListHolder = holder;
            invSt.potionSbTrack = sbTrack;
            invSt.potionSbThumb = sbThumb;
            invSt.potionTfEmpty = tfEmpty;

            if (frame.stage != null && invSt.potionWheelStage == null) {
                invSt.potionWheelStage = frame.stage;
                frame.stage.addEventListener(MouseEvent.MOUSE_WHEEL, onPotionStageWheel, true, 50, false);
            }
            return area;
        }

        private function buildCustomInvViewAndSig(invSt:Object, mode:String, nativeTab:int, outList:Array):String {
            var q:String = (invSt.tfSearch != null) ? String(TextField(invSt.tfSearch).text) : "";
            var qLow:String = q.toLowerCase();
            var hasQ:Boolean = qLow.length > 0;

            var parts:Array = invSt.tmpSigParts as Array;
            parts.length = 0;
            parts.push(mode, String(nativeTab), qLow);
            try {
                var myAv:Object = (_gameRoot != null && _gameRoot.world != null) ? _gameRoot.world.myAvatar : null;
                var items:Array = (myAv != null && myAv.items is Array) ? (myAv.items as Array) : null;
                var i:int;
                var it:Object;
                var nm:String;
                var favBit:String;
                if (mode == "potion") {
                    if (items != null) {
                        for (i = 0; i < items.length; i++) {
                            it = items[i];
                            if (it == null || it.sType != "Item" || !isConsumableItem(it)) continue;
                            if (!potionPoolAllowsItem(nativeTab, it)) continue;
                            if (hasQ) {
                                nm = (it.sName != null) ? String(it.sName).toLowerCase() : "";
                                if (nm.indexOf(qLow) < 0) continue;
                            }
                            outList.push(it);
                            favBit = isItemFavorite(it.ItemID) ? "1" : "0";
                            parts.push(int(it.ItemID) + ":" + int(it.iQty) + ":" + int(it.bEquip) + ":" + favBit);
                        }
                    }
                } else if (mode == "all") {
                    if (items != null) {
                        for (i = 0; i < items.length; i++) {
                            it = items[i];
                            if (it == null) continue;
                            if (hasQ) {
                                nm = (it.sName != null) ? String(it.sName).toLowerCase() : "";
                                if (nm.indexOf(qLow) < 0) continue;
                            }
                            outList.push(it);
                            favBit = isItemFavorite(it.ItemID) ? "1" : "0";
                            parts.push(int(it.ItemID) + ":" + int(it.iQty) + ":" + int(it.bEquip) + ":" + int(it.bWear) + ":" + favBit);
                        }
                    }
                    var hItems:Array = (myAv != null && myAv.houseitems is Array) ? (myAv.houseitems as Array) : null;
                    if (hItems != null) {
                        for (i = 0; i < hItems.length; i++) {
                            it = hItems[i];
                            if (it == null) continue;
                            if (hasQ) {
                                nm = (it.sName != null) ? String(it.sName).toLowerCase() : "";
                                if (nm.indexOf(qLow) < 0) continue;
                            }
                            outList.push(it);
                            favBit = isItemFavorite(it.ItemID) ? "1" : "0";
                            parts.push("H" + int(it.ItemID) + ":" + int(it.iQty) + ":" + int(it.bEquip) + ":" + favBit);
                        }
                    }
                }
            } catch (e:*) {}

            var sig:String = parts.join("|");
            parts.length = 0;
            return sig;
        }

        private function getMultiOrderIndex(invSt:Object, item:Object):int {
            if (item == null || invSt.multiOrder == null) return -1;
            var targetId:int = int(item.ItemID);
            var arr:Array = invSt.multiOrder as Array;
            for (var i:int = 0; i < arr.length; i++) {
                if (arr[i] != null && int(arr[i].ItemID) == targetId) return i;
            }
            return -1;
        }

        private function pruneMultiOrder(invSt:Object):Boolean {
            var arr:Array = invSt.multiOrder as Array;
            if (arr == null || arr.length == 0) return false;
            var view:Array = invSt.potionView as Array;
            var changed:Boolean = false;
            for (var i:int = arr.length - 1; i >= 0; i--) {
                var cur:Object = arr[i];
                var found:Object = null;
                if (cur != null && view != null) {
                    var cid:int = int(cur.ItemID);
                    for (var j:int = 0; j < view.length; j++) {
                        if (view[j] != null && int(view[j].ItemID) == cid && int(view[j].iQty) > 0) {
                            found = view[j];
                            break;
                        }
                    }
                }
                if (found == null) {
                    arr.splice(i, 1);
                    changed = true;
                } else {
                    arr[i] = found;
                }
            }
            return changed;
        }

        private function acquirePotionRow(invSt:Object):Sprite {
            var pool:Array = invSt.potionRowPool as Array;
            if (pool.length > 0) {
                return pool.pop() as Sprite;
            }
            var rowCls:Class = getIconClassCached("LPFElementInvAQRow");
            if (rowCls == null) return null;
            var row:Sprite = new rowCls() as Sprite;
            if (row == null) return null;
            _invUiMap[row] = { kind: "potRow", invSt: invSt };
            row.addEventListener(MouseEvent.CLICK, onPotionRowClick, false, 0, false);
            row.addEventListener(MouseEvent.ROLL_OVER, onPotionRowOver, false, 0, false);
            row.addEventListener(MouseEvent.ROLL_OUT, onPotionRowOut, false, 0, false);
            return row;
        }

        private function releasePotionRow(invSt:Object, row:Sprite):void {
            if (row == null) return;
            try { row["setHover"](false); } catch (eH:*) {}
            syncRowOrderBadge(row, -1);
            if (row.parent != null) row.parent.removeChild(row);
            var pool:Array = invSt.potionRowPool as Array;
            if (pool.length < POTION_POOL_MAX) {
                pool.push(row);
            } else {
                destroyPotionRow(row);
            }
        }

        private function destroyPotionRow(row:Sprite):void {
            if (row == null) return;
            try {
                row.removeEventListener(MouseEvent.CLICK, onPotionRowClick);
                row.removeEventListener(MouseEvent.ROLL_OVER, onPotionRowOver);
                row.removeEventListener(MouseEvent.ROLL_OUT, onPotionRowOut);
            } catch (eEv:*) {}
            delete _invUiMap[row];
            delete _rowIconState[row];
            var badge:Sprite = _rowBadgeByRow[row] as Sprite;
            if (badge != null) {
                if (badge.parent != null) badge.parent.removeChild(badge);
                delete _rowBadgeByRow[row];
            }
            try { row["destroy"](); } catch (eD:*) {}
            if (row.parent != null) row.parent.removeChild(row);
        }

        private function syncRowOrderBadge(row:Sprite, orderIdx:int):void {
            if (row == null) return;
            var badge:Sprite = _rowBadgeByRow[row] as Sprite;
            if (orderIdx < 0) {
                if (badge != null && badge.visible) badge.visible = false;
                return;
            }
            if (badge == null) {
                badge = new Sprite();
                badge.name = "__grimOrderBadge";
                badge.mouseEnabled = false;
                badge.mouseChildren = false;
                var tf:TextField = makeNativeTF(9, 0x16120A, true);
                tf.name = "tNum";
                badge.addChild(tf);
                row.addChild(badge);
                _rowBadgeByRow[row] = badge;
            } else if (badge.parent != row) {
                row.addChild(badge);
            }
            badge.visible = true;
            var numStr:String = String(orderIdx + 1);
            var numTf:TextField = badge.getChildAt(0) as TextField;
            if (numTf != null && numTf.text != numStr) {
                numTf.text = numStr;
                var bw:int = (numStr.length > 1) ? 16 : 13;
                var bh:int = 13;
                var g:Graphics = badge.graphics;
                g.clear();
                g.lineStyle(1, 0x2A1C06, 1, true);
                g.beginFill(0xE6B83A, 1.0);
                g.drawRoundRect(0, 0, bw, bh, 6, 6);
                g.endFill();
                numTf.x = Math.round((bw - numTf.width) * 0.5);
                numTf.y = Math.round((bh - numTf.height) * 0.5);
            }
            badge.x = 22;
            badge.y = 15;
            if (row.getChildIndex(badge) < row.numChildren - 1) {
                row.setChildIndex(badge, row.numChildren - 1);
            }
        }

        private function bindPotionRow(invSt:Object, row:Sprite, item:Object):void {
            var isSel:Boolean;
            var orderIdx:int = -1;
            if (invSt.multiMode) {
                orderIdx = getMultiOrderIndex(invSt, item);
                isSel = (orderIdx >= 0);
            } else {
                isSel = (item === invSt.potionSelItem);
            }
            var isEq:Boolean = (item != null && (int(item.bEquip) == 1 || int(item.bWear) == 1));
            row["rowW"] = invSt.potionRowW;
            row["bind"](item, _gameRoot as MovieClip, isSel, isEq);
            syncConsumableIconOnRow(row);
            syncRowOrderBadge(row, orderIdx);
        }

        private function layoutPotionRows(invSt:Object, forceRebind:Boolean):void {
            var holder:Sprite = invSt.potionListHolder as Sprite;
            if (holder == null) return;
            var view:Array = invSt.potionView as Array;
            var count:int = (view != null) ? view.length : 0;
            var listW:int = int(invSt.potionListW);
            var desiredRowW:int = (count * POTION_ROW_H > POTION_LIST_H) ? (listW - 12) : (listW - 2);
            if (desiredRowW != invSt.potionRowW) {
                invSt.potionRowW = desiredRowW;
                forceRebind = true;
            }

            var maxScroll:int = count * POTION_ROW_H - POTION_LIST_H;
            if (maxScroll < 0) maxScroll = 0;
            if (invSt.potionScrollY > maxScroll) invSt.potionScrollY = maxScroll;
            if (invSt.potionScrollY < 0) invSt.potionScrollY = 0;

            var sr:Rectangle = invSt.potionScrollRect as Rectangle;
            sr.x = 0;
            sr.y = invSt.potionScrollY;
            sr.width = invSt.potionRowW;
            sr.height = POTION_LIST_H;
            holder.scrollRect = sr;

            var firstIdx:int = int(invSt.potionScrollY / POTION_ROW_H);
            var lastIdx:int = int((invSt.potionScrollY + POTION_LIST_H - 1) / POTION_ROW_H);
            if (lastIdx > count - 1) lastIdx = count - 1;

            var activeRows:Object = invSt.potionActiveRows;
            var toRelease:Array = invSt.tmpRelKeys as Array;
            toRelease.length = 0;
            for (var key:String in activeRows) {
                var idx:int = int(key);
                if (idx < firstIdx || idx > lastIdx || count == 0) {
                    toRelease.push(idx);
                }
            }
            for (var r:int = 0; r < toRelease.length; r++) {
                var relIdx:int = int(toRelease[r]);
                releasePotionRow(invSt, activeRows[relIdx] as Sprite);
                delete activeRows[relIdx];
            }
            toRelease.length = 0;

            for (var i:int = firstIdx; i <= lastIdx; i++) {
                var it:Object = view[i];
                var row:Sprite = activeRows[i] as Sprite;
                if (row == null) {
                    row = acquirePotionRow(invSt);
                    if (row == null) continue;
                    activeRows[i] = row;
                    bindPotionRow(invSt, row, it);
                    row.x = 0;
                    row.y = i * POTION_ROW_H;
                    holder.addChild(row);
                } else if (forceRebind || row["item"] !== it) {
                    bindPotionRow(invSt, row, it);
                    row.y = i * POTION_ROW_H;
                }
            }

            var tfEmpty:TextField = invSt.potionTfEmpty as TextField;
            if (tfEmpty != null) {
                if (count == 0) {
                    var q:String = (invSt.tfSearch != null) ? String(TextField(invSt.tfSearch).text) : "";
                    tfEmpty.text = (q.length > 0) ? ("No results for \"" + q + "\"") : "No items";
                    tfEmpty.x = Math.round((listW - tfEmpty.width) * 0.5);
                    tfEmpty.y = Math.round((POTION_LIST_H - tfEmpty.height) * 0.5);
                    tfEmpty.visible = true;
                } else {
                    tfEmpty.visible = false;
                }
            }

            updatePotionScrollbar(invSt);
        }

        private function refreshPotionActiveRows(invSt:Object):void {
            var activeRows:Object = invSt.potionActiveRows;
            if (activeRows == null) return;
            for (var key:String in activeRows) {
                var row:Sprite = activeRows[key] as Sprite;
                if (row != null && row["item"] != null) {
                    bindPotionRow(invSt, row, row["item"]);
                }
            }
        }

        private function updatePotionScrollbar(invSt:Object):void {
            var sbTrack:Sprite = invSt.potionSbTrack as Sprite;
            var sbThumb:Sprite = invSt.potionSbThumb as Sprite;
            if (sbTrack == null || sbThumb == null) return;
            var totalH:int = invSt.potionView.length * POTION_ROW_H;
            if (totalH <= POTION_LIST_H) {
                sbTrack.visible = false;
                return;
            }
            sbTrack.visible = true;
            var trackH:int = POTION_LIST_H - 4;
            var thumbH:int = int(POTION_LIST_H * POTION_LIST_H / totalH);
            if (thumbH < 24) thumbH = 24;
            if (thumbH > trackH) thumbH = trackH;
            if (thumbH != invSt.potionThumbH) {
                invSt.potionThumbH = thumbH;
                INV_GRAD_MTX.createGradientBox(8, thumbH, 0, 0, 0);
                var g:Graphics = sbThumb.graphics;
                g.clear();
                g.lineStyle(1, 13145646, 1, true);
                g.beginGradientFill(GradientType.LINEAR, [8912896, 14155776, 8912896], [1, 1, 1], [0, 127, 255], INV_GRAD_MTX);
                g.drawRoundRect(0, 0, 8, thumbH, 8, 8);
                g.endFill();
            }
            sbThumb.y = int((trackH - thumbH) * invSt.potionScrollY / (totalH - POTION_LIST_H));
        }

        private function onPotionStageWheel(ev:MouseEvent):void {
            if (_invFrameList.length == 0) return;
            var invSt:Object = _invFrameList[_invFrameList.length - 1];
            if (invSt == null || invSt.customListMode == "") return;
            var area:Sprite = invSt.potionListArea as Sprite;
            if (area == null || !area.visible || area.stage == null) return;
            if (!area.hitTestPoint(ev.stageX, ev.stageY, true)) return;
            ev.stopImmediatePropagation();
            if (invSt.potionView.length * POTION_ROW_H <= POTION_LIST_H) return;
            invSt.potionScrollY -= ev.delta * (POTION_ROW_H / 3);
            layoutPotionRows(invSt, false);
        }

        private function onPotionTrackDown(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null || info.invSt == null) return;
            var invSt:Object = info.invSt;
            var sbTrack:Sprite = invSt.potionSbTrack as Sprite;
            var sbThumb:Sprite = invSt.potionSbThumb as Sprite;
            if (sbTrack == null || sbThumb == null) return;

            if (ev.target == sbThumb) {
                removePotionDragListeners(invSt);
                invSt.potionDragOff = sbTrack.mouseY - sbThumb.y;
                var stg:Stage = getActiveStage();
                if (stg != null) {
                    invSt.potionDragStage = stg;
                    stg.addEventListener(MouseEvent.MOUSE_MOVE, onPotionDragMove, false, 0, false);
                    stg.addEventListener(MouseEvent.MOUSE_UP, onPotionDragUp, false, 0, false);
                }
            } else {
                invSt.potionScrollY += (sbTrack.mouseY < sbThumb.y) ? -POTION_LIST_H : POTION_LIST_H;
                layoutPotionRows(invSt, false);
            }
        }

        private function onPotionDragMove(ev:MouseEvent):void {
            if (_invFrameList.length == 0) return;
            var invSt:Object = _invFrameList[_invFrameList.length - 1];
            if (invSt == null || invSt.customListMode == "" || invSt.potionDragStage == null) return;
            var sbTrack:Sprite = invSt.potionSbTrack as Sprite;
            if (sbTrack == null) return;
            var availTrack:Number = (POTION_LIST_H - 4) - invSt.potionThumbH;
            var maxScroll:int = invSt.potionView.length * POTION_ROW_H - POTION_LIST_H;
            if (availTrack <= 0 || maxScroll <= 0) return;
            var pos:Number = sbTrack.mouseY - invSt.potionDragOff;
            if (pos < 0) pos = 0;
            else if (pos > availTrack) pos = availTrack;
            invSt.potionScrollY = int((pos / availTrack) * maxScroll);
            layoutPotionRows(invSt, false);
            ev.updateAfterEvent();
        }

        private function onPotionDragUp(ev:MouseEvent):void {
            for (var i:int = 0; i < _invFrameList.length; i++) {
                removePotionDragListeners(_invFrameList[i]);
            }
        }

        private function removePotionDragListeners(invSt:Object):void {
            if (invSt == null || invSt.potionDragStage == null) return;
            try {
                invSt.potionDragStage.removeEventListener(MouseEvent.MOUSE_MOVE, onPotionDragMove);
                invSt.potionDragStage.removeEventListener(MouseEvent.MOUSE_UP, onPotionDragUp);
            } catch (e:*) {}
            invSt.potionDragStage = null;
        }

        private function onPotionRowOver(ev:MouseEvent):void {
            var row:Sprite = ev.currentTarget as Sprite;
            if (row != null) {
                try { row["setHover"](true); } catch (e:*) {}
            }
        }

        private function onPotionRowOut(ev:MouseEvent):void {
            var row:Sprite = ev.currentTarget as Sprite;
            if (row != null) {
                try { row["setHover"](false); } catch (e:*) {}
            }
        }

        private function togglePotionMultiItem(invSt:Object, item:Object):void {
            if (invSt == null || item == null) return;
            try {
                if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click");
            } catch (eSnd:*) {}

            var arr:Array = invSt.multiOrder as Array;
            var existingIdx:int = getMultiOrderIndex(invSt, item);
            if (existingIdx >= 0) {
                arr.splice(existingIdx, 1);
            } else {
                arr.push(item);
            }

            invSt.multiBtnSig = "";
            syncMultiButton(invSt);
            refreshPotionActiveRows(invSt);

            if (arr.length > 0) {
                var latest:Object = arr[arr.length - 1];
                invSt.potionSelItem = latest;
                try {
                    invSt.frame["update"]({ "eventType": "listItemASel", "fData": latest });
                } catch (eUpd2:*) {}
                syncMultiPreviewButtons(invSt);
            } else {
                invSt.potionSelItem = null;
                invSt.multiPreviewActive = false;
                hidePreviewPanelForInv(invSt);
            }
        }

        private function onPotionRowClick(ev:MouseEvent):void {
            var row:Sprite = ev.currentTarget as Sprite;
            var info:Object = (row != null) ? _invUiMap[row] : null;
            if (info == null || info.invSt == null) return;
            var invSt:Object = info.invSt;
            var item:Object = row["item"];
            if (item == null || _gameRoot == null) return;
            try {
                if (Boolean(_gameRoot.isGreedyModalInStack())) return;
            } catch (eM:*) {}

            ev.stopPropagation();

            if (!invSt.multiMode) {
                invSt.potionSelItem = item;
                refreshPotionActiveRows(invSt);
                try {
                    invSt.frame["update"]({ "eventType": "listItemASel", "fData": item });
                } catch (eUpd:*) {}
                return;
            }

            // Multi-select mode ON: toggle item in ordered click list
            togglePotionMultiItem(invSt, item);
        }

        private function syncMultiPreviewButtons(invSt:Object):void {
            var inMulti:Boolean = Boolean(invSt.potionSubActive && invSt.multiMode);
            var selCount:int = (inMulti && invSt.multiOrder != null) ? invSt.multiOrder.length : 0;
            if (!inMulti && !invSt.multiPreviewActive) return;

            var lay:Object = findInvLayout(invSt);
            if (lay == null || lay.previewPanel == null) return;
            var prevPanel:DisplayObjectContainer = lay.previewPanel as DisplayObjectContainer;
            if (prevPanel == null || !prevPanel.visible) return;

            var btn1:MovieClip = null;
            var btn2:MovieClip = null;
            try {
                var frList:Array = lay.previewPanel.frames as Array;
                if (frList != null) {
                    for (var fi:int = 0; fi < frList.length; fi++) {
                        var fe:Object = frList[fi];
                        if (fe == null || !(fe.mc is MovieClip)) continue;
                        var ets:Array = fe.eventTypes as Array;
                        if (ets != null) {
                            if (ets.indexOf("previewButton1Update") >= 0) btn1 = fe.mc as MovieClip;
                            else if (ets.indexOf("previewButton2Update") >= 0) btn2 = fe.mc as MovieClip;
                        }
                    }
                }
            } catch (eFr:*) {}
            if (btn1 == null && btn2 == null) {
                var maxY:Number = -1;
                var n:int = prevPanel.numChildren;
                for (var i:int = 0; i < n; i++) {
                    var ch0:DisplayObject = prevPanel.getChildAt(i);
                    if (ch0 != null && getQualifiedClassName(ch0) == "LPFFrameGenericButton") {
                        if (ch0.y > maxY) maxY = ch0.y;
                    }
                }
                if (maxY < 0) return;
                for (var j:int = 0; j < n; j++) {
                    var ch:DisplayObject = prevPanel.getChildAt(j);
                    if (ch != null && getQualifiedClassName(ch) == "LPFFrameGenericButton") {
                        var mc:MovieClip = ch as MovieClip;
                        if (mc != null && Math.abs(mc.y - maxY) <= 12) {
                            if (mc.x < 120) btn1 = mc;
                            else btn2 = mc;
                        }
                    }
                }
            }

            if (inMulti) {
                invSt.multiPreviewActive = true;
                // Hide Consume button (btn1) in Multi mode
                if (btn1 != null && btn1.visible) {
                    btn1.visible = false;
                }
                if (btn2 != null) {
                    if (selCount > 0) {
                        if (_invUiMap[btn2] == null) {
                            _invUiMap[btn2] = { kind: "multiUseBtn", invSt: invSt };
                            btn2.addEventListener(MouseEvent.CLICK, onMultiUseBtnClick, false, 100, false);
                            invSt.hookedPreviewBtns.push(btn2);
                        }
                        var wantLabel:String = "Use (" + selCount + ")";
                        try {
                            if (btn2["t1"] != null && btn2["t1"].text != "") btn2["t1"].text = "";
                            if (btn2["t2"] != null && btn2["t2"].text != wantLabel) btn2["t2"].text = wantLabel;
                            if (btn2["btn1"] != null && btn2["btn1"].visible) btn2["btn1"].visible = false;
                            if (btn2["btn2"] != null && !btn2["btn2"].visible) btn2["btn2"].visible = true;
                            btn2.visible = true;
                            btn2.mouseEnabled = true;
                            btn2.mouseChildren = true;
                        } catch (eB2:*) {}
                    } else if (btn2.visible) {
                        // Multi mode ON with 0 selected (browsing with arrows): hide action button until Space/Click selects one
                        btn2.visible = false;
                    }
                }
            } else {
                invSt.multiPreviewActive = false;
            }
        }

        private function onMultiUseBtnClick(ev:MouseEvent):void {
            var info:Object = _invUiMap[ev.currentTarget];
            if (info == null || info.invSt == null) return;
            var invSt:Object = info.invSt;
            if (!invSt.potionSubActive || !invSt.multiMode || invSt.multiOrder == null || invSt.multiOrder.length == 0) {
                return; // Let AQW's native handler run normally
            }

            ev.stopImmediatePropagation();
            try {
                if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click");
            } catch (eS:*) {}

            startMultiPotionUse(invSt.multiOrder as Array);

            invSt.multiOrder.length = 0;
            invSt.potionSelItem = null;
            invSt.multiPreviewActive = false;
            invSt.multiBtnSig = "";
            syncMultiButton(invSt);
            refreshPotionActiveRows(invSt);
            hidePreviewPanelForInv(invSt);
        }

        private function updatePotionTabUi(invSt:Object):void {
            syncMultiButton(invSt);

            var nativeTab:int = detectNativeTabIdx(invSt);
            var wantMode:String = "";
            if (invSt.potionSubActive) {
                wantMode = "potion";
            } else if (nativeTab == 0 && !invSt.classFilterActive && !invSt.armorFromAll && int(invSt.activeSubIdx) == 0) {
                wantMode = "all";
            }

            if (wantMode != invSt.customListMode) {
                invSt.customListMode = wantMode;
                invSt.potionScrollY = 0;
                invSt.lastPotionViewSig = "";
                invSt.lastPotionCheckFrame = -999;
                invSt.lastPotionSearchQ = "";
                invSt.lastPotionInvLen = -1;
                invSt.lastPotionFavVer = -1;
            }

            if (wantMode == "") {
                if (invSt.potionListArea != null && (invSt.potionListArea as Sprite).visible) {
                    (invSt.potionListArea as Sprite).visible = false;
                }
                if (invSt.nativeListArea != null && !(invSt.nativeListArea as Sprite).visible) {
                    (invSt.nativeListArea as Sprite).visible = true;
                }
                return;
            }

            var area:Sprite = ensurePotionListArea(invSt);
            if (area == null) return;
            if (invSt.nativeListArea != null && (invSt.nativeListArea as Sprite).visible) {
                (invSt.nativeListArea as Sprite).visible = false;
            }
            if (!area.visible) {
                area.visible = true;
            }

            // Sync single-select highlight with layout.iSel / layout.eSel when Multi is OFF
            if (!invSt.multiMode) {
                try {
                    var lay:Object = findInvLayout(invSt);
                    var curSel:Object = (lay != null) ? ((lay.iSel != null) ? lay.iSel : lay.eSel) : null;
                    if (curSel !== invSt.potionSelItem) {
                        invSt.potionSelItem = curSel;
                        refreshPotionActiveRows(invSt);
                    }
                } catch (eSel:*) {}
            }

            var curQ:String = (invSt.tfSearch != null) ? String(TextField(invSt.tfSearch).text) : "";
            var curInvLen:int = -1;
            try {
                if (_gameRoot != null && _gameRoot.world != null && _gameRoot.world.myAvatar != null) {
                    var av:Object = _gameRoot.world.myAvatar;
                    var iLen:int = (av.items is Array) ? (av.items as Array).length : 0;
                    var hLen:int = (wantMode == "all" && av.houseitems is Array) ? (av.houseitems as Array).length : 0;
                    curInvLen = iLen * 10000 + hLen;
                }
            } catch (eLen:*) {}

            var curFavVer:int = getFavStoreVersion();
            var checkInterval:int = (wantMode == "all") ? 15 : 6;
            var needCheck:Boolean = (invSt.lastPotionViewSig == "")
                || (curQ != invSt.lastPotionSearchQ)
                || (curInvLen != invSt.lastPotionInvLen)
                || (curFavVer != invSt.lastPotionFavVer)
                || ((_frameCounter - int(invSt.lastPotionCheckFrame)) >= checkInterval);

            if (needCheck) {
                invSt.lastPotionCheckFrame = _frameCounter;
                invSt.lastPotionSearchQ = curQ;
                invSt.lastPotionInvLen = curInvLen;
                invSt.lastPotionFavVer = curFavVer;

                var tmpView:Array = invSt.tmpPotionView as Array;
                tmpView.length = 0;
                var sig:String = buildCustomInvViewAndSig(invSt, wantMode, nativeTab, tmpView);
                if (sig != invSt.lastPotionViewSig) {
                    invSt.lastPotionViewSig = sig;
                    tmpView.sort(wantMode == "potion" ? comparePotionItems : compareInvAllItems);
                    var liveView:Array = invSt.potionView as Array;
                    liveView.length = 0;
                    for (var vi:int = 0; vi < tmpView.length; vi++) {
                        liveView.push(tmpView[vi]);
                    }
                    tmpView.length = 0;
                    if (wantMode == "potion" && pruneMultiOrder(invSt)) {
                        invSt.multiBtnSig = "";
                        syncMultiButton(invSt);
                        if (invSt.multiMode && invSt.multiOrder.length == 0) {
                            invSt.multiPreviewActive = false;
                            hidePreviewPanelForInv(invSt);
                        }
                    }
                    layoutPotionRows(invSt, true);
                } else {
                    tmpView.length = 0;
                }
            }

            if (wantMode == "potion") {
                syncMultiPreviewButtons(invSt);
            }
        }

        private function disposePotionTabState(invSt:Object):void {
            if (invSt == null) return;
            removePotionDragListeners(invSt);
            try {
                if (invSt.potionWheelStage != null) {
                    invSt.potionWheelStage.removeEventListener(MouseEvent.MOUSE_WHEEL, onPotionStageWheel, true);
                    invSt.potionWheelStage = null;
                }
            } catch (eW:*) {}
            try {
                if (invSt.multiBtn != null) {
                    var mb:Sprite = invSt.multiBtn as Sprite;
                    mb.removeEventListener(MouseEvent.CLICK, onMultiBtnClick);
                    mb.removeEventListener(MouseEvent.ROLL_OVER, onMultiBtnOver);
                    mb.removeEventListener(MouseEvent.ROLL_OUT, onMultiBtnOut);
                    delete _invUiMap[mb];
                    if (mb.parent != null) mb.parent.removeChild(mb);
                    invSt.multiBtn = null;
                    invSt.multiBtnTf = null;
                }
            } catch (eM:*) {}
            try {
                if (invSt.potionSbTrack != null) {
                    (invSt.potionSbTrack as Sprite).removeEventListener(MouseEvent.MOUSE_DOWN, onPotionTrackDown);
                    delete _invUiMap[invSt.potionSbTrack];
                }
            } catch (eSb:*) {}
            try {
                var act:Object = invSt.potionActiveRows;
                if (act != null) {
                    for (var k:String in act) {
                        destroyPotionRow(act[k] as Sprite);
                    }
                    invSt.potionActiveRows = {};
                }
                var pool:Array = invSt.potionRowPool as Array;
                if (pool != null) {
                    for (var p:int = 0; p < pool.length; p++) {
                        destroyPotionRow(pool[p] as Sprite);
                    }
                    pool.length = 0;
                }
            } catch (eR:*) {}
            try {
                if (invSt.potionListArea != null) {
                    var la:Sprite = invSt.potionListArea as Sprite;
                    if (la.parent != null) la.parent.removeChild(la);
                    invSt.potionListArea = null;
                }
                if (invSt.nativeListArea != null) {
                    (invSt.nativeListArea as Sprite).visible = true;
                }
            } catch (eA:*) {}
            try {
                var pb:Array = invSt.hookedPreviewBtns as Array;
                if (pb != null) {
                    for (var b:int = 0; b < pb.length; b++) {
                        var btn:Sprite = pb[b] as Sprite;
                        if (btn != null) {
                            btn.removeEventListener(MouseEvent.CLICK, onMultiUseBtnClick);
                            delete _invUiMap[btn];
                        }
                    }
                    pb.length = 0;
                }
            } catch (ePb:*) {}
            if (invSt.multiOrder != null) invSt.multiOrder.length = 0;
            if (invSt.potionView != null) invSt.potionView.length = 0;
            if (invSt.tmpPotionView != null) invSt.tmpPotionView.length = 0;
            if (invSt.tmpRelKeys != null) invSt.tmpRelKeys.length = 0;
            if (invSt.tmpSigParts != null) invSt.tmpSigParts.length = 0;
            invSt.potionSubActive = false;
            invSt.potionSubSet = null;
            invSt.activeSubIdx = 0;
            invSt.customListMode = "";
            invSt.multiMode = false;
            invSt.potionListHolder = null;
            invSt.potionSbTrack = null;
            invSt.potionSbThumb = null;
            invSt.potionTfEmpty = null;
            invSt.potionSelItem = null;
            invSt.multiPreviewActive = false;
        }

        // --- Decoupled Smart Delayed Multi-Use Queue (runs safely even after Inventory closes) ---

        private function clearMultiPotionQueue():void {
            _multiQueue.length = 0;
            _multiNextAt = 0;
            _multiQueueRoom = -1;
            _multiWaitLockdown = false;
            _multiLockdownStartAt = 0;
        }

        private function startMultiPotionUse(selectedItems:Array):void {
            clearMultiPotionQueue();
            if (selectedItems == null || selectedItems.length == 0 || _gameRoot == null || _gameRoot.world == null) return;

            try {
                _multiQueueRoom = int(_gameRoot.world.curRoom);
            } catch (eR:*) {
                _multiQueueRoom = -1;
            }

            for (var i:int = 0; i < selectedItems.length; i++) {
                var it:Object = selectedItems[i];
                if (it == null) continue;
                var lk:String = (it.sLink != null) ? String(it.sLink).toLowerCase() : "";
                // Smart mode (Option B): Tonic & Elixir -> direct Use (serverUseItem), Potion & Scroll -> Equip to Slot 6
                var act:String = (lk == "tonic" || lk == "elixir") ? "use" : "equip";
                _multiQueue.push({
                    itemId: int(it.ItemID),
                    action: act
                });
            }

            _multiNextAt = 0;
            _multiWaitLockdown = false;
            if (_multiQueue.length > 0) {
                tickMultiPotionQueue();
            }
        }

        private function findLiveAvatarItemById(itemId:int):Object {
            try {
                var arr:Array = _gameRoot.world.myAvatar.items as Array;
                if (arr == null) return null;
                for (var i:int = 0; i < arr.length; i++) {
                    var it:Object = arr[i];
                    if (it != null && int(it.ItemID) == itemId) return it;
                }
            } catch (e:*) {}
            return null;
        }

        private function tickMultiPotionQueue():void {
            if (_multiQueue.length == 0) return;
            if (_gameRoot == null || _gameRoot.world == null || _gameRoot.world.myAvatar == null || _gameRoot.sfc == null) {
                clearMultiPotionQueue();
                return;
            }

            var world:Object = _gameRoot.world;
            try {
                // Cancel safely if player changed rooms or died
                if (_multiQueueRoom >= 0 && int(world.curRoom) != _multiQueueRoom) {
                    clearMultiPotionQueue();
                    return;
                }
                var dl:Object = world.myAvatar.dataLeaf;
                if (dl != null && ("intState" in dl) && int(dl.intState) == 0) {
                    clearMultiPotionQueue();
                    return;
                }
            } catch (eGuard:*) {}

            var now:int = getTimer();
            if (_multiWaitLockdown) {
                var locked:Boolean = false;
                try { locked = Boolean(world.lockdownPots); } catch (eLk:*) {}
                if (locked && (now - _multiLockdownStartAt) < MULTI_LOCKDOWN_MAX_MS) {
                    return;
                }
                _multiWaitLockdown = false;
            }
            if (now < _multiNextAt) return;

            var entry:Object = _multiQueue.shift();
            if (entry == null) return;

            var liveItem:Object = findLiveAvatarItemById(int(entry.itemId));
            if (liveItem == null || int(liveItem.iQty) <= 0) {
                // Item no longer owned or quantity depleted; proceed immediately to next item
                _multiNextAt = now + 50;
                return;
            }

            var didAct:Boolean = false;
            if (entry.action == "use") {
                try {
                    world.sendUseItemRequest(liveItem);
                    if (_gameRoot.mixer != null) _gameRoot.mixer.playSound("Good");
                    didAct = true;
                } catch (eUse:*) {}
                if (_multiQueue.length > 0) {
                    _multiNextAt = now + (didAct ? MULTI_USE_DELAY_MS : 100);
                }
            } else {
                // Equip Potion / Scroll to Slot 6 (skip safely if already equipped so we never accidentally unequip)
                if (int(liveItem.bEquip) != 1) {
                    try {
                        _gameRoot.toggleItemEquip(liveItem);
                        didAct = true;
                    } catch (eEq:*) {}
                }
                if (_multiQueue.length > 0) {
                    var nextEntry:Object = _multiQueue[0];
                    var nextIsEquip:Boolean = (nextEntry != null && nextEntry.action == "equip");
                    if (didAct) {
                        _multiNextAt = now + (nextIsEquip ? MULTI_EQUIP_TO_EQUIP_MS : MULTI_EQUIP_DELAY_MS);
                        _multiWaitLockdown = true;
                        _multiLockdownStartAt = now;
                    } else {
                        _multiNextAt = now + 80;
                    }
                }
            }
        }

        // =========================================================================
        // FEATURE 4: Safe Arrow & Space Keyboard Navigation (Blocks Character Walk)
        // =========================================================================

        private function syncKbNavHooks():void {
            if (_scanListFrames.length == 0) {
                if (_kbStage != null) cleanupKbNavHooks();
                return;
            }
            // If armed frame was closed or detached, disarm cleanly
            if (_kbArmedFrame != null && (_kbArmedFrame.stage == null || _scanListFrames.indexOf(_kbArmedFrame) < 0)) {
                clearKbHover();
                _kbArmedFrame = null;
                _kbCursorItem = null;
                _kbCursorRowY = -1;
            }
            var stg:Stage = getActiveStage();
            if (stg == null || stg == _kbStage) return;
            cleanupKbNavHooks();
            _kbStage = stg;
            stg.addEventListener(KeyboardEvent.KEY_DOWN, onKbStageKeyDown, true, 200, false);
            stg.addEventListener(KeyboardEvent.KEY_DOWN, onKbStageKeyDown, false, 200, false);
            stg.addEventListener(KeyboardEvent.KEY_UP, onKbStageKeyUp, true, 200, false);
            stg.addEventListener(KeyboardEvent.KEY_UP, onKbStageKeyUp, false, 200, false);
            stg.addEventListener(MouseEvent.MOUSE_DOWN, onKbStageMouseDown, true, 10, false);
        }

        private function cleanupKbNavHooks():void {
            clearKbHover();
            if (_kbStage != null) {
                try {
                    _kbStage.removeEventListener(KeyboardEvent.KEY_DOWN, onKbStageKeyDown, true);
                    _kbStage.removeEventListener(KeyboardEvent.KEY_DOWN, onKbStageKeyDown, false);
                    _kbStage.removeEventListener(KeyboardEvent.KEY_UP, onKbStageKeyUp, true);
                    _kbStage.removeEventListener(KeyboardEvent.KEY_UP, onKbStageKeyUp, false);
                    _kbStage.removeEventListener(MouseEvent.MOUSE_DOWN, onKbStageMouseDown, true);
                } catch (e:*) {}
                _kbStage = null;
            }
            _kbSwallowed = {};
            _kbArmedFrame = null;
            _kbCursorItem = null;
            _kbCursorRowY = -1;
            _kbTmpRows.length = 0;
        }

        private function clearKbHover():void {
            if (_kbHoverRow != null) {
                try { _kbHoverRow["setHover"](false); } catch (e:*) {}
                _kbHoverRow = null;
            }
        }

        private function isDisplayBranchVisible(obj:DisplayObject):Boolean {
            var cur:DisplayObject = obj;
            for (var d:int = 0; d < 8 && cur != null; d++) {
                if (!cur.visible) return false;
                if (cur == _hookedPopup) return true;
                cur = cur.parent;
            }
            return obj != null && obj.stage != null;
        }

        private function getActiveKbListFrame():DisplayObjectContainer {
            for (var i:int = _scanListFrames.length - 1; i >= 0; i--) {
                var frm:DisplayObjectContainer = _scanListFrames[i] as DisplayObjectContainer;
                if (frm != null && frm.stage != null && isDisplayBranchVisible(frm)) {
                    return frm;
                }
            }
            return null;
        }

        private function isTypingFocus(stg:Stage):Boolean {
            if (stg == null) return false;
            try {
                var foc:Object = stg.focus;
                if (foc is TextField && TextField(foc).type == TextFieldType.INPUT) return true;
            } catch (e:*) {}
            return false;
        }

        private function isBankMultiOn():Boolean {
            try {
                if (_gameRoot != null && _gameRoot.litePreference != null && _gameRoot.litePreference.data != null && _gameRoot.litePreference.data.dOptions != null) {
                    return _gameRoot.litePreference.data.dOptions.bankMulti == true;
                }
            } catch (e:*) {}
            return false;
        }

        private function getLocalXInAncestor(child:DisplayObject, ancestor:DisplayObject):Number {
            var lx:Number = 0;
            var cur:DisplayObject = child;
            for (var d:int = 0; d < 8 && cur != null && cur != ancestor; d++) {
                lx += cur.x;
                cur = cur.parent;
            }
            return lx;
        }

        private function onKbStageMouseDown(ev:MouseEvent):void {
            if (_scanListFrames.length == 0) return;
            var cur:DisplayObject = ev.target as DisplayObject;
            var hitRow:Sprite = null;
            for (var d:int = 0; d < 5 && cur != null; d++) {
                if (getQualifiedClassName(cur) == "LPFElementInvAQRow") {
                    hitRow = cur as Sprite;
                    break;
                }
                cur = cur.parent;
            }
            if (hitRow == null) return;

            var owner:DisplayObjectContainer = null;
            var anc:DisplayObject = hitRow.parent;
            for (var a:int = 0; a < 8 && anc != null; a++) {
                if (_scanListFrames.indexOf(anc) >= 0) {
                    owner = anc as DisplayObjectContainer;
                    break;
                }
                anc = anc.parent;
            }
            if (owner == null) return;

            clearKbHover();
            _kbArmedFrame = owner;
            _kbCursorItem = hitRow["item"];
            _kbCursorRowY = Math.round(hitRow.y);
            if (getQualifiedClassName(owner) == "LPFFrameBankAQ") {
                _kbBankSide = (getLocalXInAncestor(hitRow, owner) < 400) ? "bank" : "inv";
            }
        }

        private function isMultiActiveOnFrame(frame:DisplayObjectContainer):Boolean {
            if (frame == null) return false;
            var clsName:String = getQualifiedClassName(frame);
            if (clsName == "LPFFrameBankAQ") {
                var bkSt:Object = _bankFrames[frame];
                if (bkSt != null && bkSt.built) return Boolean(bkSt.multiMode);
                return isBankMultiOn();
            }
            if (clsName == "LPFFrameInvAQ") {
                var invSt:Object = _invFrames[frame];
                return invSt != null && invSt.customListMode == "potion" && Boolean(invSt.multiMode);
            }
            return false;
        }

        private function onKbStageKeyUp(ev:KeyboardEvent):void {
            var kc:uint = ev.keyCode;
            if (_kbSwallowed[kc]) {
                ev.stopImmediatePropagation();
                delete _kbSwallowed[kc];
            }
        }

        private function onKbStageKeyDown(ev:KeyboardEvent):void {
            var kc:uint = ev.keyCode;
            var isArrow:Boolean = (kc == 37 || kc == 38 || kc == 39 || kc == 40);
            var isSpace:Boolean = (kc == 32);
            var isBankCatKey:Boolean = (kc == 81 || kc == 69 || kc == 65 || kc == 68);
            if (!isArrow && !isSpace && !isBankCatKey) return;

            var activeFrame:DisplayObjectContainer = getActiveKbListFrame();
            if (activeFrame == null) return;
            if (isTypingFocus(_kbStage)) return;
            try {
                if (_gameRoot != null && Boolean(_gameRoot.isGreedyModalInStack())) return;
            } catch (eMod:*) {}

            var clsName0:String = getQualifiedClassName(activeFrame);
            if (isBankCatKey) {
                if (clsName0 == "LPFFrameBankAQ") {
                    var bStKey:Object = _bankFrames[activeFrame];
                    if (bStKey != null && bStKey.uiRoot != null && (bStKey.uiRoot as Sprite).visible) {
                        ev.stopImmediatePropagation();
                        _kbSwallowed[kc] = true;
                        if (kc == 81) cycleBankSideCategory(bStKey, bStKey.bankSide, -1);
                        else if (kc == 69) cycleBankSideCategory(bStKey, bStKey.bankSide, 1);
                        else if (kc == 65) cycleBankSideCategory(bStKey, bStKey.invSide, -1);
                        else if (kc == 68) cycleBankSideCategory(bStKey, bStKey.invSide, 1);
                    }
                }
                return;
            }

            var multiOn:Boolean = isMultiActiveOnFrame(activeFrame);
            if (isSpace) {
                if (clsName0 == "LPFFrameBankAQ") {
                    var bStSp:Object = _bankFrames[activeFrame];
                    if (bStSp != null && bStSp.multiMode && _kbArmedFrame == activeFrame && _kbCursorItem != null) {
                        ev.stopImmediatePropagation();
                        _kbSwallowed[kc] = true;
                        var spNowB:int = getTimer();
                        if ((spNowB - _kbLastSpaceAt) < 80) return;
                        _kbLastSpaceAt = spNowB;
                        handleKbSpaceInCustomBank(bStSp);
                    }
                    return;
                }
                if (!multiOn || _kbArmedFrame != activeFrame || _kbCursorItem == null) return;
                ev.stopImmediatePropagation();
                _kbSwallowed[kc] = true;
                var spNow:int = getTimer();
                if ((spNow - _kbLastSpaceAt) < 80) return;
                _kbLastSpaceAt = spNow;
                handleKbSpaceInMulti(activeFrame);
                return;
            }

            // Always block Arrow keys from reaching AQW character movement while a list popup is open
            ev.stopImmediatePropagation();
            _kbSwallowed[kc] = true;

            var now:int = getTimer();
            if ((now - _kbLastMoveAt) < KB_REPEAT_MS) return;
            _kbLastMoveAt = now;

            // Activate directly on first arrow press (panel starts empty until arrow or mouse click)
            if (_kbArmedFrame != activeFrame) {
                clearKbHover();
                _kbArmedFrame = activeFrame;
                _kbCursorItem = null;
                _kbCursorRowY = -1;
                _kbBankSide = "bank";
            }

            var clsName:String = getQualifiedClassName(activeFrame);
            // Left / Right: switch Bank column (Bank <-> Inventory); blocked no-op in Inv/Shop/Merge
            if (kc == 37 || kc == 39) {
                if (clsName == "LPFFrameBankAQ") {
                    var bStLr:Object = _bankFrames[activeFrame];
                    if (bStLr != null && bStLr.uiRoot != null) {
                        switchCustomBankColumnNav(bStLr, (kc == 37) ? "bank" : "inv");
                    } else {
                        switchBankColumnNav(activeFrame, (kc == 37) ? "bank" : "inv");
                    }
                }
                return;
            }

            var dir:int = (kc == 40) ? 1 : -1;
            if (clsName == "LPFFrameBankAQ") {
                var bStNav:Object = _bankFrames[activeFrame];
                if (bStNav != null && bStNav.uiRoot != null) {
                    stepCustomBankListNav(bStNav, dir);
                    return;
                }
            }
            if (clsName == "LPFFrameInvAQ") {
                var invSt:Object = _invFrames[activeFrame];
                if (invSt != null && invSt.customListMode != "") {
                    stepCustomInvListNav(invSt, dir);
                    return;
                }
            }
            stepNativeListNav(activeFrame, clsName == "LPFFrameBankAQ", dir);
        }

        private function findItemIndexInArray(arr:Array, target:Object):int {
            if (arr == null || target == null) return -1;
            for (var i:int = 0; i < arr.length; i++) {
                if (arr[i] === target) return i;
            }
            var tid:int = int(target.ItemID);
            if (tid > 0) {
                for (var j:int = 0; j < arr.length; j++) {
                    if (arr[j] != null && int(arr[j].ItemID) == tid) return j;
                }
            }
            return -1;
        }

        private function stepCustomInvListNav(invSt:Object, dir:int):void {
            var view:Array = invSt.potionView as Array;
            if (view == null || view.length == 0) return;

            var curIdx:int = findItemIndexInArray(view, _kbCursorItem);
            if (curIdx < 0 && !invSt.multiMode) {
                curIdx = findItemIndexInArray(view, invSt.potionSelItem);
            }

            var nextIdx:int;
            if (curIdx < 0) {
                // Nothing selected yet: start at first visible row
                nextIdx = int(invSt.potionScrollY / POTION_ROW_H);
                if (nextIdx < 0) nextIdx = 0;
                else if (nextIdx >= view.length) nextIdx = view.length - 1;
            } else {
                nextIdx = curIdx + dir;
                if (nextIdx < 0) nextIdx = 0;
                else if (nextIdx >= view.length) nextIdx = view.length - 1;
                if (nextIdx == curIdx) return;
            }

            var rowTop:int = nextIdx * POTION_ROW_H;
            var rowBot:int = rowTop + POTION_ROW_H;
            if (rowTop < invSt.potionScrollY) {
                invSt.potionScrollY = rowTop;
            } else if (rowBot > invSt.potionScrollY + POTION_LIST_H) {
                invSt.potionScrollY = rowBot - POTION_LIST_H;
            }
            layoutPotionRows(invSt, false);

            var nextItem:Object = view[nextIdx];
            _kbCursorItem = nextItem;
            _kbCursorRowY = rowTop;

            if (invSt.customListMode == "potion" && invSt.multiMode) {
                // Multi ON: move hover cursor & show preview without auto-selecting; Space toggles select
                clearKbHover();
                var targetRow:Sprite = invSt.potionActiveRows[nextIdx] as Sprite;
                if (targetRow != null) {
                    try { targetRow["setHover"](true); } catch (eH:*) {}
                    _kbHoverRow = targetRow;
                }
                try {
                    invSt.frame["update"]({ "eventType": "listItemASel", "fData": nextItem });
                } catch (ePr:*) {}
                syncMultiPreviewButtons(invSt);
            } else {
                clearKbHover();
                invSt.potionSelItem = nextItem;
                refreshPotionActiveRows(invSt);
                try {
                    invSt.frame["update"]({ "eventType": "listItemASel", "fData": nextItem });
                } catch (eUpd:*) {}
            }
        }

        private function findNativeListHolder(container:DisplayObjectContainer, rootFrame:DisplayObjectContainer, wantBankSide:String, depth:int):DisplayObjectContainer {
            if (container == null || !container.visible || depth > 3) return null;
            if (container.name == "__grimPotionListArea" || container.name == "__grimPotionListHolder") return null;

            if (container.scrollRect != null && container.numChildren > 0) {
                for (var r:int = 0; r < container.numChildren; r++) {
                    var rc:DisplayObject = container.getChildAt(r);
                    if (rc != null && rc.visible && getQualifiedClassName(rc) == "LPFElementInvAQRow") {
                        if (wantBankSide != null) {
                            var lx:Number = getLocalXInAncestor(container, rootFrame);
                            var isLeft:Boolean = (lx < 400);
                            if ((wantBankSide == "bank" && !isLeft) || (wantBankSide == "inv" && isLeft)) {
                                return null;
                            }
                        }
                        return container;
                    }
                }
            }
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObjectContainer = container.getChildAt(i) as DisplayObjectContainer;
                if (c == null || !c.visible) continue;
                var found:DisplayObjectContainer = findNativeListHolder(c, rootFrame, wantBankSide, depth + 1);
                if (found != null) return found;
            }
            return null;
        }

        private function collectVisibleRowsSorted(holder:DisplayObjectContainer, outRows:Array):void {
            outRows.length = 0;
            if (holder == null) return;
            var n:int = holder.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = holder.getChildAt(i);
                if (c != null && c.visible && getQualifiedClassName(c) == "LPFElementInvAQRow") {
                    outRows.push(c);
                }
            }
            outRows.sortOn("y", Array.NUMERIC);
        }

        private function findRowInList(rows:Array, targetItem:Object, fallbackY:int):Sprite {
            var i:int;
            var r:Sprite;
            if (targetItem != null) {
                for (i = 0; i < rows.length; i++) {
                    r = rows[i] as Sprite;
                    if (r["item"] === targetItem) return r;
                }
                var tid:int = int(targetItem.ItemID);
                if (tid > 0) {
                    for (i = 0; i < rows.length; i++) {
                        r = rows[i] as Sprite;
                        if (r["item"] != null && int(r["item"].ItemID) == tid) return r;
                    }
                }
            }
            if (fallbackY >= 0) {
                for (i = 0; i < rows.length; i++) {
                    r = rows[i] as Sprite;
                    if (Math.round(r.y) == fallbackY) return r;
                }
            }
            return null;
        }

        private function findRowByY(rows:Array, targetY:int):Sprite {
            for (var i:int = 0; i < rows.length; i++) {
                var r:Sprite = rows[i] as Sprite;
                if (Math.round(r.y) == targetY) return r;
            }
            return null;
        }

        private function dispatchNativeWheelOnHolder(holder:DisplayObjectContainer, wheelDelta:int):void {
            if (holder == null || holder.parent == null || wheelDelta == 0) return;
            var area:DisplayObjectContainer = holder.parent;
            try {
                area.dispatchEvent(new MouseEvent(MouseEvent.MOUSE_WHEEL, true, false, 60, 60, null, false, false, false, false, wheelDelta));
            } catch (e:*) {}
        }

        private function showBankPreviewForItem(bankFrame:DisplayObjectContainer, item:Object):void {
            if (bankFrame == null || item == null) return;
            try {
                var lay:Object = bankFrame.parent;
                if (lay != null && lay.previewPanel != null) {
                    lay.previewPanel.Show(item);
                }
            } catch (e:*) {}
        }

        private function pickFirstVisibleRow(rows:Array, sr:Rectangle):Sprite {
            if (rows == null || rows.length == 0) return null;
            var pickRow:Sprite = rows[0] as Sprite;
            if (sr != null) {
                for (var i:int = 0; i < rows.length; i++) {
                    var cand:Sprite = rows[i] as Sprite;
                    if (cand != null && cand.y >= sr.y - 1) {
                        pickRow = cand;
                        break;
                    }
                }
            }
            return pickRow;
        }

        private function stepNativeListNav(frame:DisplayObjectContainer, isBank:Boolean, dir:int):void {
            var holder:DisplayObjectContainer = findNativeListHolder(frame, frame, isBank ? _kbBankSide : null, 0);
            if (holder == null) return;

            collectVisibleRowsSorted(holder, _kbTmpRows);
            if (_kbTmpRows.length == 0) return;

            var sr:Rectangle = holder.scrollRect;
            var curRow:Sprite = findRowInList(_kbTmpRows, _kbCursorItem, _kbCursorRowY);
            var targetRow:Sprite = null;
            var targetY:int = 0;

            if (curRow == null) {
                // Nothing selected yet: start directly at first visible row
                targetRow = pickFirstVisibleRow(_kbTmpRows, sr);
                if (targetRow == null || targetRow["item"] == null) return;
                targetY = Math.round(targetRow.y);
            } else {
                targetY = Math.round(curRow.y) + dir * POTION_ROW_H;
                if (targetY < 0) return;
                targetRow = findRowByY(_kbTmpRows, targetY);

                // Auto-scroll native list synchronously if target row is off-screen or clipped
                if (sr != null) {
                    var ticks:int = 0;
                    if (dir > 0 && (targetRow == null || targetY + POTION_ROW_H > sr.y + sr.height)) {
                        var overBot:Number = (targetY + POTION_ROW_H) - (sr.y + sr.height);
                        ticks = -Math.max(3, int(Math.ceil(overBot / 10)));
                    } else if (dir < 0 && (targetRow == null || targetY < sr.y)) {
                        var overTop:Number = sr.y - targetY;
                        ticks = Math.max(3, int(Math.ceil(overTop / 10)));
                    }
                    if (ticks != 0) {
                        dispatchNativeWheelOnHolder(holder, ticks);
                        collectVisibleRowsSorted(holder, _kbTmpRows);
                        targetRow = findRowByY(_kbTmpRows, targetY);
                    }
                }
            }

            if (targetRow == null || targetRow["item"] == null) return;

            _kbCursorItem = targetRow["item"];
            _kbCursorRowY = targetY;

            if (isBank && isBankMultiOn()) {
                // Bank Multi ON: move hover highlight & preview without toggling selection; Space toggles
                clearKbHover();
                try { targetRow["setHover"](true); } catch (eH:*) {}
                _kbHoverRow = targetRow;
                showBankPreviewForItem(frame, _kbCursorItem);
            } else {
                clearKbHover();
                try {
                    targetRow.dispatchEvent(new MouseEvent(MouseEvent.CLICK, true, false));
                } catch (eClk:*) {}
            }
        }

        private function switchBankColumnNav(bankFrame:DisplayObjectContainer, targetSide:String):void {
            if (_kbBankSide == targetSide && _kbCursorItem != null) return;
            var holder:DisplayObjectContainer = findNativeListHolder(bankFrame, bankFrame, targetSide, 0);
            if (holder == null) return;

            collectVisibleRowsSorted(holder, _kbTmpRows);
            if (_kbTmpRows.length == 0) return;

            _kbBankSide = targetSide;
            clearKbHover();

            var pickRow:Sprite = pickFirstVisibleRow(_kbTmpRows, holder.scrollRect);
            if (pickRow == null || pickRow["item"] == null) return;

            _kbCursorItem = pickRow["item"];
            _kbCursorRowY = Math.round(pickRow.y);

            if (isBankMultiOn()) {
                try { pickRow["setHover"](true); } catch (eH:*) {}
                _kbHoverRow = pickRow;
                showBankPreviewForItem(bankFrame, _kbCursorItem);
            } else {
                try {
                    pickRow.dispatchEvent(new MouseEvent(MouseEvent.CLICK, true, false));
                } catch (eClk:*) {}
            }
        }

        private function handleKbSpaceInMulti(activeFrame:DisplayObjectContainer):void {
            var clsName:String = getQualifiedClassName(activeFrame);
            if (clsName == "LPFFrameInvAQ") {
                var invSt:Object = _invFrames[activeFrame];
                if (invSt != null && invSt.customListMode == "potion" && invSt.multiMode && _kbCursorItem != null) {
                    togglePotionMultiItem(invSt, _kbCursorItem);
                    // Keep cursor row hover visual after toggle
                    var idx:int = findItemIndexInArray(invSt.potionView as Array, _kbCursorItem);
                    if (idx >= 0) {
                        var row:Sprite = invSt.potionActiveRows[idx] as Sprite;
                        if (row != null) {
                            clearKbHover();
                            try { row["setHover"](true); } catch (eH1:*) {}
                            _kbHoverRow = row;
                        }
                    }
                }
                return;
            }
            if (clsName == "LPFFrameBankAQ" && isBankMultiOn()) {
                var holder:DisplayObjectContainer = findNativeListHolder(activeFrame, activeFrame, _kbBankSide, 0);
                if (holder == null) return;
                collectVisibleRowsSorted(holder, _kbTmpRows);
                var bRow:Sprite = findRowInList(_kbTmpRows, _kbCursorItem, _kbCursorRowY);
                if (bRow != null) {
                    try {
                        bRow.dispatchEvent(new MouseEvent(MouseEvent.CLICK, true, false));
                        clearKbHover();
                        bRow["setHover"](true);
                        _kbHoverRow = bRow;
                    } catch (eSp:*) {}
                }
            }
        }

        // =========================================================================
        // BUILT-IN "FOCUS" AURA CROSSHAIR ICON (OPTION 2: CLEAN SINGLE-RING 12/3/6/9)
        // =========================================================================

        private function pushUniqueAuraContainer(arr:Array, obj:*):void {
            var doc:DisplayObjectContainer = obj as DisplayObjectContainer;
            if (doc != null && arr.indexOf(doc) < 0) {
                arr.push(doc);
            }
        }

        private function collectFocusAuraContainers():Array {
            var out:Array = [];
            if (_gameRoot == null) return out;
            try {
                var ui:DisplayObjectContainer = _gameRoot["ui"] as DisplayObjectContainer;
                var uiObj:Object = _gameRoot["ui"];
                if (ui != null) {
                    pushUniqueAuraContainer(out, ui.getChildByName("playerAuras"));
                    pushUniqueAuraContainer(out, ui.getChildByName("targetAuras"));
                    var uiCount:int = ui.numChildren;
                    for (var i:int = 0; i < uiCount; i++) {
                        var ch:DisplayObject = ui.getChildAt(i);
                        if (ch != null && ch.name != null && ch.name.toLowerCase().indexOf("aura") >= 0) {
                            pushUniqueAuraContainer(out, ch);
                        }
                    }
                }
                if (uiObj != null) {
                    pushUniqueAuraContainer(out, uiObj["playerAuras"]);
                    pushUniqueAuraContainer(out, uiObj["targetAuras"]);
                    pushUniqueAuraContainer(out, uiObj["auraUI"]);
                    pushUniqueAuraContainer(out, uiObj["mcAuras"]);
                }
                if (_gameRoot["liteAssets"] != null && _gameRoot["liteAssets"]["draw"] != null) {
                    var dr:Object = _gameRoot["liteAssets"]["draw"];
                    pushUniqueAuraContainer(out, dr["playerAuras"]);
                    pushUniqueAuraContainer(out, dr["targetAuras"]);
                    pushUniqueAuraContainer(out, dr["auraUI"]);
                    pushUniqueAuraContainer(out, dr["aurasUI"]);
                }
            } catch (e:*) {}
            return out;
        }

        private function extractFocusAuraName(clip:DisplayObject):String {
            if (clip == null) return "";
            try {
                var o:Object = clip;
                if (("nam" in o) && o["nam"] != null && ("h" in o)) {
                    return String(o["nam"]);
                }
                if (("aura" in o) && o["aura"] != null) {
                    if ("nam" in o["aura"] && o["aura"]["nam"] != null) return String(o["aura"]["nam"]);
                    if ("name" in o["aura"] && o["aura"]["name"] != null) return String(o["aura"]["name"]);
                }
                if ("auraName" in o && o["auraName"] != null) return String(o["auraName"]);
                if ("strName" in o && o["strName"] != null) return String(o["strName"]);
                if ("tName" in o && o["tName"] != null) return String(o["tName"]);
            } catch (e:*) {}
            return "";
        }

        private function walkFocusAuraClips(container:DisplayObjectContainer, depth:int, result:Array):void {
            if (container == null || depth > 5) return;
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var ch:DisplayObject = container.getChildAt(i);
                if (ch == null) continue;
                var an:String = extractFocusAuraName(ch);
                if (an != "") {
                    result.push({ clip: ch, name: an });
                } else if (ch is DisplayObjectContainer) {
                    walkFocusAuraClips(ch as DisplayObjectContainer, depth + 1, result);
                }
            }
        }

        private function findFocusAuraBase(clip:DisplayObjectContainer):DisplayObjectContainer {
            if (clip == null) return null;
            try {
                var n:int = clip.numChildren;
                for (var i:int = 0; i < n; i++) {
                    var ch:DisplayObjectContainer = clip.getChildAt(i) as DisplayObjectContainer;
                    if (ch != null) {
                        var co:Object = ch;
                        if (("cnt" in co) && (co["cnt"] is DisplayObjectContainer)) {
                            return ch;
                        }
                    }
                }
            } catch (e:*) {}
            return null;
        }

        private function hasClassModderAuraOverride(host:DisplayObjectContainer):Boolean {
            if (host == null) return false;
            try {
                var n:int = host.numChildren;
                for (var i:int = 0; i < n; i++) {
                    var ch:DisplayObject = host.getChildAt(i);
                    if (ch != null && ch.name != null && ch.name.indexOf("__sm_aura_") == 0) {
                        return true;
                    }
                }
            } catch (e:*) {}
            return false;
        }

        private function restoreFocusClip(clip:DisplayObjectContainer):void {
            if (clip == null) return;
            var ov:Sprite = _focusOverlayByClip[clip] as Sprite;
            if (ov != null) {
                try { if (ov.parent != null) ov.parent.removeChild(ov); } catch (e:*) {}
                delete _focusOverlayByClip[clip];
            }
            var hidden:Array = _focusHiddenByClip[clip] as Array;
            if (hidden != null) {
                for (var i:int = 0; i < hidden.length; i++) {
                    try { (hidden[i] as DisplayObject).visible = true; } catch (e2:*) {}
                }
                delete _focusHiddenByClip[clip];
            }
        }

        private function drawFocusSingleRing(sp:Sprite, b:Rectangle):void {
            var g:Graphics = sp.graphics;
            g.clear();

            var x0:Number = b.x;
            var y0:Number = b.y;
            var w:Number = b.width;
            var h:Number = b.height;
            var cx:Number = x0 + w * 0.5;
            var cy:Number = y0 + h * 0.5;
            var sz:Number = Math.min(w, h);
            var red:uint = 0xE60000;

            // Crisp white background
            g.beginFill(0xFFFFFF, 1.0);
            g.drawRect(x0, y0, w, h);
            g.endFill();

            // Clean Single-Ring (32% radius, 9% stroke)
            var ringStroke:Number = Math.max(2.0, sz * 0.09);
            g.lineStyle(ringStroke, red, 1.0, false, "normal", CapsStyle.NONE, JointStyle.MITER);
            g.drawCircle(cx, cy, sz * 0.32);

            // 4 cardinal clock indicator bars (12, 3, 6, 9 o'clock) flush to edges
            var barW:Number = Math.max(2.2, sz * 0.095);
            var halfW:Number = barW * 0.5;
            var innerGap:Number = sz * 0.23;

            g.lineStyle(0, 0, 0);
            g.beginFill(red, 1.0);
            // 12 o'clock (Top)
            var topH:Number = (cy - innerGap) - y0;
            if (topH > 0) g.drawRect(cx - halfW, y0, barW, topH);
            // 6 o'clock (Bottom)
            var botY:Number = cy + innerGap;
            var botH:Number = (y0 + h) - botY;
            if (botH > 0) g.drawRect(cx - halfW, botY, barW, botH);
            // 9 o'clock (Left)
            var leftW:Number = (cx - innerGap) - x0;
            if (leftW > 0) g.drawRect(x0, cy - halfW, leftW, barW);
            // 3 o'clock (Right)
            var rightX:Number = cx + innerGap;
            var rightW:Number = (x0 + w) - rightX;
            if (rightW > 0) g.drawRect(rightX, cy - halfW, rightW, barW);

            // Center dot (8% radius)
            g.drawCircle(cx, cy, Math.max(2.0, sz * 0.08));
            g.endFill();
        }

        private function syncFocusAuraDim(base:DisplayObjectContainer, forceRedraw:Boolean):void {
            if (base == null) return;
            try {
                var dim:Bitmap = null;
                var n:int = base.numChildren;
                for (var i:int = 0; i < n; i++) {
                    var ch:DisplayObject = base.getChildAt(i);
                    if (ch is Bitmap && ch.mask != null) {
                        dim = ch as Bitmap;
                        break;
                    }
                }
                if (dim == null || dim.bitmapData == null) return;
                if (!forceRedraw && _focusDimSynced[dim.bitmapData] == FOCUS_OV_NAME) return;

                var sweepObj:DisplayObject = dim.mask;
                var hiddenForDraw:Array = [];
                for (var j:int = 0; j < n; j++) {
                    var c2:DisplayObject = base.getChildAt(j);
                    if (c2 == null || !c2.visible) continue;
                    if (c2 == dim || c2 == sweepObj || (c2 is TextField)) {
                        c2.visible = false;
                        hiddenForDraw.push(c2);
                    }
                }
                dim.bitmapData.fillRect(dim.bitmapData.rect, 0);
                dim.bitmapData.draw(base, null, FOCUS_DIM_CT);
                for (var h:int = 0; h < hiddenForDraw.length; h++) {
                    (hiddenForDraw[h] as DisplayObject).visible = true;
                }
                _focusDimSynced[dim.bitmapData] = FOCUS_OV_NAME;
            } catch (e:*) {}
        }

        private function cleanupFocusHooks():void {
            try {
                if (_focusExitStage != null) {
                    _focusExitStage.removeEventListener(Event.EXIT_FRAME, onFocusExitFrame);
                    _focusExitStage.removeEventListener(Event.RENDER, onStageRender);
                    _focusExitStage = null;
                }
            } catch (e0:*) {}
            for (var i:int = 0; i < _focusHookedList.length; i++) {
                try {
                    var doc:DisplayObjectContainer = _focusHookedList[i] as DisplayObjectContainer;
                    if (doc != null) doc.removeEventListener(Event.ADDED, onFocusContainerChildAdded);
                } catch (e1:*) {}
            }
            _focusHookedList.length = 0;
            _focusHookedContainers = new Dictionary(true);
            _focusCachedContainers = [];
        }

        private function onFocusExitFrame(e:Event):void {
            if (_gameRoot == null) return;
            // 1. Pre-render Inventory / Preview / Consumable popup updates (0-frame seamless, 0 cost when closed)
            updatePopupsBeforeRender();

            // 2. Fast path for Focus aura icons: do nothing on steady-state frames unless an aura child was added
            if (!_focusDirty) {
                if ((_frameCounter - _focusLastContainerScan) < 60) return;
                var prevLen:int = _focusCachedContainers.length;
                refreshFocusContainersIfNeeded();
                if (!_focusDirty && _focusCachedContainers.length == prevLen) return;
            }
            var forceDim:Boolean = _focusResyncDim;
            _focusDirty = false;
            _focusResyncDim = false;
            updateFocusAuraIcons(forceDim);
        }

        private function onFocusContainerChildAdded(e:Event):void {
            // Coalesce all ADDED events within the frame into a single pre-render EXIT_FRAME pass
            var tgt:DisplayObject = e.target as DisplayObject;
            if (tgt != null && tgt.name == FOCUS_OV_NAME) return;
            _focusDirty = true;
            // Only mark dim resync if the added child is inside an existing tracked Focus clip
            var cur:DisplayObject = tgt;
            for (var d:int = 0; d < 4 && cur != null; d++) {
                if (_focusOverlayByClip[cur] != null) {
                    _focusResyncDim = true;
                    break;
                }
                cur = cur.parent;
            }
        }

        private function refreshFocusContainersIfNeeded():void {
            var needScan:Boolean = (_focusCachedContainers.length == 0) || ((_frameCounter - _focusLastContainerScan) >= 60);
            if (!needScan) {
                for (var ci:int = 0; ci < _focusCachedContainers.length; ci++) {
                    var cd:DisplayObject = _focusCachedContainers[ci] as DisplayObject;
                    if (cd == null || cd.stage == null) {
                        needScan = true;
                        break;
                    }
                }
            }
            if (needScan) {
                _focusCachedContainers = collectFocusAuraContainers();
                _focusLastContainerScan = _frameCounter;
                ensureFocusContainerHooks(_focusCachedContainers);
                if (_focusCachedContainers.length > 0) {
                    _focusDirty = true;
                }
            }
        }

        private function ensureFocusContainerHooks(containers:Array):void {
            for (var i:int = 0; i < containers.length; i++) {
                var doc:DisplayObjectContainer = containers[i] as DisplayObjectContainer;
                if (doc == null || _focusHookedContainers[doc] != null) continue;
                _focusHookedContainers[doc] = true;
                _focusHookedList.push(doc);
                try {
                    doc.addEventListener(Event.ADDED, onFocusContainerChildAdded, false, 0, false);
                } catch (e:*) {}
            }
        }

        private function hideOtherIconChildren(clip:DisplayObjectContainer, iconHost:DisplayObjectContainer, keepOv:Sprite):Boolean {
            var hidAny:Boolean = false;
            var hiddenList:Array = _focusHiddenByClip[clip] as Array;
            if (hiddenList == null) {
                hiddenList = [];
                _focusHiddenByClip[clip] = hiddenList;
            }
            try {
                var count:int = iconHost.numChildren;
                for (var hi:int = 0; hi < count; hi++) {
                    var hc:DisplayObject = iconHost.getChildAt(hi);
                    if (hc == null || hc == keepOv || (hc is TextField)) continue;
                    if (hc.name != null && hc.name.indexOf("__sm_aura_") == 0) continue;
                    if (hc.visible) {
                        hc.visible = false;
                        if (hiddenList.indexOf(hc) < 0) hiddenList.push(hc);
                        hidAny = true;
                    }
                }
            } catch (eH:*) {}
            return hidAny;
        }

        private function bringFocusOverlayToFront(clip:DisplayObjectContainer, iconHost:DisplayObjectContainer, ov:Sprite):Boolean {
            if (iconHost == null || ov == null || ov.parent != iconHost) return false;
            try {
                var targetIdx:int = iconHost.numChildren - 1;
                if (iconHost == clip) {
                    // Keep below TextFields (stack/duration text) when mounted directly on clip
                    for (var k:int = 0; k < iconHost.numChildren; k++) {
                        if (iconHost.getChildAt(k) is TextField) {
                            targetIdx = Math.max(0, k - 1);
                            break;
                        }
                    }
                }
                if (iconHost.getChildIndex(ov) != targetIdx) {
                    iconHost.setChildIndex(ov, targetIdx);
                    return true;
                }
            } catch (eZ:*) {}
            return false;
        }

        private function updateFocusAuraIcons(forceDimResync:Boolean):void {
            refreshFocusContainersIfNeeded();

            var containers:Array = _focusCachedContainers;
            if (containers.length == 0) return;

            var clips:Array = [];
            for (var c:int = 0; c < containers.length; c++) {
                walkFocusAuraClips(containers[c] as DisplayObjectContainer, 0, clips);
            }

            for (var i:int = 0; i < clips.length; i++) {
                var entry:Object = clips[i];
                var clip:DisplayObjectContainer = entry.clip as DisplayObjectContainer;
                if (clip == null) continue;

                var trimmedName:String = String(entry.name).replace(/^\s+|\s+$/g, "").toLowerCase();
                if (trimmedName != "focus") {
                    if (_focusOverlayByClip[clip] != null) {
                        restoreFocusClip(clip);
                    }
                    continue;
                }

                var base:DisplayObjectContainer = findFocusAuraBase(clip);
                var iconHost:DisplayObjectContainer = (base != null) ? (base["cnt"] as DisplayObjectContainer) : clip;
                if (iconHost == null) iconHost = clip;

                // Defer politely if Class Modder plugin has a user custom aura icon mounted
                if (hasClassModderAuraOverride(iconHost) || hasClassModderAuraOverride(clip)) {
                    if (_focusOverlayByClip[clip] != null) {
                        restoreFocusClip(clip);
                    }
                    continue;
                }

                var existing:Sprite = _focusOverlayByClip[clip] as Sprite;
                if (existing != null && existing.parent == iconHost && existing.name == FOCUS_OV_NAME) {
                    var hidNew:Boolean = hideOtherIconChildren(clip, iconHost, existing);
                    var movedTop:Boolean = bringFocusOverlayToFront(clip, iconHost, existing);
                    if (base != null) syncFocusAuraDim(base, forceDimResync || hidNew || movedTop);
                    continue;
                }

                restoreFocusClip(clip);

                var b:Rectangle = new Rectangle(0, 0, 26, 24);
                if (base != null) {
                    b = new Rectangle(2, 2, 38, 35);
                    try {
                        var bg:DisplayObject = base["bg"] as DisplayObject;
                        if (bg != null && bg.width > 10 && bg.height > 10) {
                            b = new Rectangle(bg.x + 2, bg.y + 2, bg.width - 4, bg.height - 4);
                        }
                    } catch (eBg:*) {}
                } else {
                    try {
                        var cb:Rectangle = clip.getBounds(clip);
                        if (cb.width >= 10 && cb.height >= 10 && cb.width <= 64) {
                            b = cb;
                        }
                    } catch (eCb:*) {}
                }

                var ov:Sprite = new Sprite();
                ov.name = FOCUS_OV_NAME;
                ov.mouseEnabled = false;
                ov.mouseChildren = false;
                drawFocusSingleRing(ov, b);

                hideOtherIconChildren(clip, iconHost, ov);

                if (iconHost == clip) {
                    var insAt:int = clip.numChildren;
                    for (var k:int = 0; k < clip.numChildren; k++) {
                        if (clip.getChildAt(k) is TextField) {
                            insAt = k;
                            break;
                        }
                    }
                    clip.addChildAt(ov, insAt);
                } else {
                    iconHost.addChild(ov);
                }
                _focusOverlayByClip[clip] = ov;

                if (base != null) {
                    syncFocusAuraDim(base, true);
                }
            }
        }

        // =========================================================================
        // FEATURE 5: Compact Dual-Independent Bank UI (Virtualized + Persistent Multi-Select)
        // =========================================================================

        private function ensureBankSortRank():void {
            if (_bankSortRank != null) return;
            _bankSortRank = {};
            for (var i:int = 0; i < BANK_SORT_ORDER.length; i++) {
                _bankSortRank[BANK_SORT_ORDER[i]] = i;
            }
        }

        private function createBankSideState(sideId:String):Object {
            return {
                sideId: sideId,
                isBank: (sideId == "bank"),
                catIdx: 0,
                rarityFilter: -1,
                rarityCounts: {},
                rarityKeys: [],
                filterAC: false,
                filterGold: false,
                filterLegend: false,
                filterFav: false,
                searchText: "",
                pendingSearchText: "",
                searchDebounceAt: 0,
                selMap: {},
                singleSelKey: "",
                singleSelItem: null,
                anchorIdx: -1,
                sourceItems: [],
                filteredItems: [],
                lastMasterSig: "",
                lastViewSig: "",
                lastHeaderSig: "",
                lastFilterSig: "",
                lastCatSig: "",
                scrollY: 0,
                scrollRect: new Rectangle(0, 0, 298, BANK_LIST_H),
                rowPool: [],
                activeRows: {},
                listW: 310,
                rowW: 298,
                colX: 8,
                // UI refs
                rarityBtn: null,
                rarityTf: null,
                chipAC: null,
                chipGold: null,
                chipLegend: null,
                chipFav: null,
                searchBox: null,
                searchTf: null,
                searchPh: null,
                searchClearBtn: null,
                catPrevBtn: null,
                catNextBtn: null,
                catBtns: [],
                headerTf: null,
                headerSelTf: null,
                btnAll: null,
                btnNone: null,
                listArea: null,
                listHolder: null,
                sbTrack: null,
                sbThumb: null,
                tfEmpty: null,
                sbDragOffsetY: 0,
                sbTrackH: BANK_LIST_H - 4,
                sbThumbH: 30
            };
        }

        private function createBankState(frame:MovieClip):Object {
            return {
                frame: frame,
                uiRoot: null,
                built: false,
                multiMode: false,
                hiddenNative: [],
                bankSide: createBankSideState("bank"),
                invSide: createBankSideState("inv"),
                multiBtn: null,
                multiBtnTf: null,
                btnDeposit: null,
                btnDepositTf: null,
                btnWithdraw: null,
                btnWithdrawTf: null,
                btnSwap: null,
                btnSwapTf: null,
                hintTf: null,
                lastCenterSig: "",
                dropdownMenu: null,
                dropdownSide: null,
                dropdownHolder: null,
                dropdownRows: [],
                dropdownScrollY: 0,
                dropdownMaxScroll: 0,
                dropdownScrollRect: new Rectangle(),
                dropdownSbTrack: null,
                dropdownSbThumb: null,
                dropdownStage: null,
                wheelStage: null,
                dragStage: null,
                dragSide: null
            };
        }

        private function disposeBankSide(side:Object):void {
            if (side == null) return;
            var active:Object = side.activeRows;
            for (var k:String in active) {
                destroyBankRow(active[k] as Sprite);
                delete active[k];
            }
            var pool:Array = side.rowPool as Array;
            if (pool != null) {
                for (var i:int = 0; i < pool.length; i++) {
                    destroyBankRow(pool[i] as Sprite);
                }
                pool.length = 0;
            }
            var uiList:Array = [
                side.rarityBtn, side.chipAC, side.chipGold, side.chipLegend, side.chipFav,
                side.searchClearBtn, side.catPrevBtn, side.catNextBtn, side.btnAll, side.btnNone,
                side.sbTrack
            ];
            for (var u:int = 0; u < uiList.length; u++) {
                var spr:Sprite = uiList[u] as Sprite;
                if (spr != null) {
                    try {
                        spr.removeEventListener(MouseEvent.CLICK, onBankUiClick);
                        spr.removeEventListener(MouseEvent.ROLL_OVER, onBankUiOver);
                        spr.removeEventListener(MouseEvent.ROLL_OUT, onBankUiOut);
                        spr.removeEventListener(MouseEvent.MOUSE_DOWN, onBankSbTrackDown);
                    } catch (eU:*) {}
                    delete _bankUiMap[spr];
                }
            }
            var catBtns:Array = side.catBtns as Array;
            if (catBtns != null) {
                for (var c:int = 0; c < catBtns.length; c++) {
                    var cb:Sprite = catBtns[c] as Sprite;
                    if (cb != null) {
                        try {
                            cb.removeEventListener(MouseEvent.CLICK, onBankUiClick);
                            cb.removeEventListener(MouseEvent.ROLL_OVER, onBankUiOver);
                            cb.removeEventListener(MouseEvent.ROLL_OUT, onBankUiOut);
                        } catch (eC:*) {}
                        delete _bankUiMap[cb];
                    }
                }
                catBtns.length = 0;
            }
            if (side.searchTf != null) {
                try {
                    (side.searchTf as TextField).removeEventListener(Event.CHANGE, onBankSearchChange);
                    (side.searchTf as TextField).removeEventListener(FocusEvent.FOCUS_IN, onBankSearchFocus);
                    (side.searchTf as TextField).removeEventListener(FocusEvent.FOCUS_OUT, onBankSearchFocus);
                } catch (eS:*) {}
                delete _bankUiMap[side.searchTf];
            }
            // Replace with fresh empty arrays - NEVER call .length = 0 on an array that could alias game state
            side.sourceItems = [];
            side.filteredItems = [];
            side.selMap = {};
        }

        private function disposeBankState(bSt:Object):void {
            if (bSt == null) return;
            closeBankDropdown(bSt);
            removeBankDragListeners(bSt);
            if (bSt.wheelStage != null) {
                try { (bSt.wheelStage as Stage).removeEventListener(MouseEvent.MOUSE_WHEEL, onBankStageWheel, true); } catch (eW:*) {}
                bSt.wheelStage = null;
            }
            disposeBankSide(bSt.bankSide);
            disposeBankSide(bSt.invSide);

            var centerBtns:Array = [bSt.multiBtn, bSt.btnDeposit, bSt.btnWithdraw, bSt.btnSwap];
            for (var i:int = 0; i < centerBtns.length; i++) {
                var cb:Sprite = centerBtns[i] as Sprite;
                if (cb != null) {
                    try {
                        cb.removeEventListener(MouseEvent.CLICK, onBankUiClick);
                        cb.removeEventListener(MouseEvent.ROLL_OVER, onBankUiOver);
                        cb.removeEventListener(MouseEvent.ROLL_OUT, onBankUiOut);
                    } catch (eCb:*) {}
                    delete _bankUiMap[cb];
                }
            }
            if (bSt.uiRoot != null) {
                var rootSpr:Sprite = bSt.uiRoot as Sprite;
                if (rootSpr.parent != null) rootSpr.parent.removeChild(rootSpr);
                bSt.uiRoot = null;
            }
            var hid:Array = bSt.hiddenNative as Array;
            if (hid != null) {
                for (var h:int = 0; h < hid.length; h++) {
                    var d:DisplayObject = hid[h] as DisplayObject;
                    if (d != null) {
                        try { d.visible = true; } catch (eR:*) {}
                    }
                }
                hid.length = 0;
            }
            _bankTransferQueue.length = 0;
            _bankTransferDir = "";
            _bankPendingSwap = null;
        }

        private function bankItemKey(it:Object):String {
            if (it == null) return "";
            var cid:int = int(it.CharItemID);
            if (cid > 0) return "C:" + cid;
            var iid:int = int(it.ItemID);
            var nm:String = (it.sName != null) ? String(it.sName) : "";
            return "I:" + iid + "|" + nm;
        }

        private function normalizeBankRty(rty:int):int {
            return (rty == 10) ? 0 : rty;
        }

        private function getBankRarityLabel(rty:int):String {
            if (rty == -1) return "All rarities";
            try {
                if (_gameRoot != null && ("getRarityString" in _gameRoot)) {
                    return String(_gameRoot.getRarityString(rty));
                }
            } catch (e:*) {}
            return "Unknown";
        }

        private function formatBankNum(n:int):String {
            try {
                if (_gameRoot != null && ("strNumWithCommas" in _gameRoot)) {
                    return String(_gameRoot.strNumWithCommas(n));
                }
            } catch (e:*) {}
            return String(n);
        }

        private function bankRarityEntryLabel(rty:int, count:int):String {
            var name:String = (rty == -1) ? "All rarities" : getBankRarityLabel(rty);
            return name + " (" + formatBankNum(count) + ")";
        }

        private function bankItemMatchesCat(it:Object, catId:String):Boolean {
            if (it == null) return false;
            if (catId == "*") return true;
            var sType:String = (it.sType != null) ? String(it.sType) : "";
            var sES:String = (it.sES != null) ? String(it.sES) : "";

            if (catId == "ho") {
                return sType == "House" || sType == "Wall Item" || sType == "Floor Item" || int(it.bHouse) == 1;
            }
            if (catId == "Weapon") {
                return sType == "Sword" || sType == "Axe" || sType == "Gauntlet" || sType == "Dagger"
                    || sType == "HandGun" || sType == "Rifle" || sType == "Gun" || sType == "Whip"
                    || sType == "Bow" || sType == "Mace" || sType == "Polearm" || sType == "Staff"
                    || sType == "Wand" || (sType == "Enhancement" && sES.indexOf("Weapon") >= 0);
            }
            if (catId == "ar") {
                return sType == "Armor" || sType == "Class" || (sType == "Enhancement" && sES.indexOf("ar") >= 0);
            }
            if (catId == "he") {
                return sType == "Helm" || (sType == "Enhancement" && sES.indexOf("he") >= 0);
            }
            if (catId == "ba") {
                return sType == "Cape" || (sType == "Enhancement" && sES.indexOf("ba") >= 0);
            }
            if (catId == "pe") {
                return sType == "Pet" || (sType == "Enhancement" && sES.indexOf("pe") >= 0);
            }
            if (catId == "am") {
                return sType == "Misc" || sType == "Earring" || sType == "Amulet"
                    || sType == "Necklace" || sType == "Belt" || sType == "Ring"
                    || (sType == "Enhancement" && sES.indexOf("am") >= 0);
            }
            if (catId == "it") {
                return sType == "Note" || sType == "Resource" || sType == "Item"
                    || sType == "Quest Item" || sType == "ServerUse";
            }
            if (catId == "enh") {
                return sType == "Enhancement";
            }
            return true;
        }

        private function isBankInvItemEquipped(it:Object):Boolean {
            if (it == null) return false;
            return int(it.bEquip) == 1 || int(it.bWear) == 1;
        }

        private function compareBankItems(a:Object, b:Object):int {
            ensureBankSortRank();
            var ta:String = (a.sType != null) ? String(a.sType) : "";
            var tb:String = (b.sType != null) ? String(b.sType) : "";
            var ra:int = (_bankSortRank[ta] != null) ? int(_bankSortRank[ta]) : 99;
            var rb:int = (_bankSortRank[tb] != null) ? int(_bankSortRank[tb]) : 99;
            if (ra != rb) return (ra < rb) ? -1 : 1;

            var na:String = (a.sName != null) ? String(a.sName).toLowerCase() : "";
            var nb:String = (b.sName != null) ? String(b.sName).toLowerCase() : "";
            if (na != nb) return (na < nb) ? -1 : 1;

            var la:int = int(a.iLvl);
            var lb:int = int(b.iLvl);
            if (la != lb) return (la > lb) ? -1 : 1;

            var ia:int = int(a.ItemID);
            var ib:int = int(b.ItemID);
            if (ia != ib) return (ia < ib) ? -1 : 1;
            return 0;
        }

        private function countSelMap(selMap:Object):int {
            if (selMap == null) return 0;
            var n:int = 0;
            for (var k:String in selMap) {
                if (selMap[k] != null) n++;
            }
            return n;
        }

        private function getFirstSelItem(selMap:Object):Object {
            if (selMap == null) return null;
            for (var k:String in selMap) {
                if (selMap[k] != null) return selMap[k];
            }
            return null;
        }

        private function getBankLayoutOfFrame(frame:MovieClip):Object {
            if (frame == null) return null;
            try {
                if ("getLayout" in frame) {
                    var lay:Object = frame["getLayout"]();
                    if (lay != null) return lay;
                }
            } catch (eL:*) {}
            var cur:DisplayObject = frame.parent;
            for (var i:int = 0; i < 6 && cur != null; i++) {
                if ("previewPanel" in cur) return cur;
                cur = cur.parent;
            }
            return null;
        }

        private function buildBankMasterArray(isBank:Boolean):Array {
            var res:Array = [];
            if (_gameRoot == null || _gameRoot.world == null) return res;
            try {
                var i:int;
                var it:Object;
                if (isBank) {
                    var bSrc:Array = null;
                    if (_gameRoot.world.bankinfo != null && _gameRoot.world.bankinfo.BankArray is Array) {
                        bSrc = _gameRoot.world.bankinfo.BankArray as Array;
                    } else if (_gameRoot.world.bankinfo != null && _gameRoot.world.bankinfo.items is Array) {
                        bSrc = _gameRoot.world.bankinfo.items as Array;
                    } else if (_gameRoot.world.myAvatar != null && _gameRoot.world.myAvatar.bank is Array) {
                        bSrc = _gameRoot.world.myAvatar.bank as Array;
                    }
                    if (bSrc != null) {
                        for (i = 0; i < bSrc.length; i++) {
                            it = bSrc[i];
                            if (it != null) res.push(it);
                        }
                    }
                } else {
                    var myAv:Object = _gameRoot.world.myAvatar;
                    if (myAv != null) {
                        var invCatCls:Class = getIconClassCached("InvCat");
                        var iSrc:Array = (myAv.items is Array) ? (myAv.items as Array) : null;
                        if (iSrc != null) {
                            for (i = 0; i < iSrc.length; i++) {
                                it = iSrc[i];
                                if (it == null) continue;
                                var isCls:Boolean = (invCatCls != null) ? Boolean(invCatCls["isClass"](it)) : (it.sType == "Class");
                                if (!isCls) res.push(it);
                            }
                        }
                        var hSrc:Array = (myAv.houseitems is Array) ? (myAv.houseitems as Array) : null;
                        if (hSrc != null) {
                            for (i = 0; i < hSrc.length; i++) {
                                it = hSrc[i];
                                if (it != null) res.push(it);
                            }
                        }
                    }
                }
            } catch (e:*) {}
            res.sort(compareBankItems);
            return res;
        }

        private function rebuildSideRarityCounts(side:Object):void {
            var counts:Object = {};
            var keys:Array = [];
            var src:Array = side.sourceItems as Array;
            for (var i:int = 0; i < src.length; i++) {
                var it:Object = src[i];
                if (it == null) continue;
                var rty:int = normalizeBankRty(int(it.iRty));
                if (counts[rty] == undefined) {
                    counts[rty] = 0;
                    keys.push(rty);
                }
                counts[rty] = int(counts[rty]) + 1;
            }
            keys.sort(Array.NUMERIC);
            side.rarityCounts = counts;
            side.rarityKeys = keys;
            if (side.rarityFilter != -1 && counts[side.rarityFilter] == undefined) {
                side.rarityFilter = -1;
            }
        }

        private function hideNativeBankChildren(bSt:Object):void {
            var frame:MovieClip = bSt.frame as MovieClip;
            if (frame == null) return;
            var uiRoot:Sprite = bSt.uiRoot as Sprite;
            var n:int = frame.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = frame.getChildAt(i);
                if (c == null || c == uiRoot) continue;
                // Preserve ALL native footer elements (goldPill/acPill y=430, helpBtn y=433, slots & + btns y=448)
                if (c.y >= 425) continue;
                if (c.visible) {
                    c.visible = false;
                    if ((bSt.hiddenNative as Array).indexOf(c) < 0) {
                        (bSt.hiddenNative as Array).push(c);
                    }
                }
            }
        }

        private function drawBankPillBtn(btn:Sprite, w:int, h:int, active:Boolean, hovered:Boolean, accentColor:uint = 0x4A3218, borderColor:uint = 0xC8962E):void {
            var g:Graphics = btn.graphics;
            g.clear();
            if (active) {
                g.lineStyle(1, borderColor, 1, true);
                g.beginFill(accentColor, 1);
                g.drawRoundRect(0.5, 0.5, w - 1, h - 1, 7, 7);
                g.endFill();
            } else {
                INV_GRAD_MTX.createGradientBox(w, h, Math.PI / 2, 0, 0);
                g.lineStyle(1, hovered ? 0x6A6A6A : 0x3A3A3A, 1, true);
                g.beginGradientFill(GradientType.LINEAR, [hovered ? 0x2B2B2B : 0x1B1B1B, 0x0F0F0F], [1, 1], [0, 255], INV_GRAD_MTX);
                g.drawRoundRect(0.5, 0.5, w - 1, h - 1, 7, 7);
                g.endFill();
            }
        }

        private function drawBankCenterButton(btn:Sprite, tf:TextField, enabled:Boolean, hovered:Boolean, w:int, h:int):void {
            var g:Graphics = btn.graphics;
            g.clear();
            INV_GRAD_MTX.createGradientBox(w, h, Math.PI / 2, 0, 0);
            if (enabled) {
                var cTop:uint = hovered ? 0xCC2C24 : 0xB3261E;
                var cBot:uint = hovered ? 0x821410 : 0x6E0E0B;
                g.lineStyle(2, hovered ? 0xE6B84C : 0xC8962E, 1, true);
                g.beginGradientFill(GradientType.LINEAR, [cTop, cBot], [1, 1], [0, 255], INV_GRAD_MTX);
                g.drawRoundRect(0, 0, w, h, 14, 14);
                g.endFill();
            } else {
                g.lineStyle(2, 0x555555, 1, true);
                g.beginGradientFill(GradientType.LINEAR, [0x3A3A3A, 0x222222], [1, 1], [0, 255], INV_GRAD_MTX);
                g.drawRoundRect(0, 0, w, h, 14, 14);
                g.endFill();
            }
            if (tf != null) {
                tf.textColor = enabled ? 0xFFFFFF : 0x888888;
                tf.x = Math.round((w - tf.width) * 0.5);
                tf.y = Math.round((h - tf.height) * 0.5);
            }
            btn.buttonMode = enabled;
        }

        private function drawVectorStar(g:Graphics, cx:Number, cy:Number, outerR:Number, innerR:Number, fillCol:uint, lineCol:uint):void {
            g.lineStyle(1, lineCol, 1, true);
            g.beginFill(fillCol, 1);
            var step:Number = Math.PI / 5;
            var angle:Number = -Math.PI * 0.5;
            g.moveTo(cx + Math.cos(angle) * outerR, cy + Math.sin(angle) * outerR);
            for (var i:int = 1; i <= 10; i++) {
                angle += step;
                var r:Number = ((i % 2) == 0) ? outerR : innerR;
                g.lineTo(cx + Math.cos(angle) * r, cy + Math.sin(angle) * r);
            }
            g.endFill();
        }

        private function buildBankSideUI(bSt:Object, side:Object, uiRoot:Sprite, colX:int, colW:int):void {
            side.colX = colX;
            side.listW = colW;
            side.rowW = colW - 12;

            // --- ROW 1 (y = 28, h = 20): Filter bar [ All rarities v ] [ AC ] [ Gold ] [ Legend ] [ ★ ] ---
            // Inset below top gold frame corners and top-right close X button
            var fy:int = 28;
            var fh:int = 20;
            var gap:int = 3;
            var wFav:int = 22;
            var wLeg:int = 48;
            var wGold:int = 36;
            var wAC:int = 28;
            var wRar:int = colW - (wAC + wGold + wLeg + wFav + gap * 4);

            var rx:int = colX;
            var rarBtn:Sprite = new Sprite();
            rarBtn.x = rx;
            rarBtn.y = fy;
            rarBtn.buttonMode = true;
            rarBtn.mouseChildren = false;
            var rarTf:TextField = makeNativeTF(11, 0xBBBBBB, true);
            rarTf.text = "All rarities \u25BC";
            rarBtn.addChild(rarTf);
            _bankUiMap[rarBtn] = { kind: "rarity", bSt: bSt, side: side, w: wRar, h: fh };
            rarBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            rarBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            rarBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(rarBtn);
            side.rarityBtn = rarBtn;
            side.rarityTf = rarTf;
            rx += wRar + gap;

            side.chipAC = createBankFilterChip(bSt, side, uiRoot, "chipAC", "AC", rx, fy, wAC, fh);
            rx += wAC + gap;
            side.chipGold = createBankFilterChip(bSt, side, uiRoot, "chipGold", "Gold", rx, fy, wGold, fh);
            rx += wGold + gap;
            side.chipLegend = createBankFilterChip(bSt, side, uiRoot, "chipLegend", "Legend", rx, fy, wLeg, fh);
            rx += wLeg + gap;

            // Crisp vector star chip for Favorites (immune to embedded font glyph limits)
            var favBtn:Sprite = new Sprite();
            favBtn.x = rx;
            favBtn.y = fy;
            favBtn.buttonMode = true;
            favBtn.mouseChildren = false;
            var starShape:Shape = new Shape();
            starShape.name = "star";
            favBtn.addChild(starShape);
            _bankUiMap[favBtn] = { kind: "chipFav", bSt: bSt, side: side, w: wFav, h: fh };
            favBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            favBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            favBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(favBtn);
            side.chipFav = favBtn;

            // --- ROW 2 (y = 50, h = 20): Separate Search Bar ---
            var sy:int = 50;
            var sh:int = 20;
            var sBox:Sprite = new Sprite();
            sBox.x = colX;
            sBox.y = sy;
            var sg:Graphics = sBox.graphics;
            sg.lineStyle(1, 0x3A3A3A, 1, true);
            sg.beginFill(0x0D0D0D, 1);
            sg.drawRoundRect(0.5, 0.5, colW - 1, sh - 1, 6, 6);
            sg.endFill();

            // Magnifier icon on right (matches LPFFrameBankAQ.buildSearch)
            var mx:Number = colW - 13;
            var my:Number = sh * 0.5;
            sg.lineStyle(1.8, 0x999999, 1, true);
            sg.drawCircle(mx, my - 1, 4.0);
            sg.moveTo(mx + 2.8, my + 1.8);
            sg.lineTo(mx + 5.5, my + 4.5);

            var phTf:TextField = makeNativeTF(11, 0x777777, false);
            phTf.text = side.isBank ? "Search bank..." : "Search inventory...";
            phTf.x = 7;
            phTf.y = 2;
            phTf.mouseEnabled = false;
            sBox.addChild(phTf);

            var inp:TextField = new TextField();
            inp.type = TextFieldType.INPUT;
            inp.defaultTextFormat = new TextFormat("Arial", 11, 0xFFFFFF, false);
            inp.x = 6;
            inp.y = 1;
            inp.width = colW - 40;
            inp.height = sh - 2;
            inp.maxChars = 60;
            inp.text = "";
            _bankUiMap[inp] = { kind: "searchInput", bSt: bSt, side: side };
            inp.addEventListener(Event.CHANGE, onBankSearchChange, false, 0, false);
            inp.addEventListener(FocusEvent.FOCUS_IN, onBankSearchFocus, false, 0, false);
            inp.addEventListener(FocusEvent.FOCUS_OUT, onBankSearchFocus, false, 0, false);
            sBox.addChild(inp);

            var clrBtn:Sprite = new Sprite();
            clrBtn.x = colW - 35;
            clrBtn.y = 2;
            clrBtn.buttonMode = true;
            clrBtn.mouseChildren = false;
            clrBtn.visible = false;
            var cg:Graphics = clrBtn.graphics;
            cg.beginFill(0x2D2D2D, 1);
            cg.drawCircle(8, 8, 6.5);
            cg.endFill();
            cg.lineStyle(1.5, 0xDDDDDD, 1, true);
            cg.moveTo(5.2, 5.2);
            cg.lineTo(10.8, 10.8);
            cg.moveTo(10.8, 5.2);
            cg.lineTo(5.2, 10.8);
            _bankUiMap[clrBtn] = { kind: "searchClear", bSt: bSt, side: side };
            clrBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            sBox.addChild(clrBtn);

            uiRoot.addChild(sBox);
            side.searchBox = sBox;
            side.searchTf = inp;
            side.searchPh = phTf;
            side.searchClearBtn = clrBtn;

            // --- ROW 3 (y = 72, h = 22): Compact Category Bar [Q]/[A] + 10 native SWF icons + [E]/[D] ---
            var cy:int = 72;
            var keyW:int = 19;
            var keyH:int = 22;
            var catCount:int = BANK_CATS.length;
            var availCatW:int = colW - (keyW * 2) - 4;
            var catGap:int = 1;
            var catW:int = Math.floor((availCatW - (catCount - 1) * catGap) / catCount);
            if (catW > 25) catW = 25;
            if (catW < 21) catW = 21;
            var catH:int = 22;
            var totalCatsW:int = catCount * catW + (catCount - 1) * catGap;
            var catStartX:int = colX + keyW + 2 + Math.floor((availCatW - totalCatsW) * 0.5);

            side.catPrevBtn = createBankKeyBadge(bSt, side, uiRoot, "catPrev", side.isBank ? "Q" : "A", colX, cy, keyW, keyH);
            side.catNextBtn = createBankKeyBadge(bSt, side, uiRoot, "catNext", side.isBank ? "E" : "D", colX + colW - keyW, cy, keyW, keyH);

            side.catBtns.length = 0;
            for (var ci:int = 0; ci < catCount; ci++) {
                var cDef:Object = BANK_CATS[ci];
                var cBtn:Sprite = new Sprite();
                cBtn.x = catStartX + ci * (catW + catGap);
                cBtn.y = cy;
                cBtn.buttonMode = true;
                cBtn.mouseChildren = false;

                var iconCls:Class = getIconClassCached(String(cDef.icon));
                if (iconCls != null) {
                    try {
                        var ic:DisplayObject = new iconCls() as DisplayObject;
                        if (ic != null) {
                            cBtn.addChild(ic);
                            var ib:Rectangle = ic.getBounds(cBtn);
                            if (ib.width > 0 && ib.height > 0) {
                                var maxDim:Number = Math.min(catW, catH) - 6;
                                var sc:Number = maxDim / Math.max(ib.width, ib.height);
                                ic.scaleX = sc;
                                ic.scaleY = sc;
                                var ib2:Rectangle = ic.getBounds(cBtn);
                                ic.x += (catW * 0.5 - (ib2.x + ib2.width * 0.5));
                                ic.y += (catH * 0.5 - (ib2.y + ib2.height * 0.5));
                            }
                        }
                    } catch (eIc:*) {}
                }

                _bankUiMap[cBtn] = { kind: "cat", bSt: bSt, side: side, idx: ci, w: catW, h: catH, label: String(cDef.label) };
                cBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
                cBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
                cBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
                uiRoot.addChild(cBtn);
                side.catBtns.push(cBtn);
            }

            // --- ROW 4 (y = 96, h = 18): Section Header + [ All ] [ None ] ---
            var hy:int = 96;
            var hdrTf:TextField = makeNativeTF(12, 0xFFFFFF, true);
            hdrTf.x = colX + 2;
            hdrTf.y = hy;
            hdrTf.text = side.isBank ? "Bank (0)" : "Inventory (0)";
            uiRoot.addChild(hdrTf);
            side.headerTf = hdrTf;

            var hdrSelTf:TextField = makeNativeTF(11, 0xE0B400, true);
            hdrSelTf.y = hy + 1;
            hdrSelTf.text = "";
            uiRoot.addChild(hdrSelTf);
            side.headerSelTf = hdrSelTf;

            var noneW:int = 46;
            var allW:int = 36;
            side.btnNone = createBankHeaderBtn(bSt, side, uiRoot, "selNone", "None", colX + colW - noneW, hy, noneW, 18);
            side.btnAll = createBankHeaderBtn(bSt, side, uiRoot, "selAll", "All", colX + colW - noneW - allW - 4, hy, allW, 18);

            // --- ROW 5 (y = 116, h = 326): Virtualized List Area (aligned above native footer y=448) ---
            var ly:int = 116;
            var area:Sprite = new Sprite();
            area.name = side.isBank ? "__grimBankListArea" : "__grimInvListArea";
            area.x = colX;
            area.y = ly;

            var bg:Shape = new Shape();
            var bgG:Graphics = bg.graphics;
            bgG.beginFill(0x0A0A0A, 1);
            bgG.drawRoundRect(0, 0, colW, BANK_LIST_H, 8, 8);
            bgG.endFill();

            var holder:Sprite = new Sprite();
            holder.name = side.isBank ? "__grimBankListHolder" : "__grimInvListHolder";

            var border:Shape = new Shape();
            var brG:Graphics = border.graphics;
            brG.lineStyle(1, 0x2A2A2A, 1, true);
            brG.drawRoundRect(0, 0, colW, BANK_LIST_H, 8, 8);

            var sbTrack:Sprite = new Sprite();
            sbTrack.x = colW - 10;
            sbTrack.y = 2;
            var stG:Graphics = sbTrack.graphics;
            stG.beginFill(0x1A1A1A, 1);
            stG.drawRoundRect(0, 0, 8, BANK_LIST_H - 4, 8, 8);
            stG.endFill();

            var sbThumb:Sprite = new Sprite();
            sbTrack.addChild(sbThumb);
            _bankUiMap[sbTrack] = { kind: "sbTrack", bSt: bSt, side: side };
            sbTrack.addEventListener(MouseEvent.MOUSE_DOWN, onBankSbTrackDown, false, 0, false);

            var tfEmpty:TextField = makeNativeTF(12, 0x777777, false);
            tfEmpty.text = "No matching items";
            tfEmpty.visible = false;

            area.addChild(bg);
            area.addChild(holder);
            area.addChild(border);
            area.addChild(sbTrack);
            area.addChild(tfEmpty);
            uiRoot.addChild(area);

            side.listArea = area;
            side.listHolder = holder;
            side.sbTrack = sbTrack;
            side.sbThumb = sbThumb;
            side.tfEmpty = tfEmpty;
        }

        private function createBankFilterChip(bSt:Object, side:Object, uiRoot:Sprite, kind:String, label:String, x:int, y:int, w:int, h:int):Sprite {
            var btn:Sprite = new Sprite();
            btn.x = x;
            btn.y = y;
            btn.buttonMode = true;
            btn.mouseChildren = false;
            var tf:TextField = makeNativeTF(11, 0xBBBBBB, true);
            tf.name = "lbl";
            tf.text = label;
            tf.x = Math.round((w - tf.width) * 0.5);
            tf.y = Math.round((h - tf.height) * 0.5);
            btn.addChild(tf);
            _bankUiMap[btn] = { kind: kind, bSt: bSt, side: side, w: w, h: h, label: label };
            btn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(btn);
            return btn;
        }

        private function createBankKeyBadge(bSt:Object, side:Object, uiRoot:Sprite, kind:String, keyText:String, x:int, y:int, w:int, h:int):Sprite {
            var btn:Sprite = new Sprite();
            btn.x = x;
            btn.y = y;
            btn.buttonMode = true;
            btn.mouseChildren = false;
            drawBankPillBtn(btn, w, h, false, false);
            var tf:TextField = makeNativeTF(11, 0xE0E0E0, true);
            tf.text = keyText;
            tf.x = Math.round((w - tf.width) * 0.5);
            tf.y = Math.round((h - tf.height) * 0.5);
            btn.addChild(tf);
            _bankUiMap[btn] = { kind: kind, bSt: bSt, side: side, w: w, h: h };
            btn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(btn);
            return btn;
        }

        private function createBankHeaderBtn(bSt:Object, side:Object, uiRoot:Sprite, kind:String, label:String, x:int, y:int, w:int, h:int):Sprite {
            var btn:Sprite = new Sprite();
            btn.x = x;
            btn.y = y;
            btn.buttonMode = true;
            btn.mouseChildren = false;
            var tf:TextField = makeNativeTF(10, 0xCCCCCC, true);
            tf.name = "lbl";
            tf.text = label;
            tf.x = Math.round((w - tf.width) * 0.5);
            tf.y = Math.round((h - tf.height) * 0.5);
            btn.addChild(tf);
            _bankUiMap[btn] = { kind: kind, bSt: bSt, side: side, w: w, h: h };
            btn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            btn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(btn);
            return btn;
        }

        private function ensureBankUI(bSt:Object):void {
            var frame:MovieClip = bSt.frame as MovieClip;
            if (frame == null) return;
            if (bSt.built && bSt.uiRoot != null && (bSt.uiRoot as Sprite).parent == frame) {
                return;
            }

            // Exact LPFFrameBankAQ 900x480 geometry (clean inside outer gold frame x=14..886):
            // Left Bank: x=14..318 (w=304) | Center: x=322..578 (w=256, exact BankPreview) | Right Inv: x=582..886 (w=304)
            var leftX:int = 14;
            var leftW:int = 304;
            var cx:int = 322;
            var cw:int = 256;
            var rightX:int = 582;
            var rightW:int = 304;

            var uiRoot:Sprite = new Sprite();
            uiRoot.name = "__grimBankUiRoot";
            frame.addChild(uiRoot);
            bSt.uiRoot = uiRoot;

            buildBankSideUI(bSt, bSt.bankSide, uiRoot, leftX, leftW);
            buildBankSideUI(bSt, bSt.invSide, uiRoot, rightX, rightW);

            // --- CENTER TOP: [ Multi-select ] pill right below "Bank" title ---
            var mW:int = 104;
            var mH:int = 22;
            var mBtn:Sprite = new Sprite();
            mBtn.x = cx + Math.round((cw - mW) * 0.5);
            mBtn.y = 38;
            mBtn.buttonMode = true;
            mBtn.mouseChildren = false;
            var mTf:TextField = makeNativeTF(11, 0xBBBBBB, true);
            mTf.text = "Multi-select";
            mBtn.addChild(mTf);
            _bankUiMap[mBtn] = { kind: "multiToggle", bSt: bSt, w: mW, h: mH };
            mBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            mBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            mBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(mBtn);
            bSt.multiBtn = mBtn;
            bSt.multiBtnTf = mTf;

            // --- CENTER ACTIONS right below native BankPreview (y = 98..332) ---
            var actY:int = 338;
            var halfGap:int = 6;
            var halfW:int = Math.floor((cw - halfGap) * 0.5);
            var actH:int = 30;

            var depBtn:Sprite = new Sprite();
            depBtn.x = cx;
            depBtn.y = actY;
            depBtn.mouseChildren = false;
            var depTf:TextField = makeNativeTF(13, 0xFFFFFF, true);
            depTf.text = "\u2190 Deposit";
            depBtn.addChild(depTf);
            _bankUiMap[depBtn] = { kind: "deposit", bSt: bSt, w: halfW, h: actH };
            depBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            depBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            depBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(depBtn);
            bSt.btnDeposit = depBtn;
            bSt.btnDepositTf = depTf;

            var wdBtn:Sprite = new Sprite();
            wdBtn.x = cx + halfW + halfGap;
            wdBtn.y = actY;
            wdBtn.mouseChildren = false;
            var wdTf:TextField = makeNativeTF(13, 0xFFFFFF, true);
            wdTf.text = "Withdraw \u2192";
            wdBtn.addChild(wdTf);
            _bankUiMap[wdBtn] = { kind: "withdraw", bSt: bSt, w: cw - halfW - halfGap, h: actH };
            wdBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            wdBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            wdBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(wdBtn);
            bSt.btnWithdraw = wdBtn;
            bSt.btnWithdrawTf = wdTf;

            var swBtn:Sprite = new Sprite();
            swBtn.x = cx;
            swBtn.y = actY + actH + 4;
            swBtn.mouseChildren = false;
            var swTf:TextField = makeNativeTF(13, 0xFFFFFF, true);
            swTf.text = "\u21C4 Swap";
            applySwapSymbolFormat(swTf);
            swBtn.addChild(swTf);
            _bankUiMap[swBtn] = { kind: "swap", bSt: bSt, w: cw, h: actH };
            swBtn.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            swBtn.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
            swBtn.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
            uiRoot.addChild(swBtn);
            bSt.btnSwap = swBtn;
            bSt.btnSwapTf = swTf;

            var hintTf:TextField = makeNativeTF(11, 0x888888, false);
            hintTf.text = "Click to select \u00B7 Shift+click for a range";
            hintTf.x = cx + Math.round((cw - hintTf.width) * 0.5);
            hintTf.y = swBtn.y + actH + 4;
            uiRoot.addChild(hintTf);
            bSt.hintTf = hintTf;

            if (frame.stage != null && bSt.wheelStage == null) {
                bSt.wheelStage = frame.stage;
                frame.stage.addEventListener(MouseEvent.MOUSE_WHEEL, onBankStageWheel, true, 60, false);
            }

            bSt.built = true;
            hideNativeBankChildren(bSt);
        }

        private function applySwapSymbolFormat(tf:TextField):void {
            if (tf == null || tf.length == 0) return;
            try {
                var mailArtCls:Class = getIconClassCached("MailArt");
                if (mailArtCls != null && ("sym" in mailArtCls)) {
                    var symFmt:TextFormat = mailArtCls["sym"]() as TextFormat;
                    if (symFmt != null) {
                        tf.setTextFormat(symFmt, 0, 1);
                    }
                }
            } catch (e:*) {}
        }

        private function updateBankState(bSt:Object):void {
            var frame:MovieClip = bSt.frame as MovieClip;
            if (frame == null || !frame.visible) return;

            ensureBankUI(bSt);
            hideNativeBankChildren(bSt);

            var now:int = getTimer();
            updateBankSide(bSt, bSt.bankSide, now);
            updateBankSide(bSt, bSt.invSide, now);
            syncBankCenterControls(bSt);
        }

        private function pruneBankSideSelection(side:Object, sourceItems:Array):void {
            // Only remove selected keys when the item genuinely left this side's source array.
            // Never reset on category switch, rarity filter, chip toggle, or search!
            var selMap:Object = side.selMap;
            var lookup:Object = {};
            for (var i:int = 0; i < sourceItems.length; i++) {
                var it:Object = sourceItems[i];
                if (it != null) lookup[bankItemKey(it)] = it;
            }
            for (var k:String in selMap) {
                var fresh:Object = lookup[k];
                if (fresh == null) delete selMap[k];
                else selMap[k] = fresh;
            }
            if (side.singleSelKey != "" && lookup[side.singleSelKey] == null) {
                side.singleSelKey = "";
                side.singleSelItem = null;
            } else if (side.singleSelKey != "") {
                side.singleSelItem = lookup[side.singleSelKey];
            }
        }

        private function computeBankRawSignature(isBank:Boolean):String {
            try {
                if (_gameRoot == null || _gameRoot.world == null) return "0";
                var i:int;
                var it:Object;
                var h1:int = 0;
                var h2:int = 0;
                if (isBank) {
                    var bArr:Array = (_gameRoot.world.bankinfo != null && _gameRoot.world.bankinfo.BankArray is Array)
                        ? (_gameRoot.world.bankinfo.BankArray as Array) : null;
                    if (bArr == null) return "0";
                    var bLen:int = bArr.length;
                    for (i = 0; i < bLen; i++) {
                        it = bArr[i];
                        if (it != null) {
                            var bid:int = int(it.ItemID);
                            var bq:int = int(it.iQty);
                            h1 = (h1 + bid + (bq << 16)) | 0;
                            h2 = (h2 ^ ((bid * 16777619) + bq)) | 0;
                        }
                    }
                    return bLen + ":" + h1 + ":" + h2;
                } else {
                    var myAv:Object = _gameRoot.world.myAvatar;
                    if (myAv == null) return "0";
                    var iArr:Array = (myAv.items is Array) ? (myAv.items as Array) : null;
                    var hArr:Array = (myAv.houseitems is Array) ? (myAv.houseitems as Array) : null;
                    var iLen:int = (iArr != null) ? iArr.length : 0;
                    var hLen:int = (hArr != null) ? hArr.length : 0;
                    for (i = 0; i < iLen; i++) {
                        it = iArr[i];
                        if (it != null) {
                            var iid:int = int(it.ItemID);
                            var iq:int = int(it.iQty);
                            var ieq:int = (it.bEquip == 1 || it.bEquip === true) ? 1 : 0;
                            h1 = (h1 + iid + (iq << 16) + (ieq << 24)) | 0;
                            h2 = (h2 ^ ((iid * 16777619) + iq + (ieq << 29))) | 0;
                        }
                    }
                    var hh1:int = 0;
                    var hh2:int = 0;
                    for (i = 0; i < hLen; i++) {
                        it = hArr[i];
                        if (it != null) {
                            var hid:int = int(it.ItemID);
                            var hq:int = int(it.iQty);
                            hh1 = (hh1 + hid + (hq << 16)) | 0;
                            hh2 = (hh2 ^ ((hid * 16777619) + hq)) | 0;
                        }
                    }
                    return iLen + ":" + h1 + ":" + h2 + "|" + hLen + ":" + hh1 + ":" + hh2;
                }
            } catch (e:*) {}
            return "0";
        }

        private function updateBankSide(bSt:Object, side:Object, now:int):void {
            if (side.searchDebounceAt > 0 && now >= side.searchDebounceAt) {
                side.searchDebounceAt = 0;
                if (side.searchText != side.pendingSearchText) {
                    side.searchText = side.pendingSearchText;
                    side.scrollY = 0;
                    side.anchorIdx = -1;
                }
            }

            var rawSig:String = computeBankRawSignature(side.isBank);
            if (rawSig != side.lastMasterSig) {
                side.lastMasterSig = rawSig;
                side.sourceItems = buildBankMasterArray(side.isBank);
                rebuildSideRarityCounts(side);
                pruneBankSideSelection(side, side.sourceItems as Array);
                side.lastFilterSig = "";
                if (bSt.dropdownMenu != null && bSt.dropdownSide == side) {
                    openBankRarityDropdown(bSt, side);
                }
            }

            var favVer:int = getFavStoreVersion();
            var catDef:Object = BANK_CATS[side.catIdx];
            var catId:String = String(catDef.id);
            var viewSig:String = side.lastMasterSig + "|" + favVer + "|" + catId + "|" + side.rarityFilter + "|"
                + (side.filterAC ? "1" : "0") + (side.filterGold ? "1" : "0")
                + (side.filterLegend ? "1" : "0") + (side.filterFav ? "1" : "0")
                + "|" + side.searchText;

            if (viewSig != side.lastViewSig) {
                side.lastViewSig = viewSig;

                var src:Array = side.sourceItems as Array;
                var eqList:Array = [];
                var favList:Array = [];
                var restList:Array = [];
                var qLow:String = String(side.searchText).toLowerCase();
                var hasQ:Boolean = qLow.length > 0;
                var rtyF:int = int(side.rarityFilter);
                var wantAC:Boolean = Boolean(side.filterAC);
                var wantGold:Boolean = Boolean(side.filterGold);
                var wantLeg:Boolean = Boolean(side.filterLegend);
                var wantFav:Boolean = Boolean(side.filterFav);

                for (var i:int = 0; i < src.length; i++) {
                    var it:Object = src[i];
                    if (it == null) continue;
                    if (!bankItemMatchesCat(it, catId)) continue;
                    if (wantAC && !wantGold && int(it.bCoins) != 1) continue;
                    if (wantGold && !wantAC && int(it.bCoins) == 1) continue;
                    if (wantLeg && int(it.bUpg) != 1) continue;
                    var isFav:Boolean = isItemFavorite(it.ItemID);
                    if (wantFav && !isFav) continue;
                    if (rtyF != -1 && normalizeBankRty(int(it.iRty)) != rtyF) continue;
                    if (hasQ) {
                        var nm:String = (it.sName != null) ? String(it.sName).toLowerCase() : "";
                        if (nm.indexOf(qLow) < 0) continue;
                    }
                    if (!side.isBank && isBankInvItemEquipped(it)) {
                        eqList.push(it);
                    } else if (isFav) {
                        favList.push(it);
                    } else {
                        restList.push(it);
                    }
                }

                var out:Array = [];
                var j:int;
                for (j = 0; j < eqList.length; j++) out.push(eqList[j]);
                for (j = 0; j < favList.length; j++) out.push(favList[j]);
                for (j = 0; j < restList.length; j++) out.push(restList[j]);
                side.filteredItems = out;

                layoutBankSideRows(bSt, side, true);
            }

            syncBankSideVisuals(bSt, side);
        }

        private function syncBankSideVisuals(bSt:Object, side:Object):void {
            var fSig:String = side.rarityFilter + "|"
                + (side.filterAC ? "1" : "0") + (side.filterGold ? "1" : "0")
                + (side.filterLegend ? "1" : "0") + (side.filterFav ? "1" : "0");
            if (fSig != side.lastFilterSig) {
                side.lastFilterSig = fSig;
                var rBtn:Sprite = side.rarityBtn as Sprite;
                var rInfo:Object = _bankUiMap[rBtn];
                var rTf:TextField = side.rarityTf as TextField;
                if (rBtn != null && rInfo != null && rTf != null) {
                    var rActive:Boolean = (int(side.rarityFilter) != -1);
                    drawBankPillBtn(rBtn, rInfo.w, rInfo.h, rActive, false, 0x4A3218, 0xC8962E);
                    var rTxt:String = getBankRarityLabel(int(side.rarityFilter)) + " \u25BC";
                    if (rTxt.length > 20) rTxt = rTxt.substr(0, 17) + ".. \u25BC";
                    rTf.text = rTxt;
                    rTf.textColor = rActive ? 0xFFFFFF : 0xBBBBBB;
                    rTf.x = Math.round((rInfo.w - rTf.width) * 0.5);
                    rTf.y = Math.round((rInfo.h - rTf.height) * 0.5);
                }
                syncBankChip(side.chipAC as Sprite, Boolean(side.filterAC), 0x4A3218, 0xC8962E, 0xFFFFFF);
                syncBankChip(side.chipGold as Sprite, Boolean(side.filterGold), 0x4A3218, 0xC8962E, 0xFFFFFF);
                syncBankChip(side.chipLegend as Sprite, Boolean(side.filterLegend), 0x4A3218, 0xC8962E, 0xFFFFFF);

                var favChip:Sprite = side.chipFav as Sprite;
                var favInfo:Object = _bankUiMap[favChip];
                if (favChip != null && favInfo != null) {
                    var favOn:Boolean = Boolean(side.filterFav);
                    drawBankPillBtn(favChip, favInfo.w, favInfo.h, favOn, false, 0x4A3218, 0xE6B83A);
                    var stSh:Shape = favChip.getChildByName("star") as Shape;
                    if (stSh != null) {
                        stSh.graphics.clear();
                        drawVectorStar(stSh.graphics, favInfo.w * 0.5, favInfo.h * 0.5, 6.2, 2.7, favOn ? 0xFFD84D : 0xD4A838, favOn ? 0xFFF2A6 : 0x6B5218);
                    }
                }
            }

            var cSig:String = String(side.catIdx);
            if (cSig != side.lastCatSig) {
                side.lastCatSig = cSig;
                var catBtns:Array = side.catBtns as Array;
                for (var ci:int = 0; ci < catBtns.length; ci++) {
                    var cb:Sprite = catBtns[ci] as Sprite;
                    var ciInfo:Object = _bankUiMap[cb];
                    if (cb != null && ciInfo != null) {
                        drawBankPillBtn(cb, ciInfo.w, ciInfo.h, ci == side.catIdx, false, 0x4A3218, 0xC8962E);
                    }
                }
            }

            var filtLen:int = (side.filteredItems as Array).length;
            var selLen:int = countSelMap(side.selMap);
            var hSig:String = filtLen + "|" + selLen + "|" + (bSt.multiMode ? "1" : "0");
            if (hSig != side.lastHeaderSig) {
                side.lastHeaderSig = hSig;
                var hdrTf:TextField = side.headerTf as TextField;
                var hdrSelTf:TextField = side.headerSelTf as TextField;
                if (hdrTf != null) {
                    var baseTitle:String = side.isBank ? "Bank" : "Inventory";
                    hdrTf.text = baseTitle + " (" + filtLen + ")";
                }
                if (hdrSelTf != null && hdrTf != null) {
                    if (bSt.multiMode && selLen > 0) {
                        hdrSelTf.text = "\u00B7 " + selLen + " sel";
                        hdrSelTf.x = Math.round(hdrTf.x + hdrTf.width + 4);
                        hdrSelTf.visible = true;
                    } else {
                        hdrSelTf.text = "";
                        hdrSelTf.visible = false;
                    }
                }
                var bAll:Sprite = side.btnAll as Sprite;
                var bNone:Sprite = side.btnNone as Sprite;
                if (bAll != null && _bankUiMap[bAll] != null) {
                    drawBankPillBtn(bAll, _bankUiMap[bAll].w, _bankUiMap[bAll].h, false, false);
                    bAll.alpha = bSt.multiMode ? 1.0 : 0.45;
                }
                if (bNone != null && _bankUiMap[bNone] != null) {
                    drawBankPillBtn(bNone, _bankUiMap[bNone].w, _bankUiMap[bNone].h, false, false);
                    bNone.alpha = bSt.multiMode ? 1.0 : 0.45;
                }
            }
        }

        private function syncBankChip(chip:Sprite, active:Boolean, fillCol:uint, borderCol:uint, textCol:uint):void {
            if (chip == null) return;
            var info:Object = _bankUiMap[chip];
            if (info == null) return;
            drawBankPillBtn(chip, info.w, info.h, active, false, fillCol, borderCol);
            var tf:TextField = chip.getChildByName("lbl") as TextField;
            if (tf != null) tf.textColor = active ? textCol : 0xBBBBBB;
        }

        private function syncBankCenterControls(bSt:Object):void {
            var multiOn:Boolean = Boolean(bSt.multiMode);
            var bankCnt:int = multiOn ? countSelMap(bSt.bankSide.selMap) : ((bSt.bankSide.singleSelItem != null) ? 1 : 0);
            var invCnt:int = multiOn ? countSelMap(bSt.invSide.selMap) : ((bSt.invSide.singleSelItem != null) ? 1 : 0);
            var qLen:int = _bankTransferQueue.length;
            var cSig:String = (multiOn ? "1" : "0") + "|" + bankCnt + "|" + invCnt + "|" + qLen + "|" + _bankTransferDir;
            if (cSig == bSt.lastCenterSig) return;
            bSt.lastCenterSig = cSig;

            var mBtn:Sprite = bSt.multiBtn as Sprite;
            var mTf:TextField = bSt.multiBtnTf as TextField;
            if (mBtn != null && mTf != null && _bankUiMap[mBtn] != null) {
                var mi:Object = _bankUiMap[mBtn];
                drawBankPillBtn(mBtn, mi.w, mi.h, multiOn, false, 0x4A3218, 0xC8962E);
                mTf.text = "Multi-select";
                mTf.textColor = multiOn ? 0xFFFFFF : 0xBBBBBB;
                mTf.x = Math.round((mi.w - mTf.width) * 0.5);
                mTf.y = Math.round((mi.h - mTf.height) * 0.5);
            }

            var depBtn:Sprite = bSt.btnDeposit as Sprite;
            var depTf:TextField = bSt.btnDepositTf as TextField;
            if (depBtn != null && depTf != null && _bankUiMap[depBtn] != null) {
                var di:Object = _bankUiMap[depBtn];
                var depEn:Boolean = (invCnt > 0 && qLen == 0);
                depTf.text = (qLen > 0 && _bankTransferDir == "deposit")
                    ? ("Depositing " + qLen)
                    : ((invCnt > 0) ? ("\u2190 Deposit " + invCnt) : "\u2190 Deposit");
                drawBankCenterButton(depBtn, depTf, depEn, false, di.w, di.h);
            }

            var wdBtn:Sprite = bSt.btnWithdraw as Sprite;
            var wdTf:TextField = bSt.btnWithdrawTf as TextField;
            if (wdBtn != null && wdTf != null && _bankUiMap[wdBtn] != null) {
                var wi:Object = _bankUiMap[wdBtn];
                var wdEn:Boolean = (bankCnt > 0 && qLen == 0);
                wdTf.text = (qLen > 0 && _bankTransferDir == "withdraw")
                    ? ("Withdrawing " + qLen)
                    : ((bankCnt > 0) ? ("Withdraw " + bankCnt + " \u2192") : "Withdraw \u2192");
                drawBankCenterButton(wdBtn, wdTf, wdEn, false, wi.w, wi.h);
            }

            var swBtn:Sprite = bSt.btnSwap as Sprite;
            var swTf:TextField = bSt.btnSwapTf as TextField;
            if (swBtn != null && swTf != null && _bankUiMap[swBtn] != null) {
                var si:Object = _bankUiMap[swBtn];
                var swEn:Boolean = (bankCnt == 1 && invCnt == 1 && qLen == 0);
                if (qLen > 0 && _bankTransferDir == "swap") {
                    swTf.text = "Swapping...";
                } else {
                    swTf.text = "\u21C4 Swap";
                    applySwapSymbolFormat(swTf);
                }
                drawBankCenterButton(swBtn, swTf, swEn, false, si.w, si.h);
            }
        }

        private function acquireBankRow(bSt:Object, side:Object):Sprite {
            var pool:Array = side.rowPool as Array;
            if (pool.length > 0) return pool.pop() as Sprite;
            var rowCls:Class = getIconClassCached("LPFElementInvAQRow");
            if (rowCls == null) return null;
            var row:Sprite = new rowCls() as Sprite;
            if (row == null) return null;
            _bankUiMap[row] = { kind: "bankRow", bSt: bSt, side: side, itemIdx: -1 };
            row.addEventListener(MouseEvent.CLICK, onBankRowClick, false, 0, false);
            row.addEventListener(MouseEvent.ROLL_OVER, onBankRowOver, false, 0, false);
            row.addEventListener(MouseEvent.ROLL_OUT, onBankRowOut, false, 0, false);
            return row;
        }

        private function releaseBankRow(side:Object, row:Sprite):void {
            if (row == null) return;
            try { row["setHover"](false); } catch (eH:*) {}
            if (row.parent != null) row.parent.removeChild(row);
            var pool:Array = side.rowPool as Array;
            if (pool.length < BANK_POOL_MAX) {
                pool.push(row);
            } else {
                destroyBankRow(row);
            }
        }

        private function destroyBankRow(row:Sprite):void {
            if (row == null) return;
            try {
                row.removeEventListener(MouseEvent.CLICK, onBankRowClick);
                row.removeEventListener(MouseEvent.ROLL_OVER, onBankRowOver);
                row.removeEventListener(MouseEvent.ROLL_OUT, onBankRowOut);
            } catch (eEv:*) {}
            delete _bankUiMap[row];
            delete _rowIconState[row];
            try { row["destroy"](); } catch (eD:*) {}
            if (row.parent != null) row.parent.removeChild(row);
        }

        private function bindBankRow(bSt:Object, side:Object, row:Sprite, item:Object, idx:int):void {
            var key:String = bankItemKey(item);
            var isSel:Boolean = bSt.multiMode
                ? (side.selMap[key] != null)
                : (side.singleSelKey == key);
            var isEq:Boolean = !side.isBank && isBankInvItemEquipped(item);
            var info:Object = _bankUiMap[row];
            if (info != null) info.itemIdx = idx;
            row["rowW"] = side.rowW;
            row["bind"](item, _gameRoot as MovieClip, isSel, isEq);
            syncConsumableIconOnRow(row);
        }

        private function layoutBankSideRows(bSt:Object, side:Object, forceRebind:Boolean):void {
            var holder:Sprite = side.listHolder as Sprite;
            if (holder == null) return;
            var view:Array = side.filteredItems as Array;
            var count:int = (view != null) ? view.length : 0;
            var listW:int = int(side.listW);
            var desiredRowW:int = (count * BANK_ROW_H > BANK_LIST_H) ? (listW - 12) : (listW - 2);
            if (desiredRowW != side.rowW) {
                side.rowW = desiredRowW;
                forceRebind = true;
            }

            var maxScroll:int = count * BANK_ROW_H - BANK_LIST_H;
            if (maxScroll < 0) maxScroll = 0;
            if (side.scrollY > maxScroll) side.scrollY = maxScroll;
            if (side.scrollY < 0) side.scrollY = 0;

            var sr:Rectangle = side.scrollRect as Rectangle;
            sr.x = 0;
            sr.y = side.scrollY;
            sr.width = side.rowW;
            sr.height = BANK_LIST_H;
            holder.scrollRect = sr;

            var active:Object = side.activeRows;
            var firstIdx:int = (count > 0) ? Math.max(0, int(side.scrollY / BANK_ROW_H) - 1) : 0;
            var lastIdx:int = (count > 0) ? Math.min(count - 1, int((side.scrollY + BANK_LIST_H) / BANK_ROW_H) + 1) : -1;

            for (var k:String in active) {
                var idxNum:int = int(k);
                if (idxNum < firstIdx || idxNum > lastIdx || idxNum >= count) {
                    releaseBankRow(side, active[k] as Sprite);
                    delete active[k];
                }
            }

            for (var i:int = firstIdx; i <= lastIdx; i++) {
                var row:Sprite = active[i] as Sprite;
                var isNew:Boolean = (row == null);
                if (isNew) {
                    row = acquireBankRow(bSt, side);
                    if (row == null) continue;
                    active[i] = row;
                    holder.addChild(row);
                }
                row.x = 1;
                row.y = i * BANK_ROW_H;
                if (isNew || forceRebind || row["item"] !== view[i]) {
                    bindBankRow(bSt, side, row, view[i], i);
                }
            }

            var tfEmpty:TextField = side.tfEmpty as TextField;
            if (tfEmpty != null) {
                tfEmpty.visible = (count == 0);
                if (count == 0) {
                    tfEmpty.x = Math.round((listW - tfEmpty.width) * 0.5);
                    tfEmpty.y = Math.round((BANK_LIST_H - tfEmpty.height) * 0.5);
                }
            }
            updateBankScrollbar(side);
        }

        private function refreshBankSideActiveRows(bSt:Object, side:Object):void {
            var active:Object = side.activeRows;
            var view:Array = side.filteredItems as Array;
            if (active == null || view == null) return;
            for (var k:String in active) {
                var idx:int = int(k);
                if (idx >= 0 && idx < view.length) {
                    bindBankRow(bSt, side, active[k] as Sprite, view[idx], idx);
                }
            }
        }

        private function updateBankScrollbar(side:Object):void {
            var sbTrack:Sprite = side.sbTrack as Sprite;
            var sbThumb:Sprite = side.sbThumb as Sprite;
            if (sbTrack == null || sbThumb == null) return;
            var totalH:int = (side.filteredItems as Array).length * BANK_ROW_H;
            if (totalH <= BANK_LIST_H) {
                sbTrack.visible = false;
                return;
            }
            sbTrack.visible = true;
            var trackH:int = BANK_LIST_H - 4;
            var thumbH:int = Math.max(24, Math.round(trackH * (BANK_LIST_H / Number(totalH))));
            var maxScroll:int = totalH - BANK_LIST_H;
            var maxThumbY:int = Math.max(0, trackH - thumbH);
            var thumbY:int = (maxScroll > 0) ? Math.round((side.scrollY / Number(maxScroll)) * maxThumbY) : 0;

            side.sbTrackH = trackH;
            side.sbThumbH = thumbH;
            sbThumb.y = thumbY;
            var g:Graphics = sbThumb.graphics;
            g.clear();
            g.beginFill(side.isBank ? 0xB82A22 : 0x555555, 1);
            g.drawRoundRect(0, 0, 8, thumbH, 8, 8);
            g.endFill();
        }

        private function onBankSearchChange(ev:Event):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info == null || info.side == null) return;
            var side:Object = info.side;
            var txt:String = TextField(ev.currentTarget).text;
            side.pendingSearchText = txt;
            side.searchDebounceAt = getTimer() + BANK_SEARCH_DEBOUNCE_MS;
            if (side.searchPh != null) (side.searchPh as TextField).visible = (txt.length == 0);
            if (side.searchClearBtn != null) (side.searchClearBtn as Sprite).visible = (txt.length > 0);
        }

        private function onBankSearchFocus(ev:FocusEvent):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info == null || info.side == null) return;
            var side:Object = info.side;
            var txt:String = TextField(ev.currentTarget).text;
            if (side.searchPh != null) {
                (side.searchPh as TextField).visible = (txt.length == 0 && ev.type != FocusEvent.FOCUS_IN);
            }
        }

        private function onBankRowOver(ev:MouseEvent):void {
            var row:Sprite = ev.currentTarget as Sprite;
            if (row != null) {
                try { row["setHover"](true); } catch (e:*) {}
            }
        }

        private function onBankRowOut(ev:MouseEvent):void {
            var row:Sprite = ev.currentTarget as Sprite;
            if (row != null) {
                try { row["setHover"](false); } catch (e:*) {}
            }
        }

        private function onBankRowClick(ev:MouseEvent):void {
            var row:Sprite = ev.currentTarget as Sprite;
            var info:Object = _bankUiMap[row];
            if (info == null || info.bSt == null || info.side == null) return;
            var bSt:Object = info.bSt;
            var side:Object = info.side;
            var idx:int = int(info.itemIdx);
            var view:Array = side.filteredItems as Array;
            if (idx < 0 || idx >= view.length) return;
            var item:Object = view[idx];
            if (item == null) return;

            closeBankDropdown(bSt);
            try {
                if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click");
            } catch (eS:*) {}

            var key:String = bankItemKey(item);
            if (bSt.multiMode) {
                if (ev.shiftKey && side.anchorIdx >= 0 && side.anchorIdx < view.length) {
                    var lo:int = Math.min(side.anchorIdx, idx);
                    var hi:int = Math.max(side.anchorIdx, idx);
                    for (var r:int = lo; r <= hi; r++) {
                        var rit:Object = view[r];
                        if (rit != null) side.selMap[bankItemKey(rit)] = rit;
                    }
                } else {
                    if (side.selMap[key] != null) delete side.selMap[key];
                    else side.selMap[key] = item;
                    side.anchorIdx = idx;
                }
            } else {
                if (side.singleSelKey == key) {
                    side.singleSelKey = "";
                    side.singleSelItem = null;
                } else {
                    side.singleSelKey = key;
                    side.singleSelItem = item;
                }
                side.anchorIdx = idx;
            }

            _kbArmedFrame = bSt.frame as DisplayObject;
            _kbBankSide = side.sideId;
            _kbCursorItem = item;
            _kbCursorRowY = idx * BANK_ROW_H;
            syncBankPreviewSelection(bSt, side, bSt.multiMode ? item : side.singleSelItem);
            refreshBankSideActiveRows(bSt, side);
            syncBankSideVisuals(bSt, side);
            syncBankCenterControls(bSt);
        }

        private function syncBankPreviewSelection(bSt:Object, side:Object, item:Object):void {
            try {
                var lay:Object = getBankLayoutOfFrame(bSt.frame as MovieClip);
                if (lay != null) {
                    if (side.isBank) {
                        if ("bSel" in lay) lay.bSel = item;
                    } else {
                        if ("iSel" in lay) lay.iSel = item;
                    }
                    if (lay.previewPanel != null) {
                        var showItem:Object = item;
                        if (showItem == null) {
                            showItem = side.isBank ? bSt.invSide.singleSelItem : bSt.bankSide.singleSelItem;
                        }
                        if (showItem != null) {
                            lay.previewPanel.Show(showItem);
                        } else {
                            lay.previewPanel.Hide();
                        }
                    }
                }
            } catch (e:*) {}
        }

        private function cycleBankSideCategory(bSt:Object, side:Object, delta:int):void {
            if (bSt == null || side == null) return;
            var n:int = BANK_CATS.length;
            side.catIdx = (side.catIdx + delta + n) % n;
            side.scrollY = 0;
            side.anchorIdx = -1;
            updateBankSide(bSt, side, getTimer());
        }

        private function onBankUiOver(ev:MouseEvent):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info == null) return;
            var kind:String = String(info.kind);
            if (kind == "rarityOption") {
                drawBankRarityRowBg(ev.currentTarget as Sprite, int(info.w), int(info.rty) == int(info.side.rarityFilter), true);
                return;
            }
            try {
                if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                    if (kind == "cat") {
                        _gameRoot.ui.ToolTip.openWith({"str": String(info.label)});
                    } else if (kind == "chipFav") {
                        _gameRoot.ui.ToolTip.openWith({"str": "Filter Favorites"});
                    } else if (kind == "multiToggle") {
                        _gameRoot.ui.ToolTip.openWith({"str": info.bSt.multiMode ? "Multi-select: ON (keeps selection across tabs)" : "Enable Multi-select"});
                    } else if (kind == "catPrev" || kind == "catNext") {
                        _gameRoot.ui.ToolTip.openWith({"str": info.side.isBank ? "Cycle Bank category (Q / E)" : "Cycle Inventory category (A / D)"});
                    }
                }
            } catch (eT:*) {}
        }

        private function onBankUiOut(ev:MouseEvent):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info != null && String(info.kind) == "rarityOption") {
                drawBankRarityRowBg(ev.currentTarget as Sprite, int(info.w), int(info.rty) == int(info.side.rarityFilter), false);
                return;
            }
            hideTooltip();
        }

        private function onBankUiClick(ev:MouseEvent):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info == null) return;
            ev.stopImmediatePropagation();

            var bSt:Object = info.bSt;
            var side:Object = info.side;
            var kind:String = String(info.kind);

            try {
                if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click");
            } catch (eS:*) {}

            if (kind == "rarityOption") {
                if (side != null) {
                    side.rarityFilter = int(info.rty);
                    side.scrollY = 0;
                    side.anchorIdx = -1;
                }
                closeBankDropdown(bSt);
                updateBankSide(bSt, side, getTimer());
                return;
            }

            if (kind == "rarity") {
                if (bSt.dropdownMenu != null && bSt.dropdownSide == side) {
                    closeBankDropdown(bSt);
                } else {
                    openBankRarityDropdown(bSt, side);
                }
                return;
            }

            closeBankDropdown(bSt);

            if (kind == "chipAC") {
                side.filterAC = !side.filterAC;
                if (side.filterAC) side.filterGold = false;
                side.scrollY = 0;
                updateBankSide(bSt, side, getTimer());
            } else if (kind == "chipGold") {
                side.filterGold = !side.filterGold;
                if (side.filterGold) side.filterAC = false;
                side.scrollY = 0;
                updateBankSide(bSt, side, getTimer());
            } else if (kind == "chipLegend") {
                side.filterLegend = !side.filterLegend;
                side.scrollY = 0;
                updateBankSide(bSt, side, getTimer());
            } else if (kind == "chipFav") {
                side.filterFav = !side.filterFav;
                side.scrollY = 0;
                updateBankSide(bSt, side, getTimer());
            } else if (kind == "searchClear") {
                if (side.searchTf != null) TextField(side.searchTf).text = "";
                if (side.searchPh != null) (side.searchPh as TextField).visible = true;
                if (side.searchClearBtn != null) (side.searchClearBtn as Sprite).visible = false;
                side.searchText = "";
                side.pendingSearchText = "";
                side.searchDebounceAt = 0;
                side.scrollY = 0;
                updateBankSide(bSt, side, getTimer());
            } else if (kind == "cat") {
                side.catIdx = int(info.idx);
                side.scrollY = 0;
                side.anchorIdx = -1;
                updateBankSide(bSt, side, getTimer());
            } else if (kind == "catPrev") {
                cycleBankSideCategory(bSt, side, -1);
            } else if (kind == "catNext") {
                cycleBankSideCategory(bSt, side, 1);
            } else if (kind == "selAll") {
                if (!bSt.multiMode) return;
                var view:Array = side.filteredItems as Array;
                for (var i:int = 0; i < view.length; i++) {
                    if (view[i] != null) side.selMap[bankItemKey(view[i])] = view[i];
                }
                refreshBankSideActiveRows(bSt, side);
                syncBankSideVisuals(bSt, side);
                syncBankCenterControls(bSt);
            } else if (kind == "selNone") {
                if (!bSt.multiMode) {
                    side.singleSelKey = "";
                    side.singleSelItem = null;
                } else {
                    side.selMap = {};
                }
                side.anchorIdx = -1;
                refreshBankSideActiveRows(bSt, side);
                syncBankSideVisuals(bSt, side);
                syncBankCenterControls(bSt);
            } else if (kind == "multiToggle") {
                bSt.multiMode = !bSt.multiMode;
                if (!bSt.multiMode) {
                    bSt.bankSide.selMap = {};
                    bSt.invSide.selMap = {};
                }
                refreshBankSideActiveRows(bSt, bSt.bankSide);
                refreshBankSideActiveRows(bSt, bSt.invSide);
                syncBankSideVisuals(bSt, bSt.bankSide);
                syncBankSideVisuals(bSt, bSt.invSide);
                syncBankCenterControls(bSt);
            } else if (kind == "deposit") {
                executeBankTransfer(bSt, "deposit");
            } else if (kind == "withdraw") {
                executeBankTransfer(bSt, "withdraw");
            } else if (kind == "swap") {
                executeBankSwap(bSt);
            }
        }

        // --- 100% Native-Matching Scrollable Rarity Dropdown ---

        private function drawBankRarityRowBg(row:Sprite, w:int, isSelected:Boolean, hovered:Boolean):void {
            var g:Graphics = row.graphics;
            g.clear();
            var col:uint = hovered ? 0x2A2A2A : (isSelected ? 0x33240F : 0x0A0A0A);
            var alp:Number = (hovered || isSelected) ? 1 : 0;
            g.beginFill(col, alp);
            g.drawRect(0, 0, w, BANK_RARITY_ROW_H);
            g.endFill();
        }

        private function openBankRarityDropdown(bSt:Object, side:Object):void {
            closeBankDropdown(bSt);
            var uiRoot:Sprite = bSt.uiRoot as Sprite;
            var rBtn:Sprite = side.rarityBtn as Sprite;
            if (uiRoot == null || rBtn == null) return;

            var entries:Array = [{ rty: -1, label: bankRarityEntryLabel(-1, (side.sourceItems as Array).length) }];
            var rKeys:Array = side.rarityKeys as Array;
            var rCounts:Object = side.rarityCounts;
            for (var i:int = 0; i < rKeys.length; i++) {
                var rk:int = int(rKeys[i]);
                entries.push({ rty: rk, label: bankRarityEntryLabel(rk, int(rCounts[rk])) });
            }

            var measureTf:TextField = makeNativeTF(12, 0xFFFFFF, true);
            var maxTw:Number = 0;
            for (var m:int = 0; m < entries.length; m++) {
                measureTf.text = String(entries[m].label);
                if (measureTf.textWidth > maxTw) maxTw = measureTf.textWidth;
            }
            var listW:int = Math.max(BANK_RARITY_MIN_W - 20, int(maxTw)) + 20;
            var totalH:int = entries.length * BANK_RARITY_ROW_H;
            var visH:int = Math.min(totalH, BANK_RARITY_MAX_H);
            if (visH < BANK_RARITY_ROW_H) visH = BANK_RARITY_ROW_H;
            var hasSb:Boolean = (totalH > visH);
            var panelW:int = listW + (hasSb ? 10 : 0);

            var menu:Sprite = new Sprite();
            var localX:int = rBtn.x;
            if (localX + panelW > 886) localX = Math.max(14, 886 - panelW);
            var localY:int = rBtn.y + int(_bankUiMap[rBtn].h) + 3;

            var bg:Shape = new Shape();
            bg.graphics.beginFill(0x0A0A0A, 1);
            bg.graphics.drawRoundRect(0, 0, panelW, visH, 8, 8);
            bg.graphics.endFill();

            var holder:Sprite = new Sprite();
            bSt.dropdownRows = [];
            for (var r:int = 0; r < entries.length; r++) {
                var ent:Object = entries[r];
                var rVal:int = int(ent.rty);
                var isCur:Boolean = (rVal == int(side.rarityFilter));
                var row:Sprite = new Sprite();
                row.y = r * BANK_RARITY_ROW_H;
                row.buttonMode = true;
                row.mouseChildren = false;
                var tf:TextField = makeNativeTF(12, isCur ? 0xE0B400 : 0xCCCCCC, true);
                tf.text = String(ent.label);
                tf.x = 10;
                tf.y = Math.round((BANK_RARITY_ROW_H - tf.height) * 0.5);
                row.addChild(tf);
                drawBankRarityRowBg(row, listW, isCur, false);
                _bankUiMap[row] = { kind: "rarityOption", bSt: bSt, side: side, rty: rVal, w: listW };
                row.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
                row.addEventListener(MouseEvent.ROLL_OVER, onBankUiOver, false, 0, false);
                row.addEventListener(MouseEvent.ROLL_OUT, onBankUiOut, false, 0, false);
                holder.addChild(row);
                (bSt.dropdownRows as Array).push(row);
            }

            var border:Shape = new Shape();
            border.graphics.lineStyle(1, 0x3A3A3A, 1, true);
            border.graphics.drawRoundRect(0, 0, panelW, visH, 8, 8);

            var sbTrack:Sprite = new Sprite();
            sbTrack.x = panelW - 9;
            sbTrack.y = 2;
            sbTrack.visible = hasSb;
            sbTrack.graphics.beginFill(0x1A1A1A, 1);
            sbTrack.graphics.drawRoundRect(0, 0, 7, visH - 4, 6, 6);
            sbTrack.graphics.endFill();

            var sbThumb:Sprite = new Sprite();
            sbTrack.addChild(sbThumb);

            menu.addChild(bg);
            menu.addChild(holder);
            menu.addChild(border);
            menu.addChild(sbTrack);

            var layHost:DisplayObjectContainer = getBankLayoutOfFrame(bSt.frame as MovieClip) as DisplayObjectContainer;
            if (layHost != null && uiRoot.stage != null) {
                var gPt:Point = uiRoot.localToGlobal(new Point(localX, localY));
                var lPt:Point = layHost.globalToLocal(gPt);
                menu.x = Math.round(lPt.x);
                menu.y = Math.round(lPt.y);
                layHost.addChild(menu);
                layHost.setChildIndex(menu, layHost.numChildren - 1);
            } else {
                menu.x = localX;
                menu.y = localY;
                uiRoot.addChild(menu);
                uiRoot.setChildIndex(menu, uiRoot.numChildren - 1);
            }

            bSt.dropdownMenu = menu;
            bSt.dropdownMenuW = panelW;
            bSt.dropdownMenuH = visH;
            bSt.dropdownSide = side;
            bSt.dropdownHolder = holder;
            bSt.dropdownScrollY = 0;
            bSt.dropdownMaxScroll = Math.max(0, totalH - visH);
            bSt.dropdownSbTrack = sbTrack;
            bSt.dropdownSbThumb = sbThumb;
            updateBankDropdownScroll(bSt, listW, visH, totalH);

            if (uiRoot.stage != null) {
                bSt.dropdownStage = uiRoot.stage;
                uiRoot.stage.addEventListener(MouseEvent.MOUSE_DOWN, onBankDropdownStageDown, true, 0, false);
            }
        }

        private function updateBankDropdownScroll(bSt:Object, listW:int, visH:int, totalH:int):void {
            if (bSt.dropdownHolder == null) return;
            if (bSt.dropdownScrollY < 0) bSt.dropdownScrollY = 0;
            if (bSt.dropdownScrollY > bSt.dropdownMaxScroll) bSt.dropdownScrollY = bSt.dropdownMaxScroll;
            var sr:Rectangle = bSt.dropdownScrollRect as Rectangle;
            sr.x = 0;
            sr.y = bSt.dropdownScrollY;
            sr.width = listW;
            sr.height = visH;
            (bSt.dropdownHolder as Sprite).scrollRect = sr;

            var sbThumb:Sprite = bSt.dropdownSbThumb as Sprite;
            if (sbThumb != null && bSt.dropdownMaxScroll > 0 && totalH > 0) {
                var trackH:int = visH - 4;
                var thumbH:int = Math.max(20, Math.round(trackH * (visH / Number(totalH))));
                var maxY:int = Math.max(0, trackH - thumbH);
                sbThumb.y = Math.round((bSt.dropdownScrollY / Number(bSt.dropdownMaxScroll)) * maxY);
                sbThumb.graphics.clear();
                sbThumb.graphics.beginFill(0x666666, 1);
                sbThumb.graphics.drawRoundRect(0, 0, 7, thumbH, 6, 6);
                sbThumb.graphics.endFill();
            }
        }

        private function onBankDropdownStageDown(ev:MouseEvent):void {
            var tgt:DisplayObject = ev.target as DisplayObject;
            for (var i:int = 0; i < _bankFrameList.length; i++) {
                var bSt:Object = _bankFrameList[i];
                if (bSt == null || bSt.dropdownMenu == null) continue;
                var menu:Sprite = bSt.dropdownMenu as Sprite;
                var rBtn:Sprite = (bSt.dropdownSide != null) ? (bSt.dropdownSide.rarityBtn as Sprite) : null;
                var inside:Boolean = false;
                var cur:DisplayObject = tgt;
                for (var d:int = 0; d < 6 && cur != null; d++) {
                    if (cur == menu || cur == rBtn) {
                        inside = true;
                        break;
                    }
                    cur = cur.parent;
                }
                if (!inside) closeBankDropdown(bSt);
            }
        }

        private function closeBankDropdown(bSt:Object):void {
            if (bSt == null || bSt.dropdownMenu == null) return;
            if (bSt.dropdownStage != null) {
                try { (bSt.dropdownStage as Stage).removeEventListener(MouseEvent.MOUSE_DOWN, onBankDropdownStageDown, true); } catch (eS:*) {}
                bSt.dropdownStage = null;
            }
            var rows:Array = bSt.dropdownRows as Array;
            if (rows != null) {
                for (var i:int = 0; i < rows.length; i++) {
                    var c:Sprite = rows[i] as Sprite;
                    if (c != null) {
                        try {
                            c.removeEventListener(MouseEvent.CLICK, onBankUiClick);
                            c.removeEventListener(MouseEvent.ROLL_OVER, onBankUiOver);
                            c.removeEventListener(MouseEvent.ROLL_OUT, onBankUiOut);
                        } catch (e:*) {}
                        delete _bankUiMap[c];
                    }
                }
                rows.length = 0;
            }
            var menu:Sprite = bSt.dropdownMenu as Sprite;
            if (menu.parent != null) menu.parent.removeChild(menu);
            bSt.dropdownMenu = null;
            bSt.dropdownSide = null;
            bSt.dropdownHolder = null;
            bSt.dropdownSbTrack = null;
            bSt.dropdownSbThumb = null;
        }

        private function executeBankTransfer(bSt:Object, dir:String):void {
            if (_bankTransferQueue.length > 0 || _gameRoot == null || _gameRoot.world == null) return;
            var side:Object = (dir == "deposit") ? bSt.invSide : bSt.bankSide;
            var itemsToMove:Array = [];
            if (bSt.multiMode) {
                for (var k:String in side.selMap) {
                    if (side.selMap[k] != null) itemsToMove.push(side.selMap[k]);
                }
            } else if (side.singleSelItem != null) {
                itemsToMove.push(side.singleSelItem);
            }
            if (itemsToMove.length == 0) return;

            if (itemsToMove.length == 1) {
                sendSingleBankTransfer(dir, itemsToMove[0]);
                var k1:String = bankItemKey(itemsToMove[0]);
                delete side.selMap[k1];
                if (side.singleSelKey == k1) {
                    side.singleSelKey = "";
                    side.singleSelItem = null;
                }
                syncBankCenterControls(bSt);
                return;
            }

            _bankTransferQueue.length = 0;
            for (var i:int = 0; i < itemsToMove.length; i++) {
                _bankTransferQueue.push({ item: itemsToMove[i], side: side, dir: dir });
            }
            _bankTransferDir = dir;
            _bankTransferNextAt = 0;
            tickBankTransferQueue();
        }

        private function sendSingleBankTransfer(dir:String, item:Object):void {
            if (item == null || _gameRoot == null || _gameRoot.world == null) return;
            try {
                if (dir == "deposit") {
                    _gameRoot.world.sendBankFromInvRequest(item);
                } else {
                    _gameRoot.world.sendBankToInvRequest(item);
                }
            } catch (e:*) {}
        }

        private function isBankHouseItem(it:Object):Boolean {
            if (it == null) return false;
            try {
                var invCatCls:Class = getIconClassCached("InvCat");
                if (invCatCls != null && ("isHouse" in invCatCls)) {
                    return Boolean(invCatCls["isHouse"](it));
                }
            } catch (e:*) {}
            return (int(it.bHouse) == 1 || it.bHouse === true || it.sType == "House" || it.sType == "Wall Item" || it.sType == "Floor Item" || it.sType == "Guild");
        }

        private function tickBankTransferQueue():void {
            if (_bankTransferQueue.length == 0) return;
            var now:int = getTimer();
            if (now < _bankTransferNextAt) return;

            var entry:Object = _bankTransferQueue.shift();
            if (entry != null && entry.item != null) {
                var stepDir:String = (entry.dir != null && entry.dir != "") ? String(entry.dir) : _bankTransferDir;
                sendSingleBankTransfer(stepDir, entry.item);
                if (entry.side != null) {
                    delete entry.side.selMap[bankItemKey(entry.item)];
                }
            }
            _bankTransferNextAt = now + BANK_TRANSFER_DELAY_MS;
            if (_bankTransferQueue.length == 0) {
                _bankTransferDir = "";
            }
            for (var i:int = 0; i < _bankFrameList.length; i++) {
                syncBankCenterControls(_bankFrameList[i]);
            }
        }

        private function tickBankPendingSwap():void {
            if (_bankPendingSwap == null || _gameRoot == null || _gameRoot.world == null) {
                _bankPendingSwap = null;
                return;
            }
            try {
                var bi:Object = _gameRoot.world.bankinfo;
                if (bi != null && !Boolean(bi.isItemInBank(_bankPendingSwap.bankId))) {
                    _bankPendingSwap = null;
                    return;
                }
                if (_gameRoot.ui != null && _gameRoot.ui.ModalStack != null && _gameRoot.ui.ModalStack.numChildren > 0) {
                    _bankPendingSwap = null;
                    return;
                }
            } catch (eChk:*) {
                _bankPendingSwap = null;
                return;
            }
            if (getTimer() >= int(_bankPendingSwap.deadline)) {
                var ps:Object = _bankPendingSwap;
                _bankPendingSwap = null;
                _bankTransferQueue.length = 0;
                _bankTransferQueue.push({ item: ps.invItem, side: ps.bSt.invSide, dir: "deposit" });
                _bankTransferQueue.push({ item: ps.bankItem, side: ps.bSt.bankSide, dir: "withdraw" });
                _bankTransferDir = "swap";
                _bankTransferNextAt = 0;
                tickBankTransferQueue();
            }
        }

        private function executeBankSwap(bSt:Object):void {
            if (_bankTransferQueue.length > 0 || _gameRoot == null || _gameRoot.world == null) return;
            var bankItem:Object = bSt.multiMode ? getFirstSelItem(bSt.bankSide.selMap) : bSt.bankSide.singleSelItem;
            var invItem:Object = bSt.multiMode ? getFirstSelItem(bSt.invSide.selMap) : bSt.invSide.singleSelItem;
            if (bankItem == null || invItem == null) return;
            try {
                bSt.bankSide.selMap = {};
                bSt.invSide.selMap = {};
                bSt.bankSide.singleSelKey = "";
                bSt.bankSide.singleSelItem = null;
                bSt.invSide.singleSelKey = "";
                bSt.invSide.singleSelItem = null;
                refreshBankSideActiveRows(bSt, bSt.bankSide);
                refreshBankSideActiveRows(bSt, bSt.invSide);
                syncBankSideVisuals(bSt, bSt.bankSide);
                syncBankSideVisuals(bSt, bSt.invSide);
                syncBankPreviewSelection(bSt, bSt.bankSide, null);

                if (isBankHouseItem(bankItem) != isBankHouseItem(invItem)) {
                    // Cross House <-> Non-House swap: native bankSwapInv rejects cross-pool,
                    // so execute cleanly as Deposit(invItem) -> Withdraw(bankItem).
                    _bankPendingSwap = null;
                    _bankTransferQueue.length = 0;
                    _bankTransferQueue.push({ item: invItem, side: bSt.invSide, dir: "deposit" });
                    _bankTransferQueue.push({ item: bankItem, side: bSt.bankSide, dir: "withdraw" });
                    _bankTransferDir = "swap";
                    _bankTransferNextAt = 0;
                    tickBankTransferQueue();
                } else {
                    _gameRoot.world.sendBankSwapInvRequest(bankItem, invItem);
                    _bankPendingSwap = {
                        bankItem: bankItem,
                        invItem: invItem,
                        bankId: int(bankItem.ItemID),
                        invId: int(invItem.ItemID),
                        bSt: bSt,
                        deadline: getTimer() + 1000
                    };
                }
                syncBankCenterControls(bSt);
            } catch (e:*) {}
        }

        private function onBankStageWheel(ev:MouseEvent):void {
            if (_bankFrameList.length == 0) return;
            for (var i:int = 0; i < _bankFrameList.length; i++) {
                var bSt:Object = _bankFrameList[i];
                if (bSt == null || !bSt.built) continue;
                // Scroll open rarity dropdown first if cursor is over it
                if (bSt.dropdownMenu != null) {
                    var menu:Sprite = bSt.dropdownMenu as Sprite;
                    var mw:Number = (bSt.dropdownMenuW > 0) ? Number(bSt.dropdownMenuW) : menu.width;
                    var mh:Number = (bSt.dropdownMenuH > 0) ? Number(bSt.dropdownMenuH) : menu.height;
                    if (menu.stage != null && menu.mouseX >= 0 && menu.mouseX <= mw && menu.mouseY >= 0 && menu.mouseY <= mh) {
                        ev.stopImmediatePropagation();
                        var rowsLen:int = (bSt.dropdownRows as Array).length;
                        var totalH:int = rowsLen * BANK_RARITY_ROW_H;
                        var visH:int = Math.min(totalH, BANK_RARITY_MAX_H);
                        bSt.dropdownScrollY -= ev.delta * 16;
                        updateBankDropdownScroll(bSt, int(bSt.dropdownScrollRect.width), visH, totalH);
                        return;
                    }
                }
                var sides:Array = [bSt.bankSide, bSt.invSide];
                for (var s:int = 0; s < sides.length; s++) {
                    var side:Object = sides[s];
                    var area:Sprite = side.listArea as Sprite;
                    if (area == null || !area.visible || area.stage == null) continue;
                    var lx:Number = area.mouseX;
                    var ly:Number = area.mouseY;
                    if (lx >= 0 && lx <= side.listW && ly >= 0 && ly <= BANK_LIST_H) {
                        ev.stopImmediatePropagation();
                        side.scrollY -= ev.delta * 20;
                        layoutBankSideRows(bSt, side, false);
                        return;
                    }
                }
            }
        }

        private function onBankSbTrackDown(ev:MouseEvent):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info == null || info.bSt == null || info.side == null) return;
            var bSt:Object = info.bSt;
            var side:Object = info.side;
            var sbTrack:Sprite = side.sbTrack as Sprite;
            var sbThumb:Sprite = side.sbThumb as Sprite;
            if (sbTrack == null || sbThumb == null || sbTrack.stage == null) return;

            var my:Number = sbTrack.mouseY;
            if (my >= sbThumb.y && my <= sbThumb.y + side.sbThumbH) {
                side.sbDragOffsetY = my - sbThumb.y;
            } else {
                side.sbDragOffsetY = side.sbThumbH * 0.5;
                applyBankScrollFromTrackY(bSt, side, my - side.sbDragOffsetY);
            }
            removeBankDragListeners(bSt);
            bSt.dragStage = sbTrack.stage;
            bSt.dragSide = side;
            sbTrack.stage.addEventListener(MouseEvent.MOUSE_MOVE, onBankSbDragMove, false, 0, false);
            sbTrack.stage.addEventListener(MouseEvent.MOUSE_UP, onBankSbDragUp, false, 0, false);
        }

        private function onBankSbDragMove(ev:MouseEvent):void {
            for (var i:int = 0; i < _bankFrameList.length; i++) {
                var bSt:Object = _bankFrameList[i];
                if (bSt != null && bSt.dragSide != null) {
                    var side:Object = bSt.dragSide;
                    var sbTrack:Sprite = side.sbTrack as Sprite;
                    if (sbTrack != null) {
                        applyBankScrollFromTrackY(bSt, side, sbTrack.mouseY - side.sbDragOffsetY);
                    }
                }
            }
        }

        private function onBankSbDragUp(ev:MouseEvent):void {
            for (var i:int = 0; i < _bankFrameList.length; i++) {
                removeBankDragListeners(_bankFrameList[i]);
            }
        }

        private function removeBankDragListeners(bSt:Object):void {
            if (bSt == null || bSt.dragStage == null) return;
            try {
                (bSt.dragStage as Stage).removeEventListener(MouseEvent.MOUSE_MOVE, onBankSbDragMove);
                (bSt.dragStage as Stage).removeEventListener(MouseEvent.MOUSE_UP, onBankSbDragUp);
            } catch (e:*) {}
            bSt.dragStage = null;
            bSt.dragSide = null;
        }

        private function applyBankScrollFromTrackY(bSt:Object, side:Object, desiredThumbY:Number):void {
            var maxThumbY:Number = Math.max(1, side.sbTrackH - side.sbThumbH);
            var ratio:Number = desiredThumbY / maxThumbY;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            var maxScroll:int = Math.max(0, (side.filteredItems as Array).length * BANK_ROW_H - BANK_LIST_H);
            side.scrollY = Math.round(ratio * maxScroll);
            layoutBankSideRows(bSt, side, false);
        }

        // --- Keyboard Navigation Helpers for Custom Bank UI ---

        private function switchCustomBankColumnNav(bSt:Object, targetSide:String):void {
            if (_kbBankSide == targetSide && _kbCursorItem != null) return;
            clearKbHover();
            _kbBankSide = targetSide;
            _kbCursorItem = null;
            _kbCursorRowY = -1;
            stepCustomBankListNav(bSt, 1);
        }

        private function stepCustomBankListNav(bSt:Object, dir:int):void {
            var side:Object = (_kbBankSide == "inv") ? bSt.invSide : bSt.bankSide;
            var view:Array = side.filteredItems as Array;
            if (view == null || view.length == 0) return;

            var curIdx:int = findItemIndexInArray(view, _kbCursorItem);
            if (curIdx < 0 && !bSt.multiMode && side.singleSelItem != null) {
                curIdx = findItemIndexInArray(view, side.singleSelItem);
            }

            var nextIdx:int;
            if (curIdx < 0) {
                nextIdx = int(side.scrollY / BANK_ROW_H);
                if (nextIdx < 0) nextIdx = 0;
                else if (nextIdx >= view.length) nextIdx = view.length - 1;
            } else {
                nextIdx = curIdx + dir;
                if (nextIdx < 0) nextIdx = 0;
                else if (nextIdx >= view.length) nextIdx = view.length - 1;
                if (nextIdx == curIdx) return;
            }

            var rowTop:int = nextIdx * BANK_ROW_H;
            var rowBot:int = rowTop + BANK_ROW_H;
            if (rowTop < side.scrollY) {
                side.scrollY = rowTop;
            } else if (rowBot > side.scrollY + BANK_LIST_H) {
                side.scrollY = rowBot - BANK_LIST_H;
            }
            layoutBankSideRows(bSt, side, false);

            var nextItem:Object = view[nextIdx];
            _kbCursorItem = nextItem;
            _kbCursorRowY = rowTop;

            if (bSt.multiMode) {
                clearKbHover();
                var targetRow:Sprite = side.activeRows[nextIdx] as Sprite;
                if (targetRow != null) {
                    try { targetRow["setHover"](true); } catch (eH:*) {}
                    _kbHoverRow = targetRow;
                }
                syncBankPreviewSelection(bSt, side, nextItem);
            } else {
                clearKbHover();
                side.singleSelKey = bankItemKey(nextItem);
                side.singleSelItem = nextItem;
                side.anchorIdx = nextIdx;
                refreshBankSideActiveRows(bSt, side);
                syncBankPreviewSelection(bSt, side, nextItem);
                syncBankCenterControls(bSt);
            }
        }

        private function handleKbSpaceInCustomBank(bSt:Object):void {
            if (!bSt.multiMode || _kbCursorItem == null) return;
            var side:Object = (_kbBankSide == "inv") ? bSt.invSide : bSt.bankSide;
            var key:String = bankItemKey(_kbCursorItem);
            if (side.selMap[key] != null) delete side.selMap[key];
            else side.selMap[key] = _kbCursorItem;
            refreshBankSideActiveRows(bSt, side);
            syncBankSideVisuals(bSt, side);
            syncBankCenterControls(bSt);
        }
    }
}
