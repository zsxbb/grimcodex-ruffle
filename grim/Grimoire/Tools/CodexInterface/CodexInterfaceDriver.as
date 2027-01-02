package {
    import flash.display.Bitmap;
    import flash.display.BitmapData;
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
    import flash.display.SimpleButton;
    import flash.display.Sprite;
    import flash.display.Stage;
    import flash.events.Event;
    import flash.events.FocusEvent;
    import flash.events.IOErrorEvent;
    import flash.events.KeyboardEvent;
    import flash.events.MouseEvent;
    import flash.events.SecurityErrorEvent;
    import flash.external.ExternalInterface;
    import flash.filters.GlowFilter;
    import flash.geom.ColorTransform;
    import flash.geom.Matrix;
    import flash.geom.Point;
    import flash.geom.Rectangle;
    import flash.net.SharedObject;
    import flash.net.URLRequest;
    import flash.system.ApplicationDomain;
    import flash.system.LoaderContext;
    import flash.text.AntiAliasType;
    import flash.text.GridFitType;
    import flash.text.StaticText;
    import flash.text.TextField;
    import flash.text.TextFieldType;
    import flash.text.TextFormat;
    import flash.text.TextFormatAlign;
    import flash.utils.ByteArray;
    import flash.utils.Dictionary;
    import flash.utils.getQualifiedClassName;
    import flash.utils.getTimer;
    import flash.utils.setTimeout;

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
        private var _exitPassFrame:int = -1;
        private var _stageMutatedSinceExit:Boolean = false;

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
        private var _bankSigScratch:Object = { s: "", q: "" };

        // --- Built-in "Focus" & "Decay" Aura Icon Replacements (Zero-Bitmap Pure Vector) ---
        private static const DECAY_BG:uint = 0xFFFFFF;
        private static const DECAY_BLUE:uint = 0x2A3DF0;
        private static const DECAY_SKULL_PTS:Array = [
            0.476,0.282, 0.546,0.286, 0.612,0.313, 0.661,0.357, 0.692,0.419, 0.696,0.502,
            0.678,0.546, 0.617,0.608, 0.617,0.705, 0.604,0.718, 0.568,0.718, 0.568,0.700,
            0.559,0.692, 0.542,0.700, 0.542,0.718, 0.511,0.718, 0.511,0.700, 0.502,0.692,
            0.485,0.700, 0.485,0.718, 0.454,0.718, 0.445,0.692, 0.427,0.700, 0.427,0.718,
            0.392,0.718, 0.379,0.705, 0.379,0.612, 0.370,0.595, 0.326,0.559, 0.300,0.507,
            0.300,0.432, 0.330,0.361, 0.383,0.313, 0.419,0.295
        ];
        private static const DECAY_EYE_L_PTS:Array = [
            0.374,0.441, 0.410,0.441, 0.436,0.454, 0.458,0.480, 0.458,0.507, 0.441,0.524,
            0.414,0.537, 0.383,0.542, 0.361,0.533, 0.344,0.507, 0.344,0.476, 0.352,0.458
        ];
        private static const DECAY_EYE_R_PTS:Array = [
            0.581,0.441, 0.617,0.441, 0.634,0.449, 0.648,0.467, 0.652,0.502, 0.648,0.515,
            0.626,0.537, 0.612,0.542, 0.581,0.537, 0.555,0.524, 0.533,0.498, 0.542,0.471
        ];
        private static const DECAY_NOSE_PTS:Array = [
            0.493,0.533, 0.507,0.537, 0.524,0.573, 0.529,0.595, 0.515,0.612, 0.498,0.604,
            0.480,0.612, 0.467,0.599, 0.476,0.559
        ];
        private static const FOCUS_DIM_CT:ColorTransform = new ColorTransform(0.18, 0.18, 0.18, 1, -24, -24, -24, 0);
        private static const FOCUS_OV_NAME:String = "__grimCodexFocusIcon";
        private var _focusOverlayByClip:Dictionary = new Dictionary(true);
        private var _focusKindByClip:Dictionary = new Dictionary(true);
        private var _focusHiddenByClip:Dictionary = new Dictionary(true);
        private var _isUpdatingFocusIcons:Boolean = false;
        private var _focusDimSynced:Dictionary = new Dictionary(true);
        private var _focusHookedContainers:Dictionary = new Dictionary(true);
        private var _focusHookedList:Array = [];
        private var _focusCachedContainers:Array = [];
        private var _focusLastContainerScan:int = -999;
        private var _focusExitStage:DisplayObjectContainer = null;
        private var _focusDirty:Boolean = true;
        private var _focusResyncDim:Boolean = false;
        private var _focusHasActive:Boolean = false;

        // --- Codex UI Feature Toggles (Options > Codex > Interface; default Checked = true) ---
        private var _codexSubTabIdx:int = 0;
        private var _optHpBarEnabled:Boolean = true;
        private var _optBossNotifEnabled:Boolean = true;
        private var _optFocusIconEnabled:Boolean = true;
        private var _optShopOwnedEnabled:Boolean = true;
        private var _optKeepWindowEnabled:Boolean = true;
        private var _optDeathIfaceEnabled:Boolean = true;
        private var _deathSuppressedMap:Dictionary = new Dictionary(true);
        private var _deathSuppressedCount:int = 0;

        // --- Keep Window UI State (Zero-Leak: primitive snapshots + max 1 shallow shopinfo ref, zero DisplayObject refs) ---
        private var _kwLastMapKey:String = "";
        private var _kwLastCellKey:String = "";
        private var _kwSnapshot:Object = null;
        private var _kwPendingRestore:Object = null;
        private var _kwPendingApply:Object = null;
        private var _kwManualCloseAt:int = -99999;
        private var _kwLastOpenSeenAt:int = -99999;
        private var _kwLastTransitionAt:int = -99999;
        private var _kwLastMapChangeAt:int = -99999;
        private var _kwRestoreAfterAt:int = 0;
        private var _kwWasTransitioning:Boolean = false;
        private var _kwLastCapFrame:int = -999;
        private var _kwClickHookedDoc:DisplayObjectContainer = null;
        private var _kwQuestClickHookedDoc:DisplayObjectContainer = null;
        private var _kwKeyHookedStage:Stage = null;
        private var _kwLastBankRoom:int = -1;
        private var _kwInvRestoreTabApplied:Boolean = false;

        // --- Shop / Merge Shop Owned Indicator Cache (Zero-Leak, O(1) steady-state) ---
        private static const SHOP_OWNED_BADGE_NAME:String = "__grimShopOwnedBadge";
        private static const SHOP_OWNED_TFMT:TextFormat = new TextFormat("Arial", 10, 0xB8FFD5, true);
        private var _scanShopFrames:Array = [];
        private var _shopOwnedRowState:Dictionary = new Dictionary(true);
        private var _shopOwnedActiveRows:Array = [];
        private var _ownedBagById:Object = {};
        private var _ownedBankById:Object = {};
        private var _ownedBagByName:Object = {};
        private var _ownedBankByName:Object = {};
        private var _ownedMaxStkById:Object = {};
        private var _ownedMaxStkByName:Object = {};
        private var _questOwnedRowState:Dictionary = new Dictionary(true);
        private var _questOwnedActiveRows:Array = [];
        private var _questScanRoots:Array = [];
        private var _questReqLayerState:Dictionary = new Dictionary(true);
        private var _questReqActiveCores:Array = [];
        private var _shopSeenGen:int = 0;
        private var _questSeenGen:int = 0;
        private var _hookedUi:DisplayObjectContainer = null;
        private var _uiDirty:Boolean = true;
        private var _lastUiChildCount:int = -1;
        private var _lastQuestScanFrame:int = -999;
        private static const QUEST_REQ_LAYER_NAME:String = "__grimQuestReqBadges";
        private static const QUEST_REQ_TFMT:TextFormat = new TextFormat("Arial", 9, 0xFFFFFF, true);
        private var _ownedInvRef:Array = null;
        private var _ownedBankRef:Array = null;
        private var _ownedInvLen:int = -1;
        private var _ownedBankLen:int = -1;
        private var _ownedInvIdSum:int = 0;
        private var _ownedBankIdSum:int = 0;
        private var _ownedInvQtySum:int = 0;
        private var _ownedBankQtySum:int = 0;
        private var _shopOwnedGen:int = 0;
        private var _lastShopOwnedFrame:int = -999;
        private var _shopOwnedDirty:Boolean = true;

        // --- Codex Voice (Options "Codex" Tab + Overhead Avatar Speaker Badges) ---
        private static const VOICE_BADGE_NAME:String = "__grimCodexVoiceBadge";
        private static const VOICE_SPEAK_GLOW:GlowFilter = new GlowFilter(0x2EE86B, 0.75, 8, 8, 1.5, 1, false, false);
        private var _optFrames:Dictionary = new Dictionary(true);
        private var _optFrameList:Array = [];
        private var _foundOptFrames:Array = [];
        private var _optDirty:Boolean = true;
        private var _optLastSig:int = -1;
        private var _cachedMcORoot:DisplayObjectContainer = null;
        private var _cachedMcOUi:DisplayObjectContainer = null;
        private var _lastOptRefFrame:int = -999;
        private var _voiceBadgeSeenGen:int = 0;
        private var _voiceUiMap:Dictionary = new Dictionary(false);
        private var _voiceRevSeen:int = -1;
        private var _voiceEnabled:Boolean = false;
        private var _voiceRunning:Boolean = false;
        private var _voiceMuted:Boolean = false;
        private var _voiceDeafened:Boolean = false;
        private var _voiceLoopback:Boolean = false;
        private var _voiceNoiseSuppress:Boolean = true;
        private var _voiceBoost:int = 100;
        private var _voiceVolume:int = 100;
        private var _voiceMicIdx:int = 0;
        private var _voiceMicLevel:int = 0;
        private var _voiceSelfSpeaking:Boolean = false;
        private var _voiceStatus:String = "Disconnected";
        private var _voiceCell:String = "";
        private var _voiceMics:Array = [];
        private var _voicePeers:Array = [];
        private var _voicePeersMap:Object = {};
        private var _voiceSpeakMap:Object = {};
        private var _voiceMutedMap:Object = {};
        private var _voiceDeafMap:Object = {};
        private var _voiceLocalCmdAt:int = 0;
        private var _voiceCmdSeq:int = 0;
        private var _voiceCmdQueue:Array = [];
        private var _voiceDragTarget:Object = null;
        private var _voiceDragStage:Stage = null;
        private var _voiceBadges:Dictionary = new Dictionary(true);
        private var _voiceBadgeList:Array = [];
        private var _voiceAnimPhase:int = 0;

        // --- Enhanced Overhead Player HP Bar (thin vibrant bar when AQW Player HP Bar [V] is on) ---
        private static const OVERHEAD_HP_NAME:String = "__grimCodexOverheadHp";
        private static const OVERHEAD_HP_LAYER_NAME:String = "__grimCodexHpLayer";
        private static const OVERHEAD_HP_W:Number = 76;
        private static const OVERHEAD_HP_H:Number = 2.5;
        private var _hpOverlays:Dictionary = new Dictionary(true);
        private var _hpOverlayList:Array = [];
        private var _hpLayer:Sprite = null;
        private var _hpTmpPt:Point = new Point();
        private var _hpSeenGen:int = 0;
        private var _hpLayerGen:int = -1;
        private var _hpCharsX:Number;
        private var _hpCharsY:Number;
        private var _hpCharsScaleX:Number;
        private var _hpCharsScaleY:Number;
        private var _hpPhaseSeq:int = 0;

        // --- Boss Combat Notification System (Tapered Ribbon Banners replacing plain mcUpdates yellow text) ---
        private static const BOSS_NOTIF_LAYER_NAME:String = "__grimCodexBossNotifLayer";
        private static const BOSS_NOTIF_W:Number = 415;
        private static const BOSS_NOTIF_MTX:Matrix = new Matrix();
        private var _bossHookedSfc:Object = null;
        private var _bossHookedUpdates:DisplayObjectContainer = null;
        private var _bossBannerLayer:Sprite = null;
        private var _bossNotifActive:Array = [];
        private var _bossRegistry:Object = {};
        private var _bossSuppressedMsgs:Object = {};
        private var _bossSuppressUntil:int = 0;
        private var _bossLastRoom:int = -1;
        private var _bossAnchorX:Number = NaN;
        private var _bossAnchorY:Number = NaN;
        private var _bossAnchorUpdatesRef:Object = null;
        private var _bossHealInverted:Boolean = false;

        // --- Dynamic Random-Map + Last-Outfit Login Screen Scene (Zero-Leak, Seamless) ---
        private static const LOGIN_SCENE_SO:String = "grimcodex_login_scene";
        private static const LOGIN_SCENE_NAME:String = "__grimCodexLoginScene";
        private static const LOGIN_DEFAULT_MAPS:Array = [
            "town-Yulgar.swf",
            "town-citadel.swf",
            "town-willowcreek.swf",
            "town-Frostvale.swf"
        ];
        private var _loginScene:Sprite = null;
        private var _loginTitleHost:DisplayObjectContainer = null;
        private var _loginMapHolder:Sprite = null;
        private var _loginCharHolder:Sprite = null;
        private var _loginMapLoader:Loader = null;
        private var _loginMapBitmapData:BitmapData = null;
        private var _loginMapDoneFn:Function = null;
        private var _loginMapErrFn:Function = null;
        private var _loginLoaders:Array = [];
        private var _loginMapDomain:ApplicationDomain = null;
        private var _loginAssetDomain:ApplicationDomain = null;
        private var _loginWorldShim:MovieClip = null;
        private var _loginAvMC:MovieClip = null;
        private var _loginWantHelm:Boolean = true;
        private var _loginWantCape:Boolean = true;
        private var _loginWantGround:Boolean = true;
        private var _loginGen:int = 0;
        private var _loginMapReady:Boolean = false;
        private var _loginShownUser:String = "";
        private var _loginTypedUser:String = "";
        private var _loginSessionBgSlot:int = -1;
        private var _loginSettleFrames:int = 0;
        private var _lastSavedOutfitSig:String = "";
        private var _lastSavedMapFile:String = "";

        // --- Enhanced /who Area User List (OFrameMC userListA: Live HP + Tonic/Elixir Icons & Hover Tooltip) ---
        private static const WHO_LEFT_TRIM:int = 22;
        private static const WHO_EXTRA_W:int = 94;
        private static const WHO_HP_COL_X:int = 268;
        private static const WHO_HP_COL_W:int = 44;
        private static const WHO_POT_COL_X:int = 318;
        private static const WHO_ICON_W:int = 17;
        private static const WHO_ICON_H:int = 16;
        private static const WHO_ICON_PITCH:int = 19;
        private static const WHO_MAX_ICONS:int = 3;
        private static const WHO_HDR_HP_NAME:String = "__grimWhoHdrHp";
        private static const WHO_HDR_POT_NAME:String = "__grimWhoHdrPot";
        private static const WHO_ROW_HP_NAME:String = "__grimWhoRowHp";
        private static const WHO_ROW_POT_NAME:String = "__grimWhoRowPot";
        private static const WHO_TONIC_SHORT_NAMES:Object = {
            "fate": true, "sage": true, "might": true, "body": true,
            "fortitude": true, "finesse": true, "brilliance": true, "cunning": true,
            "insight": true, "mastery": true, "foresight": true, "karma": true,
            "judgment": true, "brave": true, "brawn": true, "bright": true,
            "brute": true, "chance": true, "courage": true, "fortune": true,
            "mind": true, "power": true, "skill": true, "wise": true
        };
        private var _whoFrame:MovieClip = null;
        private var _whoExpanded:Boolean = false;
        private var _whoActiveCnt:MovieClip = null;
        private var _whoOrig:Object = null;
        private var _whoRowStates:Array = [];
        private var _whoSlotData:Dictionary = new Dictionary(false);
        private var _whoHoverSlot:Sprite = null;
        private var _whoLastHoverTip:String = "";
        private var _whoLastSyncFrame:int = -999;
        private var _whoLastRoom:int = -1;
        private var _whoLastRosterSig:String = "";
        private var _whoDirty:Boolean = false;
        private var _whoInUpdate:Boolean = false;

        // --- Adaptive Party-Style Area Stats HUD (toggled by "Codex Stats" in /who) ---
        private static const WHO_BTN_STATS_NAME:String = "__grimWhoBtnStats";
        private static const WHO_BTN_STATS_W:int = 80;
        private static const ASTAT_CARD_W:int = 128;
        private static const ASTAT_CARD_H:int = 59;
        private static const ASTAT_CARD_GAP:int = 3;
        private static const ASTAT_BAR_H:int = 12;
        private static const ASTAT_MAX_ROWS_PER_COL:int = 6;
        private static const ASTAT_SCALE:Number = 0.85;
        private static const ASTAT_MAX_CARDS:int = 20;
        private var _whoStatsBtn:Sprite = null;
        private var _whoStatsBtnTf:TextField = null;
        private var _areaStatsOpen:Boolean = false;
        private var _areaStatsLayer:Sprite = null;
        private var _areaStatsBg:Shape = null;
        private var _areaStatsHeader:Sprite = null;
        private var _areaStatsTitleTf:TextField = null;
        private var _areaStatsCloseBtn:Sprite = null;
        private var _areaStatsCardsHolder:Sprite = null;
        private var _areaStatsCards:Array = [];
        private var _areaStatsCardTarget:Dictionary = new Dictionary(false);
        private var _areaStatsX:Number = 12;
        private var _areaStatsY:Number = 118;
        private var _areaStatsLastW:Number = -1;
        private var _areaStatsLastH:Number = -1;
        private var _areaStatsLastCount:int = -1;
        private var _areaStatsDragOffX:Number = 0;
        private var _areaStatsDragOffY:Number = 0;
        private var _areaStatsDragStage:Stage = null;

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
                if (so != null && so.data != null) {
                    if ("enabled" in so.data) _enabled = Boolean(so.data.enabled);
                    if ("modHpBar" in so.data) _optHpBarEnabled = Boolean(so.data.modHpBar);
                    if ("modBossNotif" in so.data) _optBossNotifEnabled = Boolean(so.data.modBossNotif);
                    if ("modFocusIcon" in so.data) _optFocusIconEnabled = Boolean(so.data.modFocusIcon);
                    if ("modShopOwned" in so.data) _optShopOwnedEnabled = Boolean(so.data.modShopOwned);
                    if ("modKeepWindow" in so.data) _optKeepWindowEnabled = Boolean(so.data.modKeepWindow);
                    if ("modDeathIface" in so.data) _optDeathIfaceEnabled = Boolean(so.data.modDeathIface);
                }
            } catch (e:*) {}
            syncDeathOverlayToEngine();
        }

        private function syncDeathOverlayToEngine():void {
            try {
                if (ExternalInterface.available) {
                    ExternalInterface.call("codexDeathOverlay", _optDeathIfaceEnabled ? "1" : "0");
                }
            } catch (e:*) {}
        }

        private function saveLocalPref():void {
            try {
                var so:SharedObject = SharedObject.getLocal("grimcodex_outfit_preview");
                if (so != null && so.data != null) {
                    so.data.enabled = _enabled;
                    so.data.modHpBar = _optHpBarEnabled;
                    so.data.modBossNotif = _optBossNotifEnabled;
                    so.data.modFocusIcon = _optFocusIconEnabled;
                    so.data.modShopOwned = _optShopOwnedEnabled;
                    so.data.modKeepWindow = _optKeepWindowEnabled;
                    so.data.modDeathIface = _optDeathIfaceEnabled;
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
                _store["__grimCodexVoiceCmdRev"] = 0;
                _store["__grimCodexVoiceCmdQ"] = "";
                _store["__grimCodexVoiceUiOpen"] = "0";
                _voiceCmdSeq = 0;
                _voiceCmdQueue.length = 0;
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
            syncDeathOverlayToEngine();
            if (!hasEventListener(Event.ENTER_FRAME)) {
                addEventListener(Event.ENTER_FRAME, onEnterFrame, false, 0, false);
            }
            if (stage != null && _focusExitStage != stage) {
                try {
                    if (_focusExitStage != null) {
                        _focusExitStage.removeEventListener(Event.EXIT_FRAME, onFocusExitFrame);
                        cancelLateRender();
                    }
                } catch (e0:*) {}
                _focusExitStage = stage;
                stage.addEventListener(Event.EXIT_FRAME, onFocusExitFrame, false, -100, false);
            }
            // Immediate 0-frame attach to Login screen if already active
            tickLoginScene();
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
                            cleanupAllVoiceOptions();
                            cleanupAllVoiceBadges();
                            cleanupAllHpOverlays();
                            cleanupAllBossNotifs();
                            cleanupAllShopOwnedBadges();
                            cleanupWhoUserList();
                            cleanupAreaStatsOverlay();
                            resetKeepWindowState(true);
                            disposeLoginScene();
                            _cachedMcORoot = null;
                            _cachedMcOUi = null;
                            _scanShopFrames.length = 0;
                            _questScanRoots.length = 0;
                            if (_focusExitStage != null) {
                                try {
                                    _focusExitStage.removeEventListener(Event.EXIT_FRAME, onFocusExitFrame);
                                    cancelLateRender();
                                } catch (eStg:*) {}
                                _focusExitStage = null;
                            }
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
            var periodicHookSync:Boolean = ((_frameCounter % 30) == 0);
            if (periodicHookSync || _hookedPopup == null || _hookedPopup.stage == null) {
                ensurePopupHook();
            }
            if (periodicHookSync || _whoFrame == null || _whoFrame.stage == null) {
                ensureWhoHook();
            }
            if (_optBossNotifEnabled && (periodicHookSync || _bossHookedUpdates == null || _bossHookedUpdates.stage == null || _bossHookedSfc == null)) {
                ensureBossNotifHook();
            } else if (!_optBossNotifEnabled && (_bossHookedSfc != null || _bossHookedUpdates != null || _bossNotifActive.length > 0)) {
                ensureBossNotifHook();
            }

            // Voice live sync + overhead speaker badges (every 4 frames when active/open, ~1s when completely idle)
            var voicePollActive:Boolean = (_voiceEnabled || _voiceRunning || _voiceBadgeList.length > 0 || _optFrameList.length > 0);
            if (voicePollActive ? ((_frameCounter & 3) == 0) : ((_frameCounter % 24) == 0)) {
                pollVoiceStoreFromCs();
                if ((_voiceEnabled && _voiceRunning) || _voiceBadgeList.length > 0) {
                    updateOverheadVoiceBadges();
                }
            }

            // Keep Window UI (O(1) lightweight state tracker; zero idle cost when disabled or nothing tracked)
            if (_optKeepWindowEnabled) {
                tickKeepWindowUI();
            }
        }

        private function ensurePopupHook():void {
            if (_gameRoot == null) return;
            try {
                var ui:Object = _gameRoot.ui;
                var uiDoc:DisplayObjectContainer = ui as DisplayObjectContainer;
                if (uiDoc != _hookedUi) {
                    if (_hookedUi != null) {
                        try {
                            _hookedUi.removeEventListener(Event.ADDED, onUiTreeMutated);
                            _hookedUi.removeEventListener(Event.REMOVED, onUiTreeMutated);
                        } catch (eU0:*) {}
                    }
                    _hookedUi = uiDoc;
                    if (_hookedUi != null) {
                        _hookedUi.addEventListener(Event.ADDED, onUiTreeMutated, false, 0, false);
                        _hookedUi.addEventListener(Event.REMOVED, onUiTreeMutated, false, 0, false);
                        _uiDirty = true;
                    }
                }
                var popup:DisplayObjectContainer = (ui != null) ? (ui.mcPopup as DisplayObjectContainer) : null;
                if (popup == _hookedPopup) return;
                if (_hookedPopup != null) {
                    try {
                        _hookedPopup.removeEventListener(Event.ADDED, onPopupTreeMutated);
                        _hookedPopup.removeEventListener(Event.REMOVED, onPopupTreeMutated);
                    } catch (eP0:*) {}
                    _hookedPopup = null;
                }
                if (popup != null) {
                    _hookedPopup = popup;
                    popup.addEventListener(Event.ADDED, onPopupTreeMutated, false, 0, false);
                    popup.addEventListener(Event.REMOVED, onPopupTreeMutated, false, 0, false);
                    _popupDirty = true;
                    _uiDirty = true;
                }
            } catch (e:*) {}
        }

        private function cleanupPopupHook():void {
            cleanupKeepWindowHooks();
            if (_hookedPopup != null) {
                try {
                    _hookedPopup.removeEventListener(Event.ADDED, onPopupTreeMutated);
                    _hookedPopup.removeEventListener(Event.REMOVED, onPopupTreeMutated);
                } catch (e:*) {}
                _hookedPopup = null;
            }
            if (_hookedUi != null) {
                try {
                    _hookedUi.removeEventListener(Event.ADDED, onUiTreeMutated);
                    _hookedUi.removeEventListener(Event.REMOVED, onUiTreeMutated);
                } catch (e2:*) {}
                _hookedUi = null;
            }
            _lastUiChildCount = -1;
            _uiDirty = true;
            _cachedMcORoot = null;
            _cachedMcOUi = null;
        }

        private function onUiTreeMutated(e:Event):void {
            var tgt:DisplayObject = e.target as DisplayObject;
            if (tgt == null) return;
            var nm:String = tgt.name;
            if (nm != null && nm.indexOf("__grim") == 0) return;
            var par:DisplayObjectContainer = tgt.parent;
            if (par === _hookedUi || (_hookedPopup != null && par === _hookedPopup)) {
                _uiDirty = true;
                return;
            }
            if (par != null && par.parent === _hookedUi && par.name != "mcInterface" && par.name != "chatF") {
                _uiDirty = true;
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

            if (_inPopupUpdate || _popupDirty) {
                _optDirty = true;
                return;
            }
            if (tgt != null && isInsidePreviewSubtree(tgt)) return;

            _popupDirty = true;
            _uiDirty = true;
            _optDirty = true;
            _stageMutatedSinceExit = true;
            try {
                var stg:Stage = getActiveStage();
                requestLateRender(stg);
            } catch (eInv:*) {}
        }

        private var _lateRenderStage:Stage;

        private function cancelLateRender():void {
            if (_lateRenderStage == null) return;
            _lateRenderStage.removeEventListener(Event.RENDER, onStageRender);
            _lateRenderStage = null;
        }

        private function requestLateRender(stg:Stage):void {
            if (stg == null || stg == _lateRenderStage) return;
            cancelLateRender();
            _lateRenderStage = stg;
            stg.addEventListener(Event.RENDER, onStageRender, false, -100, false);
            stg.invalidate();
        }

        private function onStageRender(e:Event):void {
            cancelLateRender();
            if (_gameRoot == null || _inPopupUpdate) return;
            var exitAlreadyRan:Boolean = (_exitPassFrame == _frameCounter);
            if (exitAlreadyRan && !_stageMutatedSinceExit && !_popupDirty && !_optDirty && !_whoDirty) {
                return;
            }
            if (!exitAlreadyRan) {
                tickLoginScene();
            }
            if (!exitAlreadyRan || _optDirty) {
                checkOptionsPreRender();
            }
            if (!exitAlreadyRan || _whoDirty) {
                tickWhoUserList();
            }
            if (_popupDirty) {
                updatePopupsBeforeRender();
            } else if (!exitAlreadyRan && (_invFrameList.length > 0 || _scanListFrames.length > 0)) {
                _inPopupUpdate = true;
                try {
                    for (var k:int = 0; k < _invFrameList.length; k++) {
                        updateInvState(_invFrameList[k]);
                    }
                    syncAllListConsumableIcons();
                    syncAllShopOwnedBadges();
                } finally {
                    _inPopupUpdate = false;
                }
            }
            if (_uiDirty || _popupDirty || _questScanRoots.length > 0 || _questOwnedActiveRows.length > 0 || _questReqActiveCores.length > 0) {
                syncAllQuestOwnedBadges();
            }
            _stageMutatedSinceExit = false;
        }

        private function updatePopupsBeforeRender():void {
            if (_gameRoot == null || _inPopupUpdate) return;
            _inPopupUpdate = true;
            try {
                if (_hookedPopup == null || _hookedPopup.stage == null) ensurePopupHook();
                if (_whoFrame == null || _whoFrame.stage == null) ensureWhoHook();
                if (_optBossNotifEnabled && (_bossHookedUpdates == null || _bossHookedUpdates.stage == null || _bossHookedSfc == null)) ensureBossNotifHook();

                var popup:DisplayObjectContainer = _hookedPopup;
                var popupChildren:int = (popup != null) ? popup.numChildren : 0;

                // Zero-allocation battle fast path when no popup is open and nothing is tracked
                if (popupChildren == 0 && !_popupDirty && _panelList.length == 0 && _invFrameList.length == 0 && _bankFrameList.length == 0 && _optFrameList.length == 0) {
                    _lastPopupChildCount = 0;
                    _scanListFrames.length = 0;
                    _scanShopFrames.length = 0;
                    if (_shopOwnedActiveRows.length > 0) cleanupAllShopOwnedBadges();
                    if (_deathSuppressedCount > 0) clearDeathSuppressedCache();
                    if (_kbStage != null) cleanupKbNavHooks();
                    return;
                }

                // Scan mcPopup immediately whenever ANY descendant is added/removed (0-frame seamless!)
                // or on periodic 45-frame safety sync while a popup is open
                var didScanPopup:Boolean = _popupDirty || (popupChildren != _lastPopupChildCount) || ((_frameCounter % 45) == 0);
                _popupDirty = false;

                if (didScanPopup) {
                    _lastPopupChildCount = popupChildren;
                    _foundPanels.length = 0;
                    _foundInvFrames.length = 0;
                    _foundBankFrames.length = 0;
                    _foundOptFrames.length = 0;
                    _scanListFrames.length = 0;
                    _scanShopFrames.length = 0;
                    if (popupChildren > 0 && popup != null) {
                        try {
                            scanPopupTree(popup, 0);
                            if (_optDeathIfaceEnabled) {
                                stripDeathScreenAds(popup);
                            }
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

                // Keep Codex Options tab layout & active visibility synced
                for (var ok:int = 0; ok < _optFrameList.length; ok++) {
                    updateOptVoiceState(_optFrameList[ok]);
                }

                // Update Potion/Elixir/Tonic/Scroll icons on visible pooled rows (at most ~12-16 rows, O(1) steady-state)
                syncAllListConsumableIcons();

                // Update compact owned indicators on Shop (Buy tab) & Merge Shop rows
                syncAllShopOwnedBadges();

                // Update compact owned indicators on Quest reward/item cards
                syncAllQuestOwnedBadges();

                // Attach/detach safe Arrow & Space keyboard nav hooks only while a list frame is open
                syncKbNavHooks();

                // Apply pending Keep Window UI snapshot immediately after reopen (0-frame scroll/filter restore)
                if (_optKeepWindowEnabled && _kwPendingApply != null) {
                    applyPendingKeepWindowRestore();
                }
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

        private function isDeathPopupActive(popup:DisplayObjectContainer):Boolean {
            if (popup == null || !popup.visible) return false;
            try {
                if (popup is MovieClip) {
                    var lbl:String = MovieClip(popup).currentLabel;
                    if (lbl != null) {
                        var lowLbl:String = lbl.toLowerCase();
                        if (lowLbl.indexOf("dead") >= 0 || lowLbl.indexOf("death") >= 0 || lowLbl.indexOf("respawn") >= 0) {
                            return true;
                        }
                    }
                }
                if (popup.getChildByName("btnRespawn") != null || popup.getChildByName("mcDeath") != null) {
                    return true;
                }
                if (_gameRoot != null && _gameRoot.world != null && _gameRoot.world.myAvatar != null &&
                    _gameRoot.world.myAvatar.dataLeaf != null && int(_gameRoot.world.myAvatar.dataLeaf.intState) == 0) {
                    return hasDeathIndicator(popup, 0);
                }
            } catch (e:*) {}
            return false;
        }

        private function hasDeathIndicator(node:DisplayObject, depth:int):Boolean {
            if (node == null || depth > 4) return false;
            var nm:String = (node.name != null) ? node.name.toLowerCase() : "";
            if (nm.indexOf("respawn") >= 0 || nm.indexOf("death") >= 0) return true;
            if (node is TextField) {
                var txt:String = TextField(node).text;
                if (txt != null) {
                    var lowTxt:String = txt.toLowerCase();
                    if (lowTxt.indexOf("you died") >= 0 || lowTxt.indexOf("you are dead") >= 0 || lowTxt.indexOf("respawn") >= 0) {
                        return true;
                    }
                }
            }
            if (node is DisplayObjectContainer) {
                var c:DisplayObjectContainer = node as DisplayObjectContainer;
                var n:int = c.numChildren;
                for (var i:int = 0; i < n; i++) {
                    if (hasDeathIndicator(c.getChildAt(i), depth + 1)) return true;
                }
            }
            return false;
        }

        private function isProtectedDeathNode(node:DisplayObject):Boolean {
            if (node == null) return false;
            var nm:String = (node.name != null) ? node.name.toLowerCase() : "";
            if (nm.indexOf("respawn") >= 0 || nm.indexOf("revive") >= 0 || nm.indexOf("close") >= 0 || nm.indexOf("exit") >= 0 || nm == "btnok") {
                return true;
            }
            if (node is TextField) {
                var txt:String = TextField(node).text;
                if (txt != null) {
                    var low:String = txt.toLowerCase();
                    if (low.indexOf("respawn") >= 0 || low.indexOf("you died") >= 0 || low.indexOf("you are dead") >= 0) {
                        return true;
                    }
                }
            }
            return false;
        }

        private function isDeathAdName(nm:String):Boolean {
            if (nm == null || nm.length == 0) return false;
            var low:String = nm.toLowerCase();
            return low == "ad" || low == "mcad" || low == "btnad" ||
                low == "promo" || low == "mcpromo" || low == "btnpromo" ||
                low == "banner" || low == "mcbanner" ||
                low.indexOf("heromart") >= 0 || low.indexOf("deathad") >= 0 ||
                low.indexOf("upgrade") >= 0;
        }

        private function clearDeathSuppressedCache():void {
            _deathSuppressedMap = new Dictionary(true);
            _deathSuppressedCount = 0;
        }

        private function restoreDeathScreenAds():void {
            if (_deathSuppressedCount == 0) return;
            try {
                for (var k:* in _deathSuppressedMap) {
                    var node:DisplayObject = k as DisplayObject;
                    var prev:Object = _deathSuppressedMap[k];
                    if (node == null || prev == null) continue;
                    try {
                        node.visible = Boolean(prev.visible);
                        node.alpha = Number(prev.alpha);
                        if (node is InteractiveObject && ("mouseEnabled" in prev)) {
                            InteractiveObject(node).mouseEnabled = Boolean(prev.mouseEnabled);
                        }
                        if (node is DisplayObjectContainer && ("mouseChildren" in prev)) {
                            DisplayObjectContainer(node).mouseChildren = Boolean(prev.mouseChildren);
                        }
                        if (node is Sprite && ("buttonMode" in prev)) {
                            Sprite(node).buttonMode = Boolean(prev.buttonMode);
                            Sprite(node).useHandCursor = Boolean(prev.useHandCursor);
                        }
                    } catch (eNode:*) {}
                }
            } catch (eAll:*) {}
            clearDeathSuppressedCache();
        }

        private function suppressDeathAdNode(node:DisplayObject):void {
            if (node == null || isProtectedDeathNode(node)) return;
            if (_deathSuppressedMap[node] == null) {
                var prev:Object = {
                    visible: node.visible,
                    alpha: node.alpha
                };
                if (node is InteractiveObject) {
                    prev.mouseEnabled = InteractiveObject(node).mouseEnabled;
                }
                if (node is DisplayObjectContainer) {
                    prev.mouseChildren = DisplayObjectContainer(node).mouseChildren;
                }
                if (node is Sprite) {
                    prev.buttonMode = Sprite(node).buttonMode;
                    prev.useHandCursor = Sprite(node).useHandCursor;
                }
                _deathSuppressedMap[node] = prev;
                _deathSuppressedCount++;
            }
            node.visible = false;
            node.alpha = 0;
            if (node is InteractiveObject) {
                InteractiveObject(node).mouseEnabled = false;
            }
            if (node is DisplayObjectContainer) {
                DisplayObjectContainer(node).mouseChildren = false;
            }
            if (node is Sprite) {
                Sprite(node).buttonMode = false;
                Sprite(node).useHandCursor = false;
            }
        }

        private function stripDeathAdsWalk(node:DisplayObject, rootPopup:DisplayObjectContainer, depth:int):void {
            if (node == null || depth > 5 || isInsidePreviewSubtree(node)) return;
            if (node != rootPopup && isProtectedDeathNode(node)) return;

            if (node != rootPopup) {
                if (node is Loader) {
                    suppressDeathAdNode(node);
                    var p:DisplayObjectContainer = node.parent;
                    if (p != null && p != rootPopup && !hasDeathIndicator(p, 0)) {
                        suppressDeathAdNode(p);
                    }
                    return;
                }
                if (isDeathAdName(node.name)) {
                    suppressDeathAdNode(node);
                    return;
                }
            }

            if (node is DisplayObjectContainer) {
                var c:DisplayObjectContainer = node as DisplayObjectContainer;
                var n:int = c.numChildren;
                for (var i:int = 0; i < n; i++) {
                    stripDeathAdsWalk(c.getChildAt(i), rootPopup, depth + 1);
                }
            }
        }

        private function stripDeathScreenAds(popup:DisplayObjectContainer):void {
            if (isDeathPopupActive(popup)) {
                stripDeathAdsWalk(popup, popup, 0);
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
                    _scanShopFrames.push(child);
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
                lastCompactTextLen: -1,
                origInfoHeight: 0,
                favBtn: null,
                bankCachedSig: "",
                bankCachedItem: null,
                lastRawInfoText: null,
                lastWantCoin: false,
                lastWantUpg: false,
                lastBSel: null,
                lastISel: null,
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
                    st.lastRawInfoText = null;
                    st.lastBSel = null;
                    st.lastISel = null;
                    return null;
                }
                var bankLayout:Object = panel.parent;
                if (bankLayout == null) return null;

                // Extract raw text once and short-circuit on steady frames (0 split/concat/scan allocations)
                var infoTxt:String = "";
                try {
                    if (panel["tInfo"] != null) infoTxt = String(panel["tInfo"].text);
                } catch (eT:*) {}

                var iSel:Object = ("iSel" in bankLayout) ? bankLayout.iSel : null;
                var bSel:Object = ("bSel" in bankLayout) ? bankLayout.bSel : null;
                var wantCoin:Boolean = false;
                var wantUpg:Boolean = false;
                try { wantCoin = Boolean(panel["mcCoin"] && panel["mcCoin"].visible); } catch (eC1:*) {}
                try { wantUpg = Boolean(panel["mcUpgrade"] && panel["mcUpgrade"].visible); } catch (eC2:*) {}

                if (st.lastRawInfoText === infoTxt
                    && st.lastWantCoin === wantCoin
                    && st.lastWantUpg === wantUpg
                    && st.lastBSel === bSel
                    && st.lastISel === iSel) {
                    return st.bankCachedItem;
                }

                st.lastRawInfoText = infoTxt;
                st.lastWantCoin = wantCoin;
                st.lastWantUpg = wantUpg;
                st.lastBSel = bSel;
                st.lastISel = iSel;

                var lines:Array = infoTxt.split("\r");
                var firstLine:String = (lines.length > 0) ? String(lines[0]) : "";
                if (firstLine.indexOf("\n") >= 0) {
                    lines = firstLine.split("\n");
                    firstLine = String(lines[0]);
                }
                var secondLine:String = (lines.length > 1) ? String(lines[1]) : "";

                // Fast-path: legacy LPFLayoutBank.iSel / bSel if populated
                if (bSel != null && bSel.sName != null && String(bSel.sName) == firstLine) {
                    st.bankCachedItem = bSel;
                    return bSel;
                }
                if (iSel != null && iSel.sName != null && String(iSel.sName) == firstLine) {
                    st.bankCachedItem = iSel;
                    return iSel;
                }

                if (firstLine.length == 0) {
                    st.bankCachedItem = null;
                    return null;
                }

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
                if (btn.visible != showBankBtn) btn.visible = showBankBtn;
                if (!showBankBtn) return;

                var bankFav:DisplayObject = st.favBtn as DisplayObject;
                if (bankFav == null || bankFav.parent != bpParent) {
                    bankFav = findChildByClassSubstr(bpParent, "FavButton");
                    st.favBtn = bankFav;
                }
                var targetBx:int;
                var targetBy:int;
                if (bankFav != null) {
                    targetBx = Math.round(bankFav.x);
                    targetBy = Math.round(bankFav.y - DEFAULT_PITCH);
                } else {
                    targetBx = Math.round(panel.x + st.boxW - BTN_SIZE - 6);
                    targetBy = Math.round(panel.y + st.boxH - BTN_SIZE - 6 - DEFAULT_PITCH);
                }
                if (btn.x != targetBx) btn.x = targetBx;
                if (btn.y != targetBy) btn.y = targetBy;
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
                    st.lastCompactTextLen = -1;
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
                // O(1) steady-state fast path: skip ti.text allocation, measureBox & ti.textHeight layout every frame
                if (st.compactActive && st.lastCompactItem === item && ti.length == st.lastCompactTextLen) {
                    return;
                }

                var needsUpdate:Boolean = (!st.compactActive) || (st.lastCompactItem !== item);
                if (!needsUpdate) {
                    var descSample:String = ("sDesc" in item && item.sDesc != null) ? String(item.sDesc) : "";
                    if (descSample.length >= 12) {
                        var probe:String = descSample.substring(0, 12);
                        if (ti.text.indexOf(probe) >= 0) needsUpdate = true;
                    } else if (ti.length > 90 && descSample.length > 0) {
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
                st.lastCompactTextLen = ti.length;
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

        private function resolveNativePetScale():Number {
            try {
                if (_gameRoot != null && _gameRoot.world != null) {
                    var world:Object = _gameRoot.world;
                    var myAv:Object = world.myAvatar;
                    if (myAv != null && myAv.petMC != null && myAv.pMC != null) {
                        var avSy:Number = Math.abs(Number(myAv.pMC.scaleY));
                        var petSy:Number = Math.abs(Number(myAv.petMC.scaleY));
                        if (avSy > 0.01 && petSy > 0.01) {
                            var rel:Number = petSy / avSy;
                            var petChar:Object = ("mcChar" in myAv.petMC) ? myAv.petMC.mcChar : null;
                            if (petChar != null && Math.abs(Number(petChar.scaleY)) > 0.01) {
                                rel *= Math.abs(Number(petChar.scaleY));
                            }
                            if (rel > 0.05 && rel < 4.0) return rel;
                        }
                    }
                    var petMcCls:Class = null;
                    try { petMcCls = world.getClass("PetMC") as Class; } catch (eC:*) {}
                    if (petMcCls != null) {
                        var tmpPet:MovieClip = new petMcCls() as MovieClip;
                        if (tmpPet != null) {
                            var sc:Number = Math.abs(Number(tmpPet.scaleY));
                            if (sc <= 0.01) sc = 1.0;
                            if ("mcChar" in tmpPet && tmpPet["mcChar"] != null && Math.abs(Number(tmpPet["mcChar"].scaleY)) > 0.01) {
                                sc *= Math.abs(Number(tmpPet["mcChar"].scaleY));
                            }
                            if (sc > 0.05 && sc < 4.0) return sc;
                        }
                    }
                }
            } catch (e:*) {}
            return 1.0;
        }

        private function attachPetDisplay(st:Object, disp:DisplayObject, gen:int):void {
            if (st.buildGen != gen || st.petHolder == null) return;
            try {
                while (st.petHolder.numChildren > 0) {
                    st.petHolder.removeChildAt(0);
                }
                disp.filters = [PREVIEW_GLOW];
                st.petHolder.addChild(disp);

                // Exact native PetMC:AvatarMC scale ratio & native ground/hover pivot (0, 0)
                var sc:Number = resolveNativePetScale();
                disp.scaleX = sc;
                disp.scaleY = sc;
                disp.x = -20;
                disp.y = 0;

                layoutPreviewAvatar(st);
            } catch (e:*) {}
        }

        private function maintainPreviewAvatar(st:Object):void {
            var avMC:MovieClip = st.avMC as MovieClip;
            if (avMC == null) return;
            if (st.settleFrames > 0) {
                applyPreviewVisibility(st);
                st.settleFrames--;
                if (st.settleFrames == 0) {
                    layoutPreviewAvatar(st);
                }
            } else if ((_frameCounter % 15) == 0) {
                applyPreviewVisibility(st);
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
                    scale = 1.24;
                    anchorX = bw * 0.62;
                    anchorY = bh - 18;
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
                    scale = 1.16;
                    anchorX = bw * 0.62;
                    anchorY = bh - 14;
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

            // When previewing a large pet (e.g. giant battle pets), zoom out the entire holder
            // proportionally so both avatar and pet keep their exact 1:1 native ratio and fit in frame.
            if (st.isPreviewingPet && st.petHolder != null && st.petHolder.numChildren > 0) {
                try {
                    var pb:Rectangle = st.petHolder.getBounds(holder);
                    if (pb != null && pb.width > 1 && pb.height > 1) {
                        var topPad:Number = st.isBank ? 10 : 8;
                        var availH:Number = anchorY - topPad;
                        var maxTop:Number = Math.max(120, -pb.top);
                        if (maxTop * scale > availH && availH > 40) {
                            scale = availH / maxTop;
                        }
                        var leftEdge:Number = Math.min(-24, pb.left);
                        var rightEdge:Number = Math.max(40, pb.right);
                        var spanW:Number = rightEdge - leftEdge;
                        var availW:Number = bw - (st.isBank ? 20 : 34);
                        if (spanW * scale > availW && availW > 80) {
                            scale = Math.min(scale, availW / spanW);
                        }
                        if (scale < 0.68) scale = 0.68;
                        // Keep pet's left edge inside the box while centering the pair nicely
                        var desiredAnchorX:Number = (bw - (st.isBank ? 0 : 18)) * 0.5 - ((leftEdge + rightEdge) * 0.5) * scale;
                        var minAnchorX:Number = -leftEdge * scale + 8;
                        var maxAnchorX:Number = bw - rightEdge * scale - (st.isBank ? 8 : 26);
                        if (minAnchorX <= maxAnchorX) {
                            anchorX = Math.max(minAnchorX, Math.min(maxAnchorX, desiredAnchorX));
                        } else {
                            anchorX = bw * 0.64;
                        }
                    }
                } catch (eFit:*) {}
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
                var bankArr:Array = (world.bankinfo != null && world.bankinfo.BankArray is Array)
                    ? (world.bankinfo.BankArray as Array)
                    : ((myAv != null && myAv.bank is Array) ? (myAv.bank as Array) : null);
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
            var hasNonBank:Boolean = false;
            for (var m0:int = 0; m0 < _scanListFrames.length; m0++) {
                if (_bankFrames[_scanListFrames[m0]] == null) {
                    hasNonBank = true;
                    break;
                }
            }
            if (!hasNonBank) return;
            refreshConsumableMapIfNeeded();
            if (_consumableNames.length == 0) return;
            for (var m:int = 0; m < _scanListFrames.length; m++) {
                var f:DisplayObjectContainer = _scanListFrames[m] as DisplayObjectContainer;
                if (f != null && _bankFrames[f] == null) {
                    updateListFrameConsumableIcons(f);
                }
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
            var sr:Rectangle = container.scrollRect;
            var hasSr:Boolean = (sr != null && sr.height > 40);
            var minY:Number = hasSr ? (sr.y - 48) : 0;
            var maxY:Number = hasSr ? (sr.y + sr.height + 48) : 0;
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = container.getChildAt(i);
                if (c == null || !c.visible || !(c is DisplayObjectContainer)) continue;
                if (hasSr && (c.y > maxY || (c.y + 44) < minY)) continue;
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
        // FEATURE 1B: Compact Owned Indicator Pill on Shop (Buy) & Merge Shop Rows
        // =========================================================================

        private function refreshShopOwnedMapIfNeeded():void {
            // O(1) fast check first; only scan full inv/bank arrays (~5000 items) every ~90 frames unless length/ref changed or dirty
            if (!_shopOwnedDirty && (_frameCounter - _lastShopOwnedFrame) < 90) {
                try {
                    var qw:Object = (_gameRoot != null) ? _gameRoot.world : null;
                    if (qw != null) {
                        var qAv:Object = qw.myAvatar;
                        var qInv:Array = (qAv != null && qAv.items is Array) ? (qAv.items as Array) : null;
                        var qBank:Array = (qw.bankinfo != null && qw.bankinfo.BankArray is Array)
                            ? (qw.bankinfo.BankArray as Array)
                            : ((qAv != null && qAv.bank is Array) ? (qAv.bank as Array) : null);
                        var qInvLen:int = (qInv != null) ? qInv.length : 0;
                        var qBankLen:int = (qBank != null) ? qBank.length : 0;
                        if (qInv === _ownedInvRef && qBank === _ownedBankRef && qInvLen == _ownedInvLen && qBankLen == _ownedBankLen) {
                            return;
                        }
                    } else {
                        return;
                    }
                } catch (eQ:*) { return; }
            }
            _lastShopOwnedFrame = _frameCounter;
            try {
                var world:Object = (_gameRoot != null) ? _gameRoot.world : null;
                if (world == null) return;
                var myAv:Object = world.myAvatar;
                var invArr:Array = (myAv != null && myAv.items is Array) ? (myAv.items as Array) : null;
                var bankArr:Array = (world.bankinfo != null && world.bankinfo.BankArray is Array)
                    ? (world.bankinfo.BankArray as Array)
                    : ((myAv != null && myAv.bank is Array) ? (myAv.bank as Array) : null);

                var invLen:int = (invArr != null) ? invArr.length : 0;
                var bankLen:int = (bankArr != null) ? bankArr.length : 0;
                var invIdSum:int = 0;
                var invQtySum:int = 0;
                var i:int;
                var it:Object;
                var q:int;
                for (i = 0; i < invLen; i++) {
                    it = invArr[i];
                    if (it == null) continue;
                    invIdSum = (invIdSum + int(it.ItemID)) | 0;
                    q = ("iQty" in it && it.iQty != null) ? int(it.iQty) : 1;
                    if (q < 1) q = 1;
                    invQtySum = (invQtySum + q) | 0;
                }

                var bankIdSum:int = 0;
                var bankQtySum:int = 0;
                for (i = 0; i < bankLen; i++) {
                    it = bankArr[i];
                    if (it == null) continue;
                    bankIdSum = (bankIdSum + int(it.ItemID)) | 0;
                    q = ("iQty" in it && it.iQty != null) ? int(it.iQty) : 1;
                    if (q < 1) q = 1;
                    bankQtySum = (bankQtySum + q) | 0;
                }

                if (!_shopOwnedDirty
                    && invArr === _ownedInvRef
                    && bankArr === _ownedBankRef
                    && invLen == _ownedInvLen
                    && bankLen == _ownedBankLen
                    && invIdSum == _ownedInvIdSum
                    && bankIdSum == _ownedBankIdSum
                    && invQtySum == _ownedInvQtySum
                    && bankQtySum == _ownedBankQtySum) {
                    return;
                }

                _shopOwnedDirty = false;
                _ownedInvRef = invArr;
                _ownedBankRef = bankArr;
                _ownedInvLen = invLen;
                _ownedBankLen = bankLen;
                _ownedInvIdSum = invIdSum;
                _ownedBankIdSum = bankIdSum;
                _ownedInvQtySum = invQtySum;
                _ownedBankQtySum = bankQtySum;

                var bagById:Object = {};
                var bankById:Object = {};
                var bagByName:Object = {};
                var bankByName:Object = {};
                var maxStkById:Object = {};
                var maxStkByName:Object = {};
                var itemId:int;
                var stk:int;
                var nm:String;
                for (i = 0; i < invLen; i++) {
                    it = invArr[i];
                    if (it == null) continue;
                    itemId = int(it.ItemID);
                    q = ("iQty" in it && it.iQty != null) ? int(it.iQty) : 1;
                    if (q < 1) q = 1;
                    stk = ("iStk" in it && it.iStk != null) ? int(it.iStk) : 1;
                    if (itemId > 0) {
                        bagById[itemId] = (itemId in bagById ? int(bagById[itemId]) : 0) + q;
                        if (!(itemId in maxStkById) || stk > int(maxStkById[itemId])) maxStkById[itemId] = stk;
                    }
                    if (it.sName != null) {
                        nm = String(it.sName);
                        if (nm.length > 0) {
                            bagByName[nm] = (nm in bagByName ? int(bagByName[nm]) : 0) + q;
                            if (!(nm in maxStkByName) || stk > int(maxStkByName[nm])) maxStkByName[nm] = stk;
                        }
                    }
                }
                for (i = 0; i < bankLen; i++) {
                    it = bankArr[i];
                    if (it == null) continue;
                    itemId = int(it.ItemID);
                    q = ("iQty" in it && it.iQty != null) ? int(it.iQty) : 1;
                    if (q < 1) q = 1;
                    stk = ("iStk" in it && it.iStk != null) ? int(it.iStk) : 1;
                    if (itemId > 0) {
                        bankById[itemId] = (itemId in bankById ? int(bankById[itemId]) : 0) + q;
                        if (!(itemId in maxStkById) || stk > int(maxStkById[itemId])) maxStkById[itemId] = stk;
                    }
                    if (it.sName != null) {
                        nm = String(it.sName);
                        if (nm.length > 0) {
                            bankByName[nm] = (nm in bankByName ? int(bankByName[nm]) : 0) + q;
                            if (!(nm in maxStkByName) || stk > int(maxStkByName[nm])) maxStkByName[nm] = stk;
                        }
                    }
                }

                _ownedBagById = bagById;
                _ownedBankById = bankById;
                _ownedBagByName = bagByName;
                _ownedBankByName = bankByName;
                _ownedMaxStkById = maxStkById;
                _ownedMaxStkByName = maxStkByName;
                _shopOwnedGen++;
            } catch (e:*) {}
        }

        private function isShopFrameSellMode(frame:DisplayObjectContainer):Boolean {
            if (frame == null) return false;
            try {
                if (getQualifiedClassName(frame) == "LPFFrameMergeListAQ") return false;
                if ("sMode" in frame && frame["sMode"] != null) {
                    if (String(frame["sMode"]).toLowerCase() == "sell") return true;
                }
                if (frame.parent != null && "sMode" in frame.parent && frame.parent["sMode"] != null) {
                    if (String(frame.parent["sMode"]).toLowerCase() == "sell") return true;
                }
            } catch (e:*) {}
            return false;
        }

        private function isSellTabRowItem(rowItem:Object):Boolean {
            if (rowItem == null) return false;
            try {
                if (("ShopItemID" in rowItem) && int(rowItem.ShopItemID) > 0) return false;
                if (("CharItemID" in rowItem) && int(rowItem.CharItemID) > 0) return true;
            } catch (e:*) {}
            return false;
        }

        private function stripRowStackSuffix(rawRowText:String):String {
            if (rawRowText == null || rawRowText.length == 0) return "";
            var s:String = rawRowText.replace(/^\s+|\s+$/g, "");
            if (s.length == 0) return "";
            var xIdx:int = s.lastIndexOf(" x");
            if (xIdx > 0 && xIdx + 2 < s.length) {
                var afterX:String = s.substring(xIdx + 2);
                var allDigits:Boolean = true;
                for (var d:int = 0; d < afterX.length; d++) {
                    var ch:int = afterX.charCodeAt(d);
                    if (ch < 48 || ch > 57) {
                        allDigits = false;
                        break;
                    }
                }
                if (allDigits) return s.substring(0, xIdx).replace(/\s+$/g, "");
            }
            return s;
        }

        private function hideShopOwnedBadgeState(bSt:Object):void {
            if (bSt == null) return;
            var badge:Sprite = bSt.badge as Sprite;
            if (badge != null && badge.visible) {
                badge.visible = false;
            }
            var tfName:TextField = bSt.tfName as TextField;
            var origW:Number = Number(bSt.origTfW);
            if (tfName != null && origW > 0 && Math.abs(tfName.width - origW) > 0.5) {
                try { tfName.width = origW; } catch (eW:*) {}
            }
            bSt.lastActive = false;
            bSt.lastBadgeText = "";
        }

        private function removeRowFromActiveOwned(row:DisplayObjectContainer):void {
            var idx:int = _shopOwnedActiveRows.indexOf(row);
            if (idx >= 0) _shopOwnedActiveRows.splice(idx, 1);
        }

        private function cleanupAllShopOwnedBadges():void {
            for (var i:int = _shopOwnedActiveRows.length - 1; i >= 0; i--) {
                var row:DisplayObjectContainer = _shopOwnedActiveRows[i] as DisplayObjectContainer;
                var bSt:Object = (row != null) ? _shopOwnedRowState[row] : null;
                if (bSt != null) {
                    hideShopOwnedBadgeState(bSt);
                    var badge:Sprite = bSt.badge as Sprite;
                    if (badge != null && badge.parent != null) {
                        try { badge.parent.removeChild(badge); } catch (eRm:*) {}
                    }
                    bSt.badge = null;
                    bSt.badgeTf = null;
                    bSt.lastGen = -1;
                }
            }
            _shopOwnedActiveRows.length = 0;
            cleanupAllQuestOwnedBadges();
            if (!_optShopOwnedEnabled || _gameRoot == null || (_store != null && _store["__grimCodexUiOwner"] != this)) {
                _ownedBagById = {};
                _ownedBankById = {};
                _ownedBagByName = {};
                _ownedBankByName = {};
                _ownedMaxStkById = {};
                _ownedMaxStkByName = {};
                _ownedInvRef = null;
                _ownedBankRef = null;
                _ownedInvLen = -1;
                _ownedBankLen = -1;
                _shopOwnedDirty = true;
            }
        }

        private function syncAllShopOwnedBadges():void {
            if (!_optShopOwnedEnabled || _scanShopFrames.length == 0) {
                if (_shopOwnedActiveRows.length > 0) cleanupAllShopOwnedBadges();
                return;
            }
            refreshShopOwnedMapIfNeeded();

            var seenGen:int = ++_shopSeenGen;
            for (var m:int = 0; m < _scanShopFrames.length; m++) {
                var frame:DisplayObjectContainer = _scanShopFrames[m] as DisplayObjectContainer;
                if (frame == null || !frame.visible || frame.stage == null) continue;
                var isMergeFrame:Boolean = (getQualifiedClassName(frame) == "LPFFrameMergeListAQ");
                var isSellFrame:Boolean = isMergeFrame ? false : isShopFrameSellMode(frame);
                scanShopRowsInContainer(frame, isSellFrame, isMergeFrame, seenGen, 0);
            }

            // Prune detached/hidden badges (keep culled off-screen rows' cached badges intact so scrolling back is instant)
            for (var j:int = _shopOwnedActiveRows.length - 1; j >= 0; j--) {
                var aRow:DisplayObjectContainer = _shopOwnedActiveRows[j] as DisplayObjectContainer;
                var aSt:Object = (aRow != null) ? _shopOwnedRowState[aRow] : null;
                if (aRow == null || !aRow.visible || aRow.stage == null || aSt == null) {
                    if (aSt != null) hideShopOwnedBadgeState(aSt);
                    _shopOwnedActiveRows.splice(j, 1);
                } else if (int(aSt.seenGen) != seenGen) {
                    var aPar:DisplayObjectContainer = aRow.parent;
                    var isCulled:Boolean = false;
                    if (aPar != null && aPar.scrollRect != null && aPar.scrollRect.height > 40) {
                        var asr:Rectangle = aPar.scrollRect;
                        isCulled = (aRow.y > (asr.y + asr.height + 48)) || ((aRow.y + 44) < (asr.y - 48));
                    }
                    if (!isCulled) {
                        hideShopOwnedBadgeState(aSt);
                        _shopOwnedActiveRows.splice(j, 1);
                    }
                }
            }
        }

        private function scanShopRowsInContainer(container:DisplayObjectContainer, isSellFrame:Boolean, isMergeFrame:Boolean, seenGen:int, depth:int):void {
            if (container == null || !container.visible || depth > 3) return;
            var sr:Rectangle = container.scrollRect;
            var hasSr:Boolean = (sr != null && sr.height > 40);
            var minY:Number = hasSr ? (sr.y - 48) : 0;
            var maxY:Number = hasSr ? (sr.y + sr.height + 48) : 0;
            var n:int = container.numChildren;
            for (var i:int = 0; i < n; i++) {
                var c:DisplayObject = container.getChildAt(i);
                if (c == null || !c.visible || !(c is DisplayObjectContainer)) continue;
                if (hasSr && (c.y > maxY || (c.y + 44) < minY)) continue;
                var doc:DisplayObjectContainer = c as DisplayObjectContainer;
                if (_shopOwnedRowState[doc] != null || getQualifiedClassName(doc) == "LPFElementInvAQRow") {
                    syncShopOwnedOnRow(doc, isSellFrame, isMergeFrame, seenGen);
                    continue;
                }
                if (depth < 3) {
                    scanShopRowsInContainer(doc, isSellFrame, isMergeFrame, seenGen, depth + 1);
                }
            }
        }

        private function computeShopRowRightLimit(row:DisplayObjectContainer, tfName:TextField, iconHolder:DisplayObject, badge:Sprite):Number {
            var rightLimit:Number = -1;
            var rc:int = row.numChildren;
            for (var i:int = 0; i < rc; i++) {
                var ch:DisplayObject = row.getChildAt(i);
                if (ch == null || !ch.visible || ch.alpha <= 0.05) continue;
                if (ch === tfName || ch === iconHolder || ch === badge) continue;
                if (!(ch is TextField)) continue; // Ignore AC logo/graphics so badges sit cleanly on top in one column
                var tf:TextField = ch as TextField;
                if (tf.text == null || tf.text.length == 0) continue;
                try {
                    var b:Rectangle = ch.getBounds(row);
                    if (b.width > 3 && b.height > 3 && b.width < 110 && b.left > 150) {
                        if (rightLimit < 0 || b.left > rightLimit) {
                            rightLimit = b.left;
                        }
                    }
                } catch (eB:*) {}
            }
            if (rightLimit < 0) {
                if (row.parent != null && row.parent.scrollRect != null && row.parent.scrollRect.width > 160) {
                    rightLimit = row.parent.scrollRect.width - 8;
                } else {
                    rightLimit = Math.max(180, row.width - 8);
                }
            }
            return rightLimit;
        }

        private function syncShopOwnedOnRow(row:DisplayObjectContainer, isSellFrame:Boolean, isMergeFrame:Boolean, seenGen:int):void {
            if (row == null) return;
            var bSt:Object = _shopOwnedRowState[row];
            if (bSt != null) bSt.seenGen = seenGen;
            var tfName:TextField = null;
            var iconHolder:DisplayObject = null;

            if (bSt != null) {
                tfName = bSt.tfName as TextField;
                iconHolder = bSt.iconHolder as DisplayObject;
            }
            if (tfName == null || tfName.parent != row) {
                var rc:int = row.numChildren;
                for (var i:int = 0; i < rc; i++) {
                    var child:DisplayObject = row.getChildAt(i);
                    if (child is TextField && child.x >= 30 && child.x <= 48 && child.width >= 60) {
                        tfName = child as TextField;
                        if (i > 0) iconHolder = row.getChildAt(i - 1);
                        break;
                    }
                }
                if (tfName == null) return;
                bSt = {
                    tfName: tfName,
                    iconHolder: iconHolder,
                    origTfW: tfName.width,
                    badge: null,
                    badgeTf: null,
                    lastGen: -1,
                    lastItemId: -1,
                    lastText: "",
                    lastSell: false,
                    lastRightLimit: -1,
                    lastBadgeText: "",
                    lastActive: false,
                    lastTfW: tfName.width,
                    lastChildCount: -1,
                    seenGen: seenGen
                };
                _shopOwnedRowState[row] = bSt;
            }

            if (isSellFrame) {
                if (bSt.lastActive) {
                    hideShopOwnedBadgeState(bSt);
                    removeRowFromActiveOwned(row);
                }
                bSt.lastSell = true;
                return;
            }

            var rowItem:Object = null;
            try {
                if ("item" in row) rowItem = row["item"];
            } catch (eIt:*) {}

            if (!isMergeFrame && isSellTabRowItem(rowItem)) {
                if (bSt.lastActive) {
                    hideShopOwnedBadgeState(bSt);
                    removeRowFromActiveOwned(row);
                }
                bSt.lastSell = true;
                return;
            }

            var rawText:String = (tfName.text != null) ? tfName.text : "";
            var itemId:int = (rowItem != null && ("ItemID" in rowItem)) ? int(rowItem.ItemID) : 0;
            var badge:Sprite = bSt.badge as Sprite;
            var curChildCount:int = row.numChildren;

            // Fast path BEFORE computeShopRowRightLimit() (avoids expensive getBounds() on every scroll frame!)
            if (bSt.lastGen == _shopOwnedGen
                && bSt.lastItemId == itemId
                && bSt.lastText == rawText
                && !bSt.lastSell
                && int(bSt.lastChildCount) == curChildCount
                && Number(bSt.lastRightLimit) > 0
                && (!bSt.lastActive || (badge != null && badge.parent == row && badge.visible))) {
                return;
            }

            var rightLimit:Number = computeShopRowRightLimit(row, tfName, iconHolder, badge);

            // Secondary fast path when only child count changed (re-verify rightLimit without redundant redraw)
            if (bSt.lastGen == _shopOwnedGen
                && bSt.lastItemId == itemId
                && bSt.lastText == rawText
                && !bSt.lastSell
                && Math.abs(Number(bSt.lastRightLimit) - rightLimit) < 1.5
                && (!bSt.lastActive || (badge != null && badge.parent == row && badge.visible))) {
                bSt.lastChildCount = curChildCount;
                if (bSt.lastActive) {
                    if (Math.abs(tfName.width - Number(bSt.lastTfW)) > 1.0) {
                        try { tfName.width = Number(bSt.lastTfW); } catch (eFixW:*) {}
                    }
                    if (badge != null && badge.parent == row && row.getChildIndex(badge) < row.numChildren - 1) {
                        try { row.setChildIndex(badge, row.numChildren - 1); } catch (eIdx:*) {}
                    }
                }
                return;
            }

            bSt.lastGen = _shopOwnedGen;
            bSt.lastItemId = itemId;
            bSt.lastText = rawText;
            bSt.lastSell = false;
            bSt.lastRightLimit = rightLimit;
            bSt.lastChildCount = curChildCount;

            var bagQty:int = 0;
            var bankQty:int = 0;
            if (itemId > 0) {
                bagQty = (itemId in _ownedBagById) ? int(_ownedBagById[itemId]) : 0;
                bankQty = (itemId in _ownedBankById) ? int(_ownedBankById[itemId]) : 0;
            }
            if (bagQty <= 0 && bankQty <= 0 && rawText.length > 0) {
                var cleanNm:String = stripRowStackSuffix(rawText);
                if (cleanNm.length > 0) {
                    bagQty = (cleanNm in _ownedBagByName) ? int(_ownedBagByName[cleanNm]) : 0;
                    bankQty = (cleanNm in _ownedBankByName) ? int(_ownedBankByName[cleanNm]) : 0;
                }
            }

            if (bagQty <= 0 && bankQty <= 0) {
                if (bSt.lastActive) {
                    hideShopOwnedBadgeState(bSt);
                    removeRowFromActiveOwned(row);
                }
                return;
            }

            var maxStk:int = (rowItem != null && ("iStk" in rowItem) && rowItem.iStk != null) ? int(rowItem.iStk) : 1;
            var isStack:Boolean = (maxStk > 1 || bagQty > 1 || bankQty > 1);
            var label:String;
            var fillCol:uint;
            var textCol:uint;

            if (bagQty > 0 && bankQty > 0) {
                label = isStack ? ("Bag " + bagQty + " (+" + bankQty + ")") : "Bag+Bank";
                fillCol = 0x6E4720;
                textCol = 0xFFFFFF;
            } else if (bagQty > 0) {
                label = isStack ? ("Bag " + bagQty) : "Bag";
                fillCol = 0x1E7A4C;
                textCol = 0xFFFFFF;
            } else {
                label = isStack ? ("Bank " + bankQty) : "Bank";
                fillCol = 0x1E4B7A;
                textCol = 0xFFFFFF;
            }

            var badgeTf:TextField = bSt.badgeTf as TextField;
            if (badge == null || badgeTf == null) {
                badge = new Sprite();
                badge.name = SHOP_OWNED_BADGE_NAME;
                badge.mouseEnabled = false;
                badge.mouseChildren = false;
                badgeTf = new TextField();
                badgeTf.selectable = false;
                badgeTf.mouseEnabled = false;
                badgeTf.autoSize = "left";
                badgeTf.wordWrap = false;
                badgeTf.multiline = false;
                badgeTf.defaultTextFormat = SHOP_OWNED_TFMT;
                badge.addChild(badgeTf);
                bSt.badge = badge;
                bSt.badgeTf = badgeTf;
            }
            if (badge.parent != row) {
                row.addChild(badge);
                bSt.lastChildCount = row.numChildren;
            } else if (row.getChildIndex(badge) < row.numChildren - 1) {
                row.setChildIndex(badge, row.numChildren - 1);
            }

            var needRedraw:Boolean = (label != bSt.lastBadgeText) || !bSt.lastActive;
            if (needRedraw) {
                SHOP_OWNED_TFMT.color = textCol;
                badgeTf.defaultTextFormat = SHOP_OWNED_TFMT;
                badgeTf.text = label;
                badgeTf.x = 6;
                badgeTf.y = 0;

                var pillW:Number = Math.ceil(badgeTf.textWidth) + 14;
                var pillH:Number = 16;
                badgeTf.y = Math.round((pillH - badgeTf.textHeight) * 0.5) - 2;

                var g:Graphics = badge.graphics;
                g.clear();
                g.beginFill(fillCol, 1.0);
                g.drawRoundRect(0, 0, pillW, pillH, 4, 4);
                g.endFill();

                bSt.lastBadgeText = label;
                bSt.pillW = pillW;
                bSt.pillH = pillH;
            }

            var pW:Number = Number(bSt.pillW);
            var pH:Number = Number(bSt.pillH);
            var badgeX:Number = Math.round(rightLimit - pW - 4);
            var minBadgeX:Number = tfName.x + 56;
            if (badgeX < minBadgeX) {
                hideShopOwnedBadgeState(bSt);
                removeRowFromActiveOwned(row);
                return;
            }

            var rowH:Number = (row.height > 18 && row.height < 48) ? row.height : 30;
            badge.x = badgeX;
            badge.y = Math.round((rowH - pH) * 0.5);
            badge.visible = true;

            var desiredTfW:Number = Math.max(52, badgeX - tfName.x - 4);
            if (desiredTfW > Number(bSt.origTfW)) desiredTfW = Number(bSt.origTfW);
            if (Math.abs(tfName.width - desiredTfW) > 0.5) {
                try { tfName.width = desiredTfW; } catch (eSetW:*) {}
            }
            bSt.lastTfW = desiredTfW;
            bSt.lastActive = true;
            if (_shopOwnedActiveRows.indexOf(row) < 0) {
                _shopOwnedActiveRows.push(row);
            }
        }

        // =========================================================================
        // FEATURE 1C: Quest Reward Owned Indicator + Crisp White Reward Qty (strQ)
        // =========================================================================

        private static const QUEST_QTY_OUTLINE:GlowFilter = new GlowFilter(0x000000, 0.95, 2.2, 2.2, 4, 1, false, false);
        private static const QUEST_REW_CONTAINERS:Array = ["rewardsStatic", "rewardsChoice", "rewardsRoll", "rewardsRandom"];

        private function cleanupAllQuestOwnedBadges():void {
            for (var i:int = _questOwnedActiveRows.length - 1; i >= 0; i--) {
                var card:DisplayObjectContainer = _questOwnedActiveRows[i] as DisplayObjectContainer;
                var qSt:Object = (card != null) ? _questOwnedRowState[card] : null;
                if (qSt != null) {
                    var badge:Sprite = qSt.badge as Sprite;
                    if (badge != null) {
                        badge.visible = false;
                        if (badge.parent != null) {
                            try { badge.parent.removeChild(badge); } catch (eRm:*) {}
                        }
                    }
                    qSt.badge = null;
                    qSt.badgeTf = null;
                    qSt.lastGen = -1;
                    qSt.lastActive = false;
                    qSt.lastBadgeText = "";
                }
            }
            _questOwnedActiveRows.length = 0;
            cleanupAllQuestReqBadges();
        }

        private function hideQuestOwnedBadgeState(qSt:Object):void {
            if (qSt == null) return;
            var badge:Sprite = qSt.badge as Sprite;
            if (badge != null && badge.visible) {
                badge.visible = false;
            }
            qSt.lastActive = false;
            qSt.lastBadgeText = "";
        }

        private function removeCardFromActiveQuest(card:DisplayObjectContainer):void {
            var idx:int = _questOwnedActiveRows.indexOf(card);
            if (idx >= 0) _questOwnedActiveRows.splice(idx, 1);
        }

        private function isQuestFrameContainer(doc:DisplayObjectContainer):Boolean {
            if (doc == null || !doc.visible) return false;
            try {
                if (getQualifiedClassName(doc) == "QFrameMC") return true;
                if ("cnt" in doc && doc["cnt"] != null) {
                    var cnt:Object = doc["cnt"];
                    if ("core" in cnt && cnt["core"] != null) {
                        var core:Object = cnt["core"];
                        if ("rewardsStatic" in core && core["rewardsStatic"] is DisplayObjectContainer) {
                            return true;
                        }
                    }
                }
            } catch (e:*) {}
            return false;
        }

        private function collectQuestRootsFromContainer(parentDoc:DisplayObjectContainer, depth:int):void {
            if (parentDoc == null || !parentDoc.visible || depth > 2) return;
            var n:int = parentDoc.numChildren;
            for (var i:int = 0; i < n; i++) {
                var ch:DisplayObjectContainer = parentDoc.getChildAt(i) as DisplayObjectContainer;
                if (ch == null || !ch.visible) continue;
                var nm:String = ch.name;
                if (nm != null && (nm.indexOf("__grim") == 0 || nm == "mcInterface" || nm == "chatF" || nm == "mcOFrame")) continue;
                if (isQuestFrameContainer(ch)) {
                    if (_questScanRoots.indexOf(ch) < 0) _questScanRoots.push(ch);
                    continue;
                }
                if (depth < 2 && ch.numChildren > 0 && ch.numChildren <= 40) {
                    collectQuestRootsFromContainer(ch, depth + 1);
                }
            }
        }

        private function collectQuestRoots():void {
            _questScanRoots.length = 0;
            if (_gameRoot == null) return;
            try {
                var uiObj:DisplayObjectContainer = (_hookedUi != null) ? _hookedUi : (_gameRoot.ui as DisplayObjectContainer);
                if (uiObj != null) {
                    _lastUiChildCount = uiObj.numChildren;
                    collectQuestRootsFromContainer(uiObj, 0);
                }
                if (_questScanRoots.length == 0 && _gameRoot is DisplayObjectContainer) {
                    var gr:DisplayObjectContainer = _gameRoot as DisplayObjectContainer;
                    var gn:int = gr.numChildren;
                    for (var i:int = 0; i < gn; i++) {
                        var gc:DisplayObjectContainer = gr.getChildAt(i) as DisplayObjectContainer;
                        if (gc == null || !gc.visible || gc === uiObj) continue;
                        var gnm:String = gc.name;
                        if (gnm == "world" || (gnm != null && gnm.indexOf("__grim") == 0)) continue;
                        if (isQuestFrameContainer(gc)) {
                            _questScanRoots.push(gc);
                            break;
                        }
                    }
                }
            } catch (eQ:*) {}
        }

        private function syncAllQuestOwnedBadges():void {
            if (_gameRoot == null) return;
            var uiObj:DisplayObjectContainer = _hookedUi;
            if (uiObj == null) {
                try { uiObj = _gameRoot.ui as DisplayObjectContainer; } catch (eU:*) {}
            }
            var uiCount:int = (uiObj != null) ? uiObj.numChildren : 0;

            // Prune detached or hidden cached quest roots in O(1)
            for (var qr:int = _questScanRoots.length - 1; qr >= 0; qr--) {
                var cachedQf:DisplayObjectContainer = _questScanRoots[qr] as DisplayObjectContainer;
                if (cachedQf == null || !cachedQf.visible || cachedQf.stage == null) {
                    _questScanRoots.splice(qr, 1);
                    _uiDirty = true;
                }
            }

            // O(1) battle fast path: only inspect direct children of ui/mcPopup when UI mutated or safety interval elapsed
            var needRootScan:Boolean = _uiDirty
                || (uiCount != _lastUiChildCount)
                || ((_frameCounter - _lastQuestScanFrame) >= 60);
            if (needRootScan) {
                _uiDirty = false;
                _lastQuestScanFrame = _frameCounter;
                collectQuestRoots();
            }

            if (_questScanRoots.length == 0) {
                if (_questOwnedActiveRows.length > 0 || _questReqActiveCores.length > 0) {
                    cleanupAllQuestOwnedBadges();
                }
                return;
            }
            if (_optShopOwnedEnabled) {
                refreshShopOwnedMapIfNeeded();
            }

            var seenGen:int = ++_questSeenGen;
            for (var r:int = 0; r < _questScanRoots.length; r++) {
                var qFrame:DisplayObjectContainer = _questScanRoots[r] as DisplayObjectContainer;
                if (qFrame == null || !qFrame.visible || qFrame.stage == null) continue;
                try {
                    var cnt:Object = ("cnt" in qFrame) ? qFrame["cnt"] : null;
                    var core:Object = (cnt != null && "core" in cnt) ? cnt["core"] : null;
                    if (core == null) continue;
                    var coreDoc:DisplayObjectContainer = core as DisplayObjectContainer;
                    if (coreDoc != null) {
                        var coreSt:Object = _questReqLayerState[coreDoc];
                        if (_optShopOwnedEnabled) {
                            syncQuestReqOnCore(qFrame, coreDoc, seenGen);
                        } else if (coreSt != null) {
                            clearQuestReqLayer(coreSt);
                            coreSt.seenGen = seenGen;
                        }
                    }
                    for (var s:int = 0; s < QUEST_REW_CONTAINERS.length; s++) {
                        var rewCont:DisplayObjectContainer = core[QUEST_REW_CONTAINERS[s]] as DisplayObjectContainer;
                        if (rewCont == null || !rewCont.visible) continue;
                        var rn:int = rewCont.numChildren;
                        for (var cIdx:int = 0; cIdx < rn; cIdx++) {
                            var card:DisplayObjectContainer = rewCont.getChildAt(cIdx) as DisplayObjectContainer;
                            if (card == null || !card.visible) continue;
                            if (!("ItemID" in card) || !("bg" in card) || !("strName" in card)) continue;
                            styleQuestRewardQty(card);
                            if (_optShopOwnedEnabled) {
                                syncQuestOwnedOnCard(card, qFrame, seenGen);
                            } else {
                                var offSt:Object = _questOwnedRowState[card];
                                if (offSt != null) {
                                    offSt.seenGen = seenGen;
                                    if (offSt.lastActive) hideQuestOwnedBadgeState(offSt);
                                }
                            }
                        }
                    }
                } catch (eScanQ:*) {}
            }

            for (var j:int = _questOwnedActiveRows.length - 1; j >= 0; j--) {
                var aCard:DisplayObjectContainer = _questOwnedActiveRows[j] as DisplayObjectContainer;
                var aSt:Object = (aCard != null) ? _questOwnedRowState[aCard] : null;
                if (aCard == null || !aCard.visible || aCard.stage == null || aSt == null || int(aSt.seenGen) != seenGen) {
                    if (aSt != null) hideQuestOwnedBadgeState(aSt);
                    _questOwnedActiveRows.splice(j, 1);
                }
            }

            for (var jc:int = _questReqActiveCores.length - 1; jc >= 0; jc--) {
                var aCore:DisplayObjectContainer = _questReqActiveCores[jc] as DisplayObjectContainer;
                var rSt:Object = (aCore != null) ? _questReqLayerState[aCore] : null;
                if (aCore == null || !aCore.visible || aCore.stage == null || rSt == null || int(rSt.seenGen) != seenGen) {
                    if (rSt != null) clearQuestReqLayer(rSt);
                    _questReqActiveCores.splice(jc, 1);
                }
            }
        }

        private function cleanupAllQuestReqBadges():void {
            for (var i:int = _questReqActiveCores.length - 1; i >= 0; i--) {
                var coreDoc:DisplayObjectContainer = _questReqActiveCores[i] as DisplayObjectContainer;
                var rSt:Object = (coreDoc != null) ? _questReqLayerState[coreDoc] : null;
                if (rSt != null) {
                    clearQuestReqLayer(rSt);
                    var lyr:Sprite = rSt.layer as Sprite;
                    if (lyr != null && lyr.parent != null) {
                        try { lyr.parent.removeChild(lyr); } catch (eRm:*) {}
                    }
                    rSt.layer = null;
                }
            }
            _questReqActiveCores.length = 0;
        }

        private function clearQuestReqLayer(rSt:Object):void {
            if (rSt == null) return;
            var lyr:Sprite = rSt.layer as Sprite;
            if (lyr != null) {
                while (lyr.numChildren > 0) {
                    lyr.removeChildAt(0);
                }
                lyr.visible = false;
            }
            rSt.lastSig = "";
        }

        private function makeQuestReqPill(label:String, fillCol:uint, textCol:uint):Sprite {
            var sp:Sprite = new Sprite();
            sp.mouseEnabled = false;
            sp.mouseChildren = false;
            var tf:TextField = new TextField();
            tf.selectable = false;
            tf.mouseEnabled = false;
            tf.autoSize = "left";
            tf.wordWrap = false;
            tf.multiline = false;
            QUEST_REQ_TFMT.color = textCol;
            tf.defaultTextFormat = QUEST_REQ_TFMT;
            tf.text = label;
            tf.x = 5;
            var pillW:Number = Math.ceil(tf.textWidth) + 11;
            var pillH:Number = 13;
            tf.y = Math.round((pillH - tf.textHeight) * 0.5) - 2;
            var g:Graphics = sp.graphics;
            g.beginFill(fillCol, 1.0);
            g.drawRoundRect(0, 0, pillW, pillH, 3, 3);
            g.endFill();
            sp.addChild(tf);
            return sp;
        }

        private function getQuestCoreClipRight(coreDoc:DisplayObjectContainer, rootDoc:DisplayObjectContainer):Number {
            var clipRight:Number = 99999;
            var cur:DisplayObjectContainer = coreDoc;
            var steps:int = 0;
            while (cur != null && steps < 6) {
                if (cur.scrollRect != null) {
                    try {
                        var sr:Rectangle = cur.scrollRect;
                        var ptR:Point = cur.localToGlobal(new Point(sr.right, sr.y));
                        var localR:Number = coreDoc.globalToLocal(ptR).x;
                        if (localR < clipRight) clipRight = localR;
                    } catch (eSr:*) {}
                }
                if (cur.mask != null) {
                    try {
                        var mb:Rectangle = cur.mask.getBounds(coreDoc);
                        if (mb.width > 60 && mb.right < clipRight) clipRight = mb.right;
                    } catch (eMk:*) {}
                }
                if (cur === rootDoc) break;
                cur = cur.parent;
                steps++;
            }
            return clipRight;
        }

        private function lineHasExactReqSuffix(lineTxt:String, reqQty:int):Boolean {
            if (lineTxt == null || lineTxt.length == 0) return false;
            var suf:String = "/" + reqQty;
            var idx:int = lineTxt.indexOf(suf);
            while (idx >= 0) {
                var afterPos:int = idx + suf.length;
                if (afterPos >= lineTxt.length) return true;
                var code:int = lineTxt.charCodeAt(afterPos);
                if (code < 48 || code > 57) return true;
                idx = lineTxt.indexOf(suf, afterPos);
            }
            return false;
        }

        private function syncQuestReqOnCore(qFrame:DisplayObjectContainer, coreDoc:DisplayObjectContainer, seenGen:int):void {
            if (qFrame == null || coreDoc == null) return;
            var qData:Object = null;
            var strReq:TextField = null;
            try {
                if ("qData" in qFrame) qData = qFrame["qData"];
                if ("strReq" in coreDoc) strReq = coreDoc["strReq"] as TextField;
            } catch (eRd:*) {}

            var rSt:Object = _questReqLayerState[coreDoc];
            if (rSt != null) rSt.seenGen = seenGen;
            var turnin:Array = (qData != null && ("turnin" in qData) && qData["turnin"] is Array) ? (qData["turnin"] as Array) : null;
            if (turnin == null || turnin.length == 0 || strReq == null || !strReq.visible || strReq.text == null || strReq.text.length == 0) {
                if (rSt != null) clearQuestReqLayer(rSt);
                return;
            }

            var qid:String = ("QuestID" in qData && qData["QuestID"] != null) ? String(qData["QuestID"]) : "0";
            var sig:String = qid + "|" + _shopOwnedGen + "|" + Math.round(strReq.y) + "|" + strReq.text;
            if (rSt != null && rSt.lastSig == sig && rSt.layer != null && rSt.layer.parent == coreDoc && rSt.layer.visible) {
                var exLyr:Sprite = rSt.layer as Sprite;
                if (coreDoc.getChildIndex(exLyr) < coreDoc.numChildren - 1) {
                    try { coreDoc.setChildIndex(exLyr, coreDoc.numChildren - 1); } catch (eZ0:*) {}
                }
                return;
            }

            if (rSt == null) {
                rSt = { layer: null, lastSig: "", seenGen: seenGen };
                _questReqLayerState[coreDoc] = rSt;
            }
            var layer:Sprite = rSt.layer as Sprite;
            if (layer == null) {
                layer = new Sprite();
                layer.name = QUEST_REQ_LAYER_NAME;
                layer.mouseEnabled = false;
                layer.mouseChildren = false;
                rSt.layer = layer;
            }
            while (layer.numChildren > 0) {
                layer.removeChildAt(0);
            }
            if (layer.parent != coreDoc) {
                coreDoc.addChild(layer);
            } else if (coreDoc.getChildIndex(layer) < coreDoc.numChildren - 1) {
                coreDoc.setChildIndex(layer, coreDoc.numChildren - 1);
            }

            var oItems:Object = ("oItems" in qData && qData["oItems"] != null) ? qData["oItems"] : null;
            var numLines:int = strReq.numLines;
            var lineTopY:Array = [];
            var lineH:Array = [];
            var cumY:Number = strReq.y + 2;
            var ln:int;
            for (ln = 0; ln < numLines; ln++) {
                var lmH:Number = 15;
                var lm:Object = null;
                try { lm = strReq.getLineMetrics(ln); } catch (eLm:*) {}
                if (lm != null && lm.height > 6) lmH = lm.height;
                lineTopY.push(cumY);
                lineH.push(lmH);
                cumY += lmH;
            }

            var clipRight:Number = getQuestCoreClipRight(coreDoc, qFrame);
            var cursorLine:int = 0;
            var placedCount:int = 0;
            for (var i:int = 0; i < turnin.length; i++) {
                var req:Object = turnin[i];
                if (req == null) continue;
                var itemId:int = int(req.ItemID);
                var reqQty:int = int(req.iQty);
                var itemName:String = "";
                try {
                    if (oItems != null && oItems[itemId] != null && oItems[itemId].sName != null) {
                        itemName = String(oItems[itemId].sName);
                    }
                } catch (eNm:*) {}

                var bagQty:int = (itemId > 0 && (itemId in _ownedBagById)) ? int(_ownedBagById[itemId]) : 0;
                var bankQty:int = (itemId > 0 && (itemId in _ownedBankById)) ? int(_ownedBankById[itemId]) : 0;
                if (bagQty <= 0 && bankQty <= 0 && itemName.length > 0) {
                    bagQty = (itemName in _ownedBagByName) ? int(_ownedBagByName[itemName]) : 0;
                    bankQty = (itemName in _ownedBankByName) ? int(_ownedBankByName[itemName]) : 0;
                }
                if (bagQty <= 0 && bankQty <= 0) {
                    // Advance cursor past this unowned requirement line so subsequent matches stay aligned
                    if (cursorLine < numLines) {
                        for (var sk:int = cursorLine; sk < numLines; sk++) {
                            if (lineHasExactReqSuffix(strReq.getLineText(sk), reqQty)) {
                                cursorLine = sk + 1;
                                break;
                            }
                        }
                    }
                    continue;
                }

                // Locate exact line ending with "/<reqQty>" (handles wrapped item names & avoids /1 matching /10)
                var matchLine:int = -1;
                for (ln = cursorLine; ln < numLines; ln++) {
                    var lt:String = strReq.getLineText(ln);
                    if (lineHasExactReqSuffix(lt, reqQty)) {
                        if (itemName.length == 0 || (lt != null && lt.indexOf(itemName) >= 0) || ln == cursorLine) {
                            matchLine = ln;
                            break;
                        }
                        if (matchLine < 0) matchLine = ln;
                    }
                }
                if (matchLine < 0 && i < numLines) matchLine = Math.min(cursorLine, numLines - 1);
                if (matchLine < 0) continue;
                cursorLine = matchLine + 1;

                var maxStk:int = 1;
                if (itemId > 0 && (itemId in _ownedMaxStkById)) {
                    maxStk = int(_ownedMaxStkById[itemId]);
                } else if (itemName.length > 0 && (itemName in _ownedMaxStkByName)) {
                    maxStk = int(_ownedMaxStkByName[itemName]);
                }
                var isStack:Boolean = (maxStk > 1 || bagQty > 1 || bankQty > 1);
                var label:String;
                var fillCol:uint;
                var textCol:uint;
                if (bagQty > 0 && bankQty > 0) {
                    label = isStack ? ("Bag " + bagQty + " (+" + bankQty + ")") : "Bag+Bank";
                    fillCol = 0x6E4720;
                    textCol = 0xFFFFFF;
                } else if (bagQty > 0) {
                    label = isStack ? ("Bag " + bagQty) : "Bag";
                    fillCol = 0x1E7A4C;
                    textCol = 0xFFFFFF;
                } else {
                    label = isStack ? ("Bank " + bankQty) : "Bank";
                    fillCol = 0x1E4B7A;
                    textCol = 0xFFFFFF;
                }

                var pill:Sprite = makeQuestReqPill(label, fillCol, textCol);
                var lineRight:Number = strReq.x + 120;
                try {
                    var lmCur:Object = strReq.getLineMetrics(matchLine);
                    if (lmCur != null) {
                        lineRight = strReq.x + lmCur.x + lmCur.width + 8;
                    }
                } catch (eLm2:*) {}

                var pillW:Number = pill.width;
                var px:Number = Math.round(lineRight);
                if (clipRight < 90000 && px + pillW > clipRight - 4) {
                    px = Math.round(clipRight - pillW - 4);
                }
                var py:Number = Math.round(Number(lineTopY[matchLine]) + (Number(lineH[matchLine]) - 13) * 0.5);
                pill.x = px;
                pill.y = py;
                layer.addChild(pill);
                placedCount++;
            }

            layer.visible = (placedCount > 0);
            rSt.lastSig = sig;
            if (placedCount > 0 && _questReqActiveCores.indexOf(coreDoc) < 0) {
                _questReqActiveCores.push(coreDoc);
            }
        }

        private function styleQuestRewardQty(card:DisplayObjectContainer):void {
            if (card == null) return;
            try {
                if (!("strQ" in card)) return;
                var strQ:TextField = card["strQ"] as TextField;
                if (strQ == null || !strQ.visible) return;
                var qt:String = (strQ.text != null) ? strQ.text : "";
                if (qt.length == 0) return;

                if (strQ.alpha < 0.99 || strQ.textColor != 0xFFFFFF) {
                    strQ.alpha = 1.0;
                    var fmt:TextFormat = null;
                    try { fmt = strQ.getTextFormat(); } catch (eF0:*) {}
                    if (fmt == null) fmt = strQ.defaultTextFormat;
                    if (fmt == null) fmt = new TextFormat("Arial", 14, 0xFFFFFF, true);
                    fmt.color = 0xFFFFFF;
                    fmt.bold = true;
                    strQ.defaultTextFormat = fmt;
                    strQ.setTextFormat(fmt);
                    strQ.textColor = 0xFFFFFF;
                    strQ.filters = [QUEST_QTY_OUTLINE];
                }
                if (strQ.parent == card && card.getChildIndex(strQ) < card.numChildren - 1) {
                    card.setChildIndex(strQ, card.numChildren - 1);
                }
            } catch (eQty:*) {}
        }

        private function getQuestCardClipRightInCard(card:DisplayObjectContainer, rootDoc:DisplayObjectContainer):Number {
            var clipRight:Number = 99999;
            var cur:DisplayObjectContainer = card.parent;
            var steps:int = 0;
            while (cur != null && steps < 6) {
                if (cur.scrollRect != null) {
                    try {
                        var sr:Rectangle = cur.scrollRect;
                        var ptR:Point = cur.localToGlobal(new Point(sr.right, sr.y));
                        var localR:Number = card.globalToLocal(ptR).x;
                        if (localR < clipRight) clipRight = localR;
                    } catch (eSr:*) {}
                }
                if (cur.mask != null) {
                    try {
                        var mb:Rectangle = cur.mask.getBounds(card);
                        if (mb.width > 60 && mb.right < clipRight) clipRight = mb.right;
                    } catch (eMk:*) {}
                }
                if (cur === rootDoc) break;
                cur = cur.parent;
                steps++;
            }
            return clipRight;
        }

        private function syncQuestOwnedOnCard(card:DisplayObjectContainer, rootDoc:DisplayObjectContainer, seenGen:int):void {
            if (card == null) return;
            var qSt:Object = _questOwnedRowState[card];
            if (qSt == null) {
                qSt = {
                    badge: null,
                    badgeTf: null,
                    lastGen: -1,
                    lastItemId: -1,
                    lastText: "",
                    lastBadgeText: "",
                    lastActive: false,
                    pillW: 0,
                    pillH: 16,
                    seenGen: seenGen
                };
                _questOwnedRowState[card] = qSt;
            } else {
                qSt.seenGen = seenGen;
            }

            var itemId:int = 0;
            var rawText:String = "";
            try {
                itemId = int(card["ItemID"]);
                var sn:TextField = card["strName"] as TextField;
                if (sn != null && sn.text != null) rawText = sn.text;
            } catch (eRd:*) {}

            var badge:Sprite = qSt.badge as Sprite;
            if (qSt.lastGen == _shopOwnedGen
                && qSt.lastItemId == itemId
                && qSt.lastText == rawText
                && (!qSt.lastActive || (badge != null && badge.parent == card && badge.visible))) {
                if (qSt.lastActive && badge != null && card.getChildIndex(badge) < card.numChildren - 1) {
                    try { card.setChildIndex(badge, card.numChildren - 1); } catch (eZ:*) {}
                }
                return;
            }

            qSt.lastGen = _shopOwnedGen;
            qSt.lastItemId = itemId;
            qSt.lastText = rawText;

            var bagQty:int = 0;
            var bankQty:int = 0;
            var cleanNm:String = stripRowStackSuffix(rawText);
            if (itemId > 0) {
                bagQty = (itemId in _ownedBagById) ? int(_ownedBagById[itemId]) : 0;
                bankQty = (itemId in _ownedBankById) ? int(_ownedBankById[itemId]) : 0;
            }
            if (bagQty <= 0 && bankQty <= 0 && cleanNm.length > 0) {
                bagQty = (cleanNm in _ownedBagByName) ? int(_ownedBagByName[cleanNm]) : 0;
                bankQty = (cleanNm in _ownedBankByName) ? int(_ownedBankByName[cleanNm]) : 0;
            }

            if (bagQty <= 0 && bankQty <= 0) {
                if (qSt.lastActive) {
                    hideQuestOwnedBadgeState(qSt);
                    removeCardFromActiveQuest(card);
                }
                return;
            }

            var maxStk:int = 1;
            if (itemId > 0 && (itemId in _ownedMaxStkById)) {
                maxStk = int(_ownedMaxStkById[itemId]);
            } else if (cleanNm in _ownedMaxStkByName) {
                maxStk = int(_ownedMaxStkByName[cleanNm]);
            }
            var isStack:Boolean = (maxStk > 1 || bagQty > 1 || bankQty > 1);
            var label:String;
            var fillCol:uint;
            var textCol:uint;

            if (bagQty > 0 && bankQty > 0) {
                label = isStack ? ("Bag " + bagQty + " (+" + bankQty + ")") : "Bag+Bank";
                fillCol = 0x6E4720;
                textCol = 0xFFFFFF;
            } else if (bagQty > 0) {
                label = isStack ? ("Bag " + bagQty) : "Bag";
                fillCol = 0x1E7A4C;
                textCol = 0xFFFFFF;
            } else {
                label = isStack ? ("Bank " + bankQty) : "Bank";
                fillCol = 0x1E4B7A;
                textCol = 0xFFFFFF;
            }

            var badgeTf:TextField = qSt.badgeTf as TextField;
            if (badge == null || badgeTf == null) {
                badge = new Sprite();
                badge.name = SHOP_OWNED_BADGE_NAME;
                badge.mouseEnabled = false;
                badge.mouseChildren = false;
                badgeTf = new TextField();
                badgeTf.selectable = false;
                badgeTf.mouseEnabled = false;
                badgeTf.autoSize = "left";
                badgeTf.wordWrap = false;
                badgeTf.multiline = false;
                badgeTf.defaultTextFormat = SHOP_OWNED_TFMT;
                badge.addChild(badgeTf);
                qSt.badge = badge;
                qSt.badgeTf = badgeTf;
            }
            if (badge.parent != card) {
                card.addChild(badge);
            } else if (card.getChildIndex(badge) < card.numChildren - 1) {
                card.setChildIndex(badge, card.numChildren - 1);
            }

            if (label != qSt.lastBadgeText || !qSt.lastActive) {
                SHOP_OWNED_TFMT.color = textCol;
                badgeTf.defaultTextFormat = SHOP_OWNED_TFMT;
                badgeTf.text = label;
                badgeTf.x = 6;
                badgeTf.y = 0;

                var pillW:Number = Math.ceil(badgeTf.textWidth) + 14;
                var pillH:Number = 16;
                badgeTf.y = Math.round((pillH - badgeTf.textHeight) * 0.5) - 2;

                var g:Graphics = badge.graphics;
                g.clear();
                g.beginFill(fillCol, 1.0);
                g.drawRoundRect(0, 0, pillW, pillH, 4, 4);
                g.endFill();

                qSt.lastBadgeText = label;
                qSt.pillW = pillW;
                qSt.pillH = pillH;
            }

            var pW:Number = Number(qSt.pillW);
            var pH:Number = Number(qSt.pillH);
            var bgObj:DisplayObject = null;
            var cardRight:Number = 175;
            var cardY:Number = 0;
            var cardH:Number = 38;
            try {
                bgObj = card["bg"] as DisplayObject;
                if (bgObj != null) {
                    var bgB:Rectangle = bgObj.getBounds(card);
                    cardRight = bgB.right;
                    cardY = bgB.y;
                    cardH = bgB.height;
                }
            } catch (eBg:*) {}

            var clipRight:Number = getQuestCardClipRightInCard(card, rootDoc);
            // Place cleanly right outside card.bg; fall back inside card right if horizontally clipped by scroll mask
            var badgeX:Number = Math.round(cardRight + 8);
            if (badgeX + pW > clipRight - 4) {
                var strQ:TextField = ("strQ" in card) ? (card["strQ"] as TextField) : null;
                if (strQ != null && strQ.visible && strQ.text != null && strQ.text.length > 0) {
                    badgeX = Math.round(strQ.x - pW - 4);
                } else {
                    badgeX = Math.round(cardRight - pW - 6);
                }
            }
            badge.x = badgeX;
            badge.y = Math.round(cardY + (cardH - pH) * 0.5);
            badge.visible = true;
            qSt.lastActive = true;
            if (_questOwnedActiveRows.indexOf(card) < 0) {
                _questOwnedActiveRows.push(card);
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
            g.beginFill(selected ? 0x8C6520 : 0x24242B, 1.0);
            g.drawRoundRect(0, 0, size, size, 6, 6);
            g.endFill();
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
            var alreadySeen:Boolean = (invSt.hookedSubSets[subSet] != null);
            invSt.hookedSubSets[subSet] = true;
            for (var i:int = 0; i < 11; i++) {
                var sb:Sprite = subSet.getChildByName(String(i)) as Sprite;
                if (sb == null) continue;
                if (alreadySeen && _invUiMap[sb] != null) continue;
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
                invSt.activeSubIdx = 0;
                updatePotionTabUi(invSt);
                return;
            }

            if (invSt.potionSubActive) {
                if (nativeTab == 2 || nativeTab == 4 || invSt.classFilterActive || invSt.armorFromAll
                    || (invSt.potionSubSet != null && invSt.potionSubSet != subSet)) {
                    exitPotionTab(invSt);
                    if (!invSt.armorFromAll) invSt.activeSubIdx = 0;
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
            g.beginFill(isOn ? 0x8C6520 : 0x24242B, 1.0);
            g.drawRoundRect(0, 0, btnW, btnH, 6, 6);
            g.endFill();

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
                g.beginFill(0xE6B83A, 1.0);
                g.drawRoundRect(0, 0, bw, bh, 4, 4);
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
        // BUILT-IN "FOCUS" & "DECAY" AURA ICON REPLACEMENTS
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
            delete _focusKindByClip[clip];
            var hidden:Array = _focusHiddenByClip[clip] as Array;
            if (hidden != null) {
                for (var i:int = 0; i < hidden.length; i++) {
                    try { (hidden[i] as DisplayObject).visible = true; } catch (e2:*) {}
                }
                delete _focusHiddenByClip[clip];
            }
        }

        private function fillNormPoly(g:Graphics, pts:Array, ox:Number, oy:Number, sz:Number, color:uint):void {
            var len:int = pts.length;
            if (len < 6) return;
            g.beginFill(color, 1.0);
            g.moveTo(ox + Number(pts[0]) * sz, oy + Number(pts[1]) * sz);
            for (var i:int = 2; i < len; i += 2) {
                g.lineTo(ox + Number(pts[i]) * sz, oy + Number(pts[i + 1]) * sz);
            }
            g.endFill();
        }

        private function drawDecayIcon(sp:Sprite, b:Rectangle):void {
            var g:Graphics = sp.graphics;
            g.clear();

            // Crisp white background covering full icon slot
            g.beginFill(DECAY_BG, 1.0);
            g.drawRect(b.x, b.y, b.width, b.height);
            g.endFill();

            // Centered 1:1 square frame so diamond & skull keep exact proportions
            var sz:Number = Math.min(b.width, b.height);
            var ox:Number = b.x + (b.width - sz) * 0.5;
            var oy:Number = b.y + (b.height - sz) * 0.5;
            var cx:Number = ox + sz * 0.5;
            var cy:Number = oy + sz * 0.5;
            var dr:Number = sz * 0.468;

            // Rotated blue diamond
            g.beginFill(DECAY_BLUE, 1.0);
            g.moveTo(cx, cy - dr);
            g.lineTo(cx + dr, cy);
            g.lineTo(cx, cy + dr);
            g.lineTo(cx - dr, cy);
            g.endFill();

            // White skull silhouette + blue eyes & nose (pure vector, zero Bitmap/leak)
            fillNormPoly(g, DECAY_SKULL_PTS, ox, oy, sz, DECAY_BG);
            fillNormPoly(g, DECAY_EYE_L_PTS, ox, oy, sz, DECAY_BLUE);
            fillNormPoly(g, DECAY_EYE_R_PTS, ox, oy, sz, DECAY_BLUE);
            fillNormPoly(g, DECAY_NOSE_PTS, ox, oy, sz, DECAY_BLUE);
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
            cancelLateRender();
            try {
                if (_focusExitStage != null) {
                    _focusExitStage.removeEventListener(Event.EXIT_FRAME, onFocusExitFrame);
                    cancelLateRender();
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
            _focusHasActive = false;
        }

        private function disableFocusIconMod():void {
            var keys:Array = [];
            for (var k:* in _focusOverlayByClip) {
                keys.push(k);
            }
            for (var i:int = 0; i < keys.length; i++) {
                var clip:DisplayObjectContainer = keys[i] as DisplayObjectContainer;
                if (clip == null) continue;
                var base:DisplayObjectContainer = findFocusAuraBase(clip);
                restoreFocusClip(clip);
                if (base != null) {
                    try {
                        var n:int = base.numChildren;
                        for (var ci:int = 0; ci < n; ci++) {
                            var ch:DisplayObject = base.getChildAt(ci);
                            if (ch is Bitmap && ch.mask != null) {
                                var dim:Bitmap = ch as Bitmap;
                                if (dim.bitmapData != null) {
                                    delete _focusDimSynced[dim.bitmapData];
                                    var sweepObj:DisplayObject = dim.mask;
                                    var hiddenDraw:Array = [];
                                    for (var j:int = 0; j < n; j++) {
                                        var c2:DisplayObject = base.getChildAt(j);
                                        if (c2 == null || !c2.visible) continue;
                                        if (c2 == dim || c2 == sweepObj || (c2 is TextField)) {
                                            c2.visible = false;
                                            hiddenDraw.push(c2);
                                        }
                                    }
                                    dim.bitmapData.fillRect(dim.bitmapData.rect, 0);
                                    dim.bitmapData.draw(base, null, FOCUS_DIM_CT);
                                    for (var hi:int = 0; hi < hiddenDraw.length; hi++) {
                                        (hiddenDraw[hi] as DisplayObject).visible = true;
                                    }
                                }
                                break;
                            }
                        }
                    } catch (eDim:*) {}
                }
            }
            for (var fi:int = 0; fi < _focusHookedList.length; fi++) {
                try {
                    var fdoc:DisplayObjectContainer = _focusHookedList[fi] as DisplayObjectContainer;
                    if (fdoc != null) fdoc.removeEventListener(Event.ADDED, onFocusContainerChildAdded);
                } catch (e1:*) {}
            }
            _focusHookedList.length = 0;
            _focusHookedContainers = new Dictionary(true);
            _focusKindByClip = new Dictionary(true);
            _focusCachedContainers = [];
            _focusDirty = false;
            _focusResyncDim = false;
            _focusHasActive = false;
        }

        private function onFocusExitFrame(e:Event):void {
            if (_gameRoot == null) return;
            _exitPassFrame = _frameCounter;
            _stageMutatedSinceExit = false;
            // 0. 0-frame Login background intercept (runs before paint on startup & logout; lazy snapshot in-game)
            tickLoginScene(true);
            // 1. Pre-render Inventory / Preview / Consumable / Options Codex tab updates (0-frame seamless, O(1) when closed)
            checkOptionsPreRender();
            tickWhoUserList();
            if (_areaStatsOpen && (_frameCounter & 7) == 0) {
                syncAreaStatsOverlay(false);
            }
            updatePopupsBeforeRender();
            updateOverheadHpOverlays();
            tickBossNotifications();

            // 2. Fast path for Focus aura icons: skip completely in O(1) when disabled
            if (!_optFocusIconEnabled) {
                if (_focusHasActive || _focusHookedList.length > 0) {
                    disableFocusIconMod();
                }
                return;
            }
            if (!_focusDirty) {
                var scanInterval:int = (_focusCachedContainers.length > 0) ? 300 : 90;
                if ((_frameCounter - _focusLastContainerScan) < scanInterval) return;
                refreshFocusContainersIfNeeded();
                if (!_focusDirty) return;
            }
            var forceDim:Boolean = _focusResyncDim;
            _focusDirty = false;
            _focusResyncDim = false;
            updateFocusAuraIcons(forceDim);
        }

        private function onFocusContainerChildAdded(e:Event):void {
            // Coalesce all ADDED events within the frame into a single pre-render EXIT_FRAME pass
            if (_isUpdatingFocusIcons) return;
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
            var scanInterval:int = (_focusCachedContainers.length > 0) ? 300 : 90;
            var needScan:Boolean = (_focusCachedContainers.length == 0) || ((_frameCounter - _focusLastContainerScan) >= scanInterval);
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
                var addedHook:Boolean = ensureFocusContainerHooks(_focusCachedContainers);
                if (addedHook) {
                    _focusDirty = true;
                }
            }
        }

        private function ensureFocusContainerHooks(containers:Array):Boolean {
            var added:Boolean = false;
            for (var i:int = 0; i < containers.length; i++) {
                var doc:DisplayObjectContainer = containers[i] as DisplayObjectContainer;
                if (doc == null || _focusHookedContainers[doc] != null) continue;
                _focusHookedContainers[doc] = true;
                _focusHookedList.push(doc);
                added = true;
                try {
                    doc.addEventListener(Event.ADDED, onFocusContainerChildAdded, false, 0, false);
                } catch (e:*) {}
            }
            return added;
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
            if (_isUpdatingFocusIcons) return;
            _isUpdatingFocusIcons = true;
            try {
                updateFocusAuraIconsInner(forceDimResync);
            } finally {
                _isUpdatingFocusIcons = false;
            }
        }

        private function updateFocusAuraIconsInner(forceDimResync:Boolean):void {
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
                if (trimmedName != "focus" && trimmedName != "decay") {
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
                if (existing != null && existing.parent == iconHost && existing.name == FOCUS_OV_NAME && _focusKindByClip[clip] == trimmedName) {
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
                if (trimmedName == "decay") {
                    drawDecayIcon(ov, b);
                } else {
                    drawFocusSingleRing(ov, b);
                }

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
                _focusKindByClip[clip] = trimmedName;
                _focusHasActive = true;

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
                lastStructSig: "",
                lastQtySig: "",
                lastRawLen: -1,
                lastFavVer: -1,
                lastSigCheckFrame: -999,
                dirty: true,
                fastSyncUntilFrame: 0,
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
                centerDirty: true,
                lastFrameChildCount: -1,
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

            var centerBtns:Array = [bSt.multiBtn, bSt.bothSearchClearBtn, bSt.btnDeposit, bSt.btnWithdraw, bSt.btnSwap];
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
            if (bSt.bothSearchTf != null) {
                try {
                    (bSt.bothSearchTf as TextField).removeEventListener(Event.CHANGE, onBankSearchChange);
                    (bSt.bothSearchTf as TextField).removeEventListener(FocusEvent.FOCUS_IN, onBankSearchFocus);
                    (bSt.bothSearchTf as TextField).removeEventListener(FocusEvent.FOCUS_OUT, onBankSearchFocus);
                } catch (eBs:*) {}
                delete _bankUiMap[bSt.bothSearchTf];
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

        private function compareBankWrapped(a:Object, b:Object):int {
            var ra:int = int(a.rk);
            var rb:int = int(b.rk);
            if (ra != rb) return (ra < rb) ? -1 : 1;

            var na:String = String(a.nm);
            var nb:String = String(b.nm);
            if (na != nb) return (na < nb) ? -1 : 1;

            var la:int = int(a.lvl);
            var lb:int = int(b.lvl);
            if (la != lb) return (la > lb) ? -1 : 1;

            var ia:int = int(a.id);
            var ib:int = int(b.id);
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
            var wrapped:Array = [];
            if (_gameRoot == null || _gameRoot.world == null) return wrapped;
            ensureBankSortRank();
            var rankMap:Object = _bankSortRank;
            try {
                var i:int;
                var it:Object;
                var st:String;
                var rk:int;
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
                            if (it == null) continue;
                            st = (it.sType != null) ? String(it.sType) : "";
                            rk = (rankMap[st] != null) ? int(rankMap[st]) : 99;
                            wrapped.push({
                                it: it,
                                rk: rk,
                                nm: (it.sName != null) ? String(it.sName).toLowerCase() : "",
                                lvl: int(it.iLvl),
                                id: int(it.ItemID)
                            });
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
                                if (isCls) continue;
                                st = (it.sType != null) ? String(it.sType) : "";
                                rk = (rankMap[st] != null) ? int(rankMap[st]) : 99;
                                wrapped.push({
                                    it: it,
                                    rk: rk,
                                    nm: (it.sName != null) ? String(it.sName).toLowerCase() : "",
                                    lvl: int(it.iLvl),
                                    id: int(it.ItemID)
                                });
                            }
                        }
                        var hSrc:Array = (myAv.houseitems is Array) ? (myAv.houseitems as Array) : null;
                        if (hSrc != null) {
                            for (i = 0; i < hSrc.length; i++) {
                                it = hSrc[i];
                                if (it == null) continue;
                                st = (it.sType != null) ? String(it.sType) : "";
                                rk = (rankMap[st] != null) ? int(rankMap[st]) : 99;
                                wrapped.push({
                                    it: it,
                                    rk: rk,
                                    nm: (it.sName != null) ? String(it.sName).toLowerCase() : "",
                                    lvl: int(it.iLvl),
                                    id: int(it.ItemID)
                                });
                            }
                        }
                    }
                }
            } catch (e:*) {}
            wrapped.sort(compareBankWrapped);
            var n:int = wrapped.length;
            var res:Array = new Array(n);
            for (var k:int = 0; k < n; k++) {
                res[k] = wrapped[k].it;
            }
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
            var n:int = frame.numChildren;
            bSt.lastFrameChildCount = n;
            var uiRoot:Sprite = bSt.uiRoot as Sprite;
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
            var fillCol:uint;
            if (active) {
                fillCol = (accentColor == 0x4A3218) ? 0x8C6520 : accentColor;
            } else {
                fillCol = hovered ? 0x36363F : 0x24242B;
            }
            g.beginFill(fillCol, 1.0);
            g.drawRoundRect(0, 0, w, h, 5, 5);
            g.endFill();
        }

        private function drawBankCenterButton(btn:Sprite, tf:TextField, enabled:Boolean, hovered:Boolean, w:int, h:int):void {
            var g:Graphics = btn.graphics;
            g.clear();
            if (enabled) {
                g.beginFill(hovered ? 0xC42B23 : 0xA32019, 1.0);
            } else {
                g.beginFill(0x2E2E35, 1.0);
            }
            g.drawRoundRect(0, 0, w, h, 8, 8);
            g.endFill();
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

            // --- CENTER SEARCH: Combined Bank + Inventory search right below Multi-select ---
            var bsW:int = cw - 16;
            var bsH:int = 20;
            var bsBox:Sprite = new Sprite();
            bsBox.x = cx + 8;
            bsBox.y = 66;
            var bsg:Graphics = bsBox.graphics;
            bsg.lineStyle(1, 0x3A3A3A, 1, true);
            bsg.beginFill(0x0D0D0D, 1);
            bsg.drawRoundRect(0.5, 0.5, bsW - 1, bsH - 1, 6, 6);
            bsg.endFill();

            var bmx:Number = bsW - 13;
            var bmy:Number = bsH * 0.5;
            bsg.lineStyle(1.8, 0x999999, 1, true);
            bsg.drawCircle(bmx, bmy - 1, 4.0);
            bsg.moveTo(bmx + 2.8, bmy + 1.8);
            bsg.lineTo(bmx + 5.5, bmy + 4.5);

            var bsPh:TextField = makeNativeTF(11, 0x777777, false);
            bsPh.text = "Search Bank and Inventory";
            bsPh.x = 7;
            bsPh.y = 2;
            bsPh.mouseEnabled = false;
            bsBox.addChild(bsPh);

            var bsInp:TextField = new TextField();
            bsInp.type = TextFieldType.INPUT;
            bsInp.defaultTextFormat = new TextFormat("Arial", 11, 0xFFFFFF, false);
            bsInp.x = 6;
            bsInp.y = 1;
            bsInp.width = bsW - 40;
            bsInp.height = bsH - 2;
            bsInp.maxChars = 60;
            bsInp.text = "";
            _bankUiMap[bsInp] = { kind: "searchBothInput", bSt: bSt };
            bsInp.addEventListener(Event.CHANGE, onBankSearchChange, false, 0, false);
            bsInp.addEventListener(FocusEvent.FOCUS_IN, onBankSearchFocus, false, 0, false);
            bsInp.addEventListener(FocusEvent.FOCUS_OUT, onBankSearchFocus, false, 0, false);
            bsBox.addChild(bsInp);

            var bsClr:Sprite = new Sprite();
            bsClr.x = bsW - 35;
            bsClr.y = 2;
            bsClr.buttonMode = true;
            bsClr.mouseChildren = false;
            bsClr.visible = false;
            var bcg:Graphics = bsClr.graphics;
            bcg.beginFill(0x2D2D2D, 1);
            bcg.drawCircle(8, 8, 6.5);
            bcg.endFill();
            bcg.lineStyle(1.5, 0xDDDDDD, 1, true);
            bcg.moveTo(5.2, 5.2);
            bcg.lineTo(10.8, 10.8);
            bcg.moveTo(10.8, 5.2);
            bcg.lineTo(5.2, 10.8);
            _bankUiMap[bsClr] = { kind: "searchBothClear", bSt: bSt };
            bsClr.addEventListener(MouseEvent.CLICK, onBankUiClick, false, 0, false);
            bsBox.addChild(bsClr);

            uiRoot.addChild(bsBox);
            bSt.bothSearchBox = bsBox;
            bSt.bothSearchTf = bsInp;
            bSt.bothSearchPh = bsPh;
            bSt.bothSearchClearBtn = bsClr;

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
            depTf.text = "\u2190 To Bank";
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
            wdTf.text = "To Inv \u2192";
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

            if (!bSt.built || bSt.uiRoot == null || (bSt.uiRoot as Sprite).parent != frame) {
                ensureBankUI(bSt);
            } else if (frame.numChildren != bSt.lastFrameChildCount) {
                hideNativeBankChildren(bSt);
            }

            var now:int = getTimer();
            var bankChanged:Boolean = updateBankSide(bSt, bSt.bankSide, now, false);
            var invChanged:Boolean = updateBankSide(bSt, bSt.invSide, now, false);
            if (bSt.centerDirty || bankChanged || invChanged || _bankTransferQueue.length > 0 || _bankPendingSwap != null) {
                bSt.centerDirty = false;
                syncBankCenterControls(bSt);
            }
        }

        private function markBankFastSync(bSt:Object):void {
            if (bSt == null) return;
            var until:int = _frameCounter + 75;
            if (bSt.bankSide != null) bSt.bankSide.fastSyncUntilFrame = until;
            if (bSt.invSide != null) bSt.invSide.fastSyncUntilFrame = until;
            bSt.centerDirty = true;
        }

        private function getBankRawLength(isBank:Boolean):int {
            try {
                if (_gameRoot == null || _gameRoot.world == null) return 0;
                if (isBank) {
                    var bArr:Array = (_gameRoot.world.bankinfo != null && _gameRoot.world.bankinfo.BankArray is Array)
                        ? (_gameRoot.world.bankinfo.BankArray as Array) : null;
                    return (bArr != null) ? bArr.length : 0;
                }
                var myAv:Object = _gameRoot.world.myAvatar;
                if (myAv == null) return 0;
                var iLen:int = (myAv.items is Array) ? (myAv.items as Array).length : 0;
                var hLen:int = (myAv.houseitems is Array) ? (myAv.houseitems as Array).length : 0;
                return (iLen << 12) ^ hLen;
            } catch (e:*) {}
            return 0;
        }

        private function pruneBankSideSelection(side:Object, sourceItems:Array):void {
            // Only remove selected keys when the item genuinely left this side's source array.
            // Never reset on category switch, rarity filter, chip toggle, or search!
            var selMap:Object = side.selMap;
            var hasAnySel:Boolean = (side.singleSelKey != "");
            if (!hasAnySel) {
                for (var sk:String in selMap) {
                    if (selMap[sk] != null) {
                        hasAnySel = true;
                        break;
                    }
                }
            }
            if (!hasAnySel) return;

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

        private function computeBankRawSignatures(isBank:Boolean, out:Object):void {
            out.s = "0";
            out.q = "0";
            try {
                if (_gameRoot == null || _gameRoot.world == null) return;
                var i:int;
                var it:Object;
                var sh1:int = 0;
                var sh2:int = 0;
                var qh:int = 0;
                if (isBank) {
                    var bArr:Array = (_gameRoot.world.bankinfo != null && _gameRoot.world.bankinfo.BankArray is Array)
                        ? (_gameRoot.world.bankinfo.BankArray as Array) : null;
                    if (bArr == null) return;
                    var bLen:int = bArr.length;
                    for (i = 0; i < bLen; i++) {
                        it = bArr[i];
                        if (it != null) {
                            var bid:int = int(it.ItemID);
                            var bq:int = int(it.iQty);
                            sh1 = (sh1 + bid) | 0;
                            sh2 = (sh2 ^ ((bid * 16777619) + i)) | 0;
                            qh = (qh + ((bid * 31) ^ bq)) | 0;
                        }
                    }
                    out.s = bLen + ":" + sh1 + ":" + sh2;
                    out.q = String(qh);
                } else {
                    var myAv:Object = _gameRoot.world.myAvatar;
                    if (myAv == null) return;
                    var iArr:Array = (myAv.items is Array) ? (myAv.items as Array) : null;
                    var hArr:Array = (myAv.houseitems is Array) ? (myAv.houseitems as Array) : null;
                    var iLen:int = (iArr != null) ? iArr.length : 0;
                    var hLen:int = (hArr != null) ? hArr.length : 0;
                    for (i = 0; i < iLen; i++) {
                        it = iArr[i];
                        if (it != null) {
                            var iid:int = int(it.ItemID);
                            var iq:int = int(it.iQty);
                            var ieq:int = (it.bEquip == 1 || it.bEquip === true || it.bWear == 1 || it.bWear === true) ? 1 : 0;
                            sh1 = (sh1 + iid + (ieq << 24)) | 0;
                            sh2 = (sh2 ^ ((iid * 16777619) + (ieq << 29))) | 0;
                            qh = (qh + ((iid * 31) ^ iq)) | 0;
                        }
                    }
                    var hh1:int = 0;
                    var hh2:int = 0;
                    for (i = 0; i < hLen; i++) {
                        it = hArr[i];
                        if (it != null) {
                            var hid:int = int(it.ItemID);
                            var hq:int = int(it.iQty);
                            hh1 = (hh1 + hid) | 0;
                            hh2 = (hh2 ^ ((hid * 16777619) + i)) | 0;
                            qh = (qh + ((hid * 31) ^ hq)) | 0;
                        }
                    }
                    out.s = iLen + ":" + sh1 + ":" + sh2 + "|" + hLen + ":" + hh1 + ":" + hh2;
                    out.q = String(qh);
                }
            } catch (e:*) {}
        }

        private function refreshBankSideActiveRowQuantities(bSt:Object, side:Object):void {
            var active:Object = side.activeRows;
            var view:Array = side.filteredItems as Array;
            if (active == null || view == null) return;
            for (var k:String in active) {
                var idx:int = int(k);
                if (idx < 0 || idx >= view.length) continue;
                var row:Sprite = active[k] as Sprite;
                var item:Object = view[idx];
                if (row == null || item == null) continue;
                var info:Object = _bankUiMap[row];
                var curQty:int = int(item.iQty);
                if (info == null || info.lastQty != curQty) {
                    bindBankRow(bSt, side, row, item, idx);
                }
            }
        }

        private function updateBankSide(bSt:Object, side:Object, now:int, forceCheck:Boolean = false):Boolean {
            var changed:Boolean = false;
            var searchFired:Boolean = false;
            if (side.searchDebounceAt > 0 && now >= side.searchDebounceAt) {
                side.searchDebounceAt = 0;
                if (side.searchText != side.pendingSearchText) {
                    side.searchText = side.pendingSearchText;
                    side.scrollY = 0;
                    side.anchorIdx = -1;
                    side.dirty = true;
                    searchFired = true;
                }
            }

            // O(1) fast-path: skip full 3,000+ item hash on steady battle frames unless length changed,
            // a transfer/swap is active, user mutated filter/search, or the periodic safety interval elapsed.
            var rawLen:int = getBankRawLength(side.isBank);
            var lenChanged:Boolean = (rawLen != side.lastRawLen);
            var fastSync:Boolean = (_bankTransferQueue.length > 0 || _bankPendingSwap != null || _frameCounter <= side.fastSyncUntilFrame);
            var sigInterval:int = fastSync ? 4 : (side.isBank ? 45 : 15);
            var shouldCheckSig:Boolean = forceCheck
                || lenChanged
                || (side.lastStructSig == "")
                || ((_frameCounter - side.lastSigCheckFrame) >= sigInterval);

            var structChanged:Boolean = false;
            if (shouldCheckSig) {
                side.lastSigCheckFrame = _frameCounter;
                side.lastRawLen = rawLen;
                computeBankRawSignatures(side.isBank, _bankSigScratch);
                var structSig:String = String(_bankSigScratch.s);
                var qtySig:String = String(_bankSigScratch.q);

                if (structSig != side.lastStructSig) {
                    side.lastStructSig = structSig;
                    side.lastQtySig = qtySig;
                    structChanged = true;
                    changed = true;
                    refreshConsumableMapIfNeeded();
                    side.sourceItems = buildBankMasterArray(side.isBank);
                    rebuildSideRarityCounts(side);
                    pruneBankSideSelection(side, side.sourceItems as Array);
                    side.lastFilterSig = "";
                    if (bSt.dropdownMenu != null && bSt.dropdownSide == side) {
                        openBankRarityDropdown(bSt, side);
                    }
                } else if (qtySig != side.lastQtySig) {
                    // Quantity-only change (e.g. battle drops / potion stack tick):
                    // skip full sort/filter/rarity rebuild; only rebind visible rows whose iQty changed!
                    side.lastQtySig = qtySig;
                    refreshBankSideActiveRowQuantities(bSt, side);
                }
            }

            var favVer:int = getFavStoreVersion();
            var favChanged:Boolean = (favVer != side.lastFavVer);
            if (!structChanged && !side.dirty && !searchFired && !favChanged && !forceCheck) {
                return changed;
            }

            side.dirty = false;
            side.lastFavVer = favVer;

            var catDef:Object = BANK_CATS[side.catIdx];
            var catId:String = String(catDef.id);
            var viewSig:String = side.lastStructSig + "|" + favVer + "|" + catId + "|" + side.rarityFilter + "|"
                + (side.filterAC ? "1" : "0") + (side.filterGold ? "1" : "0")
                + (side.filterLegend ? "1" : "0") + (side.filterFav ? "1" : "0")
                + "|" + side.searchText;

            if (viewSig != side.lastViewSig) {
                side.lastViewSig = viewSig;
                changed = true;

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
            return changed;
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
                    ? ("To Bank (" + qLen + ")")
                    : ((invCnt > 0) ? ("\u2190 To Bank " + invCnt) : "\u2190 To Bank");
                drawBankCenterButton(depBtn, depTf, depEn, false, di.w, di.h);
            }

            var wdBtn:Sprite = bSt.btnWithdraw as Sprite;
            var wdTf:TextField = bSt.btnWithdrawTf as TextField;
            if (wdBtn != null && wdTf != null && _bankUiMap[wdBtn] != null) {
                var wi:Object = _bankUiMap[wdBtn];
                var wdEn:Boolean = (bankCnt > 0 && qLen == 0);
                wdTf.text = (qLen > 0 && _bankTransferDir == "withdraw")
                    ? ("To Inv (" + qLen + ")")
                    : ((bankCnt > 0) ? ("To Inv " + bankCnt + " \u2192") : "To Inv \u2192");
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
            _bankUiMap[row] = { kind: "bankRow", bSt: bSt, side: side, itemIdx: -1, lastQty: -1 };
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
            if (info != null) {
                info.itemIdx = idx;
                info.lastQty = int(item.iQty);
            }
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
            if (info == null) return;
            var txt:String = TextField(ev.currentTarget).text;
            var now:int = getTimer();
            if (info.kind == "searchBothInput" && info.bSt != null) {
                var bSt:Object = info.bSt;
                if (bSt.bothSearchPh != null) (bSt.bothSearchPh as TextField).visible = (txt.length == 0);
                if (bSt.bothSearchClearBtn != null) (bSt.bothSearchClearBtn as Sprite).visible = (txt.length > 0);
                var sides:Array = [bSt.bankSide, bSt.invSide];
                for (var i:int = 0; i < sides.length; i++) {
                    var sd:Object = sides[i];
                    if (sd == null) continue;
                    if (sd.searchTf != null) TextField(sd.searchTf).text = txt;
                    if (sd.searchPh != null) (sd.searchPh as TextField).visible = (txt.length == 0);
                    if (sd.searchClearBtn != null) (sd.searchClearBtn as Sprite).visible = (txt.length > 0);
                    sd.pendingSearchText = txt;
                    sd.searchDebounceAt = now + BANK_SEARCH_DEBOUNCE_MS;
                }
                return;
            }
            if (info.side == null) return;
            var side:Object = info.side;
            side.pendingSearchText = txt;
            side.searchDebounceAt = now + BANK_SEARCH_DEBOUNCE_MS;
            if (side.searchPh != null) (side.searchPh as TextField).visible = (txt.length == 0);
            if (side.searchClearBtn != null) (side.searchClearBtn as Sprite).visible = (txt.length > 0);
        }

        private function onBankSearchFocus(ev:FocusEvent):void {
            var info:Object = _bankUiMap[ev.currentTarget];
            if (info == null) return;
            var txt:String = TextField(ev.currentTarget).text;
            if (info.kind == "searchBothInput" && info.bSt != null) {
                if (info.bSt.bothSearchPh != null) {
                    (info.bSt.bothSearchPh as TextField).visible = (txt.length == 0 && ev.type != FocusEvent.FOCUS_IN);
                }
                return;
            }
            if (info.side == null) return;
            var side:Object = info.side;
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
            side.dirty = true;
            updateBankSide(bSt, side, getTimer(), false);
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
                    side.dirty = true;
                }
                closeBankDropdown(bSt);
                updateBankSide(bSt, side, getTimer(), false);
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
                side.dirty = true;
                updateBankSide(bSt, side, getTimer(), false);
            } else if (kind == "chipGold") {
                side.filterGold = !side.filterGold;
                if (side.filterGold) side.filterAC = false;
                side.scrollY = 0;
                side.dirty = true;
                updateBankSide(bSt, side, getTimer(), false);
            } else if (kind == "chipLegend") {
                side.filterLegend = !side.filterLegend;
                side.scrollY = 0;
                side.dirty = true;
                updateBankSide(bSt, side, getTimer(), false);
            } else if (kind == "chipFav") {
                side.filterFav = !side.filterFav;
                side.scrollY = 0;
                side.dirty = true;
                updateBankSide(bSt, side, getTimer(), false);
            } else if (kind == "searchBothClear") {
                if (bSt.bothSearchTf != null) TextField(bSt.bothSearchTf).text = "";
                if (bSt.bothSearchPh != null) (bSt.bothSearchPh as TextField).visible = true;
                if (bSt.bothSearchClearBtn != null) (bSt.bothSearchClearBtn as Sprite).visible = false;
                var bothSides:Array = [bSt.bankSide, bSt.invSide];
                var nowClr:int = getTimer();
                for (var bi:int = 0; bi < bothSides.length; bi++) {
                    var bsd:Object = bothSides[bi];
                    if (bsd == null) continue;
                    if (bsd.searchTf != null) TextField(bsd.searchTf).text = "";
                    if (bsd.searchPh != null) (bsd.searchPh as TextField).visible = true;
                    if (bsd.searchClearBtn != null) (bsd.searchClearBtn as Sprite).visible = false;
                    bsd.searchText = "";
                    bsd.pendingSearchText = "";
                    bsd.searchDebounceAt = 0;
                    bsd.scrollY = 0;
                    bsd.dirty = true;
                    updateBankSide(bSt, bsd, nowClr, false);
                }
            } else if (kind == "searchClear") {
                if (side.searchTf != null) TextField(side.searchTf).text = "";
                if (side.searchPh != null) (side.searchPh as TextField).visible = true;
                if (side.searchClearBtn != null) (side.searchClearBtn as Sprite).visible = false;
                side.searchText = "";
                side.pendingSearchText = "";
                side.searchDebounceAt = 0;
                side.scrollY = 0;
                side.dirty = true;
                updateBankSide(bSt, side, getTimer(), false);
            } else if (kind == "cat") {
                side.catIdx = int(info.idx);
                side.scrollY = 0;
                side.anchorIdx = -1;
                side.dirty = true;
                updateBankSide(bSt, side, getTimer(), false);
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
                markBankFastSync(bSt);
                syncBankCenterControls(bSt);
                return;
            }

            _bankTransferQueue.length = 0;
            for (var i:int = 0; i < itemsToMove.length; i++) {
                _bankTransferQueue.push({ item: itemsToMove[i], side: side, dir: dir });
            }
            _bankTransferDir = dir;
            _bankTransferNextAt = 0;
            markBankFastSync(bSt);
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
                markBankFastSync(_bankFrameList[i]);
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
                markBankFastSync(bSt);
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

        // =====================================================================
        // CODEX VOICE: Options "Codex" Tab + Overhead Avatar Speaker Indicators
        // =====================================================================

        private function callVoiceCs(action:String, arg:String = ""):void {
            _voiceCmdSeq++;
            var seqPayload:String = _voiceCmdSeq + "|" + action + "|" + arg;
            // Path 1: Guaranteed _store command queue (immune to ExternalInterface drops/sandbox quirks)
            if (_store != null) {
                try {
                    if (action == "uiOpen") {
                        _store["__grimCodexVoiceUiOpen"] = (arg == "1" || arg == "true") ? "1" : "0";
                    }
                    _voiceCmdQueue.push(seqPayload);
                    if (_voiceCmdQueue.length > 24) {
                        _voiceCmdQueue.splice(0, _voiceCmdQueue.length - 24);
                    }
                    _store["__grimCodexVoiceCmdQ"] = _voiceCmdQueue.join("\n");
                    _store["__grimCodexVoiceCmdRev"] = _voiceCmdSeq;
                } catch (eStore:*) {}
            }
            // Path 2: Instant ExternalInterface push (<1ms latency)
            try {
                if (ExternalInterface.available) {
                    var res:Object = ExternalInterface.call("codexVoice", seqPayload);
                    if (res != null) {
                        parseVoicePayload(String(res));
                        refreshAllOptVoiceUis();
                    }
                }
            } catch (e:*) {}
        }

        private function pollVoiceStoreFromCs():void {
            if (_store == null) return;
            try {
                if ("__grimCodexVoiceRev" in _store) {
                    var rev:int = int(_store["__grimCodexVoiceRev"]);
                    if (rev != _voiceRevSeen) {
                        _voiceRevSeen = rev;
                        var raw:String = String(_store["__grimCodexVoiceLive"] || "");
                        if (raw.length > 0) {
                            parseVoicePayload(raw);
                            refreshAllOptVoiceUis();
                        }
                    }
                }
            } catch (e:*) {}
        }

        private function parseVoicePayload(raw:String):void {
            if (raw == null || raw.length == 0) return;
            var lines:Array = raw.split("\n");
            for (var i:int = 0; i < lines.length; i++) {
                var line:String = String(lines[i]);
                var eq:int = line.indexOf("=");
                if (eq <= 0) continue;
                var k:String = line.substr(0, eq);
                var v:String = line.substr(eq + 1);
                var recentLocalCmd:Boolean = (_voiceLocalCmdAt > 0 && (getTimer() - _voiceLocalCmdAt) < 300);
                if (k == "en") { if (!recentLocalCmd) _voiceEnabled = (v == "1"); }
                else if (k == "run") _voiceRunning = (v == "1");
                else if (k == "mut") { if (!recentLocalCmd) _voiceMuted = (v == "1"); }
                else if (k == "def") { if (!recentLocalCmd) _voiceDeafened = (v == "1"); }
                else if (k == "lpb") { if (!recentLocalCmd) _voiceLoopback = (v == "1"); }
                else if (k == "ns") { if (!recentLocalCmd) _voiceNoiseSuppress = (v == "1"); }
                else if (k == "bst") { if (_voiceDragTarget == null) _voiceBoost = int(v); }
                else if (k == "vol") { if (_voiceDragTarget == null) _voiceVolume = int(v); }
                else if (k == "mic") _voiceMicIdx = int(v);
                else if (k == "lvl") _voiceMicLevel = int(v);
                else if (k == "self") _voiceSelfSpeaking = (v == "1");
                else if (k == "st") _voiceStatus = v;
                else if (k == "cell") _voiceCell = v;
                else if (k == "peers") {
                    _voicePeers = [];
                    _voicePeersMap = {};
                    if (v.length > 0) {
                        var pArr:Array = v.split(",");
                        for (var pi:int = 0; pi < pArr.length; pi++) {
                            var pn:String = String(pArr[pi]);
                            if (pn.length > 0) {
                                _voicePeers.push(pn);
                                _voicePeersMap[pn.toLowerCase()] = true;
                            }
                        }
                    }
                } else if (k == "speak") {
                    _voiceSpeakMap = {};
                    if (v.length > 0) {
                        var sArr:Array = v.split(",");
                        for (var si:int = 0; si < sArr.length; si++) {
                            var sn:String = String(sArr[si]);
                            if (sn.length > 0) _voiceSpeakMap[sn.toLowerCase()] = true;
                        }
                    }
                } else if (k == "muted") {
                    _voiceMutedMap = {};
                    if (v.length > 0) {
                        var mArr:Array = v.split(",");
                        for (var mi:int = 0; mi < mArr.length; mi++) {
                            var mn:String = String(mArr[mi]);
                            if (mn.length > 0) _voiceMutedMap[mn.toLowerCase()] = true;
                        }
                    }
                } else if (k == "deaf") {
                    _voiceDeafMap = {};
                    if (v.length > 0) {
                        var dArr:Array = v.split(",");
                        for (var di:int = 0; di < dArr.length; di++) {
                            var dn:String = String(dArr[di]);
                            if (dn.length > 0) _voiceDeafMap[dn.toLowerCase()] = true;
                        }
                    }
                } else if (k == "mics") {
                    _voiceMics = (v.length > 0) ? v.split("\t") : [];
                }
            }
        }

        private function extractTabLabel(obj:DisplayObject, depth:int = 0):String {
            if (obj == null || depth > 3) return "";
            if (obj is TextField) {
                var tfTxt:String = String(TextField(obj).text || "").replace(/^\s+|\s+$/g, "").toLowerCase();
                if (tfTxt.length > 0) return tfTxt;
            }
            if (obj is StaticText) {
                var stTxt:String = String(StaticText(obj).text || "").replace(/^\s+|\s+$/g, "").toLowerCase();
                if (stTxt.length > 0) return stTxt;
            }
            if (obj is SimpleButton) {
                var sb:SimpleButton = obj as SimpleButton;
                var upLbl:String = extractTabLabel(sb.upState, depth + 1);
                if (upLbl.length > 0) return upLbl;
                var ovLbl:String = extractTabLabel(sb.overState, depth + 1);
                if (ovLbl.length > 0) return ovLbl;
            }
            var doc:DisplayObjectContainer = obj as DisplayObjectContainer;
            if (doc != null) {
                var n:int = doc.numChildren;
                for (var i:int = 0; i < n; i++) {
                    var res:String = extractTabLabel(doc.getChildAt(i), depth + 1);
                    if (res.length > 0) return res;
                }
            }
            // Fallback to instance name (e.g. btnGeneral / tabGeneral / mcGeneral)
            var nm:String = (obj.name != null) ? obj.name.toLowerCase() : "";
            if (nm == "btngeneral" || nm == "tabgeneral" || nm == "general") return "general";
            if (nm == "btngameplay" || nm == "tabgameplay" || nm == "gameplay") return "gameplay";
            if (nm == "btnchat" || nm == "tabchat" || nm == "chat") return "chat";
            if (nm == "btnaccount" || nm == "tabaccount" || nm == "account") return "account";
            return "";
        }

        private function findFirstTextField(obj:DisplayObjectContainer):TextField {
            if (obj == null) return null;
            var n:int = obj.numChildren;
            for (var i:int = 0; i < n; i++) {
                var ch:DisplayObject = obj.getChildAt(i);
                if (ch is TextField) return ch as TextField;
                if (ch is DisplayObjectContainer) {
                    var nested:TextField = findFirstTextField(ch as DisplayObjectContainer);
                    if (nested != null) return nested;
                }
            }
            return null;
        }

        private function detectOptionsTabs(doc:DisplayObjectContainer):Array {
            if (doc == null || !doc.visible || doc.stage == null || doc.numChildren < 4) return null;
            var tabGen:DisplayObject = null;
            var tabGame:DisplayObject = null;
            var tabChat:DisplayObject = null;
            var tabAcc:DisplayObject = null;
            var n:int = doc.numChildren;
            for (var i:int = 0; i < n; i++) {
                var ch:DisplayObject = doc.getChildAt(i);
                if (ch == null || !ch.visible) continue;
                if (ch.name != null && ch.name.indexOf("__grim") == 0) continue;
                if (!(ch is DisplayObjectContainer) && !(ch is SimpleButton)) continue;
                var lbl:String = extractTabLabel(ch, 0);
                if (lbl == "general") tabGen = ch;
                else if (lbl == "gameplay") tabGame = ch;
                else if (lbl == "chat") tabChat = ch;
                else if (lbl == "account") tabAcc = ch;
            }
            if (tabGen != null && tabGame != null && tabChat != null && tabAcc != null) {
                return [tabGen, tabGame, tabChat, tabAcc];
            }
            return null;
        }

        private function scanOptionsSubtree(rootDoc:DisplayObjectContainer, depth:int, found:Array):void {
            if (rootDoc == null || !rootDoc.visible || rootDoc.stage == null || depth > 4) return;
            var tabs:Array = detectOptionsTabs(rootDoc);
            if (tabs != null) {
                found.push(rootDoc);
                if (_optFrames[rootDoc] == null) {
                    var oSt:Object = createOptVoiceState(rootDoc, tabs);
                    _optFrames[rootDoc] = oSt;
                    _optFrameList.push(oSt);
                }
                return;
            }
            var n:int = rootDoc.numChildren;
            for (var i:int = 0; i < n; i++) {
                var ch:DisplayObject = rootDoc.getChildAt(i);
                if (ch == null || !ch.visible || !(ch is DisplayObjectContainer)) continue;
                if (ch.name != null && ch.name.indexOf("__grim") == 0) continue;
                scanOptionsSubtree(ch as DisplayObjectContainer, depth + 1, found);
            }
        }

        private function checkOptionsPreRender():void {
            if (_gameRoot == null) return;
            var mcORoot:DisplayObjectContainer = _cachedMcORoot;
            var mcOUi:DisplayObjectContainer = _cachedMcOUi;
            var popupDoc:DisplayObjectContainer = _hookedPopup;
            var refreshRefs:Boolean = _optDirty || _uiDirty || _popupDirty || (_optFrameList.length > 0)
                || (popupDoc == null) || ((_frameCounter - _lastOptRefFrame) >= 30);
            if (refreshRefs) {
                _lastOptRefFrame = _frameCounter;
                mcORoot = null;
                mcOUi = null;
                try {
                    if ("mcO" in _gameRoot) mcORoot = _gameRoot["mcO"] as DisplayObjectContainer;
                    var uiObj:Object = (_hookedUi != null) ? _hookedUi : (("ui" in _gameRoot) ? _gameRoot["ui"] : null);
                    if (uiObj != null) {
                        if ("mcO" in uiObj) mcOUi = uiObj["mcO"] as DisplayObjectContainer;
                        if (popupDoc == null && "mcPopup" in uiObj) popupDoc = uiObj["mcPopup"] as DisplayObjectContainer;
                    }
                } catch (e0:*) {}
                _cachedMcORoot = mcORoot;
                _cachedMcOUi = mcOUi;
            }

            var hasRootMcO:Boolean = (mcORoot != null && mcORoot.visible && mcORoot.stage != null);
            var hasUiMcO:Boolean = (mcOUi != null && mcOUi.visible && mcOUi.stage != null);
            var hasPopup:Boolean = (popupDoc != null && popupDoc.visible && popupDoc.numChildren > 0);

            var sig:int = (hasRootMcO ? (1 + mcORoot.numChildren * 8) : 0)
                        + (hasUiMcO ? (2 + mcOUi.numChildren * 256) : 0)
                        + (hasPopup ? (4 + popupDoc.numChildren * 4096) : 0);

            // O(1) zero-allocation fast path when Options is closed and nothing changed
            if (_optFrameList.length == 0 && ((!hasRootMcO && !hasUiMcO && !hasPopup) || (!_optDirty && sig == _optLastSig))) {
                _optLastSig = sig;
                _optDirty = false;
                return;
            }

            // Steady-state fast path while Options is already open and structure hasn't changed
            if (_optFrameList.length > 0 && !_optDirty && sig == _optLastSig) {
                var allAlive:Boolean = true;
                for (var ki:int = 0; ki < _optFrameList.length; ki++) {
                    var oSt0:Object = _optFrameList[ki];
                    var oFrm0:DisplayObject = oSt0.container as DisplayObject;
                    if (oFrm0 == null || !oFrm0.visible || oFrm0.stage == null) {
                        allAlive = false;
                        break;
                    }
                    updateOptVoiceState(oSt0);
                }
                if (allAlive) return;
            }

            _optLastSig = sig;
            _optDirty = false;
            scanLiveOptionsPanels(mcORoot, hasRootMcO, mcOUi, hasUiMcO, popupDoc, hasPopup);
        }

        private function scanLiveOptionsPanels(mcORoot:DisplayObjectContainer, hasRootMcO:Boolean, mcOUi:DisplayObjectContainer, hasUiMcO:Boolean, popupDoc:DisplayObjectContainer, hasPopup:Boolean):void {
            if (!hasRootMcO && !hasUiMcO && !hasPopup && _optFrameList.length == 0) {
                return;
            }

            _foundOptFrames.length = 0;
            try {
                if (hasRootMcO) scanOptionsSubtree(mcORoot, 0, _foundOptFrames);
                if (hasUiMcO) scanOptionsSubtree(mcOUi, 0, _foundOptFrames);
                if (hasPopup) scanOptionsSubtree(popupDoc, 0, _foundOptFrames);
            } catch (eScan:*) {}

            // Prune closed/hidden Options panels
            for (var oi:int = _optFrameList.length - 1; oi >= 0; oi--) {
                var oSt:Object = _optFrameList[oi];
                var oFrm:DisplayObject = oSt.container as DisplayObject;
                if (oFrm == null || !oFrm.visible || oFrm.stage == null || _foundOptFrames.indexOf(oFrm) < 0) {
                    disposeOptVoiceState(oSt);
                    if (oFrm != null) delete _optFrames[oFrm];
                    _optFrameList.splice(oi, 1);
                } else {
                    updateOptVoiceState(oSt);
                }
            }
        }

        private function createOptVoiceState(doc:DisplayObjectContainer, tabs:Array):Object {
            var b0:Rectangle = DisplayObject(tabs[0]).getBounds(doc);
            var b3:Rectangle = DisplayObject(tabs[3]).getBounds(doc);
            var barLeft:Number = Math.round(b0.left);
            var barRight:Number = Math.round(b3.right);
            var barTop:Number = Math.round(b3.top) + 1;
            var barH:Number = Math.max(20, Math.round(b3.height) - 1);
            var totalW:Number = Math.max(260, barRight - barLeft);
            var gap:Number = 2;
            var slotW:Number = Math.floor((totalW - gap * 4) / 5);

            // Visual overlay container for tabs 0..3 (non-interactive, crisp un-squished text)
            var tabVisuals:Sprite = new Sprite();
            tabVisuals.name = "__grimCodexTabVisuals";
            tabVisuals.x = barLeft;
            tabVisuals.y = barTop;
            tabVisuals.mouseEnabled = false;
            tabVisuals.mouseChildren = false;
            doc.addChild(tabVisuals);

            var nativeLabels:Array = ["General", "Gameplay", "Chat", "Account"];
            var visTabs:Array = [];
            var origTabsMeta:Array = [];
            for (var i:int = 0; i < 4; i++) {
                var nt:DisplayObject = tabs[i] as DisplayObject;
                var nb:Rectangle = nt.getBounds(doc);
                var origSx:Number = nt.scaleX;
                var origX:Number = nt.x;
                var origAlpha:Number = nt.alpha;
                var ratio:Number = slotW / Math.max(1, nb.width);
                if (ratio < 0.99) {
                    nt.scaleX = origSx * ratio;
                }
                var nb2:Rectangle = nt.getBounds(doc);
                var targetLeft:Number = barLeft + i * (slotW + gap);
                nt.x += (targetLeft - nb2.left);
                // Make native tab transparent so our crisp un-squished tab bar shows while keeping native click hitbox!
                nt.alpha = 0;

                // Ensure native hitbox sits ABOVE tabVisuals so clicks always hit AQW's real tab
                try { doc.setChildIndex(nt, doc.numChildren - 1); } catch (eZi:*) {}

                // Build crisp un-squished visual tab for slot i
                var vTab:Sprite = new Sprite();
                vTab.x = i * (slotW + gap);
                vTab.y = 0;
                var vTf:TextField = new TextField();
                vTf.selectable = false;
                vTf.mouseEnabled = false;
                vTf.defaultTextFormat = new TextFormat("Arial", 11, 0xEFEFEF, false, null, null, null, null, "center");
                vTf.text = String(nativeLabels[i]);
                vTf.width = slotW;
                vTf.height = 17;
                vTf.x = 0;
                vTf.y = Math.round((barH - 16) * 0.5);
                vTab.addChild(vTf);
                tabVisuals.addChild(vTab);
                visTabs.push({ sp: vTab, tf: vTf, w: slotW, h: barH });

                origTabsMeta.push({ tab: nt, origSx: origSx, origX: origX, origAlpha: origAlpha });
                nt.addEventListener(MouseEvent.CLICK, onNativeOptTabClick, false, 10, false);
                nt.addEventListener(MouseEvent.MOUSE_OVER, onNativeOptTabOver, false, 0, false);
                nt.addEventListener(MouseEvent.MOUSE_OUT, onNativeOptTabOut, false, 0, false);
            }

            // Build 5th "Codex" tab right next to Account, flush with original barRight
            var codexX:Number = barLeft + 4 * (slotW + gap);
            var codexW:Number = Math.max(slotW, Math.round(barRight - codexX));
            var codexTab:Sprite = new Sprite();
            codexTab.name = "__grimCodexOptTab";
            codexTab.x = codexX;
            codexTab.y = barTop;
            codexTab.buttonMode = true;
            codexTab.useHandCursor = true;
            codexTab.mouseChildren = false;

            var tabTf:TextField = new TextField();
            tabTf.selectable = false;
            tabTf.mouseEnabled = false;
            tabTf.defaultTextFormat = new TextFormat("Arial", 11, 0xEFEFEF, false, null, null, null, null, "center");
            tabTf.text = "Codex";
            tabTf.width = codexW;
            tabTf.height = 17;
            tabTf.x = 0;
            tabTf.y = Math.round((barH - 16) * 0.5);
            codexTab.addChild(tabTf);
            doc.addChild(codexTab);

            // Compute content panel bounds strictly inside Options frame & above ping/version footer
            var docBounds:Rectangle = doc.getBounds(doc);
            var panelX:Number = Math.round(barLeft) + 2;
            var panelY:Number = Math.round(barTop + barH) + 5;
            var panelW:Number = Math.round(totalW) - 4;
            var panelH:Number = Math.max(276, Math.min(298, Math.round((docBounds.bottom - panelY) - 46)));

            var panel:Sprite = new Sprite();
            panel.name = "__grimCodexOptPanel";
            panel.x = panelX;
            panel.y = panelY;
            panel.visible = false;
            doc.addChild(panel);

            var oSt:Object = {
                container: doc,
                nativeTabs: tabs,
                origTabsMeta: origTabsMeta,
                tabVisuals: tabVisuals,
                visTabs: visTabs,
                codexTab: codexTab,
                codexTabTf: tabTf,
                tabW: codexW,
                tabH: barH,
                barTop: barTop,
                barBottom: barTop + barH,
                panel: panel,
                panelY: panelY,
                panelW: panelW,
                panelH: panelH,
                active: false,
                activeTabIdx: 0,
                hoverTabIdx: -1,
                tabHover: false,
                hiddenChildren: [],
                ui: {}
            };

            _voiceUiMap[codexTab] = { type: "codexTab", oSt: oSt, idx: 4 };
            codexTab.addEventListener(MouseEvent.CLICK, onCodexOptTabClick, false, 0, false);
            codexTab.addEventListener(MouseEvent.MOUSE_OVER, onCodexOptTabOver, false, 0, false);
            codexTab.addEventListener(MouseEvent.MOUSE_OUT, onCodexOptTabOut, false, 0, false);
            for (var ti:int = 0; ti < 4; ti++) {
                _voiceUiMap[tabs[ti]] = { type: "nativeTab", oSt: oSt, idx: ti };
            }

            buildCodexVoicePanelUi(oSt);
            drawCodexOptTab(oSt);
            return oSt;
        }

        private function drawRoundedTopTab(g:Graphics, w:Number, h:Number, r:Number, fillTop:uint, fillBot:uint, borderCol:uint):void {
            g.clear();
            var mtx:Matrix = new Matrix();
            mtx.createGradientBox(w, h, Math.PI * 0.5, 0, 0);
            g.beginGradientFill(GradientType.LINEAR, [fillTop, fillBot], [1, 1], [0, 255], mtx);
            g.lineStyle(1, borderCol, 0.9);
            g.moveTo(0, h);
            g.lineTo(0, r);
            g.curveTo(0, 0, r, 0);
            g.lineTo(w - r, 0);
            g.curveTo(w, 0, w, r);
            g.lineTo(w, h);
            g.lineTo(0, h);
            g.endFill();
        }

        private function drawCodexOptTab(oSt:Object):void {
            // Draw crisp un-squished visuals for the 4 native tabs
            var visTabs:Array = oSt.visTabs as Array;
            var actIdx:int = oSt.active ? 4 : int(oSt.activeTabIdx);
            var hovIdx:int = int(oSt.hoverTabIdx);
            if (visTabs != null) {
                for (var vi:int = 0; vi < visTabs.length; vi++) {
                    var vt:Object = visTabs[vi];
                    var vsp:Sprite = vt.sp as Sprite;
                    var vw:Number = Number(vt.w);
                    var vh:Number = Number(vt.h);
                    if (vsp == null) continue;
                    if (vi == actIdx) {
                        drawRoundedTopTab(vsp.graphics, vw, vh, 7, 0x646468, 0x4A4A4E, 0x84848A);
                    } else if (vi == hovIdx) {
                        drawRoundedTopTab(vsp.graphics, vw, vh, 7, 0x2A2A2E, 0x16161A, 0x626268);
                    } else {
                        drawRoundedTopTab(vsp.graphics, vw, vh, 7, 0x151518, 0x08080A, 0x3E3E44);
                    }
                }
            }

            // Draw the 5th Codex tab identically
            var tab:Sprite = oSt.codexTab as Sprite;
            if (tab == null) return;
            var w:Number = Number(oSt.tabW);
            var h:Number = Number(oSt.tabH);
            var g:Graphics = tab.graphics;
            if (oSt.active) {
                drawRoundedTopTab(g, w, h, 7, 0x646468, 0x4A4A4E, 0x84848A);
            } else if (oSt.tabHover) {
                drawRoundedTopTab(g, w, h, 7, 0x2A2A2E, 0x16161A, 0x626268);
            } else {
                drawRoundedTopTab(g, w, h, 7, 0x151518, 0x08080A, 0x3E3E44);
            }
            // Small green/red active voice dot on right side of tab
            if (_voiceEnabled && _voiceRunning) {
                g.lineStyle(0, 0, 0);
                g.beginFill((_voiceMuted || _voiceDeafened) ? 0xEF4444 : 0x2EE86B, 1);
                g.drawCircle(w - 6, 6, 2.3);
                g.endFill();
            }
        }

        private function drawVoiceBtn(btn:Sprite, w:Number, h:Number, topCol:uint, botCol:uint, borderCol:uint):void {
            var g:Graphics = btn.graphics;
            g.clear();
            g.beginFill(topCol, 1.0);
            g.drawRoundRect(0, 0, w, h, 4, 4);
            g.endFill();
        }

        private function makeVoiceButton(label:String, x:Number, y:Number, w:Number, h:Number, fontSize:int = 11):Object {
            var btn:Sprite = new Sprite();
            btn.x = x;
            btn.y = y;
            btn.buttonMode = true;
            btn.useHandCursor = true;
            btn.mouseChildren = false;
            var tf:TextField = new TextField();
            tf.selectable = false;
            tf.mouseEnabled = false;
            tf.defaultTextFormat = new TextFormat("Arial", fontSize, 0xFFFFFF, true, null, null, null, null, "center");
            tf.text = label;
            tf.width = w;
            tf.height = fontSize + 6;
            tf.x = 0;
            tf.y = Math.round((h - tf.height) * 0.5);
            btn.addChild(tf);
            return { btn: btn, tf: tf, w: w, h: h };
        }

        private function makeVoiceLabel(text:String, x:Number, y:Number, w:Number, size:int = 11, color:uint = 0xE5E5E5, bold:Boolean = false, align:String = "left"):TextField {
            var tf:TextField = new TextField();
            tf.selectable = false;
            tf.mouseEnabled = false;
            tf.defaultTextFormat = new TextFormat("Arial", size, color, bold, null, null, null, null, align);
            tf.text = text;
            tf.x = x;
            tf.y = y;
            tf.width = w;
            tf.height = size + 7;
            return tf;
        }

        private function drawVoicePillSwitch(pill:Sprite, w:Number, h:Number, isOn:Boolean, tf:TextField):void {
            var g:Graphics = pill.graphics;
            g.clear();
            var r:Number = h * 0.5;
            g.beginFill(isOn ? 0x1E8E46 : 0x2F2F38, 1.0);
            g.drawRoundRect(0, 0, w, h, h, h);
            g.endFill();

            // Sliding circular thumb
            var thumbR:Number = r - 3;
            var thumbX:Number = isOn ? (w - r) : r;
            g.lineStyle(0, 0, 0);
            g.beginFill(0xFFFFFF, 0.98);
            g.drawCircle(thumbX, r, thumbR);
            g.endFill();

            if (tf != null) {
                tf.text = isOn ? "ON" : "OFF";
                tf.x = isOn ? 6 : (h - 2);
                tf.width = w - h - 4;
            }
        }

        private function isCodexOptKeyEnabled(optKey:String):Boolean {
            if (optKey == "hp") return _optHpBarEnabled;
            if (optKey == "bossNotif") return _optBossNotifEnabled;
            if (optKey == "focus") return _optFocusIconEnabled;
            if (optKey == "shopOwned") return _optShopOwnedEnabled;
            if (optKey == "keepWindow") return _optKeepWindowEnabled;
            if (optKey == "deathIface") return _optDeathIfaceEnabled;
            return false;
        }

        private function drawCodexUiRow(rowMeta:Object):void {
            if (rowMeta == null || rowMeta.row == null) return;
            var row:Sprite = rowMeta.row as Sprite;
            var rw:Number = Number(rowMeta.w);
            var rh:Number = Number(rowMeta.h);
            var hov:Boolean = Boolean(rowMeta.hover);
            var checked:Boolean = isCodexOptKeyEnabled(String(rowMeta.key));

            var g:Graphics = row.graphics;
            g.clear();
            g.beginFill(hov ? 0x22222A : 0x16161C, 1.0);
            g.drawRoundRect(0, 0, rw, rh, 4, 4);
            g.endFill();

            // Right checkbox (flat solid square, zero border)
            var boxSz:Number = 20;
            var bx:Number = rw - 30;
            var by:Number = Math.round((rh - boxSz) * 0.5);
            g.beginFill(checked ? 0x1E7A4C : 0x2C2C36, 1.0);
            g.drawRoundRect(bx, by, boxSz, boxSz, 3, 3);
            g.endFill();

            if (checked) {
                g.lineStyle(2.4, 0xFFFFFF, 1.0, false, "normal", CapsStyle.ROUND, JointStyle.ROUND);
                g.moveTo(bx + 4.5, by + 10.2);
                g.lineTo(bx + 8.6, by + 14.5);
                g.lineTo(bx + 15.6, by + 5.8);
            }
        }

        private function refreshCodexIfaceRows(oSt:Object):void {
            if (oSt == null || oSt.ui == null || oSt.ui.ifaceRows == null) return;
            var rows:Array = oSt.ui.ifaceRows as Array;
            for (var i:int = 0; i < rows.length; i++) {
                drawCodexUiRow(rows[i]);
            }
        }

        private function drawCodexSubTabs(oSt:Object):void {
            if (oSt == null || oSt.ui == null) return;
            var ui:Object = oSt.ui;
            var btns:Array = [ui.subBtnVoice, ui.subBtnIface];
            for (var i:int = 0; i < btns.length; i++) {
                var bObj:Object = btns[i];
                if (bObj == null || bObj.btn == null) continue;
                var isAct:Boolean = (_codexSubTabIdx == i);
                if (isAct) {
                    drawVoiceBtn(bObj.btn, bObj.w, bObj.h, 0x8C6520, 0x8C6520, 0x8C6520);
                    TextField(bObj.tf).textColor = 0xFFFFFF;
                } else {
                    drawVoiceBtn(bObj.btn, bObj.w, bObj.h, 0x24242B, 0x24242B, 0x24242B);
                    TextField(bObj.tf).textColor = 0xB8B8C4;
                }
            }
        }

        private function onCodexSubTabClick(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            ev.stopPropagation();
            try { if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click"); } catch (e0:*) {}
            var newIdx:int = int(info.subIdx);
            if (_codexSubTabIdx != newIdx) {
                hideTooltip();
                removeVoiceSliderDrag();
                _codexSubTabIdx = newIdx;
                refreshOptVoiceUi(info.oSt);
            }
        }

        private function getCodexOptTooltip(optKey:String):String {
            if (optKey == "hp") {
                return "Replaces the overhead player HP bar (shown when [V] is active) with a slimmer, clearer bar and displays a centered red X when defeated.";
            }
            if (optKey == "bossNotif") {
                return "Shows bold warning ribbons and live alerts for boss mechanics and battle messages so important cues are easier to spot mid-fight.";
            }
            if (optKey == "focus") {
                return "Replaces the default Focus/taunt aura icon with a clean single-ring timer (12/3/6/9 clock) and Decay with a custom high-contrast skull icon.";
            }
            if (optKey == "shopOwned") {
                return "Displays compact Bag and Bank badges with owned stack counts directly on Shop, Merge Shop, and Quest reward rows.";
            }
            if (optKey == "keepWindow") {
                return "Automatically re-opens Inventory, Bank, Shop, Merge Shop, and Quest windows with their scroll position and filters when moving between cells in the same map or house. Closes normally when changing maps or pressing Close/Esc.";
            }
            if (optKey == "deathIface") {
                return "When ON, replaces AQW's default respawn screen with the minimalist Elden Ring-style YOU DIED overlay and removes death-screen ads. When OFF, restores AQW's default death & respawn screen.";
            }
            return "";
        }

        private function onCodexUiRowOver(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.rowMeta == null) return;
            info.rowMeta.hover = true;
            drawCodexUiRow(info.rowMeta);
            var tip:String = getCodexOptTooltip(String(info.rowMeta.key));
            if (tip != "") {
                try {
                    if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                        _gameRoot.ui.ToolTip.openWith({"str": tip});
                    }
                } catch (eTip:*) {}
            }
        }

        private function onCodexUiRowOut(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.rowMeta == null) return;
            info.rowMeta.hover = false;
            drawCodexUiRow(info.rowMeta);
            hideTooltip();
        }

        private function onCodexUiRowClick(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.rowMeta == null) return;
            ev.stopPropagation();
            try { if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click"); } catch (e0:*) {}
            var key:String = String(info.rowMeta.key);
            if (key == "hp") {
                _optHpBarEnabled = !_optHpBarEnabled;
                if (!_optHpBarEnabled) {
                    cleanupAllHpOverlays();
                } else {
                    updateOverheadHpOverlays();
                }
            } else if (key == "bossNotif") {
                _optBossNotifEnabled = !_optBossNotifEnabled;
                if (!_optBossNotifEnabled) {
                    cleanupAllBossNotifs();
                } else {
                    ensureBossNotifHook();
                }
            } else if (key == "focus") {
                _optFocusIconEnabled = !_optFocusIconEnabled;
                if (!_optFocusIconEnabled) {
                    disableFocusIconMod();
                } else {
                    _focusDirty = true;
                    _focusResyncDim = true;
                    _focusLastContainerScan = -999;
                }
            } else if (key == "shopOwned") {
                _optShopOwnedEnabled = !_optShopOwnedEnabled;
                if (!_optShopOwnedEnabled) {
                    cleanupAllShopOwnedBadges();
                } else {
                    _shopOwnedDirty = true;
                    _lastShopOwnedFrame = -999;
                }
            } else if (key == "keepWindow") {
                _optKeepWindowEnabled = !_optKeepWindowEnabled;
                if (!_optKeepWindowEnabled) {
                    resetKeepWindowState(true);
                }
            } else if (key == "deathIface") {
                _optDeathIfaceEnabled = !_optDeathIfaceEnabled;
                syncDeathOverlayToEngine();
                if (!_optDeathIfaceEnabled) {
                    restoreDeathScreenAds();
                } else {
                    _popupDirty = true;
                }
            }
            saveLocalPref();
            for (var i:int = 0; i < _optFrameList.length; i++) {
                refreshCodexIfaceRows(_optFrameList[i]);
            }
        }

        private function buildCodexVoicePanelUi(oSt:Object):void {
            var panel:Sprite = oSt.panel as Sprite;
            var pw:Number = Number(oSt.panelW);
            var ph:Number = Number(oSt.panelH);
            var ui:Object = oSt.ui;
            var innerW:Number = pw - 20;

            // Opaque AQW dark backdrop
            var bg:Graphics = panel.graphics;
            bg.clear();
            bg.beginFill(0x0B0B0D, 0.98);
            bg.lineStyle(1, 0x3A3528, 0.9);
            bg.drawRoundRect(0, 0, pw, ph, 6, 6);
            bg.endFill();

            // Sub-tab switcher at top: [ Voice ] [ Interface ]
            var subGap:Number = 6;
            var subW1:Number = Math.floor((innerW - subGap) * 0.5);
            var subW2:Number = innerW - subW1 - subGap;
            var subBtnVoice:Object = makeVoiceButton("Voice", 10, 6, subW1, 22, 11);
            var subBtnIface:Object = makeVoiceButton("Interface", 10 + subW1 + subGap, 6, subW2, 22, 11);
            panel.addChild(subBtnVoice.btn);
            panel.addChild(subBtnIface.btn);
            _voiceUiMap[subBtnVoice.btn] = { type: "codexSubTab", subIdx: 0, oSt: oSt };
            _voiceUiMap[subBtnIface.btn] = { type: "codexSubTab", subIdx: 1, oSt: oSt };
            subBtnVoice.btn.addEventListener(MouseEvent.CLICK, onCodexSubTabClick, false, 0, false);
            subBtnIface.btn.addEventListener(MouseEvent.CLICK, onCodexSubTabClick, false, 0, false);

            bg.lineStyle(1, 0x26262E, 0.95);
            bg.moveTo(8, 32); bg.lineTo(pw - 8, 32);

            // --- Sub-tab 0: Voice ---
            var voiceWrap:Sprite = new Sprite();
            voiceWrap.x = 0;
            voiceWrap.y = 34;
            panel.addChild(voiceWrap);

            var vwBg:Graphics = voiceWrap.graphics;
            vwBg.lineStyle(1, 0x26262B, 0.9);
            vwBg.moveTo(8, 34); vwBg.lineTo(pw - 8, 34);

            // Row 0: Clean Header + Pill ON/OFF Toggle
            var titleTf:TextField = makeVoiceLabel("CODEX VOICE", 10, 4, 120, 12, 0xE2BA5B, true);
            voiceWrap.addChild(titleTf);

            var statusTf:TextField = makeVoiceLabel("Off", 10, 18, pw - 96, 9, 0x9898A6, false);
            voiceWrap.addChild(statusTf);

            var pillW:Number = 64;
            var pillH:Number = 22;
            var voicePill:Sprite = new Sprite();
            voicePill.x = pw - pillW - 10;
            voicePill.y = 5;
            voicePill.buttonMode = true;
            voicePill.useHandCursor = true;
            voicePill.mouseChildren = false;
            var pillTf:TextField = makeVoiceLabel("OFF", 20, 3, pillW - 26, 10, 0xFFFFFF, true, "center");
            voicePill.addChild(pillTf);
            voiceWrap.addChild(voicePill);
            _voiceUiMap[voicePill] = { type: "toggleEnable", oSt: oSt };
            voicePill.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);

            // Minimal OFF state view (shown when Voice is OFF)
            var offWrap:Sprite = new Sprite();
            offWrap.x = 10;
            offWrap.y = 40;
            voiceWrap.addChild(offWrap);

            var offIcon:Shape = new Shape();
            offIcon.x = Math.round(innerW * 0.5);
            offIcon.y = 54;
            var og:Graphics = offIcon.graphics;
            og.beginFill(0x16161C, 1);
            og.lineStyle(1.5, 0x3C3C48, 0.9);
            og.drawCircle(0, 0, 22);
            og.endFill();
            og.lineStyle(0, 0, 0);
            og.beginFill(0x7C8292, 0.9);
            og.drawRect(-10, -4, 5, 8);
            og.moveTo(-5, -4);
            og.lineTo(3, -10);
            og.lineTo(3, 10);
            og.lineTo(-5, 4);
            og.endFill();
            og.lineStyle(1.8, 0x7C8292, 0.7, false, "normal", CapsStyle.ROUND);
            og.moveTo(6, -5); og.curveTo(10, 0, 6, 5);
            offWrap.addChild(offIcon);

            offWrap.addChild(makeVoiceLabel("Voice Chat is OFF", 0, 84, innerW, 12, 0xDCDCE4, true, "center"));
            var offHint:TextField = makeVoiceLabel("Turn ON the pill switch above to talk with\nplayers in the same cell.", 8, 104, innerW - 16, 10, 0x8C8C9A, false, "center");
            offHint.multiline = true;
            offHint.wordWrap = true;
            offHint.height = 36;
            offWrap.addChild(offHint);

            // Active Voice Controls container (shown only when Voice is ON)
            var onWrap:Sprite = new Sprite();
            onWrap.x = 0;
            onWrap.y = 0;
            onWrap.visible = false;
            voiceWrap.addChild(onWrap);

            // Section dividers inside onWrap (compacted cleanly to fit inside ph - 34)
            var ogDiv:Graphics = onWrap.graphics;
            ogDiv.lineStyle(1, 0x222228, 0.9);
            ogDiv.moveTo(8, 66); ogDiv.lineTo(pw - 8, 66);
            ogDiv.moveTo(8, 112); ogDiv.lineTo(pw - 8, 112);
            ogDiv.moveTo(8, 179); ogDiv.lineTo(pw - 8, 179);

            // Row 1: Mute | Deafen | Krisp Noise Suppress
            var btnGap:Number = 6;
            var btn3W:Number = Math.floor((innerW - btnGap * 2) / 3);
            var btnMute:Object = makeVoiceButton("Mute", 10, 40, btn3W, 22, 10);
            var btnDeafen:Object = makeVoiceButton("Deafen", 10 + btn3W + btnGap, 40, btn3W, 22, 10);
            var btnNoise:Object = makeVoiceButton("Suppress: ON", 10 + (btn3W + btnGap) * 2, 40, innerW - (btn3W + btnGap) * 2, 22, 10);
            onWrap.addChild(btnMute.btn);
            onWrap.addChild(btnDeafen.btn);
            onWrap.addChild(btnNoise.btn);

            _voiceUiMap[btnMute.btn] = { type: "toggleMute", oSt: oSt };
            _voiceUiMap[btnDeafen.btn] = { type: "toggleDeafen", oSt: oSt };
            _voiceUiMap[btnNoise.btn] = { type: "toggleNoise", oSt: oSt };
            btnMute.btn.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);
            btnDeafen.btn.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);
            btnNoise.btn.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);

            // Row 2: Microphone selector + Loopback toggle
            onWrap.addChild(makeVoiceLabel("Microphone", 10, 70, 85, 10, 0xC8A95A, true));
            var btnLoop:Object = makeVoiceButton("Loopback: OFF", pw - 104, 69, 94, 16, 10);
            onWrap.addChild(btnLoop.btn);
            _voiceUiMap[btnLoop.btn] = { type: "toggleLoopback", oSt: oSt };
            btnLoop.btn.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);

            var btnMicPrev:Object = makeVoiceButton("<", 10, 88, 24, 20, 12);
            var btnMicNext:Object = makeVoiceButton(">", pw - 34, 88, 24, 20, 12);
            onWrap.addChild(btnMicPrev.btn);
            onWrap.addChild(btnMicNext.btn);
            _voiceUiMap[btnMicPrev.btn] = { type: "micPrev", oSt: oSt };
            _voiceUiMap[btnMicNext.btn] = { type: "micNext", oSt: oSt };
            btnMicPrev.btn.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);
            btnMicNext.btn.addEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick, false, 0, false);

            var micBoxW:Number = pw - 76;
            var micBox:Sprite = new Sprite();
            micBox.x = 38;
            micBox.y = 88;
            micBox.graphics.beginFill(0x16161A, 1);
            micBox.graphics.lineStyle(1, 0x3A3A42, 1);
            micBox.graphics.drawRoundRect(0, 0, micBoxW, 20, 4, 4);
            micBox.graphics.endFill();
            var micTf:TextField = makeVoiceLabel("Loading Microphones...", 6, 2, micBoxW - 12, 10, 0xF0F0F0, false, "center");
            micBox.addChild(micTf);
            onWrap.addChild(micBox);

            // Row 3: Input Boost Slider (0-300%) + VU Meter
            var boostLbl:TextField = makeVoiceLabel("Input Boost: 100%", 10, 115, innerW, 10, 0xDEDEDE, true);
            onWrap.addChild(boostLbl);

            var sliderW:Number = innerW;
            var boostTrack:Sprite = new Sprite();
            boostTrack.x = 10;
            boostTrack.y = 129;
            boostTrack.buttonMode = true;
            boostTrack.useHandCursor = true;
            onWrap.addChild(boostTrack);
            _voiceUiMap[boostTrack] = { type: "sliderBoost", oSt: oSt, w: sliderW };
            boostTrack.addEventListener(MouseEvent.MOUSE_DOWN, onVoiceSliderDown, false, 0, false);

            var vuBar:Shape = new Shape();
            vuBar.x = 10;
            vuBar.y = 143;
            onWrap.addChild(vuBar);

            // Row 4: Output Volume Slider (0-300%)
            var volLbl:TextField = makeVoiceLabel("Output Volume: 100%", 10, 152, innerW, 10, 0xDEDEDE, true);
            onWrap.addChild(volLbl);

            var volTrack:Sprite = new Sprite();
            volTrack.x = 10;
            volTrack.y = 166;
            volTrack.buttonMode = true;
            volTrack.useHandCursor = true;
            onWrap.addChild(volTrack);
            _voiceUiMap[volTrack] = { type: "sliderVolume", oSt: oSt, w: sliderW };
            volTrack.addEventListener(MouseEvent.MOUSE_DOWN, onVoiceSliderDown, false, 0, false);

            // Row 5: Peers in Cell list
            var peersHdr:TextField = makeVoiceLabel("Peers in Cell (0)", 10, 182, innerW, 10, 0xC8A95A, true);
            onWrap.addChild(peersHdr);

            var peersBoxH:Number = Math.max(38, (ph - 34) - 204);
            var peersBox:Sprite = new Sprite();
            peersBox.x = 10;
            peersBox.y = 197;
            peersBox.graphics.beginFill(0x121216, 1);
            peersBox.graphics.lineStyle(1, 0x2E2E36, 1);
            peersBox.graphics.drawRoundRect(0, 0, innerW, peersBoxH, 4, 4);
            peersBox.graphics.endFill();
            onWrap.addChild(peersBox);

            var peersTf:TextField = makeVoiceLabel("No active peers in this cell.", 8, 4, innerW - 16, 10, 0x9999A5, false);
            peersTf.multiline = true;
            peersTf.wordWrap = true;
            peersTf.height = peersBoxH - 8;
            peersBox.addChild(peersTf);

            // --- Sub-tab 1: Interface ---
            var ifaceWrap:Sprite = new Sprite();
            ifaceWrap.x = 0;
            ifaceWrap.y = 34;
            ifaceWrap.visible = false;
            panel.addChild(ifaceWrap);

            ifaceWrap.addChild(makeVoiceLabel("CODEX INTERFACE", 12, 6, innerW, 12, 0xE2BA5B, true));
            var ig:Graphics = ifaceWrap.graphics;
            ig.lineStyle(1, 0x26262E, 0.9);
            ig.moveTo(8, 26); ig.lineTo(pw - 8, 26);

            var defs:Array = [
                { key: "hp", label: "Health Bar" },
                { key: "bossNotif", label: "Battle-Text Notification" },
                { key: "focus", label: "Focus & Decay Icons" },
                { key: "shopOwned", label: "Quantity Items Indicator" },
                { key: "keepWindow", label: "Keep Popups Window in Map" },
                { key: "deathIface", label: "Respawn Interface" }
            ];
            var ifaceRows:Array = [];
            var rowH:Number = 29;
            var startY:Number = 32;
            var rowGap:Number = 5;
            for (var ri:int = 0; ri < defs.length; ri++) {
                var def:Object = defs[ri];
                var rowSp:Sprite = new Sprite();
                rowSp.x = 10;
                rowSp.y = startY + ri * (rowH + rowGap);
                rowSp.buttonMode = true;
                rowSp.useHandCursor = true;
                rowSp.mouseChildren = false;
                var lbl:TextField = makeVoiceLabel(String(def.label), 12, Math.round((rowH - 18) * 0.5), innerW - 52, 12, 0xF2F2F2, false);
                rowSp.addChild(lbl);
                ifaceWrap.addChild(rowSp);

                var rowMeta:Object = { row: rowSp, key: def.key, w: innerW, h: rowH, hover: false, oSt: oSt };
                ifaceRows.push(rowMeta);
                drawCodexUiRow(rowMeta);

                _voiceUiMap[rowSp] = { type: "toggleCodexOpt", rowMeta: rowMeta, oSt: oSt };
                rowSp.addEventListener(MouseEvent.CLICK, onCodexUiRowClick, false, 0, false);
                rowSp.addEventListener(MouseEvent.MOUSE_OVER, onCodexUiRowOver, false, 0, false);
                rowSp.addEventListener(MouseEvent.MOUSE_OUT, onCodexUiRowOut, false, 0, false);
            }

            ui.subBtnVoice = subBtnVoice;
            ui.subBtnIface = subBtnIface;
            ui.voiceWrap = voiceWrap;
            ui.ifaceWrap = ifaceWrap;
            ui.ifaceRows = ifaceRows;
            ui.statusTf = statusTf;
            ui.voicePill = voicePill;
            ui.pillTf = pillTf;
            ui.pillW = pillW;
            ui.pillH = pillH;
            ui.offWrap = offWrap;
            ui.onWrap = onWrap;
            ui.btnMute = btnMute;
            ui.btnDeafen = btnDeafen;
            ui.btnNoise = btnNoise;
            ui.btnLoop = btnLoop;
            ui.btnMicPrev = btnMicPrev;
            ui.btnMicNext = btnMicNext;
            ui.micTf = micTf;
            ui.boostLbl = boostLbl;
            ui.boostTrack = boostTrack;
            ui.vuBar = vuBar;
            ui.volLbl = volLbl;
            ui.volTrack = volTrack;
            ui.sliderW = sliderW;
            ui.peersHdr = peersHdr;
            ui.peersTf = peersTf;

            drawVoiceBtn(btnMicPrev.btn, btnMicPrev.w, btnMicPrev.h, 0x3A3A44, 0x222228, 0x62626E);
            drawVoiceBtn(btnMicNext.btn, btnMicNext.w, btnMicNext.h, 0x3A3A44, 0x222228, 0x62626E);
            refreshOptVoiceUi(oSt);
        }

        private function drawSliderTrack(track:Sprite, w:Number, pct:Number, fillCol:uint):void {
            var g:Graphics = track.graphics;
            g.clear();
            // Invisible hit area
            g.beginFill(0x000000, 0.001);
            g.drawRect(0, -3, w, 16);
            g.endFill();
            // Track background
            g.beginFill(0x222228, 1);
            g.lineStyle(1, 0x454550, 1);
            g.drawRoundRect(0, 2, w, 6, 3, 3);
            g.endFill();
            // Filled portion
            var clamped:Number = Math.max(0, Math.min(1, pct));
            var fw:Number = Math.max(0, w * clamped);
            if (fw > 1) {
                g.lineStyle(0, 0, 0);
                g.beginFill(fillCol, 1);
                g.drawRoundRect(0, 2, fw, 6, 3, 3);
                g.endFill();
            }
            // Thumb knob
            var tx:Number = Math.max(5, Math.min(w - 5, fw));
            g.lineStyle(1, 0xFFF2C6, 0.95);
            g.beginFill(0xC99A32, 1);
            g.drawCircle(tx, 5, 5.5);
            g.endFill();
        }

        private function refreshAllOptVoiceUis():void {
            for (var i:int = 0; i < _optFrameList.length; i++) {
                refreshOptVoiceUi(_optFrameList[i]);
            }
        }

        private function refreshOptVoiceUi(oSt:Object):void {
            if (oSt == null) return;
            drawCodexOptTab(oSt);
            if (!oSt.active) return;

            var ui:Object = oSt.ui;
            if (ui == null) return;

            drawCodexSubTabs(oSt);
            var isVoiceSub:Boolean = (_codexSubTabIdx == 0);
            if (ui.voiceWrap != null) Sprite(ui.voiceWrap).visible = isVoiceSub;
            if (ui.ifaceWrap != null) Sprite(ui.ifaceWrap).visible = !isVoiceSub;
            if (!isVoiceSub) {
                refreshCodexIfaceRows(oSt);
                return;
            }

            // Update pill switch + status subtitle
            drawVoicePillSwitch(ui.voicePill as Sprite, Number(ui.pillW), Number(ui.pillH), _voiceEnabled, ui.pillTf as TextField);
            var statusText:String = "Voice Off";
            if (_voiceEnabled) {
                statusText = _voiceRunning ? _voiceStatus : "Connecting...";
                if (_voiceRunning && _voiceCell.length > 0) statusText += " • " + _voiceCell;
            }
            TextField(ui.statusTf).text = statusText;
            TextField(ui.statusTf).textColor = (_voiceEnabled && _voiceRunning) ? 0x6EE79A : 0x9898A6;

            // Toggle clean minimal OFF view vs full active controls
            Sprite(ui.offWrap).visible = !_voiceEnabled;
            Sprite(ui.onWrap).visible = _voiceEnabled;
            if (!_voiceEnabled) return;

            // Buttons: Mute, Deafen, Noise Suppress
            var mutObj:Object = ui.btnMute;
            TextField(mutObj.tf).text = _voiceMuted ? "Muted" : "Mute";
            if (_voiceMuted) {
                drawVoiceBtn(mutObj.btn, mutObj.w, mutObj.h, 0xB82828, 0x6E1212, 0xFF7B7B);
            } else {
                drawVoiceBtn(mutObj.btn, mutObj.w, mutObj.h, 0x35353E, 0x1F1F25, 0x666672);
            }

            var defObj:Object = ui.btnDeafen;
            TextField(defObj.tf).text = _voiceDeafened ? "Deafened" : "Deafen";
            if (_voiceDeafened) {
                drawVoiceBtn(defObj.btn, defObj.w, defObj.h, 0xB82828, 0x6E1212, 0xFF7B7B);
            } else {
                drawVoiceBtn(defObj.btn, defObj.w, defObj.h, 0x35353E, 0x1F1F25, 0x666672);
            }

            var nsObj:Object = ui.btnNoise;
            TextField(nsObj.tf).text = _voiceNoiseSuppress ? "Suppress: ON" : "Suppress: OFF";
            if (_voiceNoiseSuppress) {
                drawVoiceBtn(nsObj.btn, nsObj.w, nsObj.h, 0x1D7D5C, 0x104C38, 0x4CE3B0);
            } else {
                drawVoiceBtn(nsObj.btn, nsObj.w, nsObj.h, 0x35353E, 0x1F1F25, 0x666672);
            }

            var lpbObj:Object = ui.btnLoop;
            TextField(lpbObj.tf).text = _voiceLoopback ? "Loopback: ON" : "Loopback: OFF";
            if (_voiceLoopback) {
                drawVoiceBtn(lpbObj.btn, lpbObj.w, lpbObj.h, 0x267A9E, 0x164C64, 0x6BC9F2);
            } else {
                drawVoiceBtn(lpbObj.btn, lpbObj.w, lpbObj.h, 0x2C2C34, 0x1A1A20, 0x555562);
            }

            // Mic label
            var micName:String = "No Microphone Detected";
            if (_voiceMics != null && _voiceMics.length > 0) {
                var idx:int = Math.max(0, Math.min(_voiceMics.length - 1, _voiceMicIdx));
                micName = String(_voiceMics[idx]);
                if (micName.length > 28) micName = micName.substr(0, 26) + "..";
            }
            TextField(ui.micTf).text = micName;

            // Sliders (both 0-300%) & VU meter
            var sw:Number = Number(ui.sliderW);
            TextField(ui.boostLbl).text = "Input Boost: " + _voiceBoost + "%";
            drawSliderTrack(ui.boostTrack as Sprite, sw, _voiceBoost / 300, 0xD4A238);

            var vu:Shape = ui.vuBar as Shape;
            if (vu != null) {
                var vg:Graphics = vu.graphics;
                vg.clear();
                vg.beginFill(0x18181D, 1);
                vg.drawRoundRect(0, 0, sw, 4, 2, 2);
                vg.endFill();
                if (_voiceEnabled && _voiceRunning && !_voiceMuted && _voiceMicLevel > 0) {
                    var vw:Number = Math.max(2, sw * Math.min(1, _voiceMicLevel / 100));
                    var vCol:uint = (_voiceMicLevel > 80) ? 0xEF4444 : ((_voiceMicLevel > 55) ? 0xF5B942 : 0x2EE86B);
                    vg.beginFill(vCol, 1);
                    vg.drawRoundRect(0, 0, vw, 4, 2, 2);
                    vg.endFill();
                }
            }

            TextField(ui.volLbl).text = "Output Volume: " + _voiceVolume + "%";
            drawSliderTrack(ui.volTrack as Sprite, sw, _voiceVolume / 300, 0x2EE86B);

            // Peers list
            var pCount:int = (_voicePeers != null) ? _voicePeers.length : 0;
            TextField(ui.peersHdr).text = "Peers in Cell (" + pCount + ")";
            if (pCount == 0) {
                TextField(ui.peersTf).htmlText = "<font color='#888894'>No other Codex Voice peers in this cell.</font>";
            } else {
                var html:String = "";
                for (var pi:int = 0; pi < pCount; pi++) {
                    var pname:String = String(_voicePeers[pi]);
                    var pLow:String = pname.toLowerCase();
                    var isDeafP:Boolean = Boolean(_voiceDeafMap[pLow]);
                    var isMuteP:Boolean = Boolean(_voiceMutedMap[pLow]);
                    var isSpk:Boolean = Boolean(_voiceSpeakMap[pLow]);
                    if (pi > 0) html += "<br>";
                    if (isDeafP) {
                        html += "<font color='#F87171'>&#9679; " + pname + " (Deafened)</font>";
                    } else if (isMuteP) {
                        html += "<font color='#F87171'>&#9679; " + pname + " (Muted)</font>";
                    } else if (isSpk) {
                        html += "<font color='#2EE86B'><b>&#9679; " + pname + " (Speaking)</b></font>";
                    } else {
                        html += "<font color='#C2C8D0'>&#9679; " + pname + "</font>";
                    }
                }
                TextField(ui.peersTf).htmlText = html;
            }
        }

        private function setCodexOptTabActive(oSt:Object, active:Boolean):void {
            if (oSt == null || oSt.active == active) return;
            oSt.active = active;
            var doc:DisplayObjectContainer = oSt.container as DisplayObjectContainer;
            var panel:Sprite = oSt.panel as Sprite;
            var nTabs:Array = oSt.nativeTabs as Array;

            if (active) {
                // Hide ONLY native tab content children strictly inside the content area (preserve gold frame & ping footer)
                oSt.hiddenChildren = [];
                if (doc != null) {
                    var barBottom:Number = Number(oSt.barBottom);
                    var pY:Number = Number(oSt.panelY);
                    var pH:Number = Number(oSt.panelH);
                    var n:int = doc.numChildren;
                    for (var i:int = 0; i < n; i++) {
                        var ch:DisplayObject = doc.getChildAt(i);
                        if (ch == null || ch == panel || ch == oSt.codexTab || ch == oSt.tabVisuals) continue;
                        if (nTabs != null && nTabs.indexOf(ch) >= 0) continue;
                        if (!ch.visible) continue;
                        var cb:Rectangle = ch.getBounds(doc);
                        if (cb.top >= barBottom - 6 && cb.bottom <= pY + pH + 14 && cb.height < pH + 30) {
                            oSt.hiddenChildren.push(ch);
                            ch.visible = false;
                        }
                    }
                    // Bring Codex panel, tab visuals, native hitboxes, and Codex tab to front cleanly
                    if (panel != null) {
                        panel.visible = true;
                        doc.setChildIndex(panel, doc.numChildren - 1);
                    }
                    if (oSt.tabVisuals != null && DisplayObject(oSt.tabVisuals).parent == doc) {
                        doc.setChildIndex(oSt.tabVisuals as DisplayObject, doc.numChildren - 1);
                    }
                    if (nTabs != null) {
                        for (var ntIdx:int = 0; ntIdx < nTabs.length; ntIdx++) {
                            var ntObj:DisplayObject = nTabs[ntIdx] as DisplayObject;
                            if (ntObj != null && ntObj.parent == doc) doc.setChildIndex(ntObj, doc.numChildren - 1);
                        }
                    }
                    if (oSt.codexTab != null) {
                        doc.setChildIndex(oSt.codexTab as DisplayObject, doc.numChildren - 1);
                    }
                }
                callVoiceCs("uiOpen", "1");
                refreshOptVoiceUi(oSt);
            } else {
                if (panel != null) panel.visible = false;
                var hidden:Array = oSt.hiddenChildren as Array;
                if (hidden != null) {
                    for (var hi:int = 0; hi < hidden.length; hi++) {
                        try { DisplayObject(hidden[hi]).visible = true; } catch (eH:*) {}
                    }
                    oSt.hiddenChildren = [];
                }
                removeVoiceSliderDrag();
                drawCodexOptTab(oSt);
                callVoiceCs("uiOpen", "0");
            }
        }

        private function updateOptVoiceState(oSt:Object):void {
            if (oSt == null) return;
            var doc:DisplayObjectContainer = oSt.container as DisplayObjectContainer;
            if (doc == null) return;
            var nTabs:Array = oSt.nativeTabs as Array;
            // Ensure transparent native tab hitboxes stay on top of tabVisuals
            if (oSt.tabVisuals != null && DisplayObject(oSt.tabVisuals).parent == doc) {
                var visIdx:int = doc.getChildIndex(oSt.tabVisuals as DisplayObject);
                if (nTabs != null) {
                    for (var ti:int = 0; ti < nTabs.length; ti++) {
                        var nt:DisplayObject = nTabs[ti] as DisplayObject;
                        if (nt != null && nt.parent == doc) {
                            if (nt.alpha != 0) nt.alpha = 0;
                            if (doc.getChildIndex(nt) < visIdx) {
                                doc.setChildIndex(nt, doc.numChildren - 1);
                            }
                        }
                    }
                }
            }
            if (!oSt.active) return;
            var panel:Sprite = oSt.panel as Sprite;
            if (panel != null && panel.parent == doc) {
                var numCh:int = doc.numChildren;
                var needReorder:Boolean = (doc.getChildIndex(panel) < numCh - 7);
                if (!needReorder && oSt.codexTab != null && DisplayObject(oSt.codexTab).parent == doc && doc.getChildIndex(oSt.codexTab as DisplayObject) != numCh - 1) {
                    needReorder = true;
                }
                if (needReorder) {
                    doc.setChildIndex(panel, numCh - 1);
                    if (oSt.tabVisuals != null && DisplayObject(oSt.tabVisuals).parent == doc) {
                        doc.setChildIndex(oSt.tabVisuals as DisplayObject, numCh - 1);
                    }
                    if (nTabs != null) {
                        for (var tj:int = 0; tj < nTabs.length; tj++) {
                            var nt2:DisplayObject = nTabs[tj] as DisplayObject;
                            if (nt2 != null && nt2.parent == doc) doc.setChildIndex(nt2, numCh - 1);
                        }
                    }
                    if (oSt.codexTab != null && DisplayObject(oSt.codexTab).parent == doc) {
                        doc.setChildIndex(oSt.codexTab as DisplayObject, numCh - 1);
                    }
                }
            }
        }

        private function disposeOptVoiceState(oSt:Object):void {
            if (oSt == null) return;
            if (oSt.active) {
                setCodexOptTabActive(oSt, false);
            }
            removeVoiceSliderDrag();
            var tab:Sprite = oSt.codexTab as Sprite;
            if (tab != null) {
                try {
                    tab.removeEventListener(MouseEvent.CLICK, onCodexOptTabClick);
                    tab.removeEventListener(MouseEvent.MOUSE_OVER, onCodexOptTabOver);
                    tab.removeEventListener(MouseEvent.MOUSE_OUT, onCodexOptTabOut);
                    if (tab.parent != null) tab.parent.removeChild(tab);
                } catch (e0:*) {}
                delete _voiceUiMap[tab];
            }
            var panel:Sprite = oSt.panel as Sprite;
            if (panel != null) {
                try {
                    if (panel.parent != null) panel.parent.removeChild(panel);
                } catch (e1:*) {}
            }
            var tabVis:Sprite = oSt.tabVisuals as Sprite;
            if (tabVis != null) {
                try { if (tabVis.parent != null) tabVis.parent.removeChild(tabVis); } catch (eV:*) {}
            }
            var origMeta:Array = oSt.origTabsMeta as Array;
            if (origMeta != null) {
                for (var mi:int = 0; mi < origMeta.length; mi++) {
                    var meta:Object = origMeta[mi];
                    if (meta == null || meta.tab == null) continue;
                    try {
                        var mt:DisplayObject = meta.tab as DisplayObject;
                        mt.scaleX = Number(meta.origSx);
                        mt.x = Number(meta.origX);
                        mt.alpha = Number(meta.origAlpha);
                    } catch (eMeta:*) {}
                }
            }
            var tabs:Array = oSt.nativeTabs as Array;
            if (tabs != null) {
                for (var i:int = 0; i < tabs.length; i++) {
                    var nt:DisplayObject = tabs[i] as DisplayObject;
                    if (nt != null) {
                        try {
                            nt.removeEventListener(MouseEvent.CLICK, onNativeOptTabClick);
                            nt.removeEventListener(MouseEvent.MOUSE_OVER, onNativeOptTabOver);
                            nt.removeEventListener(MouseEvent.MOUSE_OUT, onNativeOptTabOut);
                        } catch (e2:*) {}
                        delete _voiceUiMap[nt];
                    }
                }
            }
            var ui:Object = oSt.ui;
            if (ui != null) {
                if (ui.subBtnVoice != null && ui.subBtnVoice.btn != null) {
                    try { Sprite(ui.subBtnVoice.btn).removeEventListener(MouseEvent.CLICK, onCodexSubTabClick); } catch (eSV:*) {}
                    delete _voiceUiMap[ui.subBtnVoice.btn];
                }
                if (ui.subBtnIface != null && ui.subBtnIface.btn != null) {
                    try { Sprite(ui.subBtnIface.btn).removeEventListener(MouseEvent.CLICK, onCodexSubTabClick); } catch (eSI:*) {}
                    delete _voiceUiMap[ui.subBtnIface.btn];
                }
                if (ui.ifaceRows is Array) {
                    var iRows:Array = ui.ifaceRows as Array;
                    for (var ir:int = 0; ir < iRows.length; ir++) {
                        var rm2:Object = iRows[ir];
                        if (rm2 != null && rm2.row != null) {
                            var rSp2:Sprite = rm2.row as Sprite;
                            try {
                                rSp2.removeEventListener(MouseEvent.CLICK, onCodexUiRowClick);
                                rSp2.removeEventListener(MouseEvent.MOUSE_OVER, onCodexUiRowOver);
                                rSp2.removeEventListener(MouseEvent.MOUSE_OUT, onCodexUiRowOut);
                            } catch (eIR:*) {}
                            delete _voiceUiMap[rSp2];
                        }
                    }
                }
                if (ui.voicePill != null) {
                    try { Sprite(ui.voicePill).removeEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick); } catch (eP:*) {}
                    delete _voiceUiMap[ui.voicePill];
                }
                var btnKeys:Array = ["btnMute", "btnDeafen", "btnNoise", "btnLoop", "btnMicPrev", "btnMicNext"];
                for (var bi:int = 0; bi < btnKeys.length; bi++) {
                    var bObj:Object = ui[btnKeys[bi]];
                    if (bObj != null && bObj.btn != null) {
                        try { Sprite(bObj.btn).removeEventListener(MouseEvent.CLICK, onCodexVoiceBtnClick); } catch (e3:*) {}
                        delete _voiceUiMap[bObj.btn];
                    }
                }
                if (ui.boostTrack != null) {
                    try { Sprite(ui.boostTrack).removeEventListener(MouseEvent.MOUSE_DOWN, onVoiceSliderDown); } catch (e4:*) {}
                    delete _voiceUiMap[ui.boostTrack];
                }
                if (ui.volTrack != null) {
                    try { Sprite(ui.volTrack).removeEventListener(MouseEvent.MOUSE_DOWN, onVoiceSliderDown); } catch (e5:*) {}
                    delete _voiceUiMap[ui.volTrack];
                }
            }
        }

        private function cleanupAllVoiceOptions():void {
            hideTooltip();
            for (var i:int = _optFrameList.length - 1; i >= 0; i--) {
                var oSt:Object = _optFrameList[i];
                disposeOptVoiceState(oSt);
                if (oSt != null && oSt.container != null) delete _optFrames[oSt.container];
            }
            _optFrameList.length = 0;
        }

        private function onCodexOptTabClick(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            ev.stopPropagation();
            try { if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click"); } catch (e0:*) {}
            setCodexOptTabActive(info.oSt, true);
        }

        private function onCodexOptTabOver(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            info.oSt.tabHover = true;
            drawCodexOptTab(info.oSt);
        }

        private function onCodexOptTabOut(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            info.oSt.tabHover = false;
            drawCodexOptTab(info.oSt);
        }

        private function onNativeOptTabClick(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            info.oSt.activeTabIdx = int(info.idx);
            if (info.oSt.active) {
                setCodexOptTabActive(info.oSt, false);
            } else {
                drawCodexOptTab(info.oSt);
            }
        }

        private function onNativeOptTabOver(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            info.oSt.hoverTabIdx = int(info.idx);
            drawCodexOptTab(info.oSt);
        }

        private function onNativeOptTabOut(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null || info.oSt == null) return;
            if (info.oSt.hoverTabIdx == int(info.idx)) {
                info.oSt.hoverTabIdx = -1;
                drawCodexOptTab(info.oSt);
            }
        }

        private function onCodexVoiceBtnClick(ev:MouseEvent):void {
            var info:Object = _voiceUiMap[ev.currentTarget];
            if (info == null) return;
            ev.stopPropagation();
            try { if (_gameRoot != null && _gameRoot.mixer != null) _gameRoot.mixer.playSound("Click"); } catch (e0:*) {}
            var t:String = String(info.type);
            if (t == "toggleEnable") {
                _voiceLocalCmdAt = getTimer();
                _voiceEnabled = !_voiceEnabled;
                refreshAllOptVoiceUis();
                callVoiceCs("setEnabled", _voiceEnabled ? "1" : "0");
            } else if (t == "toggleMute") {
                _voiceLocalCmdAt = getTimer();
                _voiceMuted = !_voiceMuted;
                refreshAllOptVoiceUis();
                callVoiceCs("setMuted", _voiceMuted ? "1" : "0");
            } else if (t == "toggleDeafen") {
                _voiceLocalCmdAt = getTimer();
                _voiceDeafened = !_voiceDeafened;
                refreshAllOptVoiceUis();
                callVoiceCs("setDeafened", _voiceDeafened ? "1" : "0");
            } else if (t == "toggleNoise") {
                _voiceLocalCmdAt = getTimer();
                _voiceNoiseSuppress = !_voiceNoiseSuppress;
                refreshAllOptVoiceUis();
                callVoiceCs("setNoiseSuppress", _voiceNoiseSuppress ? "1" : "0");
            } else if (t == "toggleLoopback") {
                _voiceLocalCmdAt = getTimer();
                _voiceLoopback = !_voiceLoopback;
                refreshAllOptVoiceUis();
                callVoiceCs("setLoopback", _voiceLoopback ? "1" : "0");
            } else if (t == "micPrev") {
                if (_voiceMics != null && _voiceMics.length > 0) {
                    _voiceMicIdx = (_voiceMicIdx - 1 + _voiceMics.length) % _voiceMics.length;
                    refreshAllOptVoiceUis();
                    callVoiceCs("setMic", String(_voiceMicIdx));
                }
            } else if (t == "micNext") {
                if (_voiceMics != null && _voiceMics.length > 0) {
                    _voiceMicIdx = (_voiceMicIdx + 1) % _voiceMics.length;
                    refreshAllOptVoiceUis();
                    callVoiceCs("setMic", String(_voiceMicIdx));
                }
            }
        }

        private function onVoiceSliderDown(ev:MouseEvent):void {
            var track:Sprite = ev.currentTarget as Sprite;
            var info:Object = _voiceUiMap[track];
            if (track == null || info == null) return;
            ev.stopPropagation();
            _voiceDragTarget = { track: track, type: info.type, w: Number(info.w), oSt: info.oSt };
            applyVoiceSliderFromMouse(track, String(info.type), Number(info.w));
            var stg:Stage = track.stage;
            if (stg != null) {
                removeVoiceSliderDrag();
                _voiceDragTarget = { track: track, type: info.type, w: Number(info.w), oSt: info.oSt };
                _voiceDragStage = stg;
                stg.addEventListener(MouseEvent.MOUSE_MOVE, onVoiceSliderMove, false, 0, false);
                stg.addEventListener(MouseEvent.MOUSE_UP, onVoiceSliderUp, false, 0, false);
            }
        }

        private function onVoiceSliderMove(ev:MouseEvent):void {
            if (_voiceDragTarget == null) return;
            applyVoiceSliderFromMouse(_voiceDragTarget.track as Sprite, String(_voiceDragTarget.type), Number(_voiceDragTarget.w));
        }

        private function onVoiceSliderUp(ev:MouseEvent):void {
            removeVoiceSliderDrag();
        }

        private function removeVoiceSliderDrag():void {
            if (_voiceDragStage != null) {
                try {
                    _voiceDragStage.removeEventListener(MouseEvent.MOUSE_MOVE, onVoiceSliderMove);
                    _voiceDragStage.removeEventListener(MouseEvent.MOUSE_UP, onVoiceSliderUp);
                } catch (e:*) {}
                _voiceDragStage = null;
            }
            _voiceDragTarget = null;
        }

        private function applyVoiceSliderFromMouse(track:Sprite, type:String, w:Number):void {
            if (track == null || w <= 0) return;
            var ratio:Number = track.mouseX / w;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            if (type == "sliderBoost") {
                var bst:int = Math.round(ratio * 300);
                if (bst != _voiceBoost) {
                    _voiceBoost = bst;
                    refreshAllOptVoiceUis();
                    callVoiceCs("setBoost", String(bst));
                }
            } else if (type == "sliderVolume") {
                var vol:int = Math.round(ratio * 300);
                if (vol != _voiceVolume) {
                    _voiceVolume = vol;
                    refreshAllOptVoiceUis();
                    callVoiceCs("setVolume", String(vol));
                }
            }
        }

        // --- Overhead Avatar Speaker Indicators (Green Speaking / Gray Idle / Red Muted) ---

        private function updateOverheadVoiceBadges():void {
            if (!_voiceEnabled || !_voiceRunning) {
                if (_voiceBadgeList.length > 0) cleanupAllVoiceBadges();
                return;
            }
            if (_gameRoot == null || _gameRoot.world == null) return;

            _voiceAnimPhase = (_voiceAnimPhase + 1) % 6;
            var world:Object = _gameRoot.world;
            var myAv:Object = null;
            try { myAv = world.myAvatar; } catch (e0:*) {}

            var seenGen:int = ++_voiceBadgeSeenGen;

            // Helper pass over world.avatars + myAvatar
            var avatarsObj:Object = null;
            try { avatarsObj = world.avatars; } catch (e1:*) {}

            if (avatarsObj != null) {
                for (var key:String in avatarsObj) {
                    var av:Object = avatarsObj[key];
                    if (av == null) continue;
                    var isMe:Boolean = (av == myAv) || Boolean(av.isMyAvatar);
                    syncAvatarVoiceBadge(av, isMe, seenGen);
                }
            }
            if (myAv != null) {
                syncAvatarVoiceBadge(myAv, true, seenGen);
            }

            // Prune badges whose avatar left the cell or disconnected from voice
            for (var bi:int = _voiceBadgeList.length - 1; bi >= 0; bi--) {
                var entry:Object = _voiceBadgeList[bi];
                var host:DisplayObjectContainer = entry.host as DisplayObjectContainer;
                var badge:Sprite = entry.badge as Sprite;
                if (host == null || host.stage == null || int(entry.seenGen) != seenGen) {
                    try { if (badge != null && badge.parent != null) badge.parent.removeChild(badge); } catch (e2:*) {}
                    if (host != null) delete _voiceBadges[host];
                    entry.host = null;
                    entry.badge = null;
                    _voiceBadgeList.splice(bi, 1);
                }
            }
        }

        private function syncAvatarVoiceBadge(av:Object, isMe:Boolean, seenGen:int):void {
            var pMC:DisplayObjectContainer = null;
            try { pMC = av.pMC as DisplayObjectContainer; } catch (e0:*) {}
            if (pMC == null || pMC.stage == null || !pMC.visible) return;

            var uname:String = "";
            try {
                if (av.dataLeaf != null && av.dataLeaf.strUsername != null) {
                    uname = String(av.dataLeaf.strUsername).replace(/^\s+|\s+$/g, "").toLowerCase();
                }
                if ((uname.length == 0 || uname == "null" || uname == "undefined") && av.objData != null && av.objData.strUsername != null) {
                    uname = String(av.objData.strUsername).replace(/^\s+|\s+$/g, "").toLowerCase();
                }
                if ((uname.length == 0 || uname == "null" || uname == "undefined") && ("pnm" in av) && av.pnm != null) {
                    uname = String(av.pnm).replace(/^\s+|\s+$/g, "").toLowerCase();
                }
                if ((uname.length == 0 || uname == "null" || uname == "undefined") && ("pname" in pMC) && pMC["pname"] != null && ("ti" in pMC["pname"]) && pMC["pname"]["ti"] is TextField) {
                    uname = String(TextField(pMC["pname"]["ti"]).text || "").replace(/^\s+|\s+$/g, "").toLowerCase();
                }
            } catch (e1:*) {}
            if (uname == "null" || uname == "undefined") uname = "";
            if (uname.length == 0 && !isMe) return;

            // Determine badge visual mode for ALL players: "deaf" | "muted" | "speak" | "idle" | ""
            var mode:String = "";
            if (isMe) {
                if (_voiceDeafened) mode = "deaf";
                else if (_voiceMuted) mode = "muted";
                else if (_voiceSelfSpeaking) mode = "speak";
                else mode = "idle";
            } else {
                if (_voiceDeafMap[uname]) mode = "deaf";
                else if (_voiceMutedMap[uname]) mode = "muted";
                else if (_voiceSpeakMap[uname]) mode = "speak";
                else if (_voicePeersMap[uname]) mode = "idle";
                else return;
            }

            // Always attach directly to pMC at top z-index (NOT pname, which sits at feet/can be hidden)
            var host:DisplayObjectContainer = pMC;

            var entry:Object = _voiceBadges[host];
            var badge:Sprite;
            if (entry == null) {
                badge = new Sprite();
                badge.name = VOICE_BADGE_NAME;
                badge.mouseEnabled = false;
                badge.mouseChildren = false;
                host.addChild(badge);
                entry = { host: host, badge: badge, lastMode: "", lastPhase: -1, seenGen: seenGen };
                _voiceBadges[host] = entry;
                _voiceBadgeList.push(entry);
            } else {
                entry.seenGen = seenGen;
                badge = entry.badge as Sprite;
                if (badge.parent != host) host.addChild(badge);
            }

            // Keep badge on top of armor/cape/helm/wings
            try {
                if (host.getChildIndex(badge) < host.numChildren - 1) {
                    host.setChildIndex(badge, host.numChildren - 1);
                }
            } catch (eIdx:*) {}

            // Keep badge upright & proportionally sized across zoomed-out and zoomed-in maps
            var sxAbs:Number = Math.max(0.35, Math.abs(host.scaleX));
            var syAbs:Number = Math.max(0.35, Math.abs(host.scaleY));

            // Read AQW's per-map character scale (world.SCALE is applied to pMC.mcChar, NOT pMC!)
            var charScale:Number = 1.0;
            var charX:Number = 0;
            var charY:Number = 0;
            var headAnchorLocal:Number = -116;
            try {
                if ("mcChar" in pMC && pMC["mcChar"] is DisplayObject) {
                    var mcCharObj:DisplayObject = pMC["mcChar"] as DisplayObject;
                    var mcSy:Number = Math.abs(mcCharObj.scaleY);
                    if (mcSy >= 0.25 && mcSy <= 3.0) {
                        charScale = mcSy;
                    }
                    charX = mcCharObj.x;
                    charY = mcCharObj.y;
                    // Use skeleton head bone pivot (independent of huge capes/weapons/helms)
                    if ("head" in mcCharObj && mcCharObj["head"] is DisplayObject) {
                        var headYLocal:Number = DisplayObject(mcCharObj["head"]).y;
                        if (headYLocal < -30 && headYLocal > -160) {
                            headAnchorLocal = headYLocal - 30;
                        }
                    }
                }
            } catch (eChar:*) {}

            var badgeScale:Number = Math.max(0.78, Math.min(1.08, 0.55 + charScale * 0.45));
            badge.scaleX = (((host.scaleX < 0) ? -1 : 1) * badgeScale) / sxAbs;
            badge.scaleY = badgeScale / syAbs;

            // Consistent overhead position scaled with mcChar so every map zoom looks identical
            var headTopInPmc:Number = charY + headAnchorLocal * charScale;
            var visualOffset:Number = (16.5 * badgeScale) / syAbs;
            var anchorTop:Number = headTopInPmc;
            try {
                if ("pname" in pMC && pMC["pname"] is DisplayObject) {
                    var pnObj:DisplayObject = pMC["pname"] as DisplayObject;
                    if (pnObj.visible) {
                        var nameTarget:DisplayObject = pnObj;
                        if ("ti" in pnObj && pnObj["ti"] is DisplayObject && DisplayObject(pnObj["ti"]).visible) {
                            nameTarget = pnObj["ti"] as DisplayObject;
                        }
                        var pb:Rectangle = nameTarget.getBounds(pMC);
                        if (pb != null && pb.height > 2 && pb.height < 90 && pb.top < -10) {
                            // Sit cleanly above whichever is higher: username nameplate or scaled head
                            anchorTop = Math.min(headTopInPmc, pb.top);
                        }
                    }
                }
            } catch (ePn:*) {}

            var badgeY:Number = anchorTop - visualOffset;
            var minY:Number = charY - (220 * charScale) - visualOffset;
            var maxY:Number = charY - (55 * charScale) - visualOffset;
            if (badgeY > maxY) badgeY = maxY;
            if (badgeY < minY) badgeY = minY;

            badge.x = Math.round(charX);
            badge.y = Math.round(badgeY);

            // Redraw only if mode changed or speaking animation phase ticked
            var needDraw:Boolean = (entry.lastMode != mode) || (mode == "speak" && entry.lastPhase != _voiceAnimPhase);
            if (needDraw) {
                entry.lastMode = mode;
                entry.lastPhase = _voiceAnimPhase;
                drawOverheadSpeakerBadge(badge, mode, _voiceAnimPhase);
            }
        }

        private function drawOverheadSpeakerBadge(badge:Sprite, mode:String, phase:int):void {
            var g:Graphics = badge.graphics;
            g.clear();

            if (mode == "speak") {
                // Dark green-tinted circular pill + glowing green ring
                g.beginFill(0x0B1A10, 0.85);
                g.lineStyle(1.4, 0x2EE86B, 0.95);
                g.drawCircle(0, 0, 10.5);
                g.endFill();

                // Speaker cone (green-white)
                g.lineStyle(0, 0, 0);
                g.beginFill(0x4CFF88, 1);
                g.drawRect(-6, -2.5, 3, 5);
                g.moveTo(-3, -2.5);
                g.lineTo(1, -5.5);
                g.lineTo(1, 5.5);
                g.lineTo(-3, 2.5);
                g.endFill();

                // Animated sound waves ))
                var wave1Alpha:Number = (phase >= 1) ? 0.95 : 0.35;
                var wave2Alpha:Number = (phase >= 3) ? 0.95 : 0.25;
                g.lineStyle(1.4, 0x2EE86B, wave1Alpha, false, "normal", CapsStyle.ROUND);
                g.moveTo(3, -3);
                g.curveTo(5.2, 0, 3, 3);
                g.lineStyle(1.4, 0x2EE86B, wave2Alpha, false, "normal", CapsStyle.ROUND);
                g.moveTo(5.2, -5);
                g.curveTo(8.2, 0, 5.2, 5);

                badge.filters = [VOICE_SPEAK_GLOW];
            } else if (mode == "deaf") {
                // Deafen: Dark crimson circle + Red Headphone with diagonal slash
                g.beginFill(0x1E0B0B, 0.88);
                g.lineStyle(1.3, 0xEF4444, 0.95);
                g.drawCircle(0, 0, 10.5);
                g.endFill();

                // Headband arc
                g.lineStyle(1.7, 0xF87171, 0.98, false, "normal", CapsStyle.ROUND);
                g.moveTo(-5.2, 0.5);
                g.curveTo(-5.2, -5.8, 0, -5.8);
                g.curveTo(5.2, -5.8, 5.2, 0.5);

                // Left & right earcups
                g.lineStyle(0, 0, 0);
                g.beginFill(0xF87171, 0.98);
                g.drawRoundRect(-6.5, -0.5, 2.8, 5.4, 1.8, 1.8);
                g.drawRoundRect(3.7, -0.5, 2.8, 5.4, 1.8, 1.8);
                g.endFill();

                // Crisp red diagonal slash
                g.lineStyle(1.8, 0xEF4444, 1, false, "normal", CapsStyle.ROUND);
                g.moveTo(-6, -6);
                g.lineTo(6, 6);

                badge.filters = null;
            } else if (mode == "muted") {
                // Mute: Dark crimson circle + Red Microphone with diagonal slash
                g.beginFill(0x1E0B0B, 0.88);
                g.lineStyle(1.3, 0xEF4444, 0.95);
                g.drawCircle(0, 0, 10.5);
                g.endFill();

                // Microphone capsule head
                g.lineStyle(0, 0, 0);
                g.beginFill(0xF87171, 0.98);
                g.drawRoundRect(-2.3, -6.2, 4.6, 7.6, 4.4, 4.4);
                g.endFill();

                // U-cradle + stand stem & base
                g.lineStyle(1.3, 0xF87171, 0.98, false, "normal", CapsStyle.ROUND);
                g.moveTo(-4.4, -1.2);
                g.curveTo(-4.4, 3.4, 0, 3.4);
                g.curveTo(4.4, 3.4, 4.4, -1.2);
                g.moveTo(0, 3.4);
                g.lineTo(0, 5.8);
                g.moveTo(-2.6, 5.8);
                g.lineTo(2.6, 5.8);

                // Crisp red diagonal slash
                g.lineStyle(1.8, 0xEF4444, 1, false, "normal", CapsStyle.ROUND);
                g.moveTo(-6, -6);
                g.lineTo(6, 6);

                badge.filters = null;
            } else {
                // Idle / Connected (soft gray)
                g.beginFill(0x12141A, 0.65);
                g.lineStyle(1, 0x7A8394, 0.7);
                g.drawCircle(0, 0, 9);
                g.endFill();

                g.lineStyle(0, 0, 0);
                g.beginFill(0xA6B0C0, 0.9);
                g.drawRect(-4.5, -2, 2.5, 4);
                g.moveTo(-2, -2);
                g.lineTo(1.5, -4.5);
                g.lineTo(1.5, 4.5);
                g.lineTo(-2, 2);
                g.endFill();

                badge.filters = null;
            }
        }

        private function cleanupAllVoiceBadges():void {
            for (var i:int = _voiceBadgeList.length - 1; i >= 0; i--) {
                var entry:Object = _voiceBadgeList[i];
                var host:DisplayObjectContainer = entry.host as DisplayObjectContainer;
                var badge:Sprite = entry.badge as Sprite;
                try { if (badge != null && badge.parent != null) badge.parent.removeChild(badge); } catch (e:*) {}
                if (host != null) delete _voiceBadges[host];
            }
            _voiceBadgeList.length = 0;
        }

        // =========================================================================
        // ENHANCED OVERHEAD PLAYER HP BAR (THIN BAR WHEN [V] IS ON)
        // =========================================================================

        private function ensureHpLayerOnce(charsCont:DisplayObjectContainer, layerParent:DisplayObjectContainer):Sprite {
            if (layerParent == null) return null;
            if (_hpLayer == null) {
                _hpLayer = new Sprite();
                _hpLayer.name = OVERHEAD_HP_LAYER_NAME;
                _hpLayer.mouseEnabled = false;
                _hpLayer.mouseChildren = false;
            }
            if (_hpLayer.parent != layerParent) {
                layerParent.addChild(_hpLayer);
            }
            try {
                if (charsCont != null && charsCont.parent == layerParent) {
                    var targetIdx:int = layerParent.getChildIndex(charsCont) + 1;
                    if (targetIdx >= layerParent.numChildren) targetIdx = layerParent.numChildren - 1;
                    if (layerParent.getChildIndex(_hpLayer) != targetIdx) {
                        layerParent.setChildIndex(_hpLayer, targetIdx);
                    }
                }
            } catch (eZ:*) {}
            return _hpLayer;
        }

        private function updateOverheadHpOverlays():void {
            if (!_optHpBarEnabled) {
                if (_hpOverlayList.length > 0 || (_hpLayer != null && _hpLayer.parent != null)) cleanupAllHpOverlays();
                return;
            }
            if (_gameRoot == null || _gameRoot.world == null) {
                if (_hpOverlayList.length > 0 || (_hpLayer != null && _hpLayer.parent != null)) cleanupAllHpOverlays();
                return;
            }
            var world:Object = _gameRoot.world;
            var myAv:Object = null;
            try { myAv = world.myAvatar; } catch (e0:*) {}

            var uoTree:Object = null;
            try { uoTree = world.uoTree; } catch (eU:*) {}

            var avatarsObj:Object = null;
            try { avatarsObj = world.avatars; } catch (e1:*) {}

            var charsCont:DisplayObjectContainer = null;
            try { charsCont = world.CHARS as DisplayObjectContainer; } catch (eC:*) {}
            if (charsCont == null && myAv != null && myAv.pMC != null) {
                try { charsCont = DisplayObject(myAv.pMC).parent; } catch (eC2:*) {}
            }
            var stg:Stage = getActiveStage();
            var layerParent:DisplayObjectContainer = (charsCont != null && charsCont.parent != null && charsCont.parent != stg)
                ? charsCont.parent
                : (world as DisplayObjectContainer);
            if (layerParent == null) layerParent = charsCont;

            var gen:int = ++_hpSeenGen;
            var myAvSeen:Boolean = false;
            var pollMask:int = (_hpOverlayList.length > 10) ? 3 : 1;

            if (avatarsObj != null) {
                for (var key:String in avatarsObj) {
                    var av:Object = avatarsObj[key];
                    if (av != null) {
                        var isMine:Boolean = (av == myAv);
                        if (isMine) myAvSeen = true;
                        syncAvatarHpOverlay(av, isMine, uoTree, gen, pollMask, charsCont, layerParent);
                    }
                }
            }
            if (myAv != null && !myAvSeen) {
                syncAvatarHpOverlay(myAv, true, uoTree, gen, pollMask, charsCont, layerParent);
            }

            for (var hi:int = _hpOverlayList.length - 1; hi >= 0; hi--) {
                var entry:Object = _hpOverlayList[hi];
                if (int(entry.seenGen) != gen || entry.host == null || DisplayObject(entry.host).stage == null) {
                    var host:DisplayObjectContainer = entry.host as DisplayObjectContainer;
                    var box:Sprite = entry.box as Sprite;
                    var nativeHp:DisplayObject = entry.nativeHp as DisplayObject;
                    try { if (nativeHp != null) nativeHp.alpha = 1.0; } catch (eA:*) {}
                    try { if (box != null && box.parent != null) box.parent.removeChild(box); } catch (eR:*) {}
                    if (host != null) delete _hpOverlays[host];
                    entry.host = null;
                    entry.nativeHp = null;
                    entry.mcChar = null;
                    entry.box = null;
                    entry.barShape = null;
                    _hpOverlayList.splice(hi, 1);
                }
            }
            if (_hpOverlayList.length == 0 && _hpLayer != null && _hpLayer.parent != null) {
                try { _hpLayer.parent.removeChild(_hpLayer); } catch (eL:*) {}
            }
        }

        private function syncAvatarHpOverlay(av:Object, isMyAv:Boolean, uoTree:Object, gen:int, pollMask:int, charsCont:DisplayObjectContainer, layerParent:DisplayObjectContainer):void {
            var pMC:DisplayObjectContainer = null;
            try { pMC = av.pMC as DisplayObjectContainer; } catch (e0:*) {}
            if (pMC == null || !pMC.visible || pMC.stage == null) return;

            var pName:String = pMC.name;
            if (pName == "grimOutfitPreviewMC" || pName == "__grimLoginAvatar") return;

            var host:DisplayObjectContainer = pMC;
            var entry:Object = _hpOverlays[host];
            var nativeHp:DisplayObject = (entry != null) ? (entry.nativeHp as DisplayObject) : null;
            if (nativeHp == null || nativeHp.parent != host) {
                nativeHp = null;
                try {
                    if ("hpBar" in host) nativeHp = host["hpBar"] as DisplayObject;
                } catch (eN:*) {}
            }
            if (nativeHp == null || !nativeHp.visible) return;

            // Attach only for visible bars. With [V] off, adding and removing an
            // empty layer every frame invalidates the display list for no benefit.
            if (_hpLayerGen != gen) {
                if (ensureHpLayerOnce(charsCont, layerParent) == null) return;
                _hpLayerGen = gen;
                if (charsCont != null) {
                    _hpCharsX = charsCont.x;
                    _hpCharsY = charsCont.y;
                    _hpCharsScaleX = charsCont.scaleX;
                    _hpCharsScaleY = charsCont.scaleY;
                }
            }
            var layer:Sprite = _hpLayer;

            // Keep nativeHp.visible under AQW control so [V] toggle still flips it, while hiding thin stock graphic
            if (nativeHp.alpha != 0) nativeHp.alpha = 0;
            var box:Sprite;
            var barShape:Shape;
            if (entry == null) {
                box = new Sprite();
                box.name = OVERHEAD_HP_NAME;
                box.mouseEnabled = false;
                box.mouseChildren = false;

                barShape = new Shape();
                box.addChild(barShape);

                layer.addChild(box);
                entry = {
                    host: host,
                    nativeHp: nativeHp,
                    mcChar: null,
                    mcCharCheckFrame: -999,
                    box: box,
                    barShape: barShape,
                    seenGen: gen,
                    phase: (++_hpPhaseSeq) & 3,
                    lcUname: null,
                    barLocalY: NaN,
                    lastNativeHpY: NaN,
                    lastCharScale: NaN,
                    lastFillW: -1,
                    lastFillTier: -1,
                    lastX: NaN,
                    lastY: NaN,
                    lastSx: NaN,
                    lastSy: NaN
                };
                _hpOverlays[host] = entry;
                _hpOverlayList.push(entry);
            } else {
                entry.seenGen = gen;
                box = entry.box as Sprite;
                barShape = entry.barShape as Shape;
                entry.nativeHp = nativeHp;
                if (box.parent != layer) layer.addChild(box);
            }

            var charScale:Number = 1.0;
            var charX:Number = 0;
            var charY:Number = 0;
            var mcCharObj:DisplayObject = entry.mcChar as DisplayObject;
            if (mcCharObj == null || mcCharObj.parent != host || (_frameCounter - int(entry.mcCharCheckFrame)) >= 32) {
                entry.mcCharCheckFrame = _frameCounter;
                mcCharObj = null;
                if ("mcChar" in host) mcCharObj = host["mcChar"] as DisplayObject;
                entry.mcChar = mcCharObj;
            }
            if (mcCharObj != null) {
                var mcSy:Number = Math.abs(mcCharObj.scaleY);
                if (mcSy >= 0.25 && mcSy <= 3.0) charScale = mcSy;
                charX = mcCharObj.x;
                charY = mcCharObj.y;
            }

            var nHpY:Number = nativeHp.y;
            if (isNaN(entry.barLocalY) || Math.abs(nHpY - Number(entry.lastNativeHpY)) > 0.5 || Math.abs(charScale - Number(entry.lastCharScale)) > 0.01) {
                entry.lastNativeHpY = nHpY;
                entry.lastCharScale = charScale;
                var computedBarY:Number = NaN;
                try {
                    var nb:Rectangle = nativeHp.getBounds(host);
                    if (nb != null && nb.height > 0 && nb.height < 60 && nb.top < -20 && nb.top > -280) {
                        computedBarY = (nb.top + nb.bottom) * 0.5;
                    }
                } catch (eNb:*) {}
                if (isNaN(computedBarY)) computedBarY = nHpY;
                if (isNaN(computedBarY) || computedBarY > -20 || computedBarY < -280) {
                    var headAnchorLocal:Number = -126;
                    try {
                        if (mcCharObj != null && ("head" in mcCharObj) && mcCharObj["head"] is DisplayObject) {
                            var headYLocal:Number = DisplayObject(mcCharObj["head"]).y;
                            if (headYLocal < -30 && headYLocal > -160) {
                                headAnchorLocal = headYLocal - 44;
                            }
                        }
                    } catch (eHd:*) {}
                    computedBarY = charY + headAnchorLocal * charScale;
                }
                entry.barLocalY = computedBarY;
            }
            var barY:Number = Number(entry.barLocalY);

            var barScale:Number = Math.max(0.84, Math.min(1.12, 0.58 + charScale * 0.42));
            var csx:Number = 1.0;
            var csy:Number = 1.0;
            var fastPath:Boolean = (charsCont != null && host.parent == charsCont && charsCont.parent == layerParent);
            if (fastPath) {
                csx = Math.abs(_hpCharsScaleX);
                csy = Math.abs(_hpCharsScaleY);
                if (csx < 0.25 || csx > 3.0) csx = 1.0;
                if (csy < 0.25 || csy > 3.0) csy = 1.0;
            } else if (host.parent != null && host.parent.parent == layerParent) {
                var hpParent:DisplayObjectContainer = host.parent;
                csx = Math.abs(hpParent.scaleX);
                csy = Math.abs(hpParent.scaleY);
                if (csx < 0.25 || csx > 3.0) csx = 1.0;
                if (csy < 0.25 || csy > 3.0) csy = 1.0;
            }

            var targetSx:Number = barScale * csx;
            var targetSy:Number = barScale * csy;
            if (isNaN(entry.lastSx) || Math.abs(targetSx - Number(entry.lastSx)) > 0.002) {
                entry.lastSx = targetSx;
                box.scaleX = targetSx;
            }
            if (isNaN(entry.lastSy) || Math.abs(targetSy - Number(entry.lastSy)) > 0.002) {
                entry.lastSy = targetSy;
                box.scaleY = targetSy;
            }

            var targetX:Number;
            var targetY:Number;
            if (fastPath) {
                targetX = Math.round(_hpCharsX + (host.x + charX * host.scaleX) * _hpCharsScaleX);
                targetY = Math.round(_hpCharsY + (host.y + barY * host.scaleY) * _hpCharsScaleY);
            } else {
                _hpTmpPt.x = charX;
                _hpTmpPt.y = barY;
                var gPt:Point = host.localToGlobal(_hpTmpPt);
                var lPt:Point = layer.globalToLocal(gPt);
                targetX = Math.round(lPt.x);
                targetY = Math.round(lPt.y);
            }
            if (targetX != entry.lastX) {
                entry.lastX = targetX;
                box.x = targetX;
            }
            if (targetY != entry.lastY) {
                entry.lastY = targetY;
                box.y = targetY;
            }

            // Stagger non-local avatar HP value/color polling (2 frames normal, 4 frames crowded) while keeping position 100% locked
            if (!isMyAv && int(entry.lastFillW) >= 0 && ((_frameCounter + int(entry.phase)) & pollMask) != 0) {
                return;
            }

            // Resolve live HP and MaxHP from av.dataLeaf / world.uoTree / av.objData
            var hpVal:int = -1;
            var hpMax:int = 0;
            var isDead:Boolean = false;
            var hasHp:Boolean = false;
            var dl:Object = av.dataLeaf;
            if (dl != null) {
                if (("intHP" in dl) && dl.intHP != null) {
                    hpVal = int(dl.intHP);
                    hasHp = true;
                }
                if (("intHPMax" in dl) && dl.intHPMax != null) {
                    hpMax = int(dl.intHPMax);
                }
                if (("intState" in dl) && dl.intState != null && int(dl.intState) == 0) {
                    isDead = true;
                }
            }

            if ((!hasHp || hpMax <= 0) && uoTree != null) {
                var lcUname:String = entry.lcUname as String;
                if (lcUname == null) {
                    var uname:String = "";
                    try {
                        if (dl != null && dl.strUsername != null) uname = String(dl.strUsername);
                        else if (av.objData != null && av.objData.strUsername != null) uname = String(av.objData.strUsername);
                        else if (("pnm" in av) && av.pnm != null) uname = String(av.pnm);
                    } catch (eNm:*) {}
                    lcUname = trimBossStr(uname).toLowerCase();
                    entry.lcUname = lcUname;
                }
                if (lcUname.length > 0) {
                    var uoLeaf:Object = uoTree[lcUname];
                    if (uoLeaf != null) {
                        if (!hasHp && ("intHP" in uoLeaf) && uoLeaf.intHP != null) {
                            hpVal = int(uoLeaf.intHP);
                            hasHp = true;
                        }
                        if (hpMax <= 0 && ("intHPMax" in uoLeaf) && uoLeaf.intHPMax != null) {
                            hpMax = int(uoLeaf.intHPMax);
                        }
                        if (!isDead && ("intState" in uoLeaf) && uoLeaf.intState != null && int(uoLeaf.intState) == 0) {
                            isDead = true;
                        }
                    }
                }
            }
            if (!hasHp && av.objData != null) {
                if (("intHP" in av.objData) && av.objData.intHP != null) {
                    hpVal = int(av.objData.intHP);
                    hasHp = true;
                }
                if (hpMax <= 0 && ("intHPMax" in av.objData) && av.objData.intHPMax != null) {
                    hpMax = int(av.objData.intHPMax);
                }
            }

            var deadFlag:Boolean = (isDead || (hasHp && hpVal <= 0));
            if (deadFlag || hpVal < 0) hpVal = 0;
            if (hpMax > 0 && hpVal > hpMax) hpVal = hpMax;

            var ratio:Number = 1.0;
            if (deadFlag) {
                ratio = 0;
            } else if (hasHp) {
                if (hpMax > 0) ratio = hpVal / hpMax;
                else ratio = (hpVal > 0) ? 1.0 : 0.0;
            }
            if (ratio < 0) ratio = 0;
            else if (ratio > 1) ratio = 1;

            var fillW:int = deadFlag ? 0 : Math.round(OVERHEAD_HP_W * ratio);
            if (!deadFlag && ratio > 0 && fillW < 2) fillW = 2;

            var fillTier:int = 0;
            var fillColor:uint = 0x00FF66;
            if (deadFlag) {
                fillTier = 4;
            } else if (ratio < 0.15) {
                fillTier = 3;
                fillColor = 0xFF1A2A;
            } else if (ratio < 0.40) {
                fillTier = 2;
                fillColor = 0xFF6B00;
            } else if (ratio < 0.75) {
                fillTier = 1;
                fillColor = 0xFFE600;
            }

            if (int(entry.lastFillW) != fillW || int(entry.lastFillTier) != fillTier) {
                entry.lastFillW = fillW;
                entry.lastFillTier = fillTier;
                drawOverheadHpBar(barShape.graphics, fillW, fillColor, deadFlag);
            }
        }

        private function drawOverheadHpBar(g:Graphics, fillW:int, fillColor:uint, isDead:Boolean = false):void {
            g.clear();
            var w:Number = OVERHEAD_HP_W;
            var h:Number = OVERHEAD_HP_H;
            var x0:Number = -w * 0.5;
            var y0:Number = -h * 0.5;

            // Crisp flat border & track using drawRect (zero rounded-corner curves)
            g.beginFill(0x090C12, 1.0);
            g.drawRect(x0 - 1.0, y0 - 1.0, w + 2.0, h + 2.0);
            g.beginFill(0x181C24, 0.90);
            g.drawRect(x0, y0, w, h);

            if (fillW > 0) {
                g.beginFill(fillColor, 1.0);
                g.drawRect(x0, y0, fillW, h);
            }
            g.endFill();

            if (isDead) {
                var r:Number = 5.5;
                g.lineStyle(4.2, 0x090C12, 0.95, false, "normal", CapsStyle.ROUND);
                g.moveTo(-r, -r);
                g.lineTo(r, r);
                g.moveTo(-r, r);
                g.lineTo(r, -r);
                g.lineStyle(2.0, 0xFF2B3A, 1.0, false, "normal", CapsStyle.ROUND);
                g.moveTo(-r, -r);
                g.lineTo(r, r);
                g.moveTo(-r, r);
                g.lineTo(r, -r);
                g.lineStyle(0, 0, 0);
            }
        }

        private function cleanupAllHpOverlays():void {
            for (var i:int = _hpOverlayList.length - 1; i >= 0; i--) {
                var entry:Object = _hpOverlayList[i];
                var host:DisplayObjectContainer = entry.host as DisplayObjectContainer;
                var box:Sprite = entry.box as Sprite;
                var nativeHp:DisplayObject = entry.nativeHp as DisplayObject;
                try { if (nativeHp != null) nativeHp.alpha = 1.0; } catch (eA:*) {}
                try { if (box != null && box.parent != null) box.parent.removeChild(box); } catch (e:*) {}
                if (host != null) delete _hpOverlays[host];
            }
            _hpOverlayList.length = 0;
            if (_hpLayer != null && _hpLayer.parent != null) {
                try { _hpLayer.parent.removeChild(_hpLayer); } catch (eL:*) {}
            }
        }

        // =========================================================================
        // BOSS COMBAT NOTIFICATION SYSTEM (TAPERED RIBBONS REPLACING PLAIN YELLOW)
        // =========================================================================

        private function syncBossRoomState():void {
            if (_gameRoot == null || _gameRoot.world == null) return;
            var curRoom:int = -1;
            try { curRoom = int(_gameRoot.world.curRoom); } catch (eR:*) {}
            if (curRoom != _bossLastRoom) {
                _bossLastRoom = curRoom;
                clearActiveBossNotifs();
            }
        }

        private function ensureBossNotifHook():void {
            if (!_optBossNotifEnabled) {
                if (_bossHookedSfc != null || _bossHookedUpdates != null || _bossNotifActive.length > 0 || (_bossBannerLayer != null && _bossBannerLayer.parent != null)) {
                    cleanupAllBossNotifs();
                }
                return;
            }
            if (_gameRoot == null) return;
            syncBossRoomState();
            try {
                var sfcObj:Object = ("sfc" in _gameRoot) ? _gameRoot["sfc"] : null;
                if (sfcObj != _bossHookedSfc) {
                    if (_bossHookedSfc != null) {
                        try { _bossHookedSfc.removeEventListener("onExtensionResponse", onBossSfsExtensionResponse); } catch (eR:*) {}
                    }
                    _bossHookedSfc = sfcObj;
                    if (sfcObj != null) {
                        sfcObj.addEventListener("onExtensionResponse", onBossSfsExtensionResponse, false, 100, false);
                    }
                }
            } catch (eS:*) {}

            try {
                var ui:Object = ("ui" in _gameRoot) ? _gameRoot["ui"] : null;
                var upd:DisplayObjectContainer = (ui != null && ("mcUpdates" in ui)) ? (ui["mcUpdates"] as DisplayObjectContainer) : null;
                if (upd != _bossHookedUpdates) {
                    if (_bossHookedUpdates != null) {
                        try { _bossHookedUpdates.removeEventListener(Event.ADDED, onBossUpdatesChildAdded); } catch (eRu:*) {}
                    }
                    _bossHookedUpdates = upd;
                    _bossAnchorUpdatesRef = null;
                    _bossAnchorX = NaN;
                    _bossAnchorY = NaN;
                    if (upd != null) {
                        upd.addEventListener(Event.ADDED, onBossUpdatesChildAdded, false, 0, false);
                    }
                }
            } catch (eU:*) {}
        }

        private function onBossUpdatesChildAdded(ev:Event):void {
            var now:int = getTimer();
            if (now <= _bossSuppressUntil) {
                suppressNativeUpdatesChildren(now);
            }
        }

        private function trimBossStr(s:String):String {
            if (s == null) return "";
            return s.replace(/^\s+|\s+$/g, "");
        }

        private function suppressNativeBossUpdate(rawText:String):void {
            if (rawText == null) return;
            var t1:String = trimBossStr(rawText);
            if (t1.length == 0) return;
            var exp:int = getTimer() + 1500;
            _bossSuppressedMsgs[rawText] = exp;
            _bossSuppressedMsgs[t1] = exp;
            if (exp > _bossSuppressUntil) _bossSuppressUntil = exp;
        }

        private function resolveBossMonMsg(msg:String, cInf:String):String {
            if (msg == null) return "";
            if (msg.indexOf("<mon>") >= 0 && cInf != null && cInf.indexOf("m:") == 0 && _gameRoot != null && _gameRoot.world != null) {
                try {
                    var cId:int = int(cInf.substr(2));
                    var mon:Object = _gameRoot.world.getMonster(cId);
                    if (mon != null && mon.objData != null && mon.objData.strMonName != null) {
                        msg = msg.split("<mon>").join(String(mon.objData.strMonName));
                    }
                } catch (eM:*) {}
            }
            return msg;
        }

        private function tInfHasUid(tInf:String, myUid:int):Boolean {
            if (tInf == null || myUid <= 0) return false;
            var token:String = "p:" + myUid;
            if (tInf == token) return true;
            if (tInf.indexOf(",") >= 0) {
                var parts:Array = tInf.split(",");
                for (var i:int = 0; i < parts.length; i++) {
                    if (trimBossStr(String(parts[i])) == token) return true;
                }
            }
            return false;
        }

        private function getBossStyle(kind:String):Object {
            switch (kind) {
                case "HAZARD_ALERT":
                    return { fill: 0xAE5409, fillA: 0.80, line: 0xFFA21A, text: 0xFFF8ED, critical: true };
                case "CC_ALERT":
                    return { fill: 0xA83E16, fillA: 0.80, line: 0xFF7A3D, text: 0xFFF7F2, critical: true };
                case "SKILL_LOCK":
                    return { fill: 0xA01622, fillA: 0.80, line: 0xFF4D5E, text: 0xFFFFFF, critical: false };
                case "EFFECT_END":
                    return { fill: 0x18603A, fillA: 0.75, line: 0x4ADE80, text: 0xECFDF5, critical: false };
                default: // BOSS_TEXT
                    return { fill: 0x32363D, fillA: 0.78, line: 0xCBD5E1, text: 0xFFE84D, critical: false };
            }
        }

        private function drawBossEmblem(g:Graphics, kind:String):void {
            g.clear();
            switch (kind) {
                case "HAZARD_ALERT":
                    // Warning triangle with crisp "!"
                    g.lineStyle(1.1, 0xFFD080, 1.0, false);
                    g.beginFill(0xD96B08, 1.0);
                    g.moveTo(0, -6.5);
                    g.lineTo(7, 5.5);
                    g.lineTo(-7, 5.5);
                    g.lineTo(0, -6.5);
                    g.endFill();
                    g.lineStyle(1.6, 0xFFFFFF, 1.0, false, "normal", CapsStyle.ROUND);
                    g.moveTo(0, -2.5);
                    g.lineTo(0, 1.3);
                    g.lineStyle(0, 0, 0);
                    g.beginFill(0xFFFFFF, 1.0);
                    g.drawCircle(0, 3.6, 0.95);
                    g.endFill();
                    break;

                case "CC_ALERT":
                    // Prohibition circle
                    g.lineStyle(1.1, 0xFFD2BF, 1.0, false);
                    g.beginFill(0xC93B16, 1.0);
                    g.drawCircle(0, 0, 6.2);
                    g.endFill();
                    g.lineStyle(1.6, 0xFFFFFF, 1.0, false, "normal", CapsStyle.ROUND);
                    g.moveTo(-3.6, 3.6);
                    g.lineTo(3.6, -3.6);
                    break;

                case "SKILL_LOCK":
                    // Padlock icon
                    g.lineStyle(1.1, 0xFECACA, 1.0, false);
                    g.beginFill(0xB91C1C, 1.0);
                    g.drawRoundRect(-6, -6, 12, 12, 3, 3);
                    g.endFill();
                    g.lineStyle(1.3, 0xFFFFFF, 1.0, false);
                    g.moveTo(-2.1, -0.4);
                    g.lineTo(-2.1, -2.2);
                    g.curveTo(-2.1, -3.9, 0, -3.9);
                    g.curveTo(2.1, -3.9, 2.1, -2.2);
                    g.lineTo(2.1, -0.4);
                    g.lineStyle(0, 0, 0);
                    g.beginFill(0xFFFFFF, 1.0);
                    g.drawRoundRect(-3.1, -0.4, 6.2, 4.4, 1.2, 1.2);
                    g.endFill();
                    break;

                case "PLAYER_DEBUFF":
                    // Diamond with 4-point star
                    g.lineStyle(1.1, 0xE9D5FF, 1.0, false);
                    g.beginFill(0x6D28D9, 1.0);
                    g.moveTo(0, -6.5);
                    g.lineTo(6.5, 0);
                    g.lineTo(0, 6.5);
                    g.lineTo(-6.5, 0);
                    g.lineTo(0, -6.5);
                    g.endFill();
                    g.lineStyle(0, 0, 0);
                    g.beginFill(0xFFFFFF, 1.0);
                    g.moveTo(0, -3.6);
                    g.lineTo(1.0, -1.0);
                    g.lineTo(3.6, 0);
                    g.lineTo(1.0, 1.0);
                    g.lineTo(0, 3.6);
                    g.lineTo(-1.0, 1.0);
                    g.lineTo(-3.6, 0);
                    g.lineTo(-1.0, -1.0);
                    g.lineTo(0, -3.6);
                    g.endFill();
                    break;

                case "EFFECT_END":
                    // Emerald diamond with checkmark
                    g.lineStyle(1.1, 0xBBF7D0, 1.0, false);
                    g.beginFill(0x15803D, 1.0);
                    g.moveTo(0, -6.5);
                    g.lineTo(6.5, 0);
                    g.lineTo(0, 6.5);
                    g.lineTo(-6.5, 0);
                    g.lineTo(0, -6.5);
                    g.endFill();
                    g.lineStyle(1.5, 0xFFFFFF, 1.0, false, "normal", CapsStyle.ROUND, JointStyle.ROUND);
                    g.moveTo(-2.7, 0.2);
                    g.lineTo(-0.7, 2.3);
                    g.lineTo(3.1, -1.9);
                    break;

                default:
                    // Dark-grey fill with crisp silver diamond outline
                    g.lineStyle(1.1, 0xCBD5E1, 1.0, false);
                    g.beginFill(0x3A3E46, 1.0);
                    g.moveTo(0, -4.5);
                    g.lineTo(4.5, 0);
                    g.lineTo(0, 4.5);
                    g.lineTo(-4.5, 0);
                    g.lineTo(0, -4.5);
                    g.endFill();
                    break;
            }
        }

        private function createBossNotifItem(id:String, kind:String, msg:String, priority:int, durSec:Number, ttlSec:Number, isNew:Boolean):Object {
            var st:Object = getBossStyle(kind);
            var wrap:Sprite = new Sprite();
            wrap.mouseEnabled = false;
            wrap.mouseChildren = false;

            var bgShape:Shape = new Shape();
            wrap.addChild(bgShape);

            var emblemShape:Shape = new Shape();
            drawBossEmblem(emblemShape.graphics, kind);
            wrap.addChild(emblemShape);

            var msgShadowTf:TextField = new TextField();
            msgShadowTf.mouseEnabled = false;
            msgShadowTf.selectable = false;
            msgShadowTf.wordWrap = true;
            msgShadowTf.multiline = true;
            msgShadowTf.width = 294;
            msgShadowTf.autoSize = "center";
            msgShadowTf.defaultTextFormat = new TextFormat("Arial", 12, 0x000000, true, false, false, null, null, TextFormatAlign.CENTER);
            msgShadowTf.alpha = 0.85;
            msgShadowTf.text = msg;
            wrap.addChild(msgShadowTf);

            var msgTf:TextField = new TextField();
            msgTf.mouseEnabled = false;
            msgTf.selectable = false;
            msgTf.wordWrap = true;
            msgTf.multiline = true;
            msgTf.width = 294;
            msgTf.autoSize = "center";
            var msgFmt:TextFormat = new TextFormat("Arial", 12, uint(st.text), true, false, false, null, null, TextFormatAlign.CENTER);
            msgTf.defaultTextFormat = msgFmt;
            msgTf.text = msg;
            wrap.addChild(msgTf);

            var timerShadowTf:TextField = new TextField();
            timerShadowTf.mouseEnabled = false;
            timerShadowTf.selectable = false;
            timerShadowTf.width = 42;
            timerShadowTf.height = 17;
            timerShadowTf.defaultTextFormat = new TextFormat("Arial", 10, 0x000000, true, false, false, null, null, TextFormatAlign.RIGHT);
            timerShadowTf.alpha = 0.85;
            wrap.addChild(timerShadowTf);

            var timerTf:TextField = new TextField();
            timerTf.mouseEnabled = false;
            timerTf.selectable = false;
            timerTf.width = 42;
            timerTf.height = 17;
            var tFmt:TextFormat = new TextFormat("Arial", 10, uint(st.line), true, false, false, null, null, TextFormatAlign.RIGHT);
            timerTf.defaultTextFormat = tFmt;
            wrap.addChild(timerTf);

            var textH:Number = Math.max(16, Math.ceil(msgTf.textHeight));
            var h:Number = Math.max(23, textH + 7);
            var w:Number = BOSS_NOTIF_W;

            msgTf.x = -Math.round(msgTf.width * 0.5);
            msgTf.y = Math.round((h - textH) * 0.5) - 1;
            msgShadowTf.x = msgTf.x + 1;
            msgShadowTf.y = msgTf.y + 1;
            timerTf.x = Math.round(w * 0.5 - 78);
            timerTf.y = Math.round((h - 16) * 0.5);
            timerShadowTf.x = timerTf.x + 1;
            timerShadowTf.y = timerTf.y + 1;
            emblemShape.scaleX = 0.90;
            emblemShape.scaleY = 0.90;
            emblemShape.x = 0;
            emblemShape.y = 0;

            var g:Graphics = bgShape.graphics;
            BOSS_NOTIF_MTX.createGradientBox(w, h, 0, -w * 0.5, 0);
            g.beginGradientFill(
                GradientType.LINEAR,
                [uint(st.fill), uint(st.fill), uint(st.fill), uint(st.fill)],
                [0.0, Number(st.fillA), Number(st.fillA), 0.0],
                [0, 46, 209, 255],
                BOSS_NOTIF_MTX
            );
            g.drawRect(-w * 0.5, 0, w, h);
            g.endFill();

            // Top faded 1px hairline
            g.lineStyle(1, uint(st.line), 1.0, false);
            g.lineGradientStyle(
                GradientType.LINEAR,
                [uint(st.line), uint(st.line), uint(st.line), uint(st.line)],
                [0.0, 0.95, 0.95, 0.0],
                [0, 51, 204, 255],
                BOSS_NOTIF_MTX
            );
            g.moveTo(-w * 0.5, 0);
            g.lineTo(w * 0.5, 0);

            // Static bottom faded 1px hairline (zero per-frame redraw/scaling)
            g.lineStyle(1, uint(st.line), 1.0, false);
            g.lineGradientStyle(
                GradientType.LINEAR,
                [uint(st.line), uint(st.line), uint(st.line), uint(st.line)],
                [0.0, 0.85, 0.85, 0.0],
                [0, 51, 204, 255],
                BOSS_NOTIF_MTX
            );
            g.moveTo(-w * 0.5, h);
            g.lineTo(w * 0.5, h);

            var hasDur:Boolean = (durSec > 0);
            if (!hasDur) {
                timerTf.visible = false;
                timerShadowTf.visible = false;
            }

            var now:int = getTimer();
            var lifeSec:Number = hasDur ? durSec : ((ttlSec > 0) ? ttlSec : 3.2);
            var lifeMs:int = Math.round(lifeSec * 1000);
            return {
                id: id,
                kind: kind,
                msg: msg,
                priority: priority,
                critical: Boolean(st.critical),
                hasDur: hasDur,
                durMs: lifeMs,
                startMs: now,
                expireMs: now + lifeMs,
                animStartMs: isNew ? now : 0,
                h: h,
                wrap: wrap,
                msgTf: msgTf,
                timerTf: timerTf,
                timerShadowTf: timerShadowTf,
                lastWholeSec: -1,
                lastWX: NaN,
                lastWY: NaN,
                lastWA: NaN,
                lastWSc: NaN
            };
        }

        private function pushBossNotif(id:String, regKey:String, kind:String, msg:String, priority:int, durSec:Number, ttlSec:Number, isNew:Boolean):void {
            if (msg == null || msg.length == 0) return;
            var now:int = getTimer();
            var hasDur:Boolean = (durSec > 0);
            var lifeSec:Number = hasDur ? durSec : ((ttlSec > 0) ? ttlSec : 3.2);
            var lifeMs:int = Math.round(lifeSec * 1000);

            var existingIdx:int = -1;
            for (var i:int = 0; i < _bossNotifActive.length; i++) {
                if (_bossNotifActive[i].id == id) {
                    existingIdx = i;
                    break;
                }
            }

            if (existingIdx >= 0) {
                var cur:Object = _bossNotifActive[existingIdx];
                if (cur.kind == kind && cur.msg == msg && Boolean(cur.hasDur) == hasDur) {
                    cur.priority = priority;
                    cur.durMs = lifeMs;
                    cur.startMs = now;
                    cur.expireMs = now + lifeMs;
                    if (isNew) cur.animStartMs = now;
                    return;
                }
                removeBossNotifAt(existingIdx);
            }

            var item:Object = createBossNotifItem(id, kind, msg, priority, durSec, ttlSec, isNew);
            item.regKey = regKey;
            _bossNotifActive.unshift(item);

            // Keep max 3 active ribbons; evict lowest-priority (largest number), then oldest
            while (_bossNotifActive.length > 3) {
                var dropIdx:int = _bossNotifActive.length - 1;
                var worstPri:int = int(_bossNotifActive[dropIdx].priority);
                for (var j:int = _bossNotifActive.length - 2; j >= 0; j--) {
                    var p:int = int(_bossNotifActive[j].priority);
                    if (p > worstPri) {
                        worstPri = p;
                        dropIdx = j;
                    }
                }
                removeBossNotifAt(dropIdx);
            }
        }

        private function removeBossNotifAt(idx:int):void {
            if (idx < 0 || idx >= _bossNotifActive.length) return;
            var item:Object = _bossNotifActive[idx];
            try {
                if (item.wrap != null && item.wrap.parent != null) {
                    item.wrap.parent.removeChild(item.wrap);
                }
            } catch (e:*) {}
            _bossNotifActive.splice(idx, 1);
        }

        private function removeBossNotifById(id:String):Boolean {
            var removed:Boolean = false;
            for (var i:int = _bossNotifActive.length - 1; i >= 0; i--) {
                var it:Object = _bossNotifActive[i];
                if (it.id == id || (it.regKey != null && it.regKey == id)) {
                    removeBossNotifAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        private function onBossSfsExtensionResponse(ev:Object):void {
            if (ev == null || ev.params == null) return;
            if (ev.params.type != "json") return;
            var o:Object = ev.params.dataObj;
            if (o == null) return;

            var cmd:String = ("cmd" in o && o.cmd != null) ? String(o.cmd) : "";
            if (cmd != "ct" && cmd != "umsg" && cmd != "stu" && cmd != "playerDeath") return;

            syncBossRoomState();

            if (cmd == "playerDeath") {
                for (var rk:String in _bossRegistry) {
                    if (rk.indexOf("p:") == 0) delete _bossRegistry[rk];
                }
                for (var ai:int = _bossNotifActive.length - 1; ai >= 0; ai--) {
                    if (String(_bossNotifActive[ai].id).indexOf("p:") == 0) {
                        removeBossNotifAt(ai);
                    }
                }
                _bossHealInverted = false;
                return;
            }

            if (cmd == "stu") {
                if (("sta" in o) && o.sta != null && ("$chi" in o.sta) && o.sta["$chi"] != null) {
                    _bossHealInverted = (Number(o.sta["$chi"]) < 0);
                }
                return;
            }

            if (cmd == "umsg") {
                if (("s" in o) && o.s != null && _gameRoot != null && _gameRoot.world != null) {
                    var uTxt:String = trimBossStr(String(o.s));
                    if (uTxt.length > 0) {
                        suppressNativeBossUpdate(uTxt);
                        pushBossNotif("umsg:" + uTxt, "", "BOSS_TEXT", uTxt, 3, 0, 3.2, true);
                    }
                }
                return;
            }

            var myUid:int = -1;
            if (_gameRoot != null && _gameRoot.sfc != null && ("myUserId" in _gameRoot.sfc)) {
                myUid = int(_gameRoot.sfc.myUserId);
            } else if (_gameRoot != null && _gameRoot.world != null && _gameRoot.world.myAvatar != null && _gameRoot.world.myAvatar.uid != null) {
                myUid = int(_gameRoot.world.myAvatar.uid);
            }

            var shownTextsInPacket:Object = null;
            var actions:Array = (("a" in o) && o.a is Array) ? (o.a as Array) : null;
            if (actions != null) {
                for (var i:int = 0; i < actions.length; i++) {
                    var act:Object = actions[i];
                    if (act == null) continue;
                    var aCmd:String = ("cmd" in act && act.cmd != null) ? String(act.cmd) : "";
                    if (aCmd != "aura+" && aCmd != "aura-" && aCmd != "aura++" && aCmd != "aura--") continue;

                    var cInf:String = ("cInf" in act && act.cInf != null) ? String(act.cInf) : "";
                    var tInf:String = ("tInf" in act && act.tInf != null) ? String(act.tInf) : "";
                    var isFromBoss:Boolean = (cInf.length > 2 && cInf.charAt(0) == "m" && cInf.charAt(1) == ":");
                    var isBossTarget:Boolean = (tInf.length > 2 && tInf.charAt(0) == "m" && tInf.charAt(1) == ":");
                    var isMe:Boolean = !isBossTarget && tInfHasUid(tInf, myUid);
                    if (!isMe && !isBossTarget) continue;

                    if (aCmd == "aura+" || aCmd == "aura++") {
                        var isBossMechanic:Boolean = (aCmd == "aura++");
                        if (isBossMechanic) {
                            // Boss -> Boss mechanic (aura++): requires m: -> m:, msgOn present, no val
                            if (!isFromBoss || !isBossTarget) continue;
                        } else {
                            // Boss -> Player effect (aura+): ignore boss targets and p: -> p: self-buffs
                            if (!isFromBoss || !isMe) continue;
                        }

                        var auras:Array = (("auras" in act) && act.auras is Array) ? (act.auras as Array) : null;
                        if (auras == null) continue;

                        for (var j:int = 0; j < auras.length; j++) {
                            var aura:Object = auras[j];
                            if (aura == null) continue;

                            var rawMsgOn:String = ("msgOn" in aura && aura.msgOn != null) ? String(aura.msgOn) : "";
                            var msgOn:String = (rawMsgOn.length > 0) ? trimBossStr(rawMsgOn) : "";
                            var hasMsgOn:Boolean = (msgOn.length > 0);
                            var hasCatProp:Boolean = ("cat" in aura && aura.cat != null && String(aura.cat).length > 0);
                            var hasValProp:Boolean = ("val" in aura && aura.val != null && String(aura.val).length > 0);
                            var cat:String = hasCatProp ? trimBossStr(String(aura.cat)).toLowerCase() : "";
                            var val:String = hasValProp ? trimBossStr(String(aura.val)) : "";
                            var hasCat:Boolean = (cat.length > 0);
                            var hasVal:Boolean = (val.length > 0);

                            var kind:String = "";
                            var pri:int = 2;
                            if (isBossMechanic) {
                                if (!hasMsgOn || hasVal) continue;
                                kind = "HAZARD_ALERT";
                                pri = 1;
                            } else {
                                if (!(hasCat || hasVal || hasMsgOn)) continue;
                                if (hasCat) {
                                    kind = "CC_ALERT";
                                    pri = 1;
                                } else if (hasVal) {
                                    kind = "SKILL_LOCK";
                                    pri = 2;
                                } else {
                                    kind = "HAZARD_ALERT";
                                    pri = 1;
                                }
                            }

                            var nam:String = ("nam" in aura && aura.nam != null) ? String(aura.nam) : "";
                            var isAt:Boolean = (hasMsgOn && msgOn.charAt(0) == "@");
                            var durNum:Number = (("dur" in aura) && aura.dur != null && !isNaN(Number(aura.dur)) && Number(aura.dur) > 0) ? Number(aura.dur) : 0;
                            var isNew:Boolean = ("isNew" in aura) ? Boolean(aura.isNew) : false;

                            var dispText:String = "";
                            if (hasMsgOn) {
                                var noAtRaw:String = isAt ? rawMsgOn.substr(rawMsgOn.indexOf("@") + 1) : rawMsgOn;
                                dispText = isAt ? trimBossStr(msgOn.substr(1)) : msgOn;
                                suppressNativeBossUpdate(noAtRaw);
                            } else if (kind == "SKILL_LOCK") {
                                dispText = val + " locked!";
                            } else if (nam.length > 0) {
                                dispText = nam;
                            }
                            if (dispText.length == 0) continue;

                            var targetScope:String = isMe ? ("p:" + myUid) : tInf;
                            var key:String = targetScope + ":" + nam + (hasVal ? (":" + val) : "");
                            var uiId:String = hasMsgOn ? (key + ":" + dispText) : key;
                            _bossRegistry[key] = true;
                            if (shownTextsInPacket == null) shownTextsInPacket = {};
                            shownTextsInPacket[dispText] = true;
                            pushBossNotif(uiId, key, kind, dispText, pri, durNum, 3.2, isNew);
                        }
                    } else {
                        // aura- / aura--: server expirations often omit cInf or set cInf to player; rely on target + registry/msgOff
                        var remList:Array = null;
                        if (("auras" in act) && act.auras is Array) remList = act.auras as Array;
                        else if (("aura" in act) && act.aura != null) remList = [act.aura];
                        if (remList == null) continue;

                        for (var rj:int = 0; rj < remList.length; rj++) {
                            var rAura:Object = remList[rj];
                            if (rAura == null) continue;
                            var rawMsgOff:String = ("msgOff" in rAura && rAura.msgOff != null) ? String(rAura.msgOff) : "";
                            var rMsgOff:String = (rawMsgOff.length > 0) ? trimBossStr(rawMsgOff) : "";
                            var hasMsgOff:Boolean = (rMsgOff.length > 0);

                            var rNam:String = ("nam" in rAura && rAura.nam != null) ? String(rAura.nam) : "";
                            var rVal:String = ("val" in rAura && rAura.val != null) ? String(rAura.val) : "";
                            var rScope:String = isMe ? ("p:" + myUid) : tInf;
                            var rKey:String = rScope + ":" + rNam + (rVal.length > 0 ? (":" + rVal) : "");
                            var wasActive:Boolean = (_bossRegistry[rKey] != null);

                            if (wasActive || hasMsgOff) {
                                delete _bossRegistry[rKey];
                                removeBossNotifById(rKey);
                                if (hasMsgOff) {
                                    var rAt:Boolean = (rMsgOff.charAt(0) == "@");
                                    var noAtOff:String = rAt ? rawMsgOff.substr(rawMsgOff.indexOf("@") + 1) : rawMsgOff;
                                    var dispOff:String = rAt ? trimBossStr(rMsgOff.substr(1)) : rMsgOff;
                                    suppressNativeBossUpdate(noAtOff);
                                    if (shownTextsInPacket == null) shownTextsInPacket = {};
                                    shownTextsInPacket[dispOff] = true;
                                    pushBossNotif(rKey + ":end:" + dispOff, "", "EFFECT_END", dispOff, 4, 0, 1.8, true);
                                }
                            }
                        }
                    }
                }
            }

            // Boss text messages from anims[].msg (ChargeA/ChargeB/"truth"/"listen"/etc.)
            var anims:Array = (("anims" in o) && o.anims is Array) ? (o.anims as Array) : null;
            if (anims != null) {
                for (var ki:int = 0; ki < anims.length; ki++) {
                    var kan:Object = anims[ki];
                    if (kan == null || !("msg" in kan) || kan.msg == null) continue;
                    var kcInf:String = ("cInf" in kan && kan.cInf != null) ? String(kan.cInf) : "";
                    if (kcInf.length < 3 || kcInf.charAt(0) != "m" || kcInf.charAt(1) != ":") continue;

                    var kResolved:String = resolveBossMonMsg(String(kan.msg), kcInf);
                    var kTrimmed:String = trimBossStr(kResolved);
                    if (kTrimmed.length > 0) {
                        suppressNativeBossUpdate(kResolved);
                        suppressNativeBossUpdate(String(kan.msg));
                        if (shownTextsInPacket == null || shownTextsInPacket[kTrimmed] != true) {
                            if (shownTextsInPacket == null) shownTextsInPacket = {};
                            shownTextsInPacket[kTrimmed] = true;
                            pushBossNotif("tele:" + kTrimmed, "", "BOSS_TEXT", kTrimmed, 2, 0, 3.2, true);
                        }
                    }
                }
            }
        }

        private function suppressNativeUpdatesChildren(now:int):void {
            if (_bossHookedUpdates == null || now > _bossSuppressUntil) return;
            var n:int = _bossHookedUpdates.numChildren;
            for (var i:int = 1; i < n; i++) {
                var ch:DisplayObject = _bossHookedUpdates.getChildAt(i);
                if (ch == null || !ch.visible) continue;
                try {
                    if (("t1" in ch) && ch["t1"] != null && ("ti" in ch["t1"]) && ch["t1"]["ti"] != null) {
                        var txt:String = String(ch["t1"]["ti"].text);
                        var trm:String = trimBossStr(txt);
                        var exp:int = int(_bossSuppressedMsgs[txt]);
                        if (exp <= 0) exp = int(_bossSuppressedMsgs[trm]);
                        if (exp >= now) {
                            ch.visible = false;
                            ch.alpha = 0;
                            if (ch is MovieClip) MovieClip(ch).stop();
                        }
                    }
                } catch (e:*) {}
            }
        }

        private function ensureBossBannerLayer():Sprite {
            if (_gameRoot == null) return null;
            var ui:DisplayObjectContainer = null;
            try { ui = _gameRoot.ui as DisplayObjectContainer; } catch (e0:*) {}
            if (ui == null) return null;

            if (_bossBannerLayer == null) {
                _bossBannerLayer = new Sprite();
                _bossBannerLayer.name = BOSS_NOTIF_LAYER_NAME;
                _bossBannerLayer.mouseEnabled = false;
                _bossBannerLayer.mouseChildren = false;
            }
            if (_bossBannerLayer.parent != ui) {
                ui.addChild(_bossBannerLayer);
            }
            try {
                if (_bossHookedUpdates != null && _bossHookedUpdates.parent == ui) {
                    var targetIdx:int = ui.getChildIndex(_bossHookedUpdates) + 1;
                    if (targetIdx >= ui.numChildren) targetIdx = ui.numChildren - 1;
                    if (ui.getChildIndex(_bossBannerLayer) != targetIdx) {
                        ui.setChildIndex(_bossBannerLayer, targetIdx);
                    }
                }
            } catch (eZ:*) {}

            if (_bossAnchorUpdatesRef != _bossHookedUpdates || isNaN(_bossAnchorX) || isNaN(_bossAnchorY)) {
                _bossAnchorUpdatesRef = _bossHookedUpdates;
                var cx:Number = 480;
                var baseY:Number = 155;
                if (_bossHookedUpdates != null) {
                    baseY = _bossHookedUpdates.y;
                    try {
                        var up:Object = ("uproto" in _bossHookedUpdates) ? _bossHookedUpdates["uproto"] : null;
                        if (up != null && ("t1" in up) && up["t1"] != null && ("ti" in up["t1"]) && up["t1"]["ti"] is DisplayObject) {
                            var tiDisp:DisplayObject = up["t1"]["ti"] as DisplayObject;
                            var bTi:Rectangle = tiDisp.getBounds(ui);
                            if (bTi != null && bTi.width > 40) {
                                cx = bTi.left + bTi.width * 0.5;
                            }
                        } else if (up is DisplayObject) {
                            cx = _bossHookedUpdates.x + DisplayObject(up).x;
                        } else {
                            cx = _bossHookedUpdates.x;
                        }
                    } catch (ePos:*) {}
                }
                _bossAnchorX = Math.round(cx);
                _bossAnchorY = Math.round(baseY);
            }
            _bossBannerLayer.x = _bossAnchorX;
            _bossBannerLayer.y = _bossAnchorY;
            return _bossBannerLayer;
        }

        private function tickBossNotifications():void {
            if (!_optBossNotifEnabled) return;
            var now:int = getTimer();
            if (_bossNotifActive.length == 0 && now > _bossSuppressUntil && (_bossBannerLayer == null || _bossBannerLayer.parent == null)) {
                return;
            }

            if (_gameRoot == null || _gameRoot.world == null) {
                if (_bossNotifActive.length > 0 || (_bossBannerLayer != null && _bossBannerLayer.parent != null)) {
                    clearActiveBossNotifs();
                }
                return;
            }

            var curRoom:int = -1;
            try { curRoom = int(_gameRoot.world.curRoom); } catch (eR:*) {}
            if (curRoom != _bossLastRoom) {
                _bossLastRoom = curRoom;
                clearActiveBossNotifs();
                return;
            }

            suppressNativeUpdatesChildren(now);
            if (now > _bossSuppressUntil) {
                _bossSuppressedMsgs = {};
            }

            for (var i:int = _bossNotifActive.length - 1; i >= 0; i--) {
                var it:Object = _bossNotifActive[i];
                if (now >= int(it.expireMs)) {
                    if (it.regKey != null && String(it.regKey).length > 0) {
                        delete _bossRegistry[it.regKey];
                    } else if (String(it.id).indexOf(":end") < 0) {
                        delete _bossRegistry[it.id];
                    }
                    removeBossNotifAt(i);
                }
            }

            if (_bossNotifActive.length == 0) {
                if (_bossBannerLayer != null && _bossBannerLayer.parent != null) {
                    try { _bossBannerLayer.parent.removeChild(_bossBannerLayer); } catch (eRm:*) {}
                }
                return;
            }

            var layer:Sprite = ensureBossBannerLayer();
            if (layer == null) return;

            var yCursor:Number = 0;
            for (var k:int = 0; k < _bossNotifActive.length; k++) {
                var entry:Object = _bossNotifActive[k];
                var wrap:Sprite = entry.wrap as Sprite;
                if (wrap == null) continue;
                if (wrap.parent != layer) layer.addChild(wrap);

                var remMs:int = int(entry.expireMs) - now;
                if (remMs < 0) remMs = 0;
                var hasDur:Boolean = Boolean(entry.hasDur);

                var tTf:TextField = entry.timerTf as TextField;
                var tsTf:TextField = entry.timerShadowTf as TextField;
                if (tTf != null) {
                    if (hasDur) {
                        var wholeSec:int = int(Math.ceil(remMs / 1000.0));
                        if (wholeSec < 1) wholeSec = 1;
                        if (wholeSec != int(entry.lastWholeSec)) {
                            entry.lastWholeSec = wholeSec;
                            var secStr:String = wholeSec + "s";
                            tTf.text = secStr;
                            if (tsTf != null) tsTf.text = secStr;
                        }
                        if (!tTf.visible) {
                            tTf.visible = true;
                            if (tsTf != null) tsTf.visible = true;
                        }
                    } else if (tTf.visible) {
                        tTf.visible = false;
                        if (tsTf != null) tsTf.visible = false;
                    }
                }

                var xOff:Number = 0;
                var alphaVal:Number = 1.0;
                var scVal:Number = 1.0;
                var animStart:int = int(entry.animStartMs);
                if (animStart > 0) {
                    var elapsed:int = now - animStart;
                    if (elapsed < 220) {
                        var p:Number = elapsed / 220.0;
                        if (Boolean(entry.critical)) {
                            xOff = Math.sin(p * Math.PI * 3.0) * 3.0 * (1.0 - p);
                        } else {
                            alphaVal = 0.35 + 0.65 * p;
                            scVal = 0.95 + 0.05 * p;
                        }
                    } else {
                        entry.animStartMs = 0;
                    }
                }

                var targetWY:Number = yCursor - Number(entry.h) * 0.5;
                if (xOff != entry.lastWX) { entry.lastWX = xOff; wrap.x = xOff; }
                if (targetWY != entry.lastWY) { entry.lastWY = targetWY; wrap.y = targetWY; }
                if (alphaVal != entry.lastWA) { entry.lastWA = alphaVal; wrap.alpha = alphaVal; }
                if (scVal != entry.lastWSc) {
                    entry.lastWSc = scVal;
                    wrap.scaleX = scVal;
                    wrap.scaleY = scVal;
                }

                yCursor -= (Number(entry.h) + 8);
            }
        }

        private function clearActiveBossNotifs():void {
            for (var i:int = _bossNotifActive.length - 1; i >= 0; i--) {
                removeBossNotifAt(i);
            }
            _bossRegistry = {};
            _bossSuppressedMsgs = {};
            _bossSuppressUntil = 0;
            _bossHealInverted = false;
            if (_bossBannerLayer != null && _bossBannerLayer.parent != null) {
                try { _bossBannerLayer.parent.removeChild(_bossBannerLayer); } catch (e:*) {}
            }
        }

        private function cleanupAllBossNotifs():void {
            if (_bossHookedSfc != null) {
                try { _bossHookedSfc.removeEventListener("onExtensionResponse", onBossSfsExtensionResponse); } catch (e:*) {}
                _bossHookedSfc = null;
            }
            if (_bossHookedUpdates != null) {
                try { _bossHookedUpdates.removeEventListener(Event.ADDED, onBossUpdatesChildAdded); } catch (e2:*) {}
                try {
                    var un:int = _bossHookedUpdates.numChildren;
                    for (var ui:int = 1; ui < un; ui++) {
                        var uch:DisplayObject = _bossHookedUpdates.getChildAt(ui);
                        if (uch != null && !uch.visible) {
                            uch.visible = true;
                            uch.alpha = 1.0;
                            if (uch is MovieClip) MovieClip(uch).play();
                        }
                    }
                } catch (e3:*) {}
                _bossHookedUpdates = null;
            }
            _bossAnchorUpdatesRef = null;
            clearActiveBossNotifs();
        }

        // =========================================================================
        // DYNAMIC LOGIN SCENE: Random In-Game Map + Last Character Outfit (Zero-Leak)
        // =========================================================================

        private function getLoginSceneStore():SharedObject {
            try {
                return SharedObject.getLocal(LOGIN_SCENE_SO);
            } catch (e:*) {}
            return null;
        }

        private var snapshotPending:Boolean = false;

        private function scheduleLoginSnapshot():void {
            if (snapshotPending) return;
            snapshotPending = true;
            setTimeout(function():void {
                snapshotPending = false;
                if (_gameRoot == null || _loginScene != null) return;
                try {
                    var w:Object = _gameRoot["world"];
                    if (w == null || w.mapLoadInProgress || w.myAvatar == null) return;
                    var leaf:Object = w.myAvatar.dataLeaf;
                    if (leaf == null || int(leaf.intState) != 1) return;
                    capturePlayerLoginSnapshot();
                } catch (ignored:*) {}
            }, 250);
        }

        private function capturePlayerLoginSnapshot():void {
            if (_gameRoot == null) return;
            try {
                var world:Object = ("world" in _gameRoot) ? _gameRoot["world"] : null;
                if (world == null) return;
                var myAv:Object = ("myAvatar" in world) ? world["myAvatar"] : null;
                if (myAv == null || myAv.objData == null) return;

                var uname:String = "";
                if (myAv.dataLeaf != null && myAv.dataLeaf.strUsername != null) {
                    uname = String(myAv.dataLeaf.strUsername).replace(/^\s+|\s+$/g, "").toLowerCase();
                }
                if (uname.length == 0 && myAv.objData.strUsername != null) {
                    uname = String(myAv.objData.strUsername).replace(/^\s+|\s+$/g, "").toLowerCase();
                }
                if (uname.length == 0 && ("pnm" in myAv) && myAv.pnm != null) {
                    uname = String(myAv.pnm).replace(/^\s+|\s+$/g, "").toLowerCase();
                }
                if (uname.length == 0 || uname == "null" || uname == "undefined") return;

                var outfitSig:String = uname + "||" + buildPlayerOutfitSig();
                var mapFile:String = "";
                if ("strMapFileName" in world && world["strMapFileName"] != null) {
                    mapFile = String(world["strMapFileName"]).replace(/^\s+|\s+$/g, "");
                }
                if (mapFile == "null" || mapFile == "undefined" || mapFile.indexOf(".swf") < 0) {
                    mapFile = "";
                }
                // Skip private houses or malformed paths so random backgrounds stay scenic
                if (mapFile.toLowerCase().indexOf("house") >= 0) {
                    mapFile = "";
                }

                var outfitChanged:Boolean = (outfitSig != _lastSavedOutfitSig);
                var mapChanged:Boolean = (mapFile.length > 0 && mapFile != _lastSavedMapFile);
                if (!outfitChanged && !mapChanged) return;

                var so:SharedObject = getLoginSceneStore();
                if (so == null || so.data == null) return;

                if (outfitChanged) {
                    _lastSavedOutfitSig = outfitSig;
                    var od:Object = myAv.objData;
                    var dl:Object = myAv.dataLeaf;
                    var eqp:Object = od.eqp;
                    var savedEqp:Object = {};
                    if (eqp != null) {
                        var slots:Array = ["Weapon", "he", "ba", "ar", "co", "pe", "mi"];
                        for (var i:int = 0; i < slots.length; i++) {
                            var sk:String = slots[i];
                            var it:Object = eqp[sk];
                            if (it != null && it.sFile != null && String(it.sFile) != "none") {
                                savedEqp[sk] = {
                                    sFile: String(it.sFile),
                                    sLink: (it.sLink != null) ? String(it.sLink) : "",
                                    sType: (it.sType != null) ? String(it.sType) : ""
                                };
                            }
                        }
                    }
                    if (so.data.outfits == null) so.data.outfits = {};
                    so.data.outfits[uname] = {
                        strGender: String(od.strGender || "M"),
                        strHairName: String(od.strHairName || ""),
                        strHairFilename: String(od.strHairFilename || ""),
                        intColorHair: od.intColorHair,
                        intColorSkin: od.intColorSkin,
                        intColorEye: od.intColorEye,
                        intColorBase: od.intColorBase,
                        intColorTrim: od.intColorTrim,
                        intColorAccessory: od.intColorAccessory,
                        showHelm: (dl != null) ? Boolean(dl.showHelm) : true,
                        showCloak: (dl != null) ? Boolean(dl.showCloak) : true,
                        showGround: isGroundVisibleBySetting(),
                        showPet: isPetVisibleBySetting(myAv),
                        eqp: savedEqp
                    };
                    so.data.lastUser = uname;
                }

                if (mapChanged) {
                    _lastSavedMapFile = mapFile;
                    var maps:Array = (so.data.maps is Array) ? (so.data.maps as Array) : [];
                    var lowMap:String = mapFile.toLowerCase();
                    for (var mi:int = maps.length - 1; mi >= 0; mi--) {
                        if (String(maps[mi]).toLowerCase() == lowMap) {
                            maps.splice(mi, 1);
                        }
                    }
                    maps.push(mapFile);
                    while (maps.length > 2) {
                        maps.shift();
                    }
                    so.data.maps = maps;

                    // Capture 1x clean in-game world.map snapshot (already scrubbed of QS/pads/spawns by AQW)
                    var aliveState:Boolean = (myAv.dataLeaf == null || !("intState" in myAv.dataLeaf) || int(myAv.dataLeaf.intState) != 0);
                    if (aliveState && ("map" in world) && world["map"] is DisplayObject) {
                        captureCleanWorldMapBitmap(world["map"] as DisplayObject, mapFile, so);
                    }
                }

                so.flush();
            } catch (e:*) {}
        }

        private function suppressDefaultLoginChildren(mcTitle:DisplayObjectContainer):void {
            if (mcTitle == null || _loginScene == null) return;
            try {
                if (_loginScene.parent != mcTitle) {
                    mcTitle.addChild(_loginScene);
                }
                if (mcTitle.getChildIndex(_loginScene) < mcTitle.numChildren - 1) {
                    mcTitle.setChildIndex(_loginScene, mcTitle.numChildren - 1);
                }
                for (var i:int = 0; i < mcTitle.numChildren; i++) {
                    var ch:DisplayObject = mcTitle.getChildAt(i);
                    if (ch != null && ch != _loginScene && ch.visible) {
                        ch.visible = false;
                    }
                }
            } catch (e:*) {}
        }

        private function onLoginTitleChildAdded(e:Event):void {
            if (_loginTitleHost == null || _loginScene == null) return;
            var tgt:DisplayObject = e.target as DisplayObject;
            if (tgt != null && tgt.parent == _loginTitleHost && tgt != _loginScene) {
                suppressDefaultLoginChildren(_loginTitleHost);
            }
        }

        private function tickLoginScene(allowSnapshot:Boolean = false):void {
            if (_gameRoot == null) return;
            var mcLogin:DisplayObjectContainer = null;
            try {
                if ("mcLogin" in _gameRoot) mcLogin = _gameRoot["mcLogin"] as DisplayObjectContainer;
            } catch (e0:*) {}

            var loginActive:Boolean = (mcLogin != null && mcLogin.stage != null && mcLogin.visible);
            if (!loginActive) {
                if (_loginScene != null) {
                    disposeLoginScene();
                }
                _loginSessionBgSlot = -1;
                _loginTypedUser = "";
                if (allowSnapshot && (_frameCounter % 150) == 0) {
                    scheduleLoginSnapshot();
                }
                return;
            }

            // Replace bottom Login pill links with "Right-click to open CodexRuffle Settings"
            applyLoginBottomHint(mcLogin);

            var mcTitle:DisplayObjectContainer = null;
            try {
                if ("mcTitle" in mcLogin) mcTitle = mcLogin["mcTitle"] as DisplayObjectContainer;
            } catch (e1:*) {}
            if (mcTitle == null) return;

            if (_loginScene == null || _loginTitleHost != mcTitle) {
                initLoginScene(mcLogin, mcTitle);
            }

            if (_loginScene == null) return;

            // Keep default Generic2.swf hidden at all times (0-frame guarantee)
            suppressDefaultLoginChildren(mcTitle);
            if (_loginMapReady && mcTitle.alpha < 1.0) {
                mcTitle.alpha = 1.0;
            }

            // Settle avatar part visibility cleanly while armor/helm/cape SWFs finish loading
            if (_loginAvMC != null) {
                if (_loginSettleFrames > 0) {
                    applyLoginAvatarVisibility();
                    _loginSettleFrames--;
                } else if ((_frameCounter % 20) == 0) {
                    applyLoginAvatarVisibility();
                }
            }

            // If user types/switches account in Login username field, live-update character outfit
            if ((_frameCounter % 15) == 0) {
                var targetUser:String = resolveLoginTargetUser(mcLogin);
                if (targetUser.length > 0 && targetUser != _loginShownUser) {
                    spawnLoginCharacter(targetUser);
                }
            }
        }

        private function applyLoginBottomHint(mcLogin:DisplayObjectContainer):void {
            if (mcLogin == null) return;
            try {
                var fp:DisplayObject = ("mcForgotPassword" in mcLogin) ? (mcLogin["mcForgotPassword"] as DisplayObject) : null;
                var existing:TextField = mcLogin.getChildByName("__grimCodexLoginHint") as TextField;
                if (fp == null) {
                    if (existing != null) existing.visible = false;
                    return;
                }

                if (existing == null) {
                    var b:Rectangle = fp.getBounds(mcLogin);
                    var hintY:Number = (b != null && b.height > 4) ? (b.y + (b.height - 20) * 0.5 + 4) : 529;
                    var tf:TextField = new TextField();
                    tf.name = "__grimCodexLoginHint";
                    tf.selectable = false;
                    tf.mouseEnabled = false;
                    tf.multiline = false;
                    tf.wordWrap = false;
                    tf.width = 400;
                    tf.height = 20;
                    tf.x = 280;
                    tf.y = hintY;
                    var fmt:TextFormat = new TextFormat("Arial", 11.5, 0x39FF14, true, false, false, null, null, "center");
                    tf.defaultTextFormat = fmt;
                    tf.text = "Right-click to open CodexRuffle Settings";
                    mcLogin.addChild(tf);
                } else {
                    existing.visible = true;
                }
            } catch (eHint:*) {}
        }

        private function readActiveGameLoginUsername():String {
            try {
                var dom:ApplicationDomain = null;
                if (_gameRoot is DisplayObject && DisplayObject(_gameRoot).loaderInfo != null) {
                    dom = DisplayObject(_gameRoot).loaderInfo.applicationDomain;
                }
                if (dom == null) dom = ApplicationDomain.currentDomain;
                while (dom != null) {
                    if (dom.hasDefinition("Game")) {
                        var gameCls:Class = dom.getDefinition("Game") as Class;
                        if (gameCls != null) {
                            if ("loginInfo" in gameCls && gameCls["loginInfo"] != null && gameCls["loginInfo"].strUsername != null) {
                                var li:String = String(gameCls["loginInfo"].strUsername).replace(/^\s+|\s+$/g, "").toLowerCase();
                                if (li.length > 0 && li != "null" && li != "undefined") return li;
                            }
                            if ("objLogin" in gameCls && gameCls["objLogin"] != null && gameCls["objLogin"].unm != null) {
                                var un:String = String(gameCls["objLogin"].unm).replace(/^\s+|\s+$/g, "").toLowerCase();
                                if (un.length > 0 && un != "null" && un != "undefined") return un;
                            }
                        }
                        break;
                    }
                    dom = dom.parentDomain;
                }
            } catch (e:*) {}
            return "";
        }

        private function resolveLoginTargetUser(mcLogin:DisplayObjectContainer):String {
            var typed:String = "";
            try {
                if (mcLogin != null && ("ni" in mcLogin) && mcLogin["ni"] is TextField) {
                    typed = String(TextField(mcLogin["ni"]).text || "").replace(/^\s+|\s+$/g, "").toLowerCase();
                    if (typed.length > 0) {
                        _loginTypedUser = typed;
                    }
                }
            } catch (e:*) {}

            var so:SharedObject = getLoginSceneStore();
            if (so == null || so.data == null || so.data.outfits == null) return "";

            // 1. Live typed username on Login screen
            if (typed.length > 0 && so.data.outfits[typed] != null) {
                return typed;
            }
            // 2. Consistent username on Select a Server screen (where mcLogin.ni no longer exists)
            if (typed.length == 0) {
                if (_loginTypedUser.length > 0 && so.data.outfits[_loginTypedUser] != null) {
                    return _loginTypedUser;
                }
                var activeLoginU:String = readActiveGameLoginUsername();
                if (activeLoginU.length > 0 && so.data.outfits[activeLoginU] != null) {
                    _loginTypedUser = activeLoginU;
                    return activeLoginU;
                }
            }
            // 3. Fallback to last logged-in user
            var lastU:String = (so.data.lastUser != null) ? String(so.data.lastUser) : "";
            if (lastU.length > 0 && so.data.outfits[lastU] != null) {
                return lastU;
            }
            return "";
        }

        private function pickRandomLoginMap():String {
            var pool:Array = [];
            var seen:Object = {};
            var so:SharedObject = getLoginSceneStore();
            var lastPicked:String = "";
            if (so != null && so.data != null) {
                if (so.data.lastLoginMap != null) lastPicked = String(so.data.lastLoginMap).toLowerCase();
                if (so.data.maps is Array) {
                    var savedMaps:Array = so.data.maps as Array;
                    if (savedMaps.length > 2) {
                        savedMaps = savedMaps.slice(savedMaps.length - 2);
                        so.data.maps = savedMaps;
                    }
                    for (var i:int = 0; i < savedMaps.length; i++) {
                        var sm:String = String(savedMaps[i] || "").replace(/^\s+|\s+$/g, "");
                        if (sm.length > 4 && sm.indexOf(".swf") > 0 && !seen[sm.toLowerCase()]) {
                            pool.push(sm);
                            seen[sm.toLowerCase()] = true;
                        }
                    }
                }
            }

            // Use built-in defaults only before the user has at least 2 visited maps saved
            if (pool.length < 2) {
                for (var d:int = 0; d < LOGIN_DEFAULT_MAPS.length; d++) {
                    var dm:String = String(LOGIN_DEFAULT_MAPS[d]);
                    if (!seen[dm.toLowerCase()]) {
                        pool.push(dm);
                        seen[dm.toLowerCase()] = true;
                    }
                }
            }

            if (pool.length == 0) return "town-Yulgar.swf";

            // Avoid repeating the exact same map twice in a row
            var filtered:Array = [];
            for (var j:int = 0; j < pool.length; j++) {
                if (String(pool[j]).toLowerCase() != lastPicked) {
                    filtered.push(pool[j]);
                }
            }
            var pickFrom:Array = (filtered.length > 0) ? filtered : pool;
            var chosen:String = String(pickFrom[int(Math.floor(Math.random() * pickFrom.length))]);

            try {
                if (so != null && so.data != null) {
                    so.data.lastLoginMap = chosen;
                    so.flush();
                }
            } catch (e:*) {}

            return chosen;
        }

        private function initLoginScene(mcLogin:DisplayObjectContainer, mcTitle:DisplayObjectContainer):void {
            disposeLoginScene();

            _loginGen++;
            var gen:int = _loginGen;
            _loginTitleHost = mcTitle;
            _loginMapReady = false;
            _loginShownUser = "";
            try { if (_store != null) _store["__grimCodexLoginMapReady"] = false; } catch (eFlag:*) {}

            var scene:Sprite = new Sprite();
            scene.name = LOGIN_SCENE_NAME;
            scene.mouseEnabled = false;
            scene.mouseChildren = false;
            scene.alpha = 1.0;
            scene.scrollRect = new Rectangle(0, 0, 960, 550);

            // Solid backdrop inside scene while map SWF downloads (~200ms) so default Generic2 never leaks through
            scene.graphics.beginFill(0x000000, 1);
            scene.graphics.drawRect(0, 0, 960, 550);
            scene.graphics.endFill();

            var mapHolder:Sprite = new Sprite();
            mapHolder.mouseEnabled = false;
            mapHolder.mouseChildren = false;
            scene.addChild(mapHolder);

            // No dark filter/scrim over map — keep map crisp and bright in its natural colors
            var charHolder:Sprite = new Sprite();
            charHolder.mouseEnabled = false;
            charHolder.mouseChildren = false;
            scene.addChild(charHolder);

            mcTitle.addChild(scene);
            _loginScene = scene;
            _loginMapHolder = mapHolder;
            _loginCharHolder = charHolder;

            // Immediately hide any default Generic2.swf children and hook future BGLoader adds synchronously (0-frame)
            suppressDefaultLoginChildren(mcTitle);
            mcTitle.alpha = 1.0;
            try {
                mcTitle.addEventListener(Event.ADDED, onLoginTitleChildAdded, false, 0, false);
            } catch (eAddL:*) {}

            // Fast path (<10ms, zero network wait, zero black delay): restore cached 100% map BitmapData from local disk
            if (!tryLoadCachedLoginMapBitmap()) {
                // Fallback for first-time run before any in-game map snapshot exists
                var mapFile:String = pickRandomLoginMap();
                loadLoginMapSwf(mapFile, gen, false);
            }

            // Spawn user's last saved character outfit proportionally on the left showcase area
            var targetUser:String = resolveLoginTargetUser(mcLogin);
            if (targetUser.length > 0) {
                spawnLoginCharacter(targetUser);
            }
        }

        private function saveLoginMapBitmapToSlot(mapFile:String, snap:BitmapData, soMeta:SharedObject):void {
            if (snap == null || soMeta == null || soMeta.data == null) return;
            try {
                var slots:Array = (soMeta.data.bgSlots is Array) ? (soMeta.data.bgSlots as Array) : ["", ""];
                while (slots.length < 2) slots.push("");
                if (slots.length > 2) slots = slots.slice(0, 2);

                var low:String = mapFile.toLowerCase();
                var targetSlot:int = -1;
                for (var i:int = 0; i < 2; i++) {
                    if (String(slots[i] || "").toLowerCase() == low) {
                        targetSlot = i;
                        break;
                    }
                }
                if (targetSlot < 0) {
                    var lastWrite:int = ("bgLastWriteSlot" in soMeta.data) ? int(soMeta.data.bgLastWriteSlot) : -1;
                    targetSlot = (lastWrite == 0) ? 1 : 0;
                }

                var ba:ByteArray = snap.getPixels(new Rectangle(0, 0, 960, 550));
                ba.compress();

                var soBg:SharedObject = SharedObject.getLocal("grimcodex_login_bg_" + targetSlot);
                if (soBg != null && soBg.data != null) {
                    soBg.data.map = mapFile;
                    soBg.data.w = 960;
                    soBg.data.h = 550;
                    soBg.data.px = ba;
                    soBg.flush();
                }

                slots[targetSlot] = mapFile;
                soMeta.data.bgSlots = slots;
                soMeta.data.bgLastWriteSlot = targetSlot;
            } catch (eSave:*) {}
        }

        private function captureCleanWorldMapBitmap(mapDisp:DisplayObject, mapFile:String, soMeta:SharedObject):void {
            if (mapDisp == null || soMeta == null || soMeta.data == null) return;
            try {
                // Skip if this map is already cached in one of the 2 slots (0 ms in-game cost on revisit)
                if (soMeta.data.bgSlots is Array) {
                    var existing:Array = soMeta.data.bgSlots as Array;
                    var low:String = mapFile.toLowerCase();
                    for (var i:int = 0; i < existing.length && i < 2; i++) {
                        if (String(existing[i] || "").toLowerCase() == low) {
                            var chkSo:SharedObject = SharedObject.getLocal("grimcodex_login_bg_" + i);
                            if (chkSo != null && chkSo.data != null && chkSo.data.px is ByteArray && ByteArray(chkSo.data.px).length > 1000) {
                                return;
                            }
                        }
                    }
                }
                if (mapDisp.width < 200 || mapDisp.height < 150) return;

                // Render clean 1.30x zoomed-in snapshot without mutating live world.map
                var mtx:Matrix = new Matrix();
                var z:Number = 1.30;
                mtx.scale(z, z);
                mtx.translate(480 - (480 * z), 275 - (275 * z));

                var snap:BitmapData = new BitmapData(960, 550, false, 0x000000);
                snap.draw(mapDisp, mtx, null, null, new Rectangle(0, 0, 960, 550), true);
                saveLoginMapBitmapToSlot(mapFile, snap, soMeta);
                snap.dispose();
            } catch (eCap:*) {}
        }

        private function tryLoadCachedLoginMapBitmap():Boolean {
            if (_loginMapHolder == null) return false;
            try {
                var soMeta:SharedObject = getLoginSceneStore();
                if (soMeta == null || soMeta.data == null) return false;

                var avail:Array = [];
                for (var s:int = 0; s < 2; s++) {
                    var soBg:SharedObject = SharedObject.getLocal("grimcodex_login_bg_" + s);
                    if (soBg != null && soBg.data != null && soBg.data.px is ByteArray && ByteArray(soBg.data.px).length > 1000) {
                        avail.push(s);
                    }
                }
                if (avail.length == 0) return false;

                var lastSlot:int = ("lastBgSlot" in soMeta.data) ? int(soMeta.data.lastBgSlot) : -1;
                var chosenSlot:int = int(avail[0]);
                if (_loginSessionBgSlot >= 0 && avail.indexOf(_loginSessionBgSlot) >= 0) {
                    // Keep the exact same map when moving from Login -> Select a Server
                    chosenSlot = _loginSessionBgSlot;
                } else if (avail.length > 1) {
                    chosenSlot = (lastSlot == int(avail[0])) ? int(avail[1]) : int(avail[0]);
                }
                _loginSessionBgSlot = chosenSlot;

                var pickSo:SharedObject = SharedObject.getLocal("grimcodex_login_bg_" + chosenSlot);
                if (pickSo == null || pickSo.data == null || !(pickSo.data.px is ByteArray)) return false;

                var srcBa:ByteArray = pickSo.data.px as ByteArray;
                var raw:ByteArray = new ByteArray();
                srcBa.position = 0;
                raw.writeBytes(srcBa, 0, srcBa.length);
                raw.position = 0;
                raw.uncompress();
                raw.position = 0;

                if (raw.length != 960 * 550 * 4) {
                    raw.clear();
                    return false;
                }

                disposeLoginMapBitmap();
                var snap:BitmapData = new BitmapData(960, 550, false, 0x000000);
                snap.setPixels(new Rectangle(0, 0, 960, 550), raw);
                raw.clear();

                var bmp:Bitmap = new Bitmap(snap, "auto", true);
                while (_loginMapHolder.numChildren > 0) {
                    _loginMapHolder.removeChildAt(0);
                }
                _loginMapHolder.addChild(bmp);
                _loginMapBitmapData = snap;
                _loginMapReady = true;

                try {
                    soMeta.data.lastBgSlot = chosenSlot;
                    soMeta.flush();
                } catch (eFl:*) {}
                try { if (_store != null) _store["__grimCodexLoginMapReady"] = true; } catch (eMR:*) {}
                suppressDefaultLoginChildren(_loginTitleHost);
                try { if (_loginTitleHost != null) _loginTitleHost.alpha = 1.0; } catch (eAl:*) {}
                return true;
            } catch (eLoad:*) {}
            return false;
        }

        private function loadLoginMapSwf(mapFile:String, gen:int, isFallback:Boolean):void {
            if (gen != _loginGen || _loginMapHolder == null) return;
            cleanupLoginMapLoader();

            try {
                var basePath:String = "";
                try { basePath = String(_gameRoot.getFilePath()); } catch (eP:*) {}
                if (basePath.length == 0) basePath = "https://game.aq.com/game/gamefiles/";
                var rel:String = (mapFile.indexOf("maps/") == 0) ? mapFile : ("maps/" + mapFile);
                var url:String = basePath + rel;
                try {
                    if ("vswf" in _gameRoot) url = _gameRoot.vswf(url);
                } catch (eV:*) {}

                var ldr:Loader = new Loader();
                _loginMapLoader = ldr;
                _loginMapDomain = new ApplicationDomain(null);

                var onDone:Function = function(ev:Event):void {
                    try {
                        ldr.contentLoaderInfo.removeEventListener(Event.COMPLETE, onDone);
                        ldr.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, onErr);
                        ldr.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr);
                    } catch (eR:*) {}
                    if (gen != _loginGen || _loginMapHolder == null) {
                        try { ldr.unloadAndStop(true); } catch (eU:*) {}
                        return;
                    }
                    try {
                        var mapDisp:DisplayObject = ldr.content;
                        if (mapDisp != null) {
                            if (mapDisp is MovieClip) {
                                var mc:MovieClip = mapDisp as MovieClip;
                                try { mc.gotoAndStop("Enter"); } catch (eF1:*) {
                                    try { mc.gotoAndStop(1); } catch (eF2:*) {}
                                }
                            }
                            if (mapDisp is InteractiveObject) InteractiveObject(mapDisp).mouseEnabled = false;
                            if (mapDisp is DisplayObjectContainer) {
                                DisplayObjectContainer(mapDisp).mouseChildren = false;
                                hideMapInteractiveClutter(mapDisp as DisplayObjectContainer);
                            }
                            while (_loginMapHolder.numChildren > 0) {
                                _loginMapHolder.removeChildAt(0);
                            }
                            _loginMapHolder.addChild(mapDisp);
                            fitMapToLoginStage(mapDisp);

                            // Bake map once to a crisp 100% (960x550) static Bitmap and immediately unload the heavy vector SWF
                            try {
                                disposeLoginMapBitmap();
                                var snap:BitmapData = new BitmapData(960, 550, false, 0x000000);
                                snap.draw(_loginMapHolder, null, null, null, new Rectangle(0, 0, 960, 550), true);
                                var bmp:Bitmap = new Bitmap(snap, "auto", true);
                                while (_loginMapHolder.numChildren > 0) {
                                    _loginMapHolder.removeChildAt(0);
                                }
                                _loginMapHolder.addChild(bmp);
                                _loginMapBitmapData = snap;
                                cleanupLoginMapLoader();
                                try {
                                    var soF:SharedObject = getLoginSceneStore();
                                    if (soF != null) {
                                        saveLoginMapBitmapToSlot(mapFile, snap, soF);
                                        soF.flush();
                                    }
                                } catch (eSc:*) {}
                            } catch (eBake:*) {}

                            _loginMapReady = true;
                            try { if (_store != null) _store["__grimCodexLoginMapReady"] = true; } catch (eMR:*) {}
                            suppressDefaultLoginChildren(_loginTitleHost);
                            try { if (_loginTitleHost != null) _loginTitleHost.alpha = 1.0; } catch (eAl:*) {}
                        }
                    } catch (eAdd:*) {}
                };

                var onErr:Function = function(ev:Event):void {
                    try {
                        ldr.contentLoaderInfo.removeEventListener(Event.COMPLETE, onDone);
                        ldr.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, onErr);
                        ldr.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr);
                    } catch (eR2:*) {}
                    if (gen == _loginGen && !isFallback) {
                        loadLoginMapSwf("town-Yulgar.swf", gen, true);
                    }
                };

                _loginMapDoneFn = onDone;
                _loginMapErrFn = onErr;
                ldr.contentLoaderInfo.addEventListener(Event.COMPLETE, onDone, false, 0, false);
                ldr.contentLoaderInfo.addEventListener(IOErrorEvent.IO_ERROR, onErr, false, 0, false);
                ldr.contentLoaderInfo.addEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr, false, 0, false);

                var ctx:LoaderContext = new LoaderContext(false, _loginMapDomain);
                ldr.load(new URLRequest(url), ctx);
            } catch (eL:*) {}
        }

        private function hideMapInteractiveClutter(mapDoc:DisplayObjectContainer, depth:int = 0):void {
            // Hide AQW map pads, green walk arrows, invisible collision shapes, NPCs, quest buttons, and monster placeholders
            if (mapDoc == null || depth > 2) return;
            try {
                var n:int = mapDoc.numChildren;
                for (var i:int = 0; i < n; i++) {
                    var ch:DisplayObject = mapDoc.getChildAt(i);
                    if (ch == null) continue;
                    if (ch is SimpleButton) {
                        ch.visible = false;
                        continue;
                    }
                    var nm:String = (ch.name != null) ? ch.name.toLowerCase() : "";
                    if (nm == "mcshadow" || nm == "shadow" || nm == "qs" || nm.indexOf("qs") == 0
                        || nm == "left" || nm == "right" || nm == "center" || nm == "top" || nm == "bottom"
                        || nm == "bounds" || nm == "enter" || nm == "cell" || nm == "wall" || nm == "solid"
                        || (nm.length <= 3 && nm.charAt(0) == "m" && !isNaN(Number(nm.substr(1))))
                        || nm.indexOf("pad") >= 0 || nm.indexOf("spawn") >= 0 || nm.indexOf("arrow") >= 0
                        || nm.indexOf("monster") >= 0 || nm.indexOf("npc") >= 0 || nm.indexOf("collision") >= 0
                        || nm.indexOf("hitbox") >= 0 || nm.indexOf("quest") >= 0 || nm.indexOf("shop") >= 0
                        || nm.indexOf("btn") >= 0 || nm.indexOf("sign") >= 0 || nm.indexOf("trigger") >= 0
                        || nm.indexOf("event") >= 0 || nm.indexOf("warp") >= 0 || nm.indexOf("zone") >= 0
                        || nm.indexOf("block") >= 0 || nm.indexOf("door") >= 0) {
                        ch.visible = false;
                        continue;
                    }
                    if (ch is Sprite && Sprite(ch).buttonMode) {
                        ch.visible = false;
                        continue;
                    }
                    if (depth < 2 && ch is DisplayObjectContainer) {
                        hideMapInteractiveClutter(ch as DisplayObjectContainer, depth + 1);
                    }
                }
            } catch (e:*) {}
        }

        private function fitMapToLoginStage(mapDisp:DisplayObject):void {
            // Zoom in uniformly (~1.30x centered) so every AQW map's side/top/bottom margin borders are cropped cleanly,
            // and expand further if a map's actual bounds still fall short of any viewport edge.
            try {
                mapDisp.scaleX = 1.0;
                mapDisp.scaleY = 1.0;
                mapDisp.x = 0;
                mapDisp.y = 0;

                var b0:Rectangle = mapDisp.getBounds(_loginMapHolder);
                var baseZoom:Number = 1.30;
                mapDisp.scaleX = baseZoom;
                mapDisp.scaleY = baseZoom;
                mapDisp.x = 480 - (480 * baseZoom);
                mapDisp.y = 275 - (275 * baseZoom);

                var b1:Rectangle = mapDisp.getBounds(_loginMapHolder);
                if (b1 != null && b0 != null && b0.width > 120 && b0.height > 100) {
                    if (b1.left > -4 || b1.right < 964 || b1.top > -4 || b1.bottom < 554) {
                        var needW:Number = 1040 / b0.width;
                        var needH:Number = 620 / b0.height;
                        var sc:Number = Math.max(baseZoom, Math.max(needW, needH));
                        sc = Math.min(2.2, sc);
                        mapDisp.scaleX = sc;
                        mapDisp.scaleY = sc;
                        mapDisp.x = 0;
                        mapDisp.y = 0;
                        var b2:Rectangle = mapDisp.getBounds(_loginMapHolder);
                        if (b2 != null) {
                            mapDisp.x = 480 - (b2.x + b2.width * 0.5);
                            mapDisp.y = 275 - (b2.y + b2.height * 0.5);
                        }
                    }
                }
            } catch (e:*) {}
        }

        private function createLoginWorldShim(gen:int):MovieClip {
            var self:CodexInterfaceDriver = this;
            var domain:ApplicationDomain = _loginAssetDomain;
            var rootObj:Object = _gameRoot;

            // AvatarMC.world is strongly typed as MovieClip (dynamic class), so the shim MUST be a MovieClip instance.
            var shim:MovieClip = new MovieClip();
            shim.rootClass = rootObj;
            shim.hideAllCapes = false;
            shim.CHARS = new MovieClip();
            shim.TRASH = new MovieClip();
            shim.uoTree = {};
            shim.myAvatar = { target: null, dataLeaf: {} };
            shim.bPvP = false;
            shim.strFrame = "Enter";
            shim.getAutoAttack = function():* { return null; };
            shim.testAction = function(a:* = null):void {};
            shim.recursiveStop = function(mc:*):void {};
            shim.setTarget = function(t:*):void {};
            shim.onWalkClick = function():void {};
            shim.approachTarget = function():void {};
            shim.castSpellFX = function(a:* = null, b:* = null, c:* = null, d:* = null):void {};
            shim.getClass = function(clsName:String):Class {
                if (clsName == null || clsName.length == 0) return null;
                try {
                    if (domain != null && domain.hasDefinition(clsName)) {
                        return domain.getDefinition(clsName) as Class;
                    }
                } catch (e1:*) {}
                try {
                    if (rootObj != null && rootObj is DisplayObject && DisplayObject(rootObj).loaderInfo != null) {
                        var gDom:ApplicationDomain = DisplayObject(rootObj).loaderInfo.applicationDomain;
                        if (gDom != null && gDom.hasDefinition(clsName)) {
                            return gDom.getDefinition(clsName) as Class;
                        }
                    }
                } catch (e1b:*) {}
                try {
                    var cur:ApplicationDomain = ApplicationDomain.currentDomain;
                    while (cur != null) {
                        if (cur.hasDefinition(clsName)) {
                            return cur.getDefinition(clsName) as Class;
                        }
                        cur = cur.parentDomain;
                    }
                } catch (e2:*) {}
                return null;
            };
            shim.queueLoad = function(req:Object):void {
                if (req == null || req.strFile == null || gen != self._loginGen) return;
                try {
                    var url:String = String(req.strFile);
                    try {
                        if (rootObj != null && ("vswf" in rootObj)) url = rootObj.vswf(url);
                    } catch (eV:*) {}
                    var ldr:Loader = new Loader();
                    var entry:Object = { ldr: ldr, onDone: null, onErr: null };
                    var onDone:Function = function(ev:Event):void {
                        try {
                            ldr.contentLoaderInfo.removeEventListener(Event.COMPLETE, onDone);
                            ldr.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, onErr);
                            ldr.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr);
                        } catch (eC:*) {}
                        if (gen != self._loginGen) {
                            try { ldr.unloadAndStop(true); } catch (eU:*) {}
                            return;
                        }
                        try {
                            if (req.callBackA is Function) req.callBackA(ev);
                        } catch (eCb:*) {}
                    };
                    var onErr:Function = function(ev:Event):void {
                        try {
                            ldr.contentLoaderInfo.removeEventListener(Event.COMPLETE, onDone);
                            ldr.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, onErr);
                            ldr.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr);
                        } catch (eC2:*) {}
                        if (gen == self._loginGen) {
                            try {
                                if (req.callBackB is Function) req.callBackB(ev);
                            } catch (eCb2:*) {}
                        }
                    };
                    entry.onDone = onDone;
                    entry.onErr = onErr;
                    self._loginLoaders.push(entry);
                    ldr.contentLoaderInfo.addEventListener(Event.COMPLETE, onDone, false, 0, false);
                    ldr.contentLoaderInfo.addEventListener(IOErrorEvent.IO_ERROR, onErr, false, 0, false);
                    ldr.contentLoaderInfo.addEventListener(SecurityErrorEvent.SECURITY_ERROR, onErr, false, 0, false);
                    var ctx:LoaderContext = new LoaderContext(false, domain);
                    ldr.load(new URLRequest(url), ctx);
                } catch (eQ:*) {}
            };
            return shim;
        }

        private function spawnLoginCharacter(uname:String):void {
            clearLoginCharacter();
            if (_loginCharHolder == null || _gameRoot == null) return;

            var so:SharedObject = getLoginSceneStore();
            if (so == null || so.data == null || so.data.outfits == null) return;
            var snap:Object = so.data.outfits[uname];
            if (snap == null) return;

            _loginShownUser = uname;
            var gen:int = _loginGen;

            try {
                var avCls:Class = null;
                var avMcCls:Class = null;
                var baseDom:ApplicationDomain = null;
                try {
                    if (_gameRoot is DisplayObject && DisplayObject(_gameRoot).loaderInfo != null) {
                        baseDom = DisplayObject(_gameRoot).loaderInfo.applicationDomain;
                        if (baseDom != null) {
                            if (baseDom.hasDefinition("Avatar")) avCls = baseDom.getDefinition("Avatar") as Class;
                            if (baseDom.hasDefinition("AvatarMC")) avMcCls = baseDom.getDefinition("AvatarMC") as Class;
                        }
                    }
                } catch (eD0:*) {}
                var dom:ApplicationDomain = ApplicationDomain.currentDomain;
                while (dom != null && (avCls == null || avMcCls == null)) {
                    if (avCls == null && dom.hasDefinition("Avatar")) avCls = dom.getDefinition("Avatar") as Class;
                    if (avMcCls == null && dom.hasDefinition("AvatarMC")) avMcCls = dom.getDefinition("AvatarMC") as Class;
                    dom = dom.parentDomain;
                }
                if (avCls == null || avMcCls == null) return;

                _loginAssetDomain = new ApplicationDomain(baseDom != null ? baseDom : ApplicationDomain.currentDomain);
                _loginWorldShim = createLoginWorldShim(gen);

                var fakeAv:Object = new avCls(_gameRoot);
                fakeAv.isCharPage = true;
                fakeAv.isMyAvatar = false;
                fakeAv.pnm = uname;

                var gender:String = String(snap.strGender || "M");
                var eqp:Object = {};
                if (snap.eqp != null) {
                    var copySlots:Array = ["Weapon", "he", "ba", "ar", "co", "pe", "mi"];
                    for (var s:int = 0; s < copySlots.length; s++) {
                        var sk:String = copySlots[s];
                        if (snap.eqp[sk] != null) {
                            eqp[sk] = {
                                sFile: String(snap.eqp[sk].sFile || ""),
                                sLink: String(snap.eqp[sk].sLink || ""),
                                sType: String(snap.eqp[sk].sType || "")
                            };
                        }
                    }
                }

                fakeAv.objData = {
                    strUsername: uname,
                    strGender: gender,
                    strHairName: String(snap.strHairName || ""),
                    strHairFilename: String(snap.strHairFilename || ""),
                    intColorHair: snap.intColorHair,
                    intColorSkin: snap.intColorSkin,
                    intColorEye: snap.intColorEye,
                    intColorBase: snap.intColorBase,
                    intColorTrim: snap.intColorTrim,
                    intColorAccessory: snap.intColorAccessory,
                    eqp: eqp
                };

                var wantHelm:Boolean = Boolean(snap.showHelm);
                var wantCape:Boolean = Boolean(snap.showCloak);
                var wantGround:Boolean = Boolean(snap.showGround) && (eqp["mi"] != null);

                fakeAv.dataLeaf = {
                    showHelm: wantHelm,
                    showCloak: wantCape
                };

                var avMC:MovieClip = new avMcCls(false) as MovieClip;
                avMC.name = "__grimLoginAvatar";
                avMC.mouseEnabled = false;
                avMC.mouseChildren = false;
                avMC.world = _loginWorldShim;
                avMC.pAV = fakeAv;
                fakeAv.pMC = avMC;
                avMC.strGender = gender;
                avMC.x = 142;
                avMC.y = 610;
                avMC.scaleX = 3.75;
                avMC.scaleY = 3.75;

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
                        if (eqp["Weapon"] == null) {
                            if ("weapon" in mcChar && mcChar.weapon != null) mcChar.weapon.visible = false;
                            if ("weaponOff" in mcChar && mcChar.weaponOff != null) mcChar.weaponOff.visible = false;
                        }
                        mcChar.filters = null;
                    }
                } catch (eInit:*) {}

                _loginCharHolder.addChild(avMC);
                _loginAvMC = avMC;
                _loginWantHelm = wantHelm;
                _loginWantCape = wantCape;
                _loginWantGround = wantGround;

                if (eqp["co"] != null && eqp["co"].sFile.length > 0 && eqp["co"].sFile != "none") {
                    avMC.loadArmor(eqp["co"].sFile, eqp["co"].sLink);
                } else if (eqp["ar"] != null && eqp["ar"].sFile.length > 0 && eqp["ar"].sFile != "none") {
                    avMC.loadClass(eqp["ar"].sFile, eqp["ar"].sLink);
                }

                if (!wantHelm || eqp["he"] == null || eqp["he"].sFile.length == 0 || eqp["he"].sFile == "none") {
                    try { avMC.loadHair(); } catch (eHair:*) {}
                }
                if (wantHelm && eqp["he"] != null && eqp["he"].sFile.length > 0 && eqp["he"].sFile != "none") {
                    avMC.loadHelm(eqp["he"].sFile, eqp["he"].sLink);
                }
                if (wantCape && eqp["ba"] != null && eqp["ba"].sFile.length > 0 && eqp["ba"].sFile != "none") {
                    avMC.loadCape(eqp["ba"].sFile, eqp["ba"].sLink);
                }
                if (eqp["Weapon"] != null && eqp["Weapon"].sFile.length > 0 && eqp["Weapon"].sFile != "none") {
                    avMC.loadWeapon(eqp["Weapon"].sFile, eqp["Weapon"].sLink);
                }
                if (wantGround && eqp["mi"] != null && eqp["mi"].sFile.length > 0 && eqp["mi"].sFile != "none") {
                    avMC.loadMisc(eqp["mi"].sFile, eqp["mi"].sLink);
                }

                _loginSettleFrames = 60;
                applyLoginAvatarVisibility();
            } catch (err:*) {}
        }

        private function applyLoginAvatarVisibility():void {
            var avMC:MovieClip = _loginAvMC;
            if (avMC == null) return;
            try {
                avMC.visible = true;
                if (avMC.mcChar != null) {
                    avMC.mcChar.visible = true;
                    if (avMC.mcChar.cape != null && !_loginWantCape) {
                        avMC.mcChar.cape.visible = false;
                    }
                    if (avMC.mcChar.head != null) {
                        if (!_loginWantHelm) {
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
                    avMC.cShadow.visible = (_loginWantGround && avMC.cShadow.numChildren > 0);
                }
            } catch (e:*) {}
        }

        private function disposeLoginMapBitmap():void {
            if (_loginMapBitmapData != null) {
                try { _loginMapBitmapData.dispose(); } catch (eBd:*) {}
                _loginMapBitmapData = null;
            }
        }

        private function cleanupLoginMapLoader():void {
            if (_loginMapLoader != null) {
                try {
                    if (_loginMapDoneFn != null) _loginMapLoader.contentLoaderInfo.removeEventListener(Event.COMPLETE, _loginMapDoneFn);
                    if (_loginMapErrFn != null) {
                        _loginMapLoader.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, _loginMapErrFn);
                        _loginMapLoader.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, _loginMapErrFn);
                    }
                } catch (e0:*) {}
                try { _loginMapLoader.close(); } catch (e1:*) {}
                try { _loginMapLoader.unloadAndStop(true); } catch (e2:*) {}
                _loginMapLoader = null;
                _loginMapDoneFn = null;
                _loginMapErrFn = null;
            }
            _loginMapDomain = null;
        }

        private function clearLoginCharacter():void {
            for (var i:int = 0; i < _loginLoaders.length; i++) {
                var ent:Object = _loginLoaders[i];
                if (ent == null || ent.ldr == null) continue;
                var l:Loader = ent.ldr as Loader;
                try {
                    if (ent.onDone != null) l.contentLoaderInfo.removeEventListener(Event.COMPLETE, ent.onDone);
                    if (ent.onErr != null) {
                        l.contentLoaderInfo.removeEventListener(IOErrorEvent.IO_ERROR, ent.onErr);
                        l.contentLoaderInfo.removeEventListener(SecurityErrorEvent.SECURITY_ERROR, ent.onErr);
                    }
                } catch (eL0:*) {}
                try { l.close(); } catch (eL1:*) {}
                try { l.unloadAndStop(true); } catch (eL2:*) {}
            }
            _loginLoaders.length = 0;

            if (_loginAvMC != null) {
                try { if ("fClose" in _loginAvMC) _loginAvMC.fClose(); } catch (eF:*) {}
                try { if (_loginAvMC.parent != null) _loginAvMC.parent.removeChild(_loginAvMC); } catch (eP:*) {}
                _loginAvMC = null;
            }
            if (_loginCharHolder != null) {
                while (_loginCharHolder.numChildren > 0) _loginCharHolder.removeChildAt(0);
            }
            _loginWorldShim = null;
            _loginAssetDomain = null;
            _loginShownUser = "";
            _loginSettleFrames = 0;
        }

        private function disposeLoginScene():void {
            _loginGen++;
            cleanupLoginMapLoader();
            disposeLoginMapBitmap();
            clearLoginCharacter();

            if (_loginMapHolder != null) {
                while (_loginMapHolder.numChildren > 0) _loginMapHolder.removeChildAt(0);
                _loginMapHolder = null;
            }
            _loginCharHolder = null;

            if (_loginTitleHost != null) {
                try { _loginTitleHost.removeEventListener(Event.ADDED, onLoginTitleChildAdded); } catch (eRm:*) {}
                try {
                    _loginTitleHost.alpha = 1.0;
                    for (var i:int = 0; i < _loginTitleHost.numChildren; i++) {
                        var ch:DisplayObject = _loginTitleHost.getChildAt(i);
                        if (ch != null && ch != _loginScene) ch.visible = true;
                    }
                } catch (eV:*) {}
                _loginTitleHost = null;
            }
            if (_loginScene != null) {
                try { if (_loginScene.parent != null) _loginScene.parent.removeChild(_loginScene); } catch (eS:*) {}
                _loginScene = null;
            }
            _loginMapReady = false;
            try { if (_store != null) _store["__grimCodexLoginMapReady"] = false; } catch (eF2:*) {}
        }

        // =========================================================================
        // FEATURE: Enhanced /who Area User List (OFrameMC userListA)
        // Adds Live HP + Active Potion (Tonic/Elixir) Icons with Hover Tooltips.
        // Zero-leak: all listeners & strong maps detached on close/type-switch.
        // =========================================================================

        private function ensureWhoHook():void {
            if (_gameRoot == null) return;
            try {
                var ui:Object = _gameRoot.ui;
                var oframe:MovieClip = null;
                if (ui != null) {
                    if ("mcOFrame" in ui) oframe = ui["mcOFrame"] as MovieClip;
                    if (oframe == null && ui is DisplayObjectContainer) {
                        oframe = DisplayObjectContainer(ui).getChildByName("mcOFrame") as MovieClip;
                    }
                }
                if (oframe == _whoFrame) return;
                cleanupWhoUserList();
                if (oframe != null) {
                    _whoFrame = oframe;
                    oframe.addEventListener(Event.ADDED, onWhoFrameMutated, false, 0, false);
                    oframe.addEventListener(Event.REMOVED, onWhoFrameMutated, false, 0, false);
                    _whoDirty = true;
                }
            } catch (e:*) {}
        }

        private function onWhoFrameMutated(e:Event):void {
            if (_whoInUpdate) return;
            var tgt:DisplayObject = e.target as DisplayObject;
            if (tgt != null) {
                var nm:String = tgt.name;
                if (nm != null && nm.indexOf("__grimWho") == 0) return;
            }
            _whoDirty = true;
            _stageMutatedSinceExit = true;
            try {
                var stg:Stage = getActiveStage();
                requestLateRender(stg);
            } catch (eInv:*) {}
        }

        private function cleanupWhoUserList():void {
            restoreWhoFrame();
            if (_whoFrame != null) {
                try {
                    _whoFrame.removeEventListener(Event.ADDED, onWhoFrameMutated);
                    _whoFrame.removeEventListener(Event.REMOVED, onWhoFrameMutated);
                } catch (e:*) {}
                _whoFrame = null;
            }
            _whoOrig = null;
            _whoDirty = false;
        }

        private function tickWhoUserList():void {
            if (_whoInUpdate || _gameRoot == null) return;
            var oframe:MovieClip = _whoFrame;
            if (oframe == null) {
                try {
                    var ui:Object = _gameRoot.ui;
                    if (ui != null) {
                        if ("mcOFrame" in ui) oframe = ui["mcOFrame"] as MovieClip;
                        if (oframe == null && ui is DisplayObjectContainer) {
                            oframe = DisplayObjectContainer(ui).getChildByName("mcOFrame") as MovieClip;
                        }
                    }
                } catch (e0:*) { oframe = null; }
                if (oframe == null) return;
                ensureWhoHook();
            }

            // O(1) fast-path when OFrameMC is closed (Init) or showing Friends/Guild/Ignore.
            // Note: OFrameMC places `bg` on Frame 5 ("Open") and adds `cnt` on Frame 6 (update()).
            // Expanding immediately on Frame 5 (when `fData.typ == "userListA"` and `bg != null`)
            // eliminates the 1-frame narrow flash before `cnt` arrives, and keeping expansion until
            // `bg` detaches on Frame 1 ("Init") eliminates the 1-frame snap on close.
            var isAreaWho:Boolean = false;
            var hasOtherTyp:Boolean = false;
            var hasBg:Boolean = false;
            var cnt:MovieClip = null;
            try {
                if (oframe.visible && oframe.stage != null) {
                    var bgObj:DisplayObject = ("bg" in oframe) ? (oframe["bg"] as DisplayObject) : oframe.getChildByName("bg");
                    hasBg = (bgObj != null);
                    var fd:Object = ("fData" in oframe) ? oframe["fData"] : null;
                    var typStr:String = (fd != null && fd.typ != null) ? String(fd.typ) : "";
                    if (typStr == "userListA" && hasBg) {
                        isAreaWho = true;
                        cnt = oframe.getChildByName("cnt") as MovieClip;
                    } else if (typStr.length > 0 && typStr != "userListA") {
                        hasOtherTyp = true;
                    }
                }
            } catch (eChk:*) {
                isAreaWho = false;
                hasOtherTyp = false;
                hasBg = false;
                cnt = null;
            }

            if (!isAreaWho) {
                if (_whoExpanded || _whoActiveCnt != null || _whoRowStates.length > 0) {
                    if (hasBg && !hasOtherTyp && _whoExpanded) {
                        // Closing fade-out frames (15..20): release rows/tooltips immediately, keep frame wide until Init
                        if (_whoRowStates.length > 0 || _whoActiveCnt != null) {
                            disposeWhoRowStates();
                            _whoActiveCnt = null;
                        }
                        _whoInUpdate = true;
                        try { applyWhoFrameExpansion(oframe); } catch (eCl:*) {} finally { _whoInUpdate = false; }
                    } else {
                        restoreWhoFrame();
                    }
                }
                _whoDirty = false;
                return;
            }

            _whoInUpdate = true;
            try {
                // Frame 5 ("Open"): `bg` is on stage, `cnt` arrives on Frame 6 -> expand frame immediately (0-frame seamless!)
                if (cnt == null) {
                    captureWhoOriginalsIfNeeded(oframe);
                    applyWhoFrameExpansion(oframe);
                    _whoDirty = false;
                    return;
                }
                if (cnt != _whoActiveCnt) {
                    disposeWhoRowStates();
                    _whoActiveCnt = cnt;
                    captureWhoOriginalsIfNeeded(oframe);
                    applyWhoFrameExpansion(oframe);
                    decorateWhoListContent(oframe, cnt);
                    captureWhoRosterBaseline();
                    syncWhoRowsLive(true);
                    _whoLastSyncFrame = _frameCounter;
                    _whoDirty = false;
                } else {
                    // During Open -> Idle timeline frames (6..10), re-assert expanded frame geometry if needed
                    if (_whoDirty || (_frameCounter - _whoLastSyncFrame) >= 8) {
                        if (checkWhoRosterChanged(oframe)) {
                            // oframe.update() replaced `cnt`; decorate immediately in the same frame (0-frame seamless)
                            var newCnt:MovieClip = oframe.getChildByName("cnt") as MovieClip;
                            if (newCnt != null && newCnt != _whoActiveCnt) {
                                disposeWhoRowStates();
                                _whoActiveCnt = newCnt;
                                applyWhoFrameExpansion(oframe);
                                decorateWhoListContent(oframe, newCnt);
                                syncWhoRowsLive(true);
                            }
                        } else {
                            applyWhoFrameExpansion(oframe);
                            repositionWhoListX(oframe, cnt);
                            syncWhoRowsLive(false);
                        }
                        _whoLastSyncFrame = _frameCounter;
                        _whoDirty = false;
                    }
                }
            } catch (eUpd:*) {} finally {
                _whoInUpdate = false;
            }
        }

        private function captureWhoOriginalsIfNeeded(oframe:MovieClip):void {
            if (_whoExpanded && _whoOrig != null) return;
            var orig:Object = {
                frameX: oframe.x,
                outerMaskW: NaN,
                bgInnerX: NaN,
                bgInnerW: NaN,
                bgScaleX: 1.0,
                rightX: {}
            };
            try {
                var cm:DisplayObject = ("cntMask" in oframe) ? (oframe["cntMask"] as DisplayObject) : null;
                if (cm != null) orig.outerMaskW = cm.width;
            } catch (eM:*) {}
            try {
                var bg:DisplayObjectContainer = ("bg" in oframe) ? (oframe["bg"] as DisplayObjectContainer) : null;
                if (bg != null) {
                    orig.bgScaleX = (Math.abs(bg.scaleX) > 0.01) ? Math.abs(bg.scaleX) : 1.0;
                    var bgInner:DisplayObject = ("bg" in bg) ? (bg["bg"] as DisplayObject) : bg.getChildByName("bg");
                    if (bgInner != null) {
                        orig.bgInnerX = bgInner.x;
                        orig.bgInnerW = bgInner.width;
                    }
                    var rightNames:Array = ["tr1", "tr2", "tr3", "br1", "btnClose", "fx"];
                    for (var i:int = 0; i < rightNames.length; i++) {
                        var rn:String = String(rightNames[i]);
                        var ch:DisplayObject = (rn in bg) ? (bg[rn] as DisplayObject) : bg.getChildByName(rn);
                        if (ch != null) {
                            orig.rightX[rn] = ch.x;
                        }
                    }
                }
            } catch (eBg:*) {}
            _whoOrig = orig;
        }

        private function applyWhoFrameExpansion(oframe:MovieClip):void {
            if (oframe == null || _whoOrig == null) return;
            var orig:Object = _whoOrig;
            var extraW:Number = WHO_EXTRA_W;
            var bgScaleX:Number = Number(orig.bgScaleX);
            if (!(bgScaleX > 0.01)) bgScaleX = 1.0;
            var extraBgLocal:Number = extraW / bgScaleX;

            try {
                var targetFrameX:Number = Math.round(Number(orig.frameX) - extraW * 0.5);
                if (Math.abs(oframe.x - targetFrameX) > 0.5) {
                    oframe.x = targetFrameX;
                }
            } catch (eX:*) {}

            try {
                var cm:DisplayObject = ("cntMask" in oframe) ? (oframe["cntMask"] as DisplayObject) : null;
                if (cm != null && !isNaN(orig.outerMaskW)) {
                    var targetMaskW:Number = Number(orig.outerMaskW) + extraW;
                    if (Math.abs(cm.width - targetMaskW) > 0.5) {
                        cm.width = targetMaskW;
                    }
                }
            } catch (eM:*) {}

            try {
                var bg:DisplayObjectContainer = ("bg" in oframe) ? (oframe["bg"] as DisplayObjectContainer) : null;
                if (bg != null) {
                    var bgInner:DisplayObject = ("bg" in bg) ? (bg["bg"] as DisplayObject) : bg.getChildByName("bg");
                    if (bgInner != null && !isNaN(orig.bgInnerW)) {
                        var targetBgW:Number = Number(orig.bgInnerW) + extraBgLocal;
                        var targetBgX:Number = Number(orig.bgInnerX) + extraBgLocal * 0.5;
                        if (Math.abs(bgInner.width - targetBgW) > 0.5) bgInner.width = targetBgW;
                        if (Math.abs(bgInner.x - targetBgX) > 0.5) bgInner.x = targetBgX;
                    }
                    var rightX:Object = orig.rightX;
                    for (var rn:String in rightX) {
                        var ch:DisplayObject = (rn in bg) ? (bg[rn] as DisplayObject) : bg.getChildByName(rn);
                        if (ch != null) {
                            var targetChX:Number = Number(rightX[rn]) + extraBgLocal;
                            if (Math.abs(ch.x - targetChX) > 0.5) ch.x = targetChX;
                        }
                    }
                }
            } catch (eBg:*) {}

            _whoExpanded = true;
            ensureWhoStatsButton(oframe);
        }

        private function restoreWhoFrame():void {
            disposeWhoRowStates();
            removeWhoStatsButton();
            if (_whoActiveCnt != null) {
                try {
                    var h1:DisplayObject = _whoActiveCnt.getChildByName(WHO_HDR_HP_NAME);
                    if (h1 != null && h1.parent == _whoActiveCnt) _whoActiveCnt.removeChild(h1);
                    var h2:DisplayObject = _whoActiveCnt.getChildByName(WHO_HDR_POT_NAME);
                    if (h2 != null && h2.parent == _whoActiveCnt) _whoActiveCnt.removeChild(h2);
                } catch (eRm:*) {}
                _whoActiveCnt = null;
            }
            if (!_whoExpanded || _whoFrame == null || _whoOrig == null) {
                _whoExpanded = false;
                return;
            }
            var oframe:MovieClip = _whoFrame;
            var orig:Object = _whoOrig;
            try { oframe.x = Number(orig.frameX); } catch (eX:*) {}
            try {
                var cm:DisplayObject = ("cntMask" in oframe) ? (oframe["cntMask"] as DisplayObject) : null;
                if (cm != null && !isNaN(orig.outerMaskW)) cm.width = Number(orig.outerMaskW);
            } catch (eM:*) {}
            try {
                var bg:DisplayObjectContainer = ("bg" in oframe) ? (oframe["bg"] as DisplayObjectContainer) : null;
                if (bg != null) {
                    var bgInner:DisplayObject = ("bg" in bg) ? (bg["bg"] as DisplayObject) : bg.getChildByName("bg");
                    if (bgInner != null && !isNaN(orig.bgInnerW)) {
                        bgInner.width = Number(orig.bgInnerW);
                        bgInner.x = Number(orig.bgInnerX);
                    }
                    var rightX:Object = orig.rightX;
                    for (var rn:String in rightX) {
                        var ch:DisplayObject = (rn in bg) ? (bg[rn] as DisplayObject) : bg.getChildByName(rn);
                        if (ch != null) ch.x = Number(rightX[rn]);
                    }
                }
            } catch (eBg:*) {}
            _whoExpanded = false;
            _whoOrig = null;
            _whoLastRoom = -1;
            _whoLastRosterSig = "";
        }

        private function repositionWhoListX(oframe:MovieClip, cnt:MovieClip):void {
            if (oframe == null || cnt == null) return;
            try {
                var bg:DisplayObject = ("bg" in oframe) ? (oframe["bg"] as DisplayObject) : null;
                var maskObj:DisplayObject = ("cntMask" in cnt) ? (cnt["cntMask"] as DisplayObject) : null;
                var scrObj:DisplayObject = ("scr" in cnt) ? (cnt["scr"] as DisplayObject) : null;
                if (bg != null && maskObj != null) {
                    var contentW:Number = maskObj.width + ((scrObj != null && scrObj.visible) ? (scrObj.width + 6) : 0);
                    var targetX:int = int(bg.x + bg.width * 0.5 - contentW * 0.5);
                    if (Math.abs(cnt.x - targetX) > 1) {
                        cnt.x = targetX;
                    }
                }
            } catch (ePos:*) {}
        }

        private function decorateWhoListContent(oframe:MovieClip, cnt:MovieClip):void {
            if (cnt == null) return;
            var extraW:Number = WHO_EXTRA_W;

            // 1. Widen mcUListA header bar (depth 1 child at x~0, y~1.1)
            try {
                if (cnt.numChildren > 0) {
                    var hdrBar:DisplayObject = cnt.getChildAt(0);
                    if (hdrBar != null && hdrBar.y < 10 && hdrBar.width > 150 && hdrBar.width < 340) {
                        hdrBar.width = hdrBar.width + extraW;
                    }
                }
            } catch (eHb:*) {}

            // 2. Widen mcUListA.cntMask and shift scrollbar right
            try {
                var listMask:DisplayObject = ("cntMask" in cnt) ? (cnt["cntMask"] as DisplayObject) : null;
                if (listMask != null && listMask.width < 340) {
                    listMask.width = listMask.width + extraW;
                }
            } catch (eLm:*) {}

            try {
                var scr:DisplayObject = ("scr" in cnt) ? (cnt["scr"] as DisplayObject) : null;
                if (scr != null && scr.x < 360) {
                    scr.x = scr.x + extraW;
                }
            } catch (eSc:*) {}

            // 3. Add "HP" (red) and "Potion" (gold) column headers matching native strMeta size/baseline
            // Use device Arial Bold (`embedFonts = false`) so no glyph subset can ever hide characters.
            var strMetaTf:TextField = ("strMeta" in cnt) ? (cnt["strMeta"] as TextField) : null;
            var hdrSize:Object = 12;
            if (strMetaTf != null) {
                try {
                    var metaFmt:TextFormat = strMetaTf.getTextFormat();
                    if (metaFmt != null && metaFmt.size != null) hdrSize = metaFmt.size;
                } catch (eFmt:*) {}
            }

            if (cnt.getChildByName(WHO_HDR_HP_NAME) == null) {
                // Trim unused horizontal gap between Name and Class by shifting Class & Lvl headers left
                try {
                    for (var hi:int = 0; hi < cnt.numChildren; hi++) {
                        var hObj:TextField = cnt.getChildAt(hi) as TextField;
                        if (hObj == null) continue;
                        var hNm:String = hObj.name;
                        var hTx:String = (hObj.text != null) ? hObj.text.toLowerCase() : "";
                        if (hNm == "strMeta" || hNm == "strLevel" || hNm == "strLvl"
                            || hTx == "class" || hTx == "lvl" || hTx == "level") {
                            hObj.x = hObj.x - WHO_LEFT_TRIM;
                        }
                    }
                } catch (eSh:*) {}

                var hdrHp:TextField = new TextField();
                hdrHp.name = WHO_HDR_HP_NAME;
                hdrHp.selectable = false;
                hdrHp.mouseEnabled = false;
                hdrHp.embedFonts = false;
                var hpFmt:TextFormat = new TextFormat("Arial", hdrSize, 0x0099FF, true);
                hpFmt.align = "right";
                hdrHp.defaultTextFormat = hpFmt;
                hdrHp.text = "HP";
                hdrHp.x = WHO_HP_COL_X;
                hdrHp.y = (strMetaTf != null) ? strMetaTf.y : 2;
                hdrHp.width = WHO_HP_COL_W;
                hdrHp.height = 18;
                cnt.addChild(hdrHp);
            }

            if (cnt.getChildByName(WHO_HDR_POT_NAME) == null) {
                var hdrPot:TextField = new TextField();
                hdrPot.name = WHO_HDR_POT_NAME;
                hdrPot.selectable = false;
                hdrPot.mouseEnabled = false;
                hdrPot.embedFonts = false;
                var potFmt:TextFormat = new TextFormat("Arial", hdrSize, 0x0099FF, true);
                potFmt.align = "left";
                hdrPot.defaultTextFormat = potFmt;
                hdrPot.text = "Potion";
                hdrPot.x = WHO_POT_COL_X;
                hdrPot.y = (strMetaTf != null) ? strMetaTf.y : 2;
                hdrPot.width = 58;
                hdrPot.height = 18;
                cnt.addChild(hdrPot);
            }

            repositionWhoListX(oframe, cnt);

            // 4. Decorate each mcUListAItem row inside cnt.cnt
            var rowsHolder:DisplayObjectContainer = ("cnt" in cnt) ? (cnt["cnt"] as DisplayObjectContainer) : null;
            if (rowsHolder == null) return;
            var nRows:int = rowsHolder.numChildren;
            for (var i:int = 0; i < nRows; i++) {
                var row:MovieClip = rowsHolder.getChildAt(i) as MovieClip;
                if (row == null || !row.visible) continue;
                var nmRow:String = row.name;
                if (nmRow == "iproto") continue;
                var tfName:TextField = ("txtName" in row) ? (row["txtName"] as TextField) : null;
                if (tfName == null || tfName.text == null || tfName.text.length == 0) continue;

                // Widen hit area so clicking anywhere across HP / row still opens AQW's native user menu
                try {
                    var hitObj:DisplayObject = ("hit" in row) ? (row["hit"] as DisplayObject) : null;
                    if (hitObj != null && hitObj.width < 340) {
                        hitObj.width = hitObj.width + extraW;
                    }
                } catch (eHit:*) {}

                // Match txtLevel size/baseline using device Arial Bold so digits & "--" always render
                var lvlTf:TextField = ("txtLevel" in row) ? (row["txtLevel"] as TextField) : tfName;
                var rowSize:Object = 12;
                if (lvlTf != null) {
                    try {
                        var lvlFmt:TextFormat = lvlTf.getTextFormat();
                        if (lvlFmt != null && lvlFmt.size != null) rowSize = lvlFmt.size;
                    } catch (eRF:*) {}
                }

                var hpTf:TextField = row.getChildByName(WHO_ROW_HP_NAME) as TextField;
                if (hpTf == null) {
                    // Shift native Class & Lvl columns left to match trimmed headers (idempotent via hpTf check)
                    try {
                        var rowMetaShift:TextField = ("txtMeta" in row) ? (row["txtMeta"] as TextField) : null;
                        if (rowMetaShift != null) rowMetaShift.x = rowMetaShift.x - WHO_LEFT_TRIM;
                        var rowLvlShift:TextField = ("txtLevel" in row) ? (row["txtLevel"] as TextField) : null;
                        if (rowLvlShift != null) rowLvlShift.x = rowLvlShift.x - WHO_LEFT_TRIM;
                    } catch (eRs:*) {}

                    hpTf = new TextField();
                    hpTf.name = WHO_ROW_HP_NAME;
                    hpTf.selectable = false;
                    hpTf.mouseEnabled = false;
                    hpTf.embedFonts = false;
                    var rHpFmt:TextFormat = new TextFormat("Arial", rowSize, 0xFED23B, true);
                    rHpFmt.align = "right";
                    hpTf.defaultTextFormat = rHpFmt;
                    hpTf.x = WHO_HP_COL_X - 4;
                    hpTf.y = (lvlTf != null) ? lvlTf.y : 2;
                    hpTf.width = WHO_HP_COL_W;
                    hpTf.height = 18;
                    row.addChild(hpTf);
                }

                var potBox:Sprite = row.getChildByName(WHO_ROW_POT_NAME) as Sprite;
                if (potBox == null) {
                    potBox = new Sprite();
                    potBox.name = WHO_ROW_POT_NAME;
                    potBox.x = WHO_POT_COL_X - 2;
                    potBox.y = 2;
                    potBox.mouseEnabled = false;
                    potBox.mouseChildren = true;
                    row.addChild(potBox);
                }

                var uidVal:int = ("ID" in row) ? int(row["ID"]) : 0;
                var metaTf:TextField = ("txtMeta" in row) ? (row["txtMeta"] as TextField) : null;
                _whoRowStates.push({
                    row: row,
                    name: tfName.text,
                    nameLower: tfName.text.toLowerCase(),
                    uid: uidVal,
                    metaTf: metaTf,
                    lvlTf: lvlTf,
                    lastClassName: (metaTf != null && metaTf.text != null) ? metaTf.text : "",
                    lastLvlText: (lvlTf != null && lvlTf.text != null) ? lvlTf.text : "",
                    hpTf: hpTf,
                    potBox: potBox,
                    lastHpSig: "",
                    lastPotSig: "",
                    slots: []
                });
            }
        }

        private function disposeWhoRowStates():void {
            if (_whoHoverSlot != null) {
                _whoHoverSlot = null;
                _whoLastHoverTip = "";
                hideTooltip();
            }
            for (var i:int = 0; i < _whoRowStates.length; i++) {
                var rs:Object = _whoRowStates[i];
                clearWhoRowSlots(rs);
                try {
                    var hpTf:DisplayObject = rs.hpTf as DisplayObject;
                    if (hpTf != null && hpTf.parent != null) hpTf.parent.removeChild(hpTf);
                } catch (e1:*) {}
                try {
                    var potBox:DisplayObject = rs.potBox as DisplayObject;
                    if (potBox != null && potBox.parent != null) potBox.parent.removeChild(potBox);
                } catch (e2:*) {}
            }
            _whoRowStates.length = 0;
            // Clear any remaining strong references from _whoSlotData
            var leftover:Array = [];
            for (var k:* in _whoSlotData) {
                leftover.push(k);
            }
            for (var j:int = 0; j < leftover.length; j++) {
                delete _whoSlotData[leftover[j]];
            }
        }

        private function clearWhoRowSlots(rs:Object):void {
            if (rs == null) return;
            var slots:Array = rs.slots as Array;
            if (slots != null) {
                for (var i:int = 0; i < slots.length; i++) {
                    var sl:Sprite = slots[i] as Sprite;
                    if (sl == null) continue;
                    if (sl == _whoHoverSlot) {
                        _whoHoverSlot = null;
                        _whoLastHoverTip = "";
                        hideTooltip();
                    }
                    try {
                        sl.removeEventListener(MouseEvent.ROLL_OVER, onWhoPotionOver);
                        sl.removeEventListener(MouseEvent.ROLL_OUT, onWhoPotionOut);
                    } catch (eRm:*) {}
                    delete _whoSlotData[sl];
                    stopAllMovieClipsIn(sl);
                    try {
                        if (sl.parent != null) sl.parent.removeChild(sl);
                    } catch (eP:*) {}
                }
                slots.length = 0;
            }
            var potBox:Sprite = rs.potBox as Sprite;
            if (potBox != null) {
                while (potBox.numChildren > 0) {
                    var ch:DisplayObject = potBox.removeChildAt(0);
                    stopAllMovieClipsIn(ch);
                }
            }
        }

        private function stopAllMovieClipsIn(obj:DisplayObject):void {
            if (obj == null) return;
            if (obj is MovieClip) {
                try { MovieClip(obj).stop(); } catch (e:*) {}
            }
            if (obj is DisplayObjectContainer) {
                var doc:DisplayObjectContainer = obj as DisplayObjectContainer;
                var n:int = doc.numChildren;
                for (var i:int = 0; i < n; i++) {
                    stopAllMovieClipsIn(doc.getChildAt(i));
                }
            }
        }

        private function captureWhoRosterBaseline():void {
            _whoLastRoom = -1;
            _whoLastRosterSig = "";
            if (_gameRoot == null) return;
            try {
                var world:Object = _gameRoot.world;
                if (world == null) return;
                _whoLastRoom = ("curRoom" in world) ? int(world.curRoom) : -1;
                _whoLastRosterSig = buildWhoLiveRosterSig(world, _whoLastRoom);
            } catch (e:*) {}
        }

        private function buildWhoLiveRosterSig(world:Object, roomId:int):String {
            var uoTree:Object = null;
            try { uoTree = world.uoTree; } catch (e1:*) {}
            if (uoTree == null) return roomId + "|";
            var names:Array = [];
            for (var k:String in uoTree) {
                var leaf:Object = uoTree[k];
                if (leaf == null) continue;
                var unm:String = ("strUsername" in leaf && leaf.strUsername != null) ? String(leaf.strUsername) : k;
                if (unm.length > 0) names.push(unm.toLowerCase());
            }
            if (names.length > 1) names.sort();
            return roomId + "|" + names.join(",");
        }

        private function checkWhoRosterChanged(oframe:MovieClip):Boolean {
            if (oframe == null || _gameRoot == null) return false;
            var world:Object = null;
            try { world = _gameRoot.world; } catch (eW:*) { return false; }
            if (world == null) return false;

            var curRoom:int = ("curRoom" in world) ? int(world.curRoom) : -1;
            var uoTree:Object = null;
            try { uoTree = world.uoTree; } catch (eU:*) {}
            if (uoTree == null) return false;

            var sig:String = buildWhoLiveRosterSig(world, curRoom);
            if (sig == _whoLastRosterSig) return false;

            // Skip rebuilding during brief map-load frame when uoTree is empty
            var liveCount:int = 0;
            for (var kChk:String in uoTree) {
                if (uoTree[kChk] != null) liveCount++;
            }
            if (liveCount == 0) return false;

            // Preserve known class/level from current fData.ul only if still in the same room
            var prevByLower:Object = {};
            if (curRoom == _whoLastRoom) {
                try {
                    var oldFd:Object = ("fData" in oframe) ? oframe["fData"] : null;
                    if (oldFd != null && oldFd.ul != null) {
                        for (var ok:String in oldFd.ul) {
                            var oe:Object = oldFd.ul[ok];
                            if (oe != null && oe.sName != null) {
                                prevByLower[String(oe.sName).toLowerCase()] = oe;
                            }
                        }
                    }
                } catch (eOld:*) {}
            }

            var avatars:Object = null;
            var myAv:Object = null;
            try { avatars = world.avatars; } catch (eAv:*) {}
            try { myAv = world.myAvatar; } catch (eMe:*) {}

            var newUl:Array = [];
            for (var key:String in uoTree) {
                var leaf:Object = uoTree[key];
                if (leaf == null) continue;
                var sName:String = ("strUsername" in leaf && leaf.strUsername != null) ? String(leaf.strUsername) : key;
                if (sName.length == 0) continue;
                var low:String = sName.toLowerCase();
                var entId:int = ("entID" in leaf && leaf.entID != null) ? int(leaf.entID) : 0;
                var av:Object = resolveWhoAvatar(avatars, myAv, low, entId);
                if (entId <= 0 && av != null && ("uid" in av)) entId = int(av.uid);

                var sClass:String = "";
                try {
                    if (av != null && av.objData != null && ("strClassName" in av.objData) && av.objData.strClassName != null) {
                        sClass = String(av.objData.strClassName);
                    } else if ("strClassName" in leaf && leaf.strClassName != null) {
                        sClass = String(leaf.strClassName);
                    } else if (av != null && av.dataLeaf != null && ("strClassName" in av.dataLeaf) && av.dataLeaf.strClassName != null) {
                        sClass = String(av.dataLeaf.strClassName);
                    }
                } catch (eC:*) {}
                if (sClass.length == 0 && (low in prevByLower) && prevByLower[low].sClass != null) {
                    sClass = String(prevByLower[low].sClass);
                }

                var iLvl:int = 0;
                try {
                    if ("intLevel" in leaf && leaf.intLevel != null) iLvl = int(leaf.intLevel);
                    else if (av != null && av.objData != null && ("intLevel" in av.objData) && av.objData.intLevel != null) iLvl = int(av.objData.intLevel);
                } catch (eL:*) {}
                if (iLvl <= 0 && (low in prevByLower) && prevByLower[low].iLvl != null) {
                    iLvl = int(prevByLower[low].iLvl);
                }

                newUl.push({
                    ID: entId,
                    sName: sName,
                    sClass: sClass,
                    iLvl: (iLvl > 0 ? iLvl : "")
                });
            }

            if (newUl.length == 0) return false;
            newUl.sortOn("sName", Array.CASEINSENSITIVE);

            _whoLastRoom = curRoom;
            _whoLastRosterSig = sig;
            try {
                var fd:Object = ("fData" in oframe) ? oframe["fData"] : null;
                if (fd != null) {
                    fd.ul = newUl;
                    if ("update" in oframe) {
                        oframe["update"]();
                        return true;
                    }
                }
            } catch (eUp:*) {}
            return false;
        }

        private function syncWhoRowsLive(force:Boolean):void {
            if (_whoRowStates.length == 0 || _gameRoot == null) return;
            var world:Object = null;
            try { world = _gameRoot.world; } catch (eW:*) { return; }
            if (world == null) return;

            // Keep consumable icon cache warm so potion icons can resolve item sFile if needed
            refreshConsumableMapIfNeeded();

            var uoTree:Object = null;
            var avatars:Object = null;
            var myAv:Object = null;
            try { uoTree = world.uoTree; } catch (e1:*) {}
            try { avatars = world.avatars; } catch (e2:*) {}
            try { myAv = world.myAvatar; } catch (e3:*) {}

            var nowTimer:int = getTimer();
            var nowEpoch:Number = new Date().getTime();

            for (var i:int = 0; i < _whoRowStates.length; i++) {
                var rs:Object = _whoRowStates[i];
                var nameLower:String = String(rs.nameLower);
                var uid:int = int(rs.uid);

                var uoLeaf:Object = (uoTree != null && nameLower in uoTree) ? uoTree[nameLower] : null;
                var av:Object = resolveWhoAvatar(avatars, myAv, nameLower, uid);
                if (uoLeaf == null && av != null && av.dataLeaf != null) {
                    uoLeaf = av.dataLeaf;
                }

                // 0. Adaptive live Class detection (updates row.txtMeta when player switches class while /who is open)
                var liveClass:String = "";
                try {
                    if (av != null && av.objData != null && ("strClassName" in av.objData) && av.objData.strClassName != null) {
                        liveClass = String(av.objData.strClassName);
                    } else if (uoLeaf != null && ("strClassName" in uoLeaf) && uoLeaf.strClassName != null) {
                        liveClass = String(uoLeaf.strClassName);
                    } else if (av != null && av.dataLeaf != null && ("strClassName" in av.dataLeaf) && av.dataLeaf.strClassName != null) {
                        liveClass = String(av.dataLeaf.strClassName);
                    }
                } catch (eCls:*) {}
                if (liveClass.length > 0 && liveClass != rs.lastClassName) {
                    rs.lastClassName = liveClass;
                    var metaTfRow:TextField = rs.metaTf as TextField;
                    if (metaTfRow != null) {
                        metaTfRow.text = liveClass;
                    }
                }

                // 0b. Adaptive live Level detection (fills in level if avatar finished loading after map change)
                var liveLvl:int = 0;
                try {
                    if (uoLeaf != null && ("intLevel" in uoLeaf) && uoLeaf.intLevel != null) liveLvl = int(uoLeaf.intLevel);
                    else if (av != null && av.objData != null && ("intLevel" in av.objData) && av.objData.intLevel != null) liveLvl = int(av.objData.intLevel);
                } catch (eLv:*) {}
                if (liveLvl > 0) {
                    var liveLvlStr:String = String(liveLvl);
                    if (liveLvlStr != rs.lastLvlText) {
                        rs.lastLvlText = liveLvlStr;
                        var lvlTfRow:TextField = rs.lvlTf as TextField;
                        if (lvlTfRow != null) lvlTfRow.text = liveLvlStr;
                    }
                }

                // 1. Update HP column
                var hpText:String = "--";
                var hpColor:uint = 0x777777;
                var hasHp:Boolean = false;
                var hpVal:int = -1;
                var isDead:Boolean = false;
                if (uoLeaf != null && ("intHP" in uoLeaf) && uoLeaf.intHP != null) {
                    hpVal = int(uoLeaf.intHP);
                    if (("intState" in uoLeaf) && uoLeaf.intState != null && int(uoLeaf.intState) == 0) isDead = true;
                    hasHp = true;
                } else if (av != null && av.dataLeaf != null && ("intHP" in av.dataLeaf) && av.dataLeaf.intHP != null) {
                    hpVal = int(av.dataLeaf.intHP);
                    if (("intState" in av.dataLeaf) && av.dataLeaf.intState != null && int(av.dataLeaf.intState) == 0) isDead = true;
                    hasHp = true;
                } else if (av != null && av.objData != null && ("intHP" in av.objData) && av.objData.intHP != null) {
                    hpVal = int(av.objData.intHP);
                    hasHp = true;
                }

                if (hasHp) {
                    if (isDead || hpVal <= 0) {
                        hpText = "0";
                        hpColor = 0x888888;
                    } else {
                        hpText = String(hpVal);
                        hpColor = 0xFED23B;
                    }
                }

                var hpSig:String = hpText + "|" + hpColor;
                if (force || hpSig != rs.lastHpSig) {
                    rs.lastHpSig = hpSig;
                    var hpTf:TextField = rs.hpTf as TextField;
                    if (hpTf != null) {
                        hpTf.text = hpText;
                        hpTf.textColor = hpColor;
                    }
                }

                // 2. Update Potion (Tonic / Elixir / Combat Potion) column
                var pots:Array = collectWhoPotions(uoLeaf, av, world, nowTimer, nowEpoch);
                var potSig:String = "";
                for (var p:int = 0; p < pots.length; p++) {
                    var pi:Object = pots[p];
                    potSig += pi.kind + ":" + pi.name + ":" + pi.icon + ":" + pi.stacks + "|";
                }
                if (force || potSig != rs.lastPotSig) {
                    rs.lastPotSig = potSig;
                    rebuildWhoRowPotionIcons(rs, pots);
                } else if (pots.length > 0) {
                    // Refresh live expiry timestamps on existing slot data without rebuilding display objects
                    var curSlots:Array = rs.slots as Array;
                    for (var s:int = 0; s < curSlots.length && s < pots.length; s++) {
                        var sl:Sprite = curSlots[s] as Sprite;
                        if (sl != null && _whoSlotData[sl] != null) {
                            _whoSlotData[sl].end = pots[s].end;
                            _whoSlotData[sl].dur = pots[s].dur;
                            _whoSlotData[sl].desc = pots[s].desc;
                        }
                    }
                }
            }

            // Refresh countdown text if user is currently hovering a potion icon
            if (_whoHoverSlot != null && _whoHoverSlot.stage != null && _whoSlotData[_whoHoverSlot] != null) {
                showWhoPotionTooltip(_whoHoverSlot);
            }
        }

        private function resolveWhoAvatar(avatars:Object, myAv:Object, nameLower:String, uid:int):Object {
            if (myAv != null) {
                try {
                    if (uid > 0 && int(myAv.uid) == uid) return myAv;
                    if (myAv.pnm != null && String(myAv.pnm).toLowerCase() == nameLower) return myAv;
                    if (myAv.objData != null && myAv.objData.strUsername != null && String(myAv.objData.strUsername).toLowerCase() == nameLower) return myAv;
                } catch (eMe:*) {}
            }
            if (avatars == null) return null;
            if (uid > 0) {
                var byId:Object = avatars[uid];
                if (byId == null) byId = avatars[String(uid)];
                if (byId != null) return byId;
            }
            for (var k:String in avatars) {
                var av:Object = avatars[k];
                if (av == null) continue;
                try {
                    if (av.pnm != null && String(av.pnm).toLowerCase() == nameLower) return av;
                    if (av.objData != null && av.objData.strUsername != null && String(av.objData.strUsername).toLowerCase() == nameLower) return av;
                } catch (eAv:*) {}
            }
            return null;
        }

        private function collectWhoPotions(uoLeaf:Object, av:Object, world:Object, nowTimer:int, nowEpoch:Number):Array {
            var explicitTypes:Object = {};
            var rawAuraByLower:Object = {};
            var auraDescs:Object = null;
            try { auraDescs = world.auraDescs; } catch (eD:*) {}

            // Gather explicit potionType & fallback aura entries from uoLeaf.auras + av.dataLeaf.auras
            var auraArrays:Array = [];
            if (uoLeaf != null && uoLeaf.auras is Array) auraArrays.push(uoLeaf.auras);
            if (av != null && av.dataLeaf != null && av.dataLeaf.auras is Array && av.dataLeaf.auras != (uoLeaf != null ? uoLeaf.auras : null)) {
                auraArrays.push(av.dataLeaf.auras);
            }
            for (var aIdx:int = 0; aIdx < auraArrays.length; aIdx++) {
                var arr:Array = auraArrays[aIdx] as Array;
                for (var j:int = 0; j < arr.length; j++) {
                    var au:Object = arr[j];
                    if (au == null || au.nam == null) continue;
                    var aName:String = String(au.nam);
                    var aLow:String = aName.toLowerCase();
                    // Check epoch expiration if ts + dur are present
                    var aDur:Number = (au.dur != null) ? Number(au.dur) : 0;
                    var aTs:Number = (au.ts != null) ? Number(au.ts) : 0;
                    if (aDur > 0 && aTs > 0 && nowEpoch > (aTs + aDur * 1000 + 2500)) continue;
                    if (au.potionType != null && String(au.potionType).length > 0) {
                        explicitTypes[aLow] = String(au.potionType).toLowerCase();
                    }
                    if (!(aLow in rawAuraByLower)) {
                        rawAuraByLower[aLow] = au;
                    }
                }
            }

            var foundByLower:Object = {};
            var list:Array = [];
            var hasTonic:Boolean = false;
            var hasElixir:Boolean = false;

            // 1. Scan hudAuras (primary live source for all players in map)
            var hudMaps:Array = [];
            if (uoLeaf != null && uoLeaf.hudAuras != null) hudMaps.push(uoLeaf.hudAuras);
            if (av != null && av.dataLeaf != null && av.dataLeaf.hudAuras != null && av.dataLeaf.hudAuras != (uoLeaf != null ? uoLeaf.hudAuras : null)) {
                hudMaps.push(av.dataLeaf.hudAuras);
            }
            for (var mIdx:int = 0; mIdx < hudMaps.length; mIdx++) {
                var hMap:Object = hudMaps[mIdx];
                for (var hName:String in hMap) {
                    var h:Object = hMap[hName];
                    if (h == null) continue;
                    var hEnd:int = (h.end != null) ? int(h.end) : 0;
                    if (hEnd > 0 && nowTimer > (hEnd + 2500)) continue;

                    var hLow:String = hName.toLowerCase();
                    if (hLow in foundByLower) continue;

                    var hIcon:String = (h.icon != null) ? String(h.icon) : "";
                    var hPersist:Boolean = Boolean(h.persist);
                    var hDur:Number = (h.dur != null) ? Number(h.dur) : 0;
                    var expType:String = (hLow in explicitTypes) ? String(explicitTypes[hLow]) : "";
                    var kind:int = classifyWhoPotionKind(hName, hIcon, hPersist, hDur, expType);
                    if (kind == 0) continue;

                    var desc:String = (auraDescs != null && hName in auraDescs && auraDescs[hName] != null) ? String(auraDescs[hName]) : "";
                    if (desc.length == 0 && (hLow in rawAuraByLower) && rawAuraByLower[hLow].desc != null) {
                        desc = String(rawAuraByLower[hLow].desc);
                    }
                    var entry:Object = {
                        kind: kind,
                        name: hName,
                        icon: hIcon,
                        desc: desc,
                        stacks: (h.n != null && int(h.n) > 1) ? int(h.n) : 1,
                        end: hEnd,
                        dur: hDur
                    };
                    foundByLower[hLow] = entry;
                    list.push(entry);
                    if (kind == 1) hasTonic = true;
                    else if (kind == 2) hasElixir = true;
                }
            }

            // 2. Scan raw auras array for any potion aura not yet in hudAuras
            for (var rLow:String in rawAuraByLower) {
                if (rLow in foundByLower) continue;
                var rau:Object = rawAuraByLower[rLow];
                var rName:String = String(rau.nam);
                var rIcon:String = (rau.icon != null) ? String(rau.icon) : "";
                var rPersist:Boolean = Boolean(rau.persist);
                var rDur:Number = (rau.dur != null) ? Number(rau.dur) : 0;
                var rExpType:String = (rLow in explicitTypes) ? String(explicitTypes[rLow]) : "";
                var rKind:int = classifyWhoPotionKind(rName, rIcon, rPersist, rDur, rExpType);
                if (rKind == 0) continue;

                var rEnd:int = 0;
                var rTs:Number = (rau.ts != null) ? Number(rau.ts) : 0;
                if (rDur > 0 && rTs > 0) {
                    var remMs:Number = (rTs + rDur * 1000) - nowEpoch;
                    if (remMs > 0) rEnd = nowTimer + int(remMs);
                }
                var rDesc:String = (rau.desc != null) ? String(rau.desc) : "";
                if (rDesc.length == 0 && auraDescs != null && rName in auraDescs && auraDescs[rName] != null) {
                    rDesc = String(auraDescs[rName]);
                }
                var rEntry:Object = {
                    kind: rKind,
                    name: rName,
                    icon: rIcon,
                    desc: rDesc,
                    stacks: (rau.stk != null && int(rau.stk) > 1) ? int(rau.stk) : 1,
                    end: rEnd,
                    dur: rDur
                };
                foundByLower[rLow] = rEntry;
                list.push(rEntry);
                if (rKind == 1) hasTonic = true;
                else if (rKind == 2) hasElixir = true;
            }

            // 3. Fallback boolean flags on av.objData (Tonic / Elixir) if server flagged them without named aura
            if (av != null && av.objData != null) {
                if (!hasTonic && ("Tonic" in av.objData) && Boolean(av.objData.Tonic)) {
                    list.push({
                        kind: 1,
                        name: "Active Tonic",
                        icon: "imr2",
                        desc: "Tonic buff active",
                        stacks: 1,
                        end: 0,
                        dur: 0
                    });
                }
                if (!hasElixir && ("Elixir" in av.objData) && Boolean(av.objData.Elixir)) {
                    list.push({
                        kind: 2,
                        name: "Active Elixir",
                        icon: "imr1",
                        desc: "Elixir buff active",
                        stacks: 1,
                        end: 0,
                        dur: 0
                    });
                }
            }

            if (list.length > 1) {
                list.sortOn(["kind", "name"], [Array.NUMERIC, Array.CASEINSENSITIVE]);
            }
            if (list.length > WHO_MAX_ICONS) {
                list.length = WHO_MAX_ICONS;
            }
            return list;
        }

        private function classifyWhoPotionKind(auraName:String, icon:String, persist:Boolean, dur:Number, explicitPotionType:String):int {
            if (explicitPotionType == "tonic") return 1;
            if (explicitPotionType == "elixir") return 2;

            var low:String = (auraName != null) ? auraName.toLowerCase() : "";
            if (low.length == 0) return 0;

            if (low.indexOf("tonic") >= 0) return 1;
            if (low.indexOf("elixir") >= 0) return 2;

            var isLongBuff:Boolean = persist || dur >= 300;
            if (isLongBuff) {
                // Match short AQW Tonic aura names (e.g. "Fate", "Sage", "Potent Fate", "Unstable Might")
                var base:String = low;
                if (base.indexOf("potent ") == 0) base = base.substring(7);
                else if (base.indexOf("unstable ") == 0) base = base.substring(9);
                else if (base.indexOf("basic ") == 0) base = base.substring(6);
                if (base in WHO_TONIC_SHORT_NAMES) return 1;

                var icLow:String = (icon != null) ? icon.toLowerCase() : "";
                if (icLow.indexOf("tonic") >= 0) return 1;
                if (icLow.indexOf("elixir") >= 0) return 2;
            }
            return 0;
        }

        private function rebuildWhoRowPotionIcons(rs:Object, pots:Array):void {
            clearWhoRowSlots(rs);
            var potBox:Sprite = rs.potBox as Sprite;
            if (potBox == null || pots == null || pots.length == 0) return;

            var slots:Array = rs.slots as Array;
            for (var i:int = 0; i < pots.length; i++) {
                var pInfo:Object = pots[i];
                var sl:Sprite = createWhoPotionSlot(pInfo);
                sl.x = i * WHO_ICON_PITCH;
                sl.y = 0;
                potBox.addChild(sl);
                slots.push(sl);
            }
        }

        private function createWhoPotionSlot(pInfo:Object):Sprite {
            var sl:Sprite = new Sprite();
            sl.mouseEnabled = true;
            sl.mouseChildren = false;
            sl.buttonMode = true;

            // Use AQW's native ib3 aura cell frame (identical to AuraHUD) scaled cleanly to 20x18
            var baseClip:MovieClip = null;
            var ib3Cls:Class = getIconClassCached("ib3");
            if (ib3Cls != null) {
                try {
                    baseClip = new ib3Cls() as MovieClip;
                } catch (eB:*) { baseClip = null; }
            }

            var iconDisp:DisplayObject = createWhoPotionVisual(pInfo);

            if (baseClip != null) {
                baseClip.mouseEnabled = false;
                baseClip.mouseChildren = false;
                try {
                    if (baseClip.cnt != null) {
                        while (baseClip.cnt.numChildren > 0) baseClip.cnt.removeChildAt(0);
                    }
                    if (baseClip.tQty != null) baseClip.tQty.visible = false;
                } catch (eC:*) {}

                if (iconDisp != null && baseClip.cnt != null) {
                    if (iconDisp is MovieClip) {
                        MovieClip(iconDisp).stop();
                        MovieClip(iconDisp).mouseEnabled = false;
                        MovieClip(iconDisp).mouseChildren = false;
                    }
                    baseClip.cnt.addChild(iconDisp);
                    if (iconDisp.width > 0 && iconDisp.height > 0) {
                        if (iconDisp.width > iconDisp.height) {
                            iconDisp.scaleX = iconDisp.scaleY = 34 / iconDisp.width;
                        } else {
                            iconDisp.scaleX = iconDisp.scaleY = 31 / iconDisp.height;
                        }
                    }
                    var bgW:Number = (baseClip.bg != null) ? baseClip.bg.width : 42;
                    var bgH:Number = (baseClip.bg != null) ? baseClip.bg.height : 39;
                    iconDisp.x = bgW * 0.5 - iconDisp.width * 0.5;
                    iconDisp.y = bgH * 0.5 - iconDisp.height * 0.5;
                }
                baseClip.width = WHO_ICON_W;
                baseClip.height = WHO_ICON_H;
                sl.addChild(baseClip);
            } else {
                // Crisp dark bevel fallback box if ib3 isn't loaded
                var g:Graphics = sl.graphics;
                g.beginFill(0x1E1E24, 0.92);
                g.lineStyle(1, 0x6A6A76, 0.9);
                g.drawRoundRect(0, 0, WHO_ICON_W, WHO_ICON_H, 3, 3);
                g.endFill();
                if (iconDisp != null) {
                    sl.addChild(iconDisp);
                    if (iconDisp.width > 0 && iconDisp.height > 0) {
                        var sc:Number = Math.min((WHO_ICON_W - 4) / iconDisp.width, (WHO_ICON_H - 4) / iconDisp.height);
                        iconDisp.scaleX = iconDisp.scaleY = sc;
                    }
                    iconDisp.x = (WHO_ICON_W - iconDisp.width) * 0.5;
                    iconDisp.y = (WHO_ICON_H - iconDisp.height) * 0.5;
                }
            }

            _whoSlotData[sl] = pInfo;
            sl.addEventListener(MouseEvent.ROLL_OVER, onWhoPotionOver, false, 0, false);
            sl.addEventListener(MouseEvent.ROLL_OUT, onWhoPotionOut, false, 0, false);
            return sl;
        }

        private function createWhoPotionVisual(pInfo:Object):DisplayObject {
            var candidates:Array = [];
            var rawIcon:String = (pInfo.icon != null) ? String(pInfo.icon) : "";
            if (rawIcon.length > 0 && rawIcon != "undefined") {
                var link:String = rawIcon;
                if (link.indexOf(",") > -1) {
                    var parts:Array = link.split(",");
                    link = parts[parts.length - 1];
                }
                if (link.length > 0) candidates.push(link);
            }
            if (pInfo.name != null && (String(pInfo.name) in _consumableByName)) {
                candidates.push(String(_consumableByName[String(pInfo.name)]));
            }
            if (int(pInfo.kind) == 1) {
                candidates.push("imr2", "iitonic", "iipotion", "isp2");
            } else {
                candidates.push("imr1", "iielixir", "iipotion", "isp2");
            }

            for (var i:int = 0; i < candidates.length; i++) {
                var c:Class = getIconClassCached(String(candidates[i]));
                if (c != null) {
                    try {
                        var d:DisplayObject = new c() as DisplayObject;
                        if (d != null) return d;
                    } catch (eNew:*) {}
                }
            }

            // Clean vector flask fallback (purple = Tonic, amber = Elixir)
            var vec:Sprite = new Sprite();
            var vg:Graphics = vec.graphics;
            var fillCol:uint = (int(pInfo.kind) == 1) ? 0xD946EF : 0xF59E0B;
            vg.lineStyle(1.5, 0xE5E7EB, 0.95);
            vg.beginFill(fillCol, 0.95);
            vg.moveTo(12, 4);
            vg.lineTo(18, 4);
            vg.lineTo(18, 11);
            vg.lineTo(25, 25);
            vg.lineTo(5, 25);
            vg.lineTo(12, 11);
            vg.lineTo(12, 4);
            vg.endFill();
            return vec;
        }

        private function onWhoPotionOver(ev:MouseEvent):void {
            var sl:Sprite = ev.currentTarget as Sprite;
            if (sl == null || _whoSlotData[sl] == null) return;
            _whoHoverSlot = sl;
            _whoLastHoverTip = "";
            showWhoPotionTooltip(sl);
        }

        private function onWhoPotionOut(ev:MouseEvent):void {
            var sl:Sprite = ev.currentTarget as Sprite;
            if (_whoHoverSlot == sl) {
                _whoHoverSlot = null;
                _whoLastHoverTip = "";
                hideTooltip();
            }
        }

        private function showWhoPotionTooltip(sl:Sprite):void {
            var pInfo:Object = _whoSlotData[sl];
            if (pInfo == null) return;
            var kindTag:String = (int(pInfo.kind) == 1)
                ? "<font color='#7E22CE'>Tonic</font>"
                : "<font color='#B45309'>Elixir</font>";
            var title:String = "<b>" + whoEscapeHtml(String(pInfo.name))
                + (int(pInfo.stacks) > 1 ? ("  x" + int(pInfo.stacks)) : "")
                + "</b>";
            var metaLine:String = kindTag;
            var endTs:int = int(pInfo.end);
            if (endTs > 0) {
                var remSec:int = int(Math.ceil((endTs - getTimer()) / 1000));
                if (remSec > 0) {
                    metaLine += "  <font color='#000000'>(" + whoFormatDuration(remSec) + ")</font>";
                }
            }
            var tip:String = title + "\n" + metaLine;
            if (pInfo.desc != null && String(pInfo.desc).length > 0) {
                tip += "\n" + whoEscapeHtml(String(pInfo.desc));
            }
            if (tip == _whoLastHoverTip) return;
            _whoLastHoverTip = tip;
            try {
                if (_gameRoot != null && _gameRoot.ui != null && _gameRoot.ui.ToolTip != null) {
                    _gameRoot.ui.ToolTip.openWith({"str": tip});
                }
            } catch (eTip:*) {}
        }

        private function whoFormatDuration(totalSec:int):String {
            if (totalSec < 60) return totalSec + "s";
            var m:int = int(totalSec / 60);
            var s:int = totalSec % 60;
            return m + "m " + (s < 10 ? "0" : "") + s + "s";
        }

        private function whoEscapeHtml(s:String):String {
            if (s == null || s.length == 0) return "";
            return s.split("&").join("&amp;").split("<").join("&lt;").split(">").join("&gt;");
        }

        // =========================================================================
        // SHOW STATS BUTTON (in /who) & ADAPTIVE PARTY-STYLE AREA STATS OVERLAY
        // =========================================================================

        private function ensureWhoStatsButton(oframe:MovieClip):void {
            if (oframe == null) return;
            var btn:Sprite = _whoStatsBtn;
            if (btn == null) {
                btn = new Sprite();
                btn.name = WHO_BTN_STATS_NAME;
                btn.mouseEnabled = true;
                btn.mouseChildren = false;
                btn.buttonMode = true;

                var tf:TextField = new TextField();
                tf.selectable = false;
                tf.mouseEnabled = false;
                tf.embedFonts = false;
                tf.width = WHO_BTN_STATS_W;
                tf.height = 18;
                tf.x = 0;
                tf.y = 1;
                var fmt:TextFormat = new TextFormat("Arial", 10.5, 0xE5E7EB, true);
                fmt.align = "center";
                tf.defaultTextFormat = fmt;
                tf.text = "Codex Stats";
                btn.addChild(tf);

                btn.addEventListener(MouseEvent.CLICK, onWhoStatsBtnClick, false, 0, false);
                _whoStatsBtn = btn;
                _whoStatsBtnTf = tf;
            }
            paintWhoStatsButton();

            if (btn.parent != oframe) {
                oframe.addChild(btn);
            }

            // Position cleanly to the right of "Users in your area" title, clear of the X close button
            var bx:Number = 178;
            var by:Number = 22;
            var maxRightX:Number = 360;
            try {
                var titleTf:TextField = null;
                var searchRoots:Array = [oframe];
                var bgObj:DisplayObjectContainer = ("bg" in oframe) ? (oframe["bg"] as DisplayObjectContainer) : null;
                if (bgObj != null) searchRoots.push(bgObj);
                for (var ri:int = 0; ri < searchRoots.length && titleTf == null; ri++) {
                    var sr:DisplayObjectContainer = searchRoots[ri] as DisplayObjectContainer;
                    var nCh:int = sr.numChildren;
                    for (var ci:int = 0; ci < nCh; ci++) {
                        var tfCand:TextField = sr.getChildAt(ci) as TextField;
                        if (tfCand == null || tfCand.text == null) continue;
                        var txLow:String = tfCand.text.toLowerCase();
                        if (txLow.indexOf("users in your") >= 0 || tfCand.name == "strTitle" || tfCand.name == "txtTitle") {
                            titleTf = tfCand;
                            break;
                        }
                    }
                }
                if (titleTf != null && titleTf.stage != null && oframe.stage != null) {
                    var pt:Point = oframe.globalToLocal(titleTf.localToGlobal(new Point(0, 0)));
                    var tW:Number = (titleTf.textWidth > 0) ? titleTf.textWidth : 122;
                    bx = Math.round(pt.x + tW + 12);
                    by = Math.round(pt.y + 1);
                }
                if (bgObj != null) {
                    var btnCl:DisplayObject = ("btnClose" in bgObj) ? (bgObj["btnClose"] as DisplayObject) : bgObj.getChildByName("btnClose");
                    if (btnCl != null && btnCl.stage != null && oframe.stage != null) {
                        var clPt:Point = oframe.globalToLocal(btnCl.localToGlobal(new Point(0, 0)));
                        maxRightX = clPt.x - 10;
                    }
                }
            } catch (ePos:*) {}
            if (bx + WHO_BTN_STATS_W > maxRightX) bx = Math.max(120, maxRightX - WHO_BTN_STATS_W);
            btn.x = bx;
            btn.y = by;
            try {
                if (oframe.getChildIndex(btn) < oframe.numChildren - 1) {
                    oframe.setChildIndex(btn, oframe.numChildren - 1);
                }
            } catch (eIdx:*) {}
        }

        private function paintWhoStatsButton():void {
            if (_whoStatsBtn == null || _whoStatsBtnTf == null) return;
            var g:Graphics = _whoStatsBtn.graphics;
            g.clear();
            if (_areaStatsOpen) {
                g.beginFill(0xD4A238, 1.0);
                g.drawRoundRect(0, 0, WHO_BTN_STATS_W, 19, 4, 4);
                g.endFill();
                _whoStatsBtnTf.textColor = 0x171206;
                _whoStatsBtnTf.text = "Hide Stats";
            } else {
                g.beginFill(0x2D2D36, 1.0);
                g.drawRoundRect(0, 0, WHO_BTN_STATS_W, 19, 4, 4);
                g.endFill();
                _whoStatsBtnTf.textColor = 0xFFFFFF;
                _whoStatsBtnTf.text = "Codex Stats";
            }
        }

        private function removeWhoStatsButton():void {
            if (_whoStatsBtn != null) {
                try {
                    if (_whoStatsBtn.parent != null) _whoStatsBtn.parent.removeChild(_whoStatsBtn);
                } catch (eRm:*) {}
            }
        }

        private function onWhoStatsBtnClick(ev:MouseEvent):void {
            ev.stopPropagation();
            _areaStatsOpen = !_areaStatsOpen;
            paintWhoStatsButton();
            if (_areaStatsOpen) {
                syncAreaStatsOverlay(true);
            } else {
                hideAreaStatsOverlay();
            }
        }

        private function ensureAreaStatsLayer():Sprite {
            if (_gameRoot == null) return null;
            var ui:DisplayObjectContainer = null;
            try { ui = _gameRoot.ui as DisplayObjectContainer; } catch (eU:*) { return null; }
            if (ui == null) return null;

            if (_areaStatsLayer == null) {
                var layer:Sprite = new Sprite();
                layer.name = "__grimAreaStatsLayer";
                layer.mouseEnabled = true;
                layer.mouseChildren = true;

                var bg:Shape = new Shape();
                layer.addChild(bg);

                var hdr:Sprite = new Sprite();
                hdr.mouseEnabled = true;
                hdr.mouseChildren = true;
                hdr.buttonMode = true;
                hdr.addEventListener(MouseEvent.MOUSE_DOWN, onAreaStatsDragStart, false, 0, false);

                // Gold title with crisp 1px dark shadow (matches AQW "YOUR PARTY" style)
                var titleShadow:TextField = new TextField();
                titleShadow.selectable = false;
                titleShadow.mouseEnabled = false;
                titleShadow.embedFonts = false;
                titleShadow.width = 120;
                titleShadow.height = 17;
                titleShadow.x = 6;
                titleShadow.y = 3;
                titleShadow.antiAliasType = AntiAliasType.NORMAL;
                titleShadow.gridFitType = GridFitType.NONE;
                titleShadow.defaultTextFormat = new TextFormat("Arial", 10.5, 0x000000, false);
                titleShadow.text = "AREA STATS";
                hdr.addChild(titleShadow);

                var titleTf:TextField = new TextField();
                titleTf.selectable = false;
                titleTf.mouseEnabled = false;
                titleTf.embedFonts = false;
                titleTf.antiAliasType = AntiAliasType.NORMAL;
                titleTf.gridFitType = GridFitType.NONE;
                titleTf.width = 120;
                titleTf.height = 17;
                titleTf.x = 5;
                titleTf.y = 2;
                titleTf.defaultTextFormat = new TextFormat("Arial", 10.5, 0xFDE08D, false);
                titleTf.text = "AREA STATS";
                hdr.addChild(titleTf);

                var closeBtn:Sprite = new Sprite();
                closeBtn.mouseEnabled = true;
                closeBtn.mouseChildren = false;
                closeBtn.buttonMode = true;
                var cg:Graphics = closeBtn.graphics;
                cg.beginFill(0x27272A, 0.85);
                cg.lineStyle(1, 0x71717A, 0.9);
                cg.drawRoundRect(0, 0, 13, 13, 3, 3);
                cg.endFill();
                cg.lineStyle(1.4, 0xE5E7EB, 1.0);
                cg.moveTo(3.5, 3.5);
                cg.lineTo(9.5, 9.5);
                cg.moveTo(9.5, 3.5);
                cg.lineTo(3.5, 9.5);
                closeBtn.y = 3;
                closeBtn.addEventListener(MouseEvent.CLICK, onAreaStatsCloseClick, false, 0, false);
                hdr.addChild(closeBtn);

                layer.addChild(hdr);

                var holder:Sprite = new Sprite();
                holder.x = 5;
                holder.y = 19;
                holder.mouseEnabled = false;
                holder.mouseChildren = true;
                layer.addChild(holder);

                _areaStatsLayer = layer;
                _areaStatsBg = bg;
                _areaStatsHeader = hdr;
                _areaStatsTitleTf = titleTf;
                _areaStatsCloseBtn = closeBtn;
                _areaStatsCardsHolder = holder;
            }

            if (_areaStatsLayer.parent != ui) {
                ui.addChild(_areaStatsLayer);
            }
            _areaStatsLayer.x = _areaStatsX;
            _areaStatsLayer.y = _areaStatsY;
            _areaStatsLayer.scaleX = ASTAT_SCALE;
            _areaStatsLayer.scaleY = ASTAT_SCALE;
            _areaStatsLayer.visible = true;
            return _areaStatsLayer;
        }

        private function onAreaStatsCloseClick(ev:MouseEvent):void {
            ev.stopPropagation();
            _areaStatsOpen = false;
            paintWhoStatsButton();
            hideAreaStatsOverlay();
        }

        private function onAreaStatsDragStart(ev:MouseEvent):void {
            if (_areaStatsLayer == null) return;
            var tgt:DisplayObject = ev.target as DisplayObject;
            if (tgt == _areaStatsCloseBtn) return;
            ev.stopPropagation();
            _areaStatsDragOffX = ev.stageX - _areaStatsLayer.x;
            _areaStatsDragOffY = ev.stageY - _areaStatsLayer.y;
            var stg:Stage = getActiveStage();
            if (stg != null) {
                _areaStatsDragStage = stg;
                stg.addEventListener(MouseEvent.MOUSE_MOVE, onAreaStatsDragMove, false, 0, false);
                stg.addEventListener(MouseEvent.MOUSE_UP, onAreaStatsDragEnd, false, 0, false);
            }
        }

        private function onAreaStatsDragMove(ev:MouseEvent):void {
            if (_areaStatsLayer == null) return;
            var nx:Number = Math.round(ev.stageX - _areaStatsDragOffX);
            var ny:Number = Math.round(ev.stageY - _areaStatsDragOffY);
            if (nx < 0) nx = 0;
            if (ny < 0) ny = 0;
            var stg:Stage = _areaStatsDragStage;
            if (stg != null) {
                var maxX:Number = Math.max(0, stg.stageWidth - Math.max(32, _areaStatsLastW * ASTAT_SCALE));
                var maxY:Number = Math.max(0, stg.stageHeight - Math.round(28 * ASTAT_SCALE));
                if (nx > maxX) nx = maxX;
                if (ny > maxY) ny = maxY;
            }
            _areaStatsX = nx;
            _areaStatsY = ny;
            _areaStatsLayer.x = nx;
            _areaStatsLayer.y = ny;
        }

        private function onAreaStatsDragEnd(ev:MouseEvent):void {
            if (_areaStatsDragStage != null) {
                try {
                    _areaStatsDragStage.removeEventListener(MouseEvent.MOUSE_MOVE, onAreaStatsDragMove);
                    _areaStatsDragStage.removeEventListener(MouseEvent.MOUSE_UP, onAreaStatsDragEnd);
                } catch (e:*) {}
                _areaStatsDragStage = null;
            }
        }

        private function hideAreaStatsOverlay():void {
            onAreaStatsDragEnd(null);
            if (_areaStatsLayer != null) {
                _areaStatsLayer.visible = false;
            }
        }

        private function cleanupAreaStatsOverlay():void {
            hideAreaStatsOverlay();
            removeWhoStatsButton();
            if (_whoStatsBtn != null) {
                try { _whoStatsBtn.removeEventListener(MouseEvent.CLICK, onWhoStatsBtnClick); } catch (eB:*) {}
                _whoStatsBtn = null;
                _whoStatsBtnTf = null;
            }
            if (_areaStatsHeader != null) {
                try { _areaStatsHeader.removeEventListener(MouseEvent.MOUSE_DOWN, onAreaStatsDragStart); } catch (eH:*) {}
            }
            if (_areaStatsCloseBtn != null) {
                try { _areaStatsCloseBtn.removeEventListener(MouseEvent.CLICK, onAreaStatsCloseClick); } catch (eC:*) {}
            }
            for (var i:int = 0; i < _areaStatsCards.length; i++) {
                var c:Object = _areaStatsCards[i];
                if (c != null && c.root != null) {
                    try { Sprite(c.root).removeEventListener(MouseEvent.CLICK, onAreaStatsCardClick); } catch (eCc:*) {}
                    delete _areaStatsCardTarget[c.root];
                }
            }
            _areaStatsCards.length = 0;
            if (_areaStatsLayer != null && _areaStatsLayer.parent != null) {
                try { _areaStatsLayer.parent.removeChild(_areaStatsLayer); } catch (eLp:*) {}
            }
            _areaStatsLayer = null;
            _areaStatsBg = null;
            _areaStatsHeader = null;
            _areaStatsTitleTf = null;
            _areaStatsCloseBtn = null;
            _areaStatsCardsHolder = null;
            _areaStatsLastW = -1;
            _areaStatsLastH = -1;
            _areaStatsLastCount = -1;
        }

        private function createAreaStatsCard():Object {
            var root:Sprite = new Sprite();
            root.mouseEnabled = true;
            root.mouseChildren = false;
            root.buttonMode = true;
            root.addEventListener(MouseEvent.CLICK, onAreaStatsCardClick, false, 0, false);

            var bg:Shape = new Shape();
            root.addChild(bg);

            var barX:int = 5;
            var barW:int = ASTAT_CARD_W - 10;

            var nameTf:TextField = new TextField();
            nameTf.selectable = false;
            nameTf.mouseEnabled = false;
            nameTf.embedFonts = false;
            nameTf.wordWrap = false;
            nameTf.multiline = false;
            nameTf.antiAliasType = AntiAliasType.NORMAL;
            nameTf.gridFitType = GridFitType.NONE;
            nameTf.x = barX;
            nameTf.y = 1;
            nameTf.width = barW;
            nameTf.height = 16;
            nameTf.defaultTextFormat = new TextFormat("Arial", 10, 0xFFFFFF, false);
            root.addChild(nameTf);

            var classTf:TextField = new TextField();
            classTf.selectable = false;
            classTf.mouseEnabled = false;
            classTf.embedFonts = false;
            classTf.wordWrap = false;
            classTf.multiline = false;
            classTf.antiAliasType = AntiAliasType.NORMAL;
            classTf.gridFitType = GridFitType.NONE;
            classTf.x = barX;
            classTf.y = 14;
            classTf.width = barW;
            classTf.height = 15;
            classTf.defaultTextFormat = new TextFormat("Arial", 9, 0xE4E4E7, false);
            root.addChild(classTf);

            var hpY:int = 30;
            var mpY:int = hpY + ASTAT_BAR_H + 2;

            var hpFill:Shape = new Shape();
            hpFill.x = barX;
            hpFill.y = hpY;
            root.addChild(hpFill);

            var mpFill:Shape = new Shape();
            mpFill.x = barX;
            mpFill.y = mpY;
            root.addChild(mpFill);

            var shFmt:TextFormat = new TextFormat("Arial", 9.5, 0x000000, false);
            shFmt.align = "center";
            var txFmt:TextFormat = new TextFormat("Arial", 9.5, 0xFFFFFF, false);
            txFmt.align = "center";

            var hpTxtShadow:TextField = new TextField();
            hpTxtShadow.selectable = false;
            hpTxtShadow.mouseEnabled = false;
            hpTxtShadow.embedFonts = false;
            hpTxtShadow.antiAliasType = AntiAliasType.NORMAL;
            hpTxtShadow.gridFitType = GridFitType.NONE;
            hpTxtShadow.alpha = 0.72;
            hpTxtShadow.x = barX + 1;
            hpTxtShadow.y = hpY - 1;
            hpTxtShadow.width = barW;
            hpTxtShadow.height = 15;
            hpTxtShadow.defaultTextFormat = shFmt;
            root.addChild(hpTxtShadow);

            var hpTxt:TextField = new TextField();
            hpTxt.selectable = false;
            hpTxt.mouseEnabled = false;
            hpTxt.embedFonts = false;
            hpTxt.antiAliasType = AntiAliasType.NORMAL;
            hpTxt.gridFitType = GridFitType.NONE;
            hpTxt.x = barX;
            hpTxt.y = hpY - 2;
            hpTxt.width = barW;
            hpTxt.height = 15;
            hpTxt.defaultTextFormat = txFmt;
            root.addChild(hpTxt);

            var mpTxtShadow:TextField = new TextField();
            mpTxtShadow.selectable = false;
            mpTxtShadow.mouseEnabled = false;
            mpTxtShadow.embedFonts = false;
            mpTxtShadow.antiAliasType = AntiAliasType.NORMAL;
            mpTxtShadow.gridFitType = GridFitType.NONE;
            mpTxtShadow.alpha = 0.72;
            mpTxtShadow.x = barX + 1;
            mpTxtShadow.y = mpY - 1;
            mpTxtShadow.width = barW;
            mpTxtShadow.height = 15;
            mpTxtShadow.defaultTextFormat = shFmt;
            root.addChild(mpTxtShadow);

            var mpTxt:TextField = new TextField();
            mpTxt.selectable = false;
            mpTxt.mouseEnabled = false;
            mpTxt.embedFonts = false;
            mpTxt.antiAliasType = AntiAliasType.NORMAL;
            mpTxt.gridFitType = GridFitType.NONE;
            mpTxt.x = barX;
            mpTxt.y = mpY - 2;
            mpTxt.width = barW;
            mpTxt.height = 15;
            mpTxt.defaultTextFormat = txFmt;
            root.addChild(mpTxt);

            return {
                root: root,
                bg: bg,
                nameTf: nameTf,
                classTf: classTf,
                hpFill: hpFill,
                mpFill: mpFill,
                hpTxt: hpTxt,
                hpTxtShadow: hpTxtShadow,
                mpTxt: mpTxt,
                mpTxtShadow: mpTxtShadow,
                barW: barW,
                lastSig: ""
            };
        }

        private function onAreaStatsCardClick(ev:MouseEvent):void {
            var card:Sprite = ev.currentTarget as Sprite;
            if (card == null) return;
            var info:Object = _areaStatsCardTarget[card];
            if (info == null || _gameRoot == null) return;
            try {
                var world:Object = _gameRoot.world;
                if (world != null && info.av != null && ("setTarget" in world)) {
                    world.setTarget(info.av);
                }
            } catch (eT:*) {}
        }

        private function syncAreaStatsOverlay(force:Boolean):void {
            if (!_areaStatsOpen || _gameRoot == null) return;
            var world:Object = null;
            try { world = _gameRoot.world; } catch (eW:*) { return; }
            if (world == null) {
                if (_areaStatsLayer != null) _areaStatsLayer.visible = false;
                return;
            }
            var layer:Sprite = ensureAreaStatsLayer();
            if (layer == null) return;

            var uoTree:Object = null;
            var avatars:Object = null;
            var myAv:Object = null;
            var myTarget:Object = null;
            try { uoTree = world.uoTree; } catch (e1:*) {}
            try { avatars = world.avatars; } catch (e2:*) {}
            try { myAv = world.myAvatar; } catch (e3:*) {}
            try { myTarget = (myAv != null && ("target" in myAv)) ? myAv.target : null; } catch (e4:*) {}
            if (uoTree == null) return;

            var myLow:String = "";
            var myUid:int = 0;
            try {
                if (myAv != null) {
                    if ("uid" in myAv && myAv.uid != null) myUid = int(myAv.uid);
                    if (myAv.dataLeaf != null) {
                        if (myUid <= 0 && ("entID" in myAv.dataLeaf) && myAv.dataLeaf.entID != null) myUid = int(myAv.dataLeaf.entID);
                        if (("strUsername" in myAv.dataLeaf) && myAv.dataLeaf.strUsername != null) myLow = String(myAv.dataLeaf.strUsername).toLowerCase();
                    }
                    if (myLow.length == 0 && myAv.objData != null && ("strUsername" in myAv.objData) && myAv.objData.strUsername != null) {
                        myLow = String(myAv.objData.strUsername).toLowerCase();
                    }
                }
                if (myLow.length == 0 && _gameRoot != null && ("sfc" in _gameRoot) && _gameRoot.sfc != null && ("myUserName" in _gameRoot.sfc) && _gameRoot.sfc.myUserName != null) {
                    myLow = String(_gameRoot.sfc.myUserName).toLowerCase();
                }
            } catch (eMe:*) {}

            var entries:Array = [];
            for (var k:String in uoTree) {
                var leaf:Object = uoTree[k];
                if (leaf == null) continue;
                var nm:String = ("strUsername" in leaf && leaf.strUsername != null) ? String(leaf.strUsername) : k;
                if (nm.length == 0) continue;
                var low:String = nm.toLowerCase();
                var uid:int = ("entID" in leaf && leaf.entID != null) ? int(leaf.entID) : 0;
                if (myLow.length > 0 && low == myLow) continue;
                if (myUid > 0 && uid == myUid) continue;
                var av:Object = resolveWhoAvatar(avatars, myAv, low, uid);
                if (myAv != null && av == myAv) continue;

                var hp:int = -1;
                var hpMax:int = -1;
                var mp:int = -1;
                var mpMax:int = -1;
                var isDead:Boolean = false;

                var dl:Object = (av != null && av.dataLeaf != null) ? av.dataLeaf : null;
                var od:Object = (av != null && av.objData != null) ? av.objData : null;

                var clsName:String = "";
                if (od != null && ("strClassName" in od) && od.strClassName != null && String(od.strClassName).length > 0) {
                    clsName = String(od.strClassName);
                } else if ("strClassName" in leaf && leaf.strClassName != null && String(leaf.strClassName).length > 0) {
                    clsName = String(leaf.strClassName);
                } else if (dl != null && ("strClassName" in dl) && dl.strClassName != null && String(dl.strClassName).length > 0) {
                    clsName = String(dl.strClassName);
                }

                if ("intHP" in leaf && leaf.intHP != null) hp = int(leaf.intHP);
                else if (dl != null && "intHP" in dl && dl.intHP != null) hp = int(dl.intHP);
                else if (od != null && "intHP" in od && od.intHP != null) hp = int(od.intHP);

                if ("intHPMax" in leaf && leaf.intHPMax != null) hpMax = int(leaf.intHPMax);
                else if (dl != null && "intHPMax" in dl && dl.intHPMax != null) hpMax = int(dl.intHPMax);
                else if (od != null && "intHPMax" in od && od.intHPMax != null) hpMax = int(od.intHPMax);

                if ("intMP" in leaf && leaf.intMP != null) mp = int(leaf.intMP);
                else if (dl != null && "intMP" in dl && dl.intMP != null) mp = int(dl.intMP);
                else if (od != null && "intMP" in od && od.intMP != null) mp = int(od.intMP);

                if ("intMPMax" in leaf && leaf.intMPMax != null) mpMax = int(leaf.intMPMax);
                else if (dl != null && "intMPMax" in dl && dl.intMPMax != null) mpMax = int(dl.intMPMax);
                else if (od != null && "intMPMax" in od && od.intMPMax != null) mpMax = int(od.intMPMax);

                if (("intState" in leaf && leaf.intState != null && int(leaf.intState) == 0)
                    || (dl != null && "intState" in dl && dl.intState != null && int(dl.intState) == 0)) {
                    isDead = true;
                }
                if (isDead) hp = 0;

                entries.push({
                    name: nm.toUpperCase(),
                    nameLower: low,
                    cls: clsName,
                    av: av,
                    isTarget: (myTarget != null && av != null && av == myTarget),
                    hp: hp,
                    hpMax: hpMax,
                    mp: mp,
                    mpMax: mpMax,
                    isDead: isDead
                });
            }

            if (entries.length > 1) {
                entries.sortOn("nameLower", Array.CASEINSENSITIVE);
            }
            var totalPlayers:int = entries.length;
            if (entries.length > ASTAT_MAX_CARDS) {
                entries.length = ASTAT_MAX_CARDS;
            }
            var n:int = entries.length;
            var cols:int = (n > ASTAT_MAX_ROWS_PER_COL) ? int((n + ASTAT_MAX_ROWS_PER_COL - 1) / ASTAT_MAX_ROWS_PER_COL) : 1;
            var rows:int = (cols > 1) ? ASTAT_MAX_ROWS_PER_COL : Math.max(1, n);

            var holderW:Number = cols * ASTAT_CARD_W + (cols - 1) * ASTAT_CARD_GAP;
            var holderH:Number = rows * ASTAT_CARD_H + (rows - 1) * ASTAT_CARD_GAP;
            var panelW:Number = holderW + 10;
            var panelH:Number = holderH + 24;

            if (force || Math.abs(panelW - _areaStatsLastW) > 0.5 || Math.abs(panelH - _areaStatsLastH) > 0.5) {
                _areaStatsLastW = panelW;
                _areaStatsLastH = panelH;
                var bgG:Graphics = _areaStatsBg.graphics;
                bgG.clear();
                bgG.beginFill(0x0E0E12, 0.62);
                bgG.drawRoundRect(0, 0, panelW, panelH, 8, 8);
                bgG.endFill();

                var hdrG:Graphics = _areaStatsHeader.graphics;
                hdrG.clear();
                hdrG.beginFill(0x000000, 0.001);
                hdrG.drawRect(0, 0, panelW, 19);
                hdrG.endFill();
                _areaStatsCloseBtn.x = panelW - 18;
            }

            if (force || totalPlayers != _areaStatsLastCount) {
                _areaStatsLastCount = totalPlayers;
                var hdrText:String = "AREA STATS (" + totalPlayers + ")";
                _areaStatsTitleTf.text = hdrText;
                try {
                    var shTf:TextField = _areaStatsHeader.getChildAt(0) as TextField;
                    if (shTf != null) shTf.text = hdrText;
                } catch (eSh:*) {}
            }

            // Grow card pool lazily and reuse cards cleanly
            while (_areaStatsCards.length < n) {
                var newCard:Object = createAreaStatsCard();
                _areaStatsCardsHolder.addChild(newCard.root as Sprite);
                _areaStatsCards.push(newCard);
            }

            for (var i:int = 0; i < _areaStatsCards.length; i++) {
                var c:Object = _areaStatsCards[i];
                var cRoot:Sprite = c.root as Sprite;
                if (i >= n) {
                    if (cRoot.visible) cRoot.visible = false;
                    delete _areaStatsCardTarget[cRoot];
                    continue;
                }
                if (!cRoot.visible) cRoot.visible = true;
                var col:int = (cols > 1) ? int(i / ASTAT_MAX_ROWS_PER_COL) : 0;
                var rowIdx:int = (cols > 1) ? (i % ASTAT_MAX_ROWS_PER_COL) : i;
                cRoot.x = col * (ASTAT_CARD_W + ASTAT_CARD_GAP);
                cRoot.y = rowIdx * (ASTAT_CARD_H + ASTAT_CARD_GAP);

                var ent:Object = entries[i];
                _areaStatsCardTarget[cRoot] = ent;

                var clsStr:String = (ent.cls != null) ? String(ent.cls) : "";
                var sig:String = ent.name + "|" + clsStr + "|" + ent.hp + "|" + ent.hpMax + "|" + ent.mp + "|" + ent.mpMax + "|" + (ent.isDead ? "1" : "0") + "|" + (ent.isTarget ? "1" : "0");
                if (!force && sig == c.lastSig) continue;
                c.lastSig = sig;

                // Card background + border (matches official AQW portrait plate tone)
                var cbg:Graphics = Shape(c.bg).graphics;
                cbg.clear();
                var borderCol:uint = ent.isTarget ? 0xEAB308 : (ent.isDead ? 0x52525B : 0x5A5652);
                cbg.beginFill(0x272727, ent.isDead ? 0.65 : 0.90);
                cbg.lineStyle(1.0, borderCol, 0.92);
                cbg.drawRoundRect(0, 0, ASTAT_CARD_W, ASTAT_CARD_H, 6, 6);
                cbg.endFill();

                var nmTf:TextField = c.nameTf as TextField;
                nmTf.text = String(ent.name);
                nmTf.textColor = ent.isDead ? 0xA1A1AA : 0xFFFFFF;

                var clsTf:TextField = c.classTf as TextField;
                clsTf.text = clsStr;
                clsTf.textColor = ent.isDead ? 0x8A8A94 : 0xE4E4E7;

                var barW:Number = Number(c.barW);
                var barTopH:Number = ASTAT_BAR_H * 0.62;
                var barBotH:Number = ASTAT_BAR_H - barTopH;

                // HP bar (slightly deeper crimson red)
                var hpG:Graphics = Shape(c.hpFill).graphics;
                hpG.clear();
                hpG.beginFill(0x240809, 0.92);
                hpG.drawRect(0, 0, barW, ASTAT_BAR_H);
                hpG.endFill();
                var hpRatio:Number = 0;
                if (ent.hp >= 0) {
                    hpRatio = (ent.hpMax > 0) ? Math.max(0, Math.min(1, Number(ent.hp) / Number(ent.hpMax))) : (ent.hp > 0 ? 1 : 0);
                }
                if (hpRatio > 0) {
                    var hw:Number = barW * hpRatio;
                    hpG.beginFill(0xDC161A, 1.0);
                    hpG.drawRect(0, 0, hw, barTopH);
                    hpG.endFill();
                    hpG.beginFill(0x960E12, 1.0);
                    hpG.drawRect(0, barTopH, hw, barBotH);
                    hpG.endFill();
                    hpG.beginFill(0xF08088, 0.50);
                    hpG.drawRect(0, 0, hw, 1);
                    hpG.endFill();
                }
                hpG.lineStyle(1, 0x1A1A1E, 0.78);
                hpG.drawRect(-0.5, -0.5, barW + 1, ASTAT_BAR_H + 1);
                var hpLabel:String = (ent.hp >= 0) ? String(ent.hp) : "--";
                TextField(c.hpTxt).text = hpLabel;
                TextField(c.hpTxtShadow).text = hpLabel;

                // MP bar (slightly deeper royal blue)
                var mpG:Graphics = Shape(c.mpFill).graphics;
                mpG.clear();
                mpG.beginFill(0x09142B, 0.92);
                mpG.drawRect(0, 0, barW, ASTAT_BAR_H);
                mpG.endFill();
                var mpRatio:Number = 0;
                if (ent.mp >= 0) {
                    mpRatio = (ent.mpMax > 0) ? Math.max(0, Math.min(1, Number(ent.mp) / Number(ent.mpMax))) : (ent.mp > 0 ? 1 : 0);
                }
                if (mpRatio > 0) {
                    var mw:Number = barW * mpRatio;
                    mpG.beginFill(0x3174D1, 1.0);
                    mpG.drawRect(0, 0, mw, barTopH);
                    mpG.endFill();
                    mpG.beginFill(0x1F2CA3, 1.0);
                    mpG.drawRect(0, barTopH, mw, barBotH);
                    mpG.endFill();
                    mpG.beginFill(0x8BB4F5, 0.50);
                    mpG.drawRect(0, 0, mw, 1);
                    mpG.endFill();
                }
                mpG.lineStyle(1, 0x1A1A1E, 0.78);
                mpG.drawRect(-0.5, -0.5, barW + 1, ASTAT_BAR_H + 1);
                var mpLabel:String = (ent.mp >= 0) ? String(ent.mp) : "--";
                TextField(c.mpTxt).text = mpLabel;
                TextField(c.mpTxtShadow).text = mpLabel;
            }
        }

        // =====================================================================
        // KEEP WINDOW UI (Inventory / Bank / Quest NPC / Shop / Merge Shop)
        // Auto re-opens last active window across room/map changes and restores
        // exact scroll, search, filter, and tab state.
        // Zero-leak guarantee: no DisplayObject refs retained, max 1 snapshot,
        // max 1 shallow shopinfo ref (cleared immediately on close/off/dispose).
        // =====================================================================

        private function clearKeepWindowSnapshot():void {
            if (_kwSnapshot != null) {
                _kwSnapshot.shopInfo = null;
                _kwSnapshot.questIds = null;
                _kwSnapshot.bankSide = null;
                _kwSnapshot.invSide = null;
                _kwSnapshot = null;
            }
            if (_kwPendingRestore != null) {
                _kwPendingRestore.shopInfo = null;
                _kwPendingRestore.questIds = null;
                _kwPendingRestore.bankSide = null;
                _kwPendingRestore.invSide = null;
                _kwPendingRestore = null;
            }
            if (_kwPendingApply != null) {
                _kwPendingApply.shopInfo = null;
                _kwPendingApply.questIds = null;
                _kwPendingApply.bankSide = null;
                _kwPendingApply.invSide = null;
                _kwPendingApply = null;
            }
            _kwInvRestoreTabApplied = false;
        }

        private function cleanupKeepWindowHooks():void {
            if (_kwClickHookedDoc != null) {
                try {
                    _kwClickHookedDoc.removeEventListener(MouseEvent.CLICK, onKwPopupClickCapture, true);
                } catch (eC:*) {}
                _kwClickHookedDoc = null;
            }
            if (_kwQuestClickHookedDoc != null) {
                try {
                    _kwQuestClickHookedDoc.removeEventListener(MouseEvent.CLICK, onKwQuestClickCapture, true);
                } catch (eQ:*) {}
                _kwQuestClickHookedDoc = null;
            }
            if (_kwKeyHookedStage != null) {
                try {
                    _kwKeyHookedStage.removeEventListener(KeyboardEvent.KEY_DOWN, onKwStageKeyDown, true);
                } catch (eK:*) {}
                _kwKeyHookedStage = null;
            }
        }

        private function resetKeepWindowState(clearMapKey:Boolean):void {
            clearKeepWindowSnapshot();
            cleanupKeepWindowHooks();
            _kwManualCloseAt = -99999;
            _kwLastOpenSeenAt = -99999;
            _kwLastTransitionAt = -99999;
            _kwLastMapChangeAt = -99999;
            _kwRestoreAfterAt = 0;
            _kwWasTransitioning = false;
            _kwLastCapFrame = -999;
            _kwLastBankRoom = -1;
            if (clearMapKey) {
                _kwLastMapKey = "";
                _kwLastCellKey = "";
            }
        }

        private function syncKeepWindowHooks(hasOpenWindow:Boolean, questDoc:DisplayObjectContainer):void {
            if (!_optKeepWindowEnabled || !hasOpenWindow) {
                cleanupKeepWindowHooks();
                return;
            }
            if (_hookedPopup != _kwClickHookedDoc) {
                if (_kwClickHookedDoc != null) {
                    try { _kwClickHookedDoc.removeEventListener(MouseEvent.CLICK, onKwPopupClickCapture, true); } catch (e0:*) {}
                    _kwClickHookedDoc = null;
                }
                if (_hookedPopup != null) {
                    try {
                        _hookedPopup.addEventListener(MouseEvent.CLICK, onKwPopupClickCapture, true, 100, false);
                        _kwClickHookedDoc = _hookedPopup;
                    } catch (e1:*) {}
                }
            }
            if (questDoc != _kwQuestClickHookedDoc) {
                if (_kwQuestClickHookedDoc != null) {
                    try { _kwQuestClickHookedDoc.removeEventListener(MouseEvent.CLICK, onKwQuestClickCapture, true); } catch (e2:*) {}
                    _kwQuestClickHookedDoc = null;
                }
                if (questDoc != null) {
                    try {
                        questDoc.addEventListener(MouseEvent.CLICK, onKwQuestClickCapture, true, 100, false);
                        _kwQuestClickHookedDoc = questDoc;
                    } catch (e3:*) {}
                }
            }
            var stg:Stage = getActiveStage();
            if (stg != _kwKeyHookedStage) {
                if (_kwKeyHookedStage != null) {
                    try { _kwKeyHookedStage.removeEventListener(KeyboardEvent.KEY_DOWN, onKwStageKeyDown, true); } catch (e4:*) {}
                    _kwKeyHookedStage = null;
                }
                if (stg != null) {
                    try {
                        stg.addEventListener(KeyboardEvent.KEY_DOWN, onKwStageKeyDown, true, 100, false);
                        _kwKeyHookedStage = stg;
                    } catch (e5:*) {}
                }
            }
        }

        private function isCloseButtonTarget(tgt:DisplayObject, stopAt:DisplayObject):Boolean {
            var cur:DisplayObject = tgt;
            var depth:int = 0;
            while (cur != null && cur != stopAt && depth < 5) {
                var nm:String = (cur.name != null) ? cur.name.toLowerCase() : "";
                if (nm == "btnclose" || nm == "mcclose" || nm == "btnexit" || nm == "btnx" || nm == "x" || nm == "close" || nm.indexOf("btnclose") >= 0 || nm.indexOf("mcclose") >= 0) {
                    return true;
                }
                cur = cur.parent;
                depth++;
            }
            return false;
        }

        private function onKwPopupClickCapture(ev:MouseEvent):void {
            if (!_optKeepWindowEnabled) return;
            var tgt:DisplayObject = ev.target as DisplayObject;
            if (tgt == null) return;
            if (isCloseButtonTarget(tgt, _kwClickHookedDoc)) {
                _kwManualCloseAt = getTimer();
                clearKeepWindowSnapshot();
            }
        }

        private function onKwQuestClickCapture(ev:MouseEvent):void {
            if (!_optKeepWindowEnabled) return;
            var tgt:DisplayObject = ev.target as DisplayObject;
            if (tgt == null) return;
            if (isCloseButtonTarget(tgt, _kwQuestClickHookedDoc)) {
                _kwManualCloseAt = getTimer();
                clearKeepWindowSnapshot();
            }
        }

        private function onKwStageKeyDown(ev:KeyboardEvent):void {
            if (!_optKeepWindowEnabled || _kwSnapshot == null) return;
            var kc:uint = ev.keyCode;
            if (kc != 27 && kc != 73 && kc != 66) return;
            var stg:Stage = _kwKeyHookedStage;
            if (stg != null) {
                try {
                    var foc:Object = stg.focus;
                    if (foc is TextField && TextField(foc).type == TextFieldType.INPUT) return;
                } catch (eF:*) {}
            }
            var kind:String = String(_kwSnapshot.kind);
            if (kc == 27 || (kc == 73 && kind == "inv") || (kc == 66 && kind == "bank")) {
                _kwManualCloseAt = getTimer();
                clearKeepWindowSnapshot();
            }
        }

        private function readCurrentMapKey():String {
            try {
                if (_gameRoot == null || _gameRoot.world == null) return "";
                var w:Object = _gameRoot.world;
                var mp:String = ("strMapName" in w && w.strMapName != null) ? String(w.strMapName).toLowerCase() : "";
                var rm:int = ("curRoom" in w) ? int(w.curRoom) : -1;
                if (mp == "" && rm < 0) return "";
                if (mp == "house") {
                    if ("objHouseData" in w && w.objHouseData != null && "unm" in w.objHouseData && w.objHouseData.unm != null) {
                        var owner:String = String(w.objHouseData.unm).toLowerCase();
                        if (owner != "") return "house:" + owner;
                    }
                    return "house|" + String(rm);
                }
                return mp + "|" + String(rm);
            } catch (e:*) {}
            return "";
        }

        private function isWorldTransitioning():Boolean {
            try {
                if (_gameRoot == null || _gameRoot.world == null) return true;
                if ("mapLoadInProgress" in _gameRoot.world && Boolean(_gameRoot.world.mapLoadInProgress)) return true;
                if (_gameRoot is DisplayObjectContainer && "mcConnDetail" in _gameRoot && _gameRoot.mcConnDetail != null) {
                    var gr:DisplayObjectContainer = _gameRoot as DisplayObjectContainer;
                    var n:int = gr.numChildren;
                    if (n > 0 && gr.getChildAt(n - 1) === _gameRoot.mcConnDetail) return true;
                }
            } catch (e:*) {}
            return false;
        }

        private function readCurrentCellKey():String {
            try {
                if (_gameRoot == null || _gameRoot.world == null) return "";
                var w:Object = _gameRoot.world;
                return ("strFrame" in w && w.strFrame != null) ? String(w.strFrame).toLowerCase() : "";
            } catch (e:*) {}
            return "";
        }

        private function isAnotherBlockingPopupOpen():Boolean {
            if (_hookedPopup == null || !_hookedPopup.visible) return false;
            try {
                if (isDeathPopupActive(_hookedPopup)) return true;
                if (_hookedPopup is MovieClip) {
                    var lbl:String = MovieClip(_hookedPopup).currentLabel;
                    if (lbl != null) {
                        var low:String = lbl.toLowerCase();
                        if (low != "" && low != "none" && low != "close" && low != "closed" && low != "init" && low != "empty" && low != "off") {
                            return true;
                        }
                    }
                }
            } catch (e:*) {}
            return false;
        }

        private function findPopupFrameLabel(popupMc:MovieClip, candidates:Array):String {
            if (popupMc == null || candidates == null) return null;
            try {
                var labels:Array = popupMc.currentLabels;
                if (labels != null && labels.length > 0) {
                    for (var c:int = 0; c < candidates.length; c++) {
                        var want:String = String(candidates[c]).toLowerCase();
                        for (var i:int = 0; i < labels.length; i++) {
                            var fl:Object = labels[i];
                            if (fl != null && fl.name != null && String(fl.name).toLowerCase() == want) {
                                return String(fl.name);
                            }
                        }
                    }
                }
            } catch (e:*) {}
            return (candidates.length > 0) ? String(candidates[0]) : null;
        }

        private function setKwDebug(msg:String):void {
            if (_store != null) {
                try { _store["__grimKwDebug"] = msg; } catch (e:*) {}
            }
        }

        private function isPlayerAliveForKeepWindow():Boolean {
            try {
                if (_gameRoot == null || _gameRoot.world == null || _gameRoot.world.myAvatar == null) return false;
                var dl:Object = _gameRoot.world.myAvatar.dataLeaf;
                if (dl != null && "intState" in dl && int(dl.intState) == 0) return false;
                if (_hookedPopup != null && isDeathPopupActive(_hookedPopup)) return false;
                if (_gameRoot.ui != null && "visible" in _gameRoot.ui && !_gameRoot.ui.visible) return false;
                return true;
            } catch (e:*) {}
            return false;
        }

        private function captureBankSideSnapshot(side:Object):Object {
            if (side == null) return null;
            return {
                catIdx: int(side.catIdx),
                rarityFilter: int(side.rarityFilter),
                filterAC: Boolean(side.filterAC),
                filterGold: Boolean(side.filterGold),
                filterLegend: Boolean(side.filterLegend),
                filterFav: Boolean(side.filterFav),
                searchText: (side.searchText != null) ? String(side.searchText) : "",
                scrollY: Math.max(0, int(side.scrollY))
            };
        }

        private function captureNativeScrollY(root:DisplayObjectContainer):int {
            if (root == null) return 0;
            var stack:Array = [root];
            var depths:Array = [0];
            var visited:int = 0;
            var bestY:int = 0;
            while (stack.length > 0 && visited < 140) {
                var doc:DisplayObjectContainer = stack.pop() as DisplayObjectContainer;
                var d:int = int(depths.pop());
                if (doc == null || !doc.visible) continue;
                var nm:String = (doc.name != null) ? doc.name : "";
                if (nm.indexOf("__grim") == 0) continue;
                visited++;
                var sr:Rectangle = doc.scrollRect;
                if (sr != null && sr.height >= 100 && sr.y > bestY) {
                    bestY = int(sr.y);
                }
                if (d < 5) {
                    var n:int = doc.numChildren;
                    for (var i:int = n - 1; i >= 0; i--) {
                        var ch:DisplayObjectContainer = doc.getChildAt(i) as DisplayObjectContainer;
                        if (ch != null && ch.visible) {
                            stack.push(ch);
                            depths.push(d + 1);
                        }
                    }
                }
            }
            return bestY;
        }

        private function restoreNativeScrollY(root:DisplayObjectContainer, targetY:int):Boolean {
            if (root == null || targetY <= 0) return true;
            var stack:Array = [root];
            var depths:Array = [0];
            var visited:int = 0;
            while (stack.length > 0 && visited < 140) {
                var doc:DisplayObjectContainer = stack.pop() as DisplayObjectContainer;
                var d:int = int(depths.pop());
                if (doc == null || !doc.visible) continue;
                var nm:String = (doc.name != null) ? doc.name : "";
                if (nm.indexOf("__grim") == 0) continue;
                visited++;
                var sr:Rectangle = doc.scrollRect;
                if (sr != null && sr.height >= 100) {
                    var contentH:Number = 0;
                    try {
                        var cn:int = doc.numChildren;
                        for (var c:int = 0; c < cn; c++) {
                            var child:DisplayObject = doc.getChildAt(c);
                            if (child != null && child.visible) {
                                var bot:Number = child.y + child.height;
                                if (bot > contentH) contentH = bot;
                            }
                        }
                    } catch (eB:*) {}
                    if (contentH > sr.height + 4) {
                        var maxY:Number = contentH - sr.height;
                        var clampedY:Number = Math.max(0, Math.min(maxY, Number(targetY)));
                        doc.scrollRect = new Rectangle(sr.x, clampedY, sr.width, sr.height);
                        // Sync nearby AQW scrollbar thumb if present
                        syncSiblingNativeScrollBar(doc.parent, clampedY, maxY);
                        return true;
                    }
                }
                if (d < 5) {
                    var n:int = doc.numChildren;
                    for (var i:int = n - 1; i >= 0; i--) {
                        var ch:DisplayObjectContainer = doc.getChildAt(i) as DisplayObjectContainer;
                        if (ch != null && ch.visible) {
                            stack.push(ch);
                            depths.push(d + 1);
                        }
                    }
                }
            }
            return false;
        }

        private function syncSiblingNativeScrollBar(par:DisplayObjectContainer, scrollY:Number, maxY:Number):void {
            if (par == null || maxY <= 0) return;
            var ratio:Number = Math.max(0, Math.min(1, scrollY / maxY));
            var n:int = par.numChildren;
            for (var i:int = 0; i < n; i++) {
                var ch:DisplayObjectContainer = par.getChildAt(i) as DisplayObjectContainer;
                if (ch == null || !ch.visible) continue;
                var cls:String = getQualifiedClassName(ch);
                if (cls.indexOf("ScrollBar") >= 0 || (ch.name != null && ch.name.toLowerCase().indexOf("scr") >= 0)) {
                    try {
                        if ("h" in ch && "b" in ch && ch["h"] is DisplayObject && ch["b"] is DisplayObject) {
                            var hObj:DisplayObject = ch["h"] as DisplayObject;
                            var bObj:DisplayObject = ch["b"] as DisplayObject;
                            var trackSpan:Number = bObj.height - hObj.height;
                            if (trackSpan > 0) {
                                hObj.y = bObj.y + trackSpan * ratio;
                            }
                            return;
                        }
                    } catch (eSb:*) {}
                }
            }
        }

        private function captureInputSearchText(root:DisplayObjectContainer):String {
            if (root == null) return "";
            var stack:Array = [root];
            var depths:Array = [0];
            var visited:int = 0;
            while (stack.length > 0 && visited < 100) {
                var doc:DisplayObjectContainer = stack.pop() as DisplayObjectContainer;
                var d:int = int(depths.pop());
                if (doc == null || !doc.visible) continue;
                var nm:String = (doc.name != null) ? doc.name : "";
                if (nm.indexOf("__grim") == 0) continue;
                visited++;
                var n:int = doc.numChildren;
                for (var i:int = n - 1; i >= 0; i--) {
                    var ch:DisplayObject = doc.getChildAt(i);
                    if (ch == null || !ch.visible) continue;
                    if (ch is TextField && TextField(ch).type == TextFieldType.INPUT) {
                        var t:String = TextField(ch).text;
                        return (t != null) ? t : "";
                    }
                    if (d < 4 && ch is DisplayObjectContainer) {
                        stack.push(ch);
                        depths.push(d + 1);
                    }
                }
            }
            return "";
        }

        private function restoreInputSearchText(root:DisplayObjectContainer, txt:String):void {
            if (root == null || txt == null || txt == "") return;
            var stack:Array = [root];
            var depths:Array = [0];
            var visited:int = 0;
            while (stack.length > 0 && visited < 100) {
                var doc:DisplayObjectContainer = stack.pop() as DisplayObjectContainer;
                var d:int = int(depths.pop());
                if (doc == null || !doc.visible) continue;
                var nm:String = (doc.name != null) ? doc.name : "";
                if (nm.indexOf("__grim") == 0) continue;
                visited++;
                var n:int = doc.numChildren;
                for (var i:int = n - 1; i >= 0; i--) {
                    var ch:DisplayObject = doc.getChildAt(i);
                    if (ch == null || !ch.visible) continue;
                    if (ch is TextField && TextField(ch).type == TextFieldType.INPUT) {
                        var tf:TextField = ch as TextField;
                        if (tf.text != txt) {
                            tf.text = txt;
                            try { tf.dispatchEvent(new Event(Event.CHANGE, true, false)); } catch (eCh:*) {}
                        }
                        return;
                    }
                    if (d < 4 && ch is DisplayObjectContainer) {
                        stack.push(ch);
                        depths.push(d + 1);
                    }
                }
            }
        }

        private function shallowCloneShopInfo(si:Object):Object {
            if (si == null) return null;
            return {
                ShopID: ("ShopID" in si) ? si.ShopID : 0,
                sName: ("sName" in si) ? si.sName : "",
                bStaff: ("bStaff" in si) ? si.bStaff : 0,
                bHouse: ("bHouse" in si) ? si.bHouse : 0,
                bLimited: ("bLimited" in si) ? si.bLimited : 0,
                bUpg: ("bUpg" in si) ? si.bUpg : 0,
                sField: ("sField" in si) ? si.sField : "",
                iIndex: ("iIndex" in si) ? si.iIndex : -1,
                Location: ("Location" in si) ? si.Location : "",
                items: ("items" in si) ? si.items : null
            };
        }

        private function extractQuestIds(qDoc:DisplayObjectContainer):Array {
            if (qDoc == null) return null;
            var out:Array = [];
            try {
                var o:Object = qDoc as Object;
                if ("qIDs" in o && o["qIDs"] is Array) {
                    var arr:Array = o["qIDs"] as Array;
                    var lim:int = Math.min(30, arr.length);
                    for (var i:int = 0; i < lim; i++) {
                        var qid:int = int(arr[i]);
                        if (qid > 0) out.push(qid);
                    }
                    if (out.length > 0) return out;
                }
                if ("qData" in o && o["qData"] != null && "QuestID" in o["qData"]) {
                    var dq:int = int(o["qData"].QuestID);
                    if (dq > 0) {
                        out.push(dq);
                        return out;
                    }
                }
                if ("oQuest" in o && o["oQuest"] != null && "QuestID" in o["oQuest"]) {
                    var oq:int = int(o["oQuest"].QuestID);
                    if (oq > 0) {
                        out.push(oq);
                        return out;
                    }
                }
            } catch (e:*) {}
            return null;
        }

        private function captureOpenWindowSnapshot(now:int):Object {
            var snap:Object = null;
            // Priority order: Bank > Inv > Shop/Merge > Quest
            if (_bankFrameList.length > 0) {
                var bSt:Object = _bankFrameList[_bankFrameList.length - 1];
                var bFrm:DisplayObject = bSt.frame as DisplayObject;
                if (bFrm != null && bFrm.visible && bFrm.stage != null) {
                    var bothTxt:String = "";
                    try {
                        if (bSt.bothSearchTf != null) bothTxt = String(TextField(bSt.bothSearchTf).text);
                    } catch (eBt:*) {}
                    snap = {
                        kind: "bank",
                        multiMode: Boolean(bSt.multiMode),
                        bothSearchText: bothTxt,
                        bankSide: captureBankSideSnapshot(bSt.bankSide),
                        invSide: captureBankSideSnapshot(bSt.invSide),
                        capturedAt: now
                    };
                    return snap;
                }
            }
            if (_invFrameList.length > 0) {
                var invSt:Object = _invFrameList[_invFrameList.length - 1];
                var invFrm:MovieClip = invSt.frame as MovieClip;
                if (invFrm != null && invFrm.visible && invFrm.stage != null) {
                    var sTxt:String = "";
                    try {
                        if (invSt.tfSearch != null) sTxt = String(TextField(invSt.tfSearch).text);
                    } catch (eSt:*) {}
                    snap = {
                        kind: "inv",
                        topTab: int(invSt.lastVisibleTab),
                        activeSubIdx: int(invSt.activeSubIdx),
                        classFilterActive: Boolean(invSt.classFilterActive),
                        armorFromAll: Boolean(invSt.armorFromAll),
                        potionSubActive: Boolean(invSt.potionSubActive),
                        multiMode: Boolean(invSt.multiMode),
                        searchText: sTxt,
                        potionScrollY: Math.max(0, int(invSt.potionScrollY)),
                        nativeScrollY: captureNativeScrollY(invFrm),
                        capturedAt: now
                    };
                    return snap;
                }
            }
            if (_scanShopFrames.length > 0) {
                var sFrm:DisplayObjectContainer = _scanShopFrames[_scanShopFrames.length - 1] as DisplayObjectContainer;
                if (sFrm != null && sFrm.visible && sFrm.stage != null) {
                    var isMerge:Boolean = (getQualifiedClassName(sFrm) == "LPFFrameMergeListAQ");
                    var si:Object = (_gameRoot != null && _gameRoot.world != null) ? _gameRoot.world.shopinfo : null;
                    var shopId:int = (si != null && "ShopID" in si) ? int(si.ShopID) : 0;
                    if (shopId > 0) {
                        var prevInfo:Object = (_kwSnapshot != null && _kwSnapshot.kind == (isMerge ? "merge" : "shop") && int(_kwSnapshot.shopId) == shopId)
                            ? _kwSnapshot.shopInfo : null;
                        snap = {
                            kind: isMerge ? "merge" : "shop",
                            shopId: shopId,
                            shopInfo: (prevInfo != null) ? prevInfo : shallowCloneShopInfo(si),
                            sMode: (!isMerge && isShopFrameSellMode(sFrm)) ? "sell" : "buy",
                            searchText: captureInputSearchText(sFrm),
                            nativeScrollY: captureNativeScrollY(sFrm),
                            capturedAt: now
                        };
                        return snap;
                    }
                }
            }
            if (_questScanRoots.length > 0) {
                var qDoc:DisplayObjectContainer = _questScanRoots[_questScanRoots.length - 1] as DisplayObjectContainer;
                if (qDoc != null && qDoc.visible && qDoc.stage != null) {
                    var qIds:Array = extractQuestIds(qDoc);
                    if (qIds != null && qIds.length > 0) {
                        snap = {
                            kind: "quest",
                            questIds: qIds,
                            nativeScrollY: captureNativeScrollY(qDoc),
                            capturedAt: now
                        };
                        return snap;
                    }
                }
            }
            return null;
        }

        private function tickKeepWindowUI():void {
            if (_gameRoot == null) return;
            var questDoc:DisplayObjectContainer = (_questScanRoots.length > 0) ? (_questScanRoots[_questScanRoots.length - 1] as DisplayObjectContainer) : null;
            var hasOpen:Boolean = (_bankFrameList.length > 0 || _invFrameList.length > 0 || _scanShopFrames.length > 0 || questDoc != null);
            var hasState:Boolean = (_kwSnapshot != null || _kwPendingRestore != null || _kwPendingApply != null);

            // Zero-overhead idle fast path when nothing is open and nothing is tracked
            if (!hasOpen && !hasState) {
                if (_kwClickHookedDoc != null || _kwQuestClickHookedDoc != null || _kwKeyHookedStage != null) {
                    cleanupKeepWindowHooks();
                }
                var idleMap:String = readCurrentMapKey();
                if (idleMap != "") _kwLastMapKey = idleMap;
                var idleCell:String = readCurrentCellKey();
                if (idleCell != "") _kwLastCellKey = idleCell;
                return;
            }

            var now:int = getTimer();
            var transitioning:Boolean = isWorldTransitioning();
            var mapKey:String = readCurrentMapKey();
            var cellKey:String = readCurrentCellKey();

            if (_kwLastMapKey == "" && mapKey != "") _kwLastMapKey = mapKey;
            if (_kwLastCellKey == "" && cellKey != "") _kwLastCellKey = cellKey;

            var mapChanged:Boolean = (mapKey != "" && _kwLastMapKey != "" && mapKey != _kwLastMapKey);
            var isHouseMap:Boolean = (mapKey.indexOf("house:") == 0 || mapKey.indexOf("house|") == 0);
            var cellChanged:Boolean = (!mapChanged && !transitioning && cellKey != "" && _kwLastCellKey != "" && cellKey != _kwLastCellKey);

            // Rule: Map/Room change -> let AQW close windows normally as default (clear all Keep Window state!)
            // Exception: transient transitioning inside the SAME house map keeps snapshot (cleared immediately if mapKey changes!)
            if (mapChanged || (transitioning && !isHouseMap)) {
                if (mapChanged) _kwLastMapKey = mapKey;
                if (cellKey != "") _kwLastCellKey = cellKey;
                _kwWasTransitioning = transitioning;
                clearKeepWindowSnapshot();
                cleanupKeepWindowHooks();
                setKwDebug("mapClose");
                return;
            }
            if (transitioning && isHouseMap) {
                _kwLastTransitionAt = now;
                if (!_kwWasTransitioning && _kwSnapshot != null && (now - _kwManualCloseAt > 900)) {
                    _kwPendingRestore = _kwSnapshot;
                    _kwPendingRestore.confirmedTransition = true;
                    _kwPendingRestore.closedAt = now;
                    _kwPendingRestore.transitionAt = now;
                    _kwPendingRestore.seenNewLoc = false;
                    _kwSnapshot = null;
                }
                _kwWasTransitioning = true;
                return;
            } else if (_kwWasTransitioning && isHouseMap) {
                _kwRestoreAfterAt = now + 260;
            }
            _kwWasTransitioning = false;

            // Rule: Cell change inside the SAME map/room -> keep & auto re-open window!
            if (cellChanged) {
                _kwLastCellKey = cellKey;
                _kwLastMapChangeAt = now;
                _kwRestoreAfterAt = now + 200;
                if (_kwPendingRestore != null) {
                    _kwPendingRestore.confirmedTransition = true;
                    _kwPendingRestore.transitionAt = now;
                    _kwPendingRestore.seenNewLoc = true;
                } else if (_kwSnapshot != null && (now - _kwManualCloseAt > 900)) {
                    _kwPendingRestore = _kwSnapshot;
                    _kwPendingRestore.confirmedTransition = true;
                    _kwPendingRestore.closedAt = now;
                    _kwPendingRestore.transitionAt = now;
                    _kwPendingRestore.seenNewLoc = true;
                    _kwSnapshot = null;
                }
            }

            syncKeepWindowHooks(hasOpen, questDoc);

            // While pending apply is waiting on a reopened window, keep applying until settled or timed out
            if (_kwPendingApply != null) {
                if (now - int(_kwPendingApply.startedAt) > 3000 || int(_kwPendingApply.tries) > 30) {
                    _kwPendingApply.shopInfo = null;
                    _kwPendingApply = null;
                    _kwInvRestoreTabApplied = false;
                } else {
                    applyPendingKeepWindowRestore();
                }
            }

            // Throttle snapshot capture (walking scrollRect/search nodes) to every 15 frames (~0.5s) unless cell changed!
            if (hasOpen) {
                if (_kwPendingRestore != null) {
                    var prOpenAge:int = now - int(_kwPendingRestore.transitionAt);
                    var prSettledNewLoc:Boolean = Boolean(_kwPendingRestore.seenNewLoc) && (prOpenAge > 600);
                    if (prSettledNewLoc) {
                        _kwPendingRestore.shopInfo = null;
                        _kwPendingRestore = null;
                    } else {
                        return;
                    }
                }
                if (_kwPendingApply == null && (cellChanged || (_frameCounter - _kwLastCapFrame) >= 15)) {
                    _kwLastCapFrame = _frameCounter;
                    var liveSnap:Object = captureOpenWindowSnapshot(now);
                    if (liveSnap != null) {
                        if (_kwSnapshot != null && _kwSnapshot != liveSnap && _kwSnapshot.shopInfo != liveSnap.shopInfo) {
                            _kwSnapshot.shopInfo = null;
                        }
                        _kwSnapshot = liveSnap;
                        _kwLastOpenSeenAt = now;
                    }
                }
                return;
            }

            // No tracked window currently open
            if (_kwSnapshot != null && _kwPendingRestore == null) {
                if ((now - _kwManualCloseAt) <= 900) {
                    clearKeepWindowSnapshot();
                    return;
                }
                var likelyCellMove:Boolean = ((now - _kwLastMapChangeAt) <= 1200);
                _kwPendingRestore = _kwSnapshot;
                _kwPendingRestore.confirmedTransition = likelyCellMove;
                _kwPendingRestore.closedAt = now;
                _kwPendingRestore.transitionAt = likelyCellMove ? now : 0;
                _kwPendingRestore.seenNewLoc = false;
                _kwSnapshot = null;
            }

            if (_kwPendingRestore == null) return;

            var pr:Object = _kwPendingRestore;
            // If cell move was NOT confirmed within 1000ms of closing, user closed manually -> drop cache immediately!
            if (!Boolean(pr.confirmedTransition)) {
                if ((now - int(pr.closedAt)) > 1000) {
                    clearKeepWindowSnapshot();
                }
                return;
            }
            if ((now - int(pr.closedAt)) > 5000) {
                clearKeepWindowSnapshot();
                return;
            }
            if (now < _kwRestoreAfterAt || !isPlayerAliveForKeepWindow()) {
                return;
            }
            if (isAnotherBlockingPopupOpen()) {
                clearKeepWindowSnapshot();
                setKwDebug("blocked:" + String(MovieClip(_hookedPopup).currentLabel));
                return;
            }

            // Perform safe 1-shot reopen
            var opened:Boolean = reopenWindowFromSnapshot(pr);
            if (!opened) {
                setKwDebug("openFail:" + String(pr.kind));
                clearKeepWindowSnapshot();
                return;
            }
            setKwDebug("opened:" + String(pr.kind));
            _kwPendingApply = pr;
            _kwPendingApply.startedAt = now;
            _kwPendingApply.tries = 0;
            _kwInvRestoreTabApplied = false;
            _kwPendingRestore = null;
            _popupDirty = true;
            _uiDirty = true;
        }

        private function reopenWindowFromSnapshot(snap:Object):Boolean {
            if (snap == null || _gameRoot == null || _gameRoot.world == null) return false;
            var world:Object = _gameRoot.world;
            var ui:Object = _gameRoot.ui;
            var popupMc:MovieClip = (ui != null) ? (ui.mcPopup as MovieClip) : null;
            var kind:String = String(snap.kind);
            try {
                if (kind == "bank") {
                    if (_bankFrameList.length > 0) return false;
                    if ("toggleBank" in world && world.toggleBank is Function) {
                        world.toggleBank();
                        return true;
                    }
                    if (popupMc != null && "fOpen" in popupMc && popupMc.fOpen is Function) {
                        var bLbl:String = findPopupFrameLabel(popupMc, ["Bank"]);
                        if (bLbl != null) {
                            popupMc.fOpen(bLbl);
                            return true;
                        }
                    }
                    return false;
                }
                if (kind == "inv") {
                    if (_invFrameList.length > 0) return false;
                    if ("toggleInventory" in world && world.toggleInventory is Function) {
                        world.toggleInventory();
                        return true;
                    }
                    if ("toggleInventory" in _gameRoot && _gameRoot.toggleInventory is Function) {
                        _gameRoot.toggleInventory();
                        return true;
                    }
                    if (popupMc != null && "fOpen" in popupMc && popupMc.fOpen is Function) {
                        var iLbl:String = findPopupFrameLabel(popupMc, ["Inventory"]);
                        if (iLbl != null) {
                            popupMc.fOpen(iLbl);
                            return true;
                        }
                    }
                    return false;
                }
                if (kind == "shop" || kind == "merge") {
                    var shopId:int = int(snap.shopId);
                    if (shopId <= 0) return false;
                    if (world.shopinfo == null || int(world.shopinfo.ShopID) != shopId) {
                        if (snap.shopInfo != null) {
                            world.shopinfo = snap.shopInfo;
                        } else {
                            return false;
                        }
                    }
                    if (popupMc != null && "fOpen" in popupMc && popupMc.fOpen is Function) {
                        var sCandidates:Array = (kind == "merge") ? ["MergeShop", "Merge", "Shop"] : ["Shop"];
                        var sLbl:String = findPopupFrameLabel(popupMc, sCandidates);
                        if (sLbl != null) {
                            popupMc.fOpen(sLbl);
                            return true;
                        }
                    }
                    return false;
                }
                if (kind == "quest") {
                    var qIds:Array = snap.questIds as Array;
                    if (qIds == null || qIds.length == 0) return false;
                    var qt:Object = world.questTree;
                    if (qt == null) return false;
                    var cachedIds:Array = [];
                    for (var i:int = 0; i < qIds.length; i++) {
                        var id:int = int(qIds[i]);
                        if (id > 0 && qt[id] != null) cachedIds.push(id);
                    }
                    if (cachedIds.length == 0) return false;
                    if ("showQuests" in world && world.showQuests is Function) {
                        world.showQuests(cachedIds, "q");
                        return true;
                    }
                    return false;
                }
            } catch (e:*) {
                setKwDebug("err:" + kind + ":" + String(e));
            }
            return false;
        }

        private function applyBankSideSnapshot(side:Object, snapSide:Object):void {
            if (side == null || snapSide == null) return;
            side.catIdx = int(snapSide.catIdx);
            side.rarityFilter = int(snapSide.rarityFilter);
            side.filterAC = Boolean(snapSide.filterAC);
            side.filterGold = Boolean(snapSide.filterGold);
            side.filterLegend = Boolean(snapSide.filterLegend);
            side.filterFav = Boolean(snapSide.filterFav);
            var st:String = (snapSide.searchText != null) ? String(snapSide.searchText) : "";
            side.searchText = st;
            side.pendingSearchText = st;
            side.searchDebounceAt = 0;
            if (side.searchTf != null) TextField(side.searchTf).text = st;
            if (side.searchPh != null) (side.searchPh as TextField).visible = (st == "");
            if (side.searchClearBtn != null) (side.searchClearBtn as Sprite).visible = (st != "");
            side.scrollY = Math.max(0, int(snapSide.scrollY));
            side.dirty = true;
        }

        private function applyPendingKeepWindowRestore():void {
            var pa:Object = _kwPendingApply;
            if (pa == null) return;
            pa.tries = int(pa.tries) + 1;
            var kind:String = String(pa.kind);

            if (kind == "bank") {
                if (_bankFrameList.length == 0) return;
                var bSt:Object = _bankFrameList[_bankFrameList.length - 1];
                if (!bSt.built) return;
                bSt.multiMode = Boolean(pa.multiMode);
                var bt:String = (pa.bothSearchText != null) ? String(pa.bothSearchText) : "";
                if (bSt.bothSearchTf != null) TextField(bSt.bothSearchTf).text = bt;
                if (bSt.bothSearchPh != null) (bSt.bothSearchPh as TextField).visible = (bt == "");
                if (bSt.bothSearchClearBtn != null) (bSt.bothSearchClearBtn as Sprite).visible = (bt != "");
                applyBankSideSnapshot(bSt.bankSide, pa.bankSide);
                applyBankSideSnapshot(bSt.invSide, pa.invSide);
                bSt.centerDirty = true;
                var nowB:int = getTimer();
                updateBankSide(bSt, bSt.bankSide, nowB, true);
                updateBankSide(bSt, bSt.invSide, nowB, true);
                syncBankCenterControls(bSt);
                var bReady:Boolean = (bSt.bankSide.sourceItems.length > 0 || bSt.invSide.sourceItems.length > 0);
                if (bReady || int(pa.tries) >= 12) {
                    _kwPendingApply = null;
                }
                return;
            }

            if (kind == "inv") {
                if (_invFrameList.length == 0) return;
                var invSt:Object = _invFrameList[_invFrameList.length - 1];
                var invFrm:MovieClip = invSt.frame as MovieClip;
                if (invFrm == null) return;
                if (!_kwInvRestoreTabApplied) {
                    _kwInvRestoreTabApplied = true;
                    invSt.suppressHooks = true;
                    try {
                        var wantTab:int = int(pa.topTab);
                        if (wantTab == 2) wantTab = 0;
                        if (Boolean(pa.classFilterActive)) {
                            clickNativeTab(invSt, 2);
                            invSt.classFilterActive = true;
                            invSt.activeSubIdx = 0;
                        } else if (Boolean(pa.potionSubActive)) {
                            clickNativeTab(invSt, 0);
                            enterPotionTab(invSt);
                            invSt.multiMode = Boolean(pa.multiMode);
                            invSt.potionScrollY = Math.max(0, int(pa.potionScrollY));
                        } else if (wantTab > 0) {
                            clickNativeTab(invSt, wantTab);
                            invSt.lastVisibleTab = wantTab;
                        }
                        var invQ:String = (pa.searchText != null) ? String(pa.searchText) : "";
                        if (invQ != "" && invSt.tfSearch != null) {
                            TextField(invSt.tfSearch).text = invQ;
                            try { TextField(invSt.tfSearch).dispatchEvent(new Event(Event.CHANGE, true, false)); } catch (eIq:*) {}
                        }
                        collapseInvTopTabs(invSt);
                        updatePotionTabUi(invSt);
                    } finally {
                        invSt.suppressHooks = false;
                    }
                }
                if (Boolean(pa.potionSubActive)) {
                    invSt.potionScrollY = Math.max(0, int(pa.potionScrollY));
                    if (invSt.potionView != null && invSt.potionView.length > 0) {
                        _kwPendingApply = null;
                        _kwInvRestoreTabApplied = false;
                    }
                } else {
                    var iDone:Boolean = restoreNativeScrollY(invFrm, int(pa.nativeScrollY));
                    if (iDone || int(pa.nativeScrollY) <= 0 || int(pa.tries) >= 12) {
                        _kwPendingApply = null;
                        _kwInvRestoreTabApplied = false;
                    }
                }
                return;
            }

            if (kind == "shop" || kind == "merge") {
                if (_scanShopFrames.length == 0) return;
                var sFrm:DisplayObjectContainer = _scanShopFrames[_scanShopFrames.length - 1] as DisplayObjectContainer;
                if (sFrm == null) return;
                if (int(pa.tries) == 1 && pa.searchText != null && String(pa.searchText) != "") {
                    restoreInputSearchText(sFrm, String(pa.searchText));
                }
                var sDone:Boolean = restoreNativeScrollY(sFrm, int(pa.nativeScrollY));
                if (sDone || int(pa.nativeScrollY) <= 0 || int(pa.tries) >= 12) {
                    pa.shopInfo = null;
                    _kwPendingApply = null;
                }
                return;
            }

            if (kind == "quest") {
                if (_questScanRoots.length == 0) return;
                var qDoc:DisplayObjectContainer = _questScanRoots[_questScanRoots.length - 1] as DisplayObjectContainer;
                if (qDoc == null) return;
                var qDone:Boolean = restoreNativeScrollY(qDoc, int(pa.nativeScrollY));
                if (qDone || int(pa.nativeScrollY) <= 0 || int(pa.tries) >= 12) {
                    pa.questIds = null;
                    _kwPendingApply = null;
                }
            }
        }

    }
}