# GrimCodex .gbot Complete Specification (AI-Ready Reference)

Authoritative reference generated directly from `grim/Grimoire/Botting/`. Reading this document gives an AI everything required to generate 100% valid, runnable `.gbot` files for GrimCodex Ruffle / Grimoire.

- **Total Commands:** 153 (66 Action Commands + 87 Conditional Statement Commands)
- **Format:** JSON (`.gbot`) serialized with `Newtonsoft.Json` using:
  - `TypeNameHandling = TypeNameHandling.All`
  - `DefaultValueHandling = DefaultValueHandling.Ignore`
  - `NullValueHandling = NullValueHandling.Ignore`
  - `SerializationBinder = GrimoireSerializationBinder.Instance` (always emits assembly name `Grimoire`)

## 1. Critical Serialization Rules (MUST FOLLOW)

1. **Root object** MUST have `"$type": "Grimoire.Botting.Configuration, Grimoire"`.
2. **Every `List<T>`** MUST be wrapped with `$type` and `$values`:
   - `Commands`: `"$type": "System.Collections.Generic.List`1[[Grimoire.Botting.IBotCommand, Grimoire]], mscorlib"`
   - `Skills`: `"$type": "System.Collections.Generic.List`1[[Grimoire.Game.Data.Skill, Grimoire]], mscorlib"`
   - `Quests`: `"$type": "System.Collections.Generic.List`1[[Grimoire.Game.Data.Quest, Grimoire]], mscorlib"`
   - `Boosts`: `"$type": "System.Collections.Generic.List`1[[Grimoire.Game.Data.InventoryItem, Grimoire]], mscorlib"`
   - `Drops` / `NotifyUponDrop` / `Items`: `"$type": "System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib"`
3. **Every object inside `$values`** MUST include its exact `"$type": "<Namespace.ClassName>, Grimoire"`.
4. **Omit null or default properties** (`DefaultValueHandling.Ignore`). Enums are serialized as integers (e.g., `ItemType: 1` for `TempItems`).
5. **No trailing commas or comments** in `.gbot` files (strict JSON).

## 2. Execution Model & Control Flow

- Commands run sequentially from `Index = 0` to `Commands.Count - 1`, then automatically wrap back to `0`.
- **Statement Commands (IF logic):** Every `StatementCommand` returns a boolean. If **TRUE**, the immediately following command executes. If **FALSE**, the immediately following command is **skipped**.
  - To branch multiple commands, put a `CmdGotoLabel` right after a Statement.
- **Labels:** `CmdLabel` (`Name`) marks a target; `CmdGotoLabel` (`Label`) jumps to it.
- **Disabled Commands:** `CmdBlank3` with `"DisabledCommandJson": "{...}"` stores a temporarily disabled command (`IsDisabledCommand` is read-only computed).
- **Variables & Math (`Bot.ResolveVars`):**
  - `{PLAYERNAME}` expands to current player username.
  - `[varName]` expands from `Tempvariable` (strings) or `Tempvalues` (ints), up to 5 nested levels.
  - Pure math strings (matching `^[0-9+\-*\/%.()\s]+$`) are evaluated automatically via `DataTable.Compute` (e.g., `"[count]+1"`).
- **Packet Placeholders (`CmdPacket` / `CmdPacketDelay`):**
  - `{ROOM_ID}` expands to `World.RoomId`, `{ROOM_NUMBER}` to `World.RoomNumber`, `{GETMAP}` to `Player.Map`.
  - `PLAYERNAME` (or `{PLAYERNAME}`) expands to `Player.Username`.
  - `1e<digits>` (e.g. `1e99`) randomizes to `1001`-`99999`; repeated `--` collapses to `-`.
- **Assembly Name:** Always emit `, Grimoire` in `$type` (canonical). `GrimoireSerializationBinder` maps `, Grimoire` <-> `, GrimCodex Ruffle` automatically.

## 3. Root Configuration Schema

| Property | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `Commands` | `List<IBotCommand>` | `[]` | Sequential list of bot commands executed in a loop (wraps back to index 0 after the end). |
| `Skills` | `List<Skill>` | `[]` | Skill rotation used during combat (Attack/Kill/Hunt commands). |
| `Quests` | `List<Quest>` | `[]` | Auto-quest list accepted/turned in by the background quest loop. |
| `Author` | `string` | `null` | Bot author display name. |
| `Description` | `string` | `null` | Bot description shown in Bot Manager. |
| `Boosts` | `List<InventoryItem>` | `[]` | Boosts automatically consumed every 10s when not active. |
| `Drops` | `List<string>` | `[]` | Drop whitelist (item names or numeric IDs). |
| `NotifyUponDrop` | `List<string>` | `[]` | Item names that trigger a notification when dropped. |
| `Items` | `List<string>` | `[]` | Saved item list metadata. |
| `Server` | `Server` | `null` | Target server object used by AutoRelogin (sName, sIP, iPort). |
| `SkillDelay` | `int` | `150` | Delay between skill casts in milliseconds. |
| `BotDelay` | `int` | `0` | Delay between commands in milliseconds. |
| `optionDelay` | `int` | `500` | Polling interval (ms) for background option checks. |
| `WalkSpeed` | `int` | `0` | Custom player walk speed (0 = default game speed). |
| `RestHp` | `int` | `0` | HP% threshold to trigger auto-rest when RestIfHp=true. |
| `RestMp` | `int` | `0` | MP% threshold to trigger auto-rest when RestIfMp=true. |
| `RelogDelay` | `int` | `0` | Wait time (ms) before reconnecting when disconnected. |
| `EnablePickup` | `bool` | `false` | Pick up items listed in Drops. |
| `EnablePickupAll` | `bool` | `false` | Pick up every dropped item regardless of Drops list. |
| `EnablePickupAcTagged` | `bool` | `false` | Automatically pick up AC-tagged drops. |
| `EnableRejection` | `bool` | `false` | Automatically reject drops not whitelisted. |
| `ExitCombatBeforeRest` | `bool` | `false` | Refresh cell and wait 2s before resting. |
| `ExitCombatBeforeQuest` | `bool` | `false` | Exit combat before completing quests. |
| `RestIfHp` | `bool` | `false` | Enable auto-rest when HP <= RestHp%. |
| `RestIfMp` | `bool` | `false` | Enable auto-rest when MP <= RestMp%. |
| `AutoRelogin` | `bool` | `false` | Automatically relogin to Server on disconnect. |
| `RelogRetryUponFailure` | `bool` | `false` | Keep retrying relogin if a login attempt fails. |
| `RelogUponItemBuyFailure` | `string` | `null` | Behavior/flag when item buy fails. |
| `WaitForAllSkills` | `bool` | `false` | Wait for all skills in rotation to come off cooldown. |
| `WaitForSkill` | `bool` | `false` | Wait for the next skill cooldown before casting. |
| `SkipDelayIndexIf` | `bool` | `false` | Skip BotDelay after StatementCommand (IF) lines. |
| `InfiniteAttackRange` | `bool` | `false` | Allow attacking monsters from anywhere in the cell. |
| `ProvokeMonsters` | `bool` | `false` | Continuously provoke monsters in the current cell. |
| `respawnProvoke` | `bool` | `false` | Re-provoke monsters on respawn. |
| `EnemyMagnet` | `bool` | `false` | Pull monsters closer to player position. |
| `UseSkillZeroAutomatically` | `bool` | `false` | Automatically weave skill 0 (auto-attack). |
| `LagKiller` | `bool` | `false` | Hide game rendering/graphics to reduce CPU/RAM usage. |
| `keepLagKiller` | `bool` | `false` | Keep LagKiller enabled after bot stops. |
| `HidePlayers` | `bool` | `false` | Hide other players in the room. |
| `SkipCutscenes` | `bool` | `false` | Automatically skip cutscenes. |
| `DisableAnimations` | `bool` | `false` | Disable combat/skill animations. |
| `RestartUponDeath` | `bool` | `false` | Restart bot from index 0 if player dies. |
| `RestartOnAFK` | `bool` | `false` | Restart bot if player goes AFK. |
| `AFK` | `bool` | `false` | Enable AFK handling. |
| `AntiCounter` | `bool` | `false` | Pause attacks during enemy counter-attack phases. |
| `SkipAttack` | `bool` | `false` | Skip auto-attacking in specific loops. |
| `Packet` | `bool` | `false` | Enable packet mode flag. |
| `BankOnStop` | `bool` | `false` | Bank non-equipped items when stopping. |
| `FollowCheck` | `bool` | `false` | Enable follow-player check. |
| `FollowName` | `string` | `null` | Target player name for FollowCheck. |
| `AutoZone` | `string` | `null` | Zone identifier for automatic zone handler. |

## 4. Nested Data Objects

### Skill (`Grimoire.Game.Data.Skill, Grimoire`)
| Property | Type | Description |
| :--- | :--- | :--- |
| `Text` | `string` | Display label (e.g., `"Atramentous Shade"`) |
| `Index` | `string` | Skill slot index `"0"`-`"4"` (`"0"` = auto-attack) |
| `Type` | `int` | `0` Normal, `1` Safe, `2` Label |
| `SType` | `int` | `0` LowerThan (`<=`), `1` GreaterThan (`>=`), `2` Equals (`==`) |
| `IsSafeMp` | `bool` | `true` checks MP%, `false` checks HP% |
| `SafeValue` | `int` | Threshold percentage (0-100) |
| `waitCd` | `bool` | Wait for cooldown before casting |
| `aura` | `string` | Self-aura condition using `>=`, `<=`, `=`, or `!=` (e.g., `"Void Aura>=5"`) |

### Quest (`Grimoire.Game.Data.Quest, Grimoire`)
| Property | Type | Description |
| :--- | :--- | :--- |
| `QuestID` | `int` | Numeric AQW Quest ID (note JSON key is `QuestID`, NOT `Id`!) |
| `ItemId` | `string` | Optional selectable reward Item ID. Set `"-1"` for auto-select unowned reward. |
| `CompleteInBlank` | `bool` | Jump to a blank cell before turning in |
| `SafeRelogin` | `bool` | Turn in max available quantity safely |
| `Text` | `string` | Display label |

### InventoryItem (`Grimoire.Game.Data.InventoryItem, Grimoire`) - used in Boosts
| JSON Property | Type | Description |
| :--- | :--- | :--- |
| `ItemID` | `int` | Numeric AQW Item ID (NOT `Id`!) |
| `sName` | `string` | Exact item name (NOT `Name`!) |
| `iQty` | `int` | Quantity (optional) |
| `iEnh` | `int` | Enhancement ID (optional; see `forgeID`) |
| `CharItemId` | `int` | Character item instance ID (optional) |

### Server (`Grimoire.Game.Data.Server, Grimoire`)
Properties: `sName` (string), `sIP` (string), `iPort` (int).

## 4b. Special Engine Features (All .gbot Capabilities)

- **Multi-Skill-Set Rotation (`CmdSkillSet`):** Add a `Skill` with `Type: 2` (Label) and `Text: "BOSS"` in `Skills`, followed by its skills. Call `CmdSkillSet` with `Name: "BOSS"` (case-insensitive).
- **Built-in `AutoZone` / `CmdSpecialHandler` Zones:** `"Auto Zone - Ultradage"`, `"Auto Zone - Dark Carnax"`, `"Auto Zone - Astral Empyrean"`, `"Auto Zone - Astral Empyrean P1"`, `"Auto Zone - Astral Empyrean P2"`, `"Auto Zone - Queen Iona"`, `"Auto Zone - Colossal Vordred"`.
- **`CmdToggleProvoke.Type`:** `0` = Off, `1` = On, any other int = Toggle.
- **`CmdTauntcycle`:** `type` `0` Start / `1` Stop. `order <= 0` picks turn dynamically from `World.PlayersInMap`; `>= 1` is fixed 1-based slot.
- **`CmdSpecialAnims` / `CmdDelayedAnims`:** `Value1` takes comma-separated warning substrings. Optional `Value2` skill index casts immediately without skipping the next command.
- **`CmdKillFor` Quest Mode:** Valid integer string in `QuestId` auto-accepts the quest before killing.

## 5. Enums (Serialize as Integer)

- **`ItemType`** (`Grimoire.Botting.Commands.ItemType`): 0 = Items (permanent inventory), 1 = TempItems (temporary quest drop)
- **`EquipType`** (`Grimoire.Botting.EquipType`): 0 = None, 1 = Helm, 2 = Cape, 3 = Armor, 4 = Class, 5 = Pet, 6 = Weapon, 7 = Offhand, 8 = Ground
- **`Skill.SkillType`** (`Grimoire.Game.Data.Skill+SkillType`): 0 = Normal, 1 = Safe (triggers only when HP/MP meets SafeValue condition), 2 = Label (visual label row)
- **`Skill.SafeType`** (`Grimoire.Game.Data.Skill+SafeType`): 0 = LowerThan (<=), 1 = GreaterThan (>=), 2 = Equals (==)
- **`CmdWhitelist.State`** (`Grimoire.Botting.Commands.Item.CmdWhitelist+State`): 0 = On, 1 = Off, 2 = Toggle, 3 = Add, 4 = Remove
- **`CmdBackgroundPacket.Action`** (`Grimoire.Botting.Commands.Misc.CmdBackgroundPacket+Action`): 0 = ADD, 1 = STOP
- **`CmdIndex.IndexCommand`** (`Grimoire.Botting.Commands.Misc.CmdIndex+IndexCommand`): 0 = Up, 1 = Down, 2 = Goto
- **`CmdInt.Types`** (`Grimoire.Botting.Commands.Misc.CmdInt+Types`): 0 = Set, 1 = Upper (+Value), 2 = Lower (-Value)
- **`CmdPacketSpammer.CommandType`** (`Grimoire.Botting.Commands.Misc.CmdPacketSpammer+CommandType`): 0 = Add, 1 = Remove, 2 = Start, 3 = Stop, 4 = Clear, 5 = Restart, 6 = SetDelay
- **`CmdSpecialHandler.SpecialMode`** (`Grimoire.Botting.Commands.Misc.CmdSpecialHandler+SpecialMode`): 0 = Start, 1 = Stop, 2 = Switch
- **`CmdTauntcycle.option`** (`Grimoire.Botting.Commands.Misc.CmdTauntcycle+option`): 0 = Start, 1 = Stop

## 6. Action Commands (66)

### Category: Combat (10)

#### `CmdAttack`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdAttack, Grimoire`
- **Behavior:** Attacks target monster once (optionally using skill if UseSkill is true). Supports variables in Monster.
- **Properties:** `Monster` (`string`), `UseSkill` (`bool` = false)

#### `CmdCancelTarget`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdCancelTarget, Grimoire`
- **Behavior:** Cancels current target. Set LeaveCombat=true to exit combat cleanly.
- **Properties:** `LeaveCombat` (`bool`)

#### `CmdFollow`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdFollow, Grimoire`
- **Behavior:** Follows PlayerName across maps/cells and attacks monsters. MaxGotoTry limits retries; WaitForever keeps trying.
- **Properties:** `PlayerName` (`string`), `KillPriority` (`string` = ""), `MaxGotoTry` (`int` = 5), `WaitForever` (`bool` = false), `AntiCounter` (`bool` = false)

#### `CmdKill`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdKill, Grimoire`
- **Behavior:** Kills Monster (use '*' for any monster in cell). KillPriority is comma-separated priority names.
- **Properties:** `Monster` (`string`), `KillPriority` (`string` = ""), `AntiCounter` (`bool` = false)

#### `CmdKillFor`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdKillFor, Grimoire`
- **Behavior:** Repeatedly kills Monster until ItemName reaches Quantity. ItemType: 0=Items, 1=TempItems. Optional QuestId auto-accepts the quest.
- **Properties:** `Monster` (`string`), `ItemName` (`string`), `ItemType` (`ItemType`), `Quantity` (`string`), `KillPriority` (`string` = ""), `AntiCounter` (`bool` = false), `QuestId` (`string`), `DelayAfterKill` (`int` = 500)

#### `CmdQuestHunt`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdQuestHunt, Grimoire`
- **Behavior:** Auto-joins Map, hunts Monster for comma-separated ItemName/Quantity (optional Quest ID QID). Supports maxcell cycling and BlankFirst.
- **Properties:** `Map` (`string`), `Cell` (`string`), `Pad` (`string`), `Monster` (`string`), `ItemName` (`string`), `Quantity` (`string`), `QID` (`int` = 0), `maxcell` (`int` = 10), `BlankFirst` (`bool` = false)

#### `CmdRest`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdRest, Grimoire`
- **Behavior:** Rests player. Set Full=true to wait until HP/MP are 100%.
- **Properties:** `Full` (`bool`)

#### `CmdShortHunt`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdShortHunt, Grimoire`
- **Behavior:** All-in-one: skips if already collected; joins Map (supports -a private room), moves to Cell/Pad, kills Monster until ItemName/Quantity. ItemType: 0=Items, 1=TempItems.
- **Properties:** `Map` (`string`), `Cell` (`string`), `Pad` (`string`), `Monster` (`string`), `ItemName` (`string`), `ItemType` (`ItemType` = 0), `Quantity` (`string`), `KillPriority` (`string` = ""), `AntiCounter` (`bool` = false), `QuestId` (`string`), `DelayAfterKill` (`int` = 50), `BlankFirst` (`bool`)

#### `CmdSkillSet`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdSkillSet, Grimoire`
- **Behavior:** Switches active skill preset by Name.
- **Properties:** `Name` (`string`)

#### `CmdUseSkill`
- `$type`: `Grimoire.Botting.Commands.Combat.CmdUseSkill, Grimoire`
- **Behavior:** Casts skill at Index ('0'-'4') on Monster. Wait=true waits for cooldown; Force=true bypasses checks.
- **Properties:** `Monster` (`string` = "*"), `Index` (`string`), `Wait` (`bool`), `Force` (`bool`)

### Category: Item (13)

#### `CmdBankSwap`
- `$type`: `Grimoire.Botting.Commands.Item.CmdBankSwap, Grimoire`
- **Behavior:** Swaps BankItemName (from bank) with InventoryItemName (in inventory).
- **Properties:** `BankItemName` (`string`), `InventoryItemName` (`string`)

#### `CmdBankTransfer`
- `$type`: `Grimoire.Botting.Commands.Item.CmdBankTransfer, Grimoire`
- **Behavior:** Moves ItemName between inventory and bank. TransferFromBank=true pulls from bank to inventory.
- **Properties:** `TransferFromBank` (`bool`), `ItemName` (`string`)

#### `CmdBuy`
- `$type`: `Grimoire.Botting.Commands.Item.CmdBuy, Grimoire`
- **Behavior:** Buys item from ShopId. Set ByID=true to buy by ItemId/ShopItemId; SafeRelogin=true relogs if needed.
- **Properties:** `ShopId` (`int`), `ItemName` (`string`), `ItemId` (`int`), `ShopItemId` (`int`), `Qty` (`int` = 1), `ByID` (`bool` = false), `SafeRelogin` (`bool`)

#### `CmdBuyBack`
- `$type`: `Grimoire.Botting.Commands.Item.CmdBuyBack, Grimoire`
- **Behavior:** Attempts to buy back AC-tagged ItemName from AQW BuyBack page up to PageNumberCap.
- **Properties:** `ItemName` (`string`), `PageNumberCap` (`int`)

#### `CmdBuyFast`
- `$type`: `Grimoire.Botting.Commands.Item.CmdBuyFast, Grimoire`
- **Behavior:** Fast-buys ItemName (Qty) from currently loaded shop.
- **Properties:** `ItemName` (`string`), `Qty` (`int` = 1)

#### `CmdEquip`
- `$type`: `Grimoire.Botting.Commands.Item.CmdEquip, Grimoire`
- **Behavior:** Equips ItemName. Set Safe=true to exit combat / check ownership before equipping.
- **Properties:** `ItemName` (`string`), `Safe` (`bool`)

#### `CmdEquipSet`
- `$type`: `Grimoire.Botting.Commands.Item.CmdEquipSet, Grimoire`
- **Behavior:** Equips a saved equipment set by ItemName.
- **Properties:** `ItemName` (`string`)

#### `CmdGetDrop`
- `$type`: `Grimoire.Botting.Commands.Item.CmdGetDrop, Grimoire`
- **Behavior:** Picks up dropped item by ItemName (or '*' / ID).
- **Properties:** `ItemName` (`string`)

#### `CmdLoad`
- `$type`: `Grimoire.Botting.Commands.Item.CmdLoad, Grimoire`
- **Behavior:** Loads shop with ShopId.
- **Properties:** `ShopId` (`int`)

#### `CmdLoadTravel`
- `$type`: `Grimoire.Botting.Commands.Item.CmdLoadTravel, Grimoire`
- **Behavior:** Loads shop with ShopId while moving/traveling (useful for non-combat shop triggers).
- **Properties:** `ShopId` (`int`)

#### `CmdMapItem`
- `$type`: `Grimoire.Botting.Commands.Item.CmdMapItem, Grimoire`
- **Behavior:** Picks up a map item (quest ground pickup) by numeric ItemId.
- **Properties:** `ItemId` (`int`)

#### `CmdSell`
- `$type`: `Grimoire.Botting.Commands.Item.CmdSell, Grimoire`
- **Behavior:** Sells ItemName with quantity Qty (string, supports variables).
- **Properties:** `ItemName` (`string`), `Qty` (`string` = "1")

#### `CmdWhitelist`
- `$type`: `Grimoire.Botting.Commands.Item.CmdWhitelist, Grimoire`
- **Behavior:** Modifies drop whitelist at runtime. state: 0=On, 1=Off, 2=Toggle, 3=Add, 4=Remove.
- **Properties:** `ItemName` (`string`), `state` (`State`)

### Category: Map (7)

#### `CmdJoin`
- `$type`: `Grimoire.Botting.Commands.Map.CmdJoin, Grimoire`
- **Behavior:** Joins AQW Map (e.g., 'battleon-1e99' or 'tercessuinotlim-a'), then jumps to Cell/Pad. MapSwf optional for custom SWFs.
- **Properties:** `Map` (`string`), `Cell` (`string`), `Pad` (`string`), `Try` (`int` = 1), `MapSwf` (`string` = "")

#### `CmdMoveToCell`
- `$type`: `Grimoire.Botting.Commands.Map.CmdMoveToCell, Grimoire`
- **Behavior:** Moves instantly to Cell and Pad in current map.
- **Properties:** `Cell` (`string`), `Pad` (`string`)

#### `CmdMoveToCell2`
- `$type`: `Grimoire.Botting.Commands.Map.CmdMoveToCell2, Grimoire`
- **Behavior:** Smart cell move targeting monster or cycling up to maxcell cells.
- **Properties:** `Cell` (`string`), `Pad` (`string`), `target` (`string` = "*"), `stop` (`bool` = false), `maxcell` (`int` = 5)

#### `CmdSetSpawn`
- `$type`: `Grimoire.Botting.Commands.Map.CmdSetSpawn, Grimoire`
- **Behavior:** Sets current cell/pad as respawn point.
- **Properties:** *(none)*

#### `CmdTravel`
- `$type`: `Grimoire.Botting.Commands.Map.CmdTravel, Grimoire`
- **Behavior:** Fast-travels to Map, Cell, Pad.
- **Properties:** `Map` (`string`), `Cell` (`string`), `Pad` (`string`)

#### `CmdWalk`
- `$type`: `Grimoire.Botting.Commands.Map.CmdWalk, Grimoire`
- **Behavior:** Walks player to X, Y coordinates (Wait ms). Type='Random' or coordinate mode.
- **Properties:** `X` (`string`), `Y` (`string`), `Wait` (`int` = 5000), `Type` (`string`)

#### `CmdYulgar`
- `$type`: `Grimoire.Botting.Commands.Map.CmdYulgar, Grimoire`
- **Behavior:** Quickly joins Yulgar's Inn.
- **Properties:** *(none)*

### Category: Misc (32)

#### `CmdBackgroundPacket`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBackgroundPacket, Grimoire`
- **Behavior:** Starts/stops a repeating background packet task. ActionW: 0=ADD, 1=STOP.
- **Properties:** `ActionW` (`Action`), `Label` (`string`), `Packet` (`string`), `Delay` (`int` = 500)

#### `CmdBankList`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBankList, Grimoire`
- **Behavior:** Loads/refreshes bank item list from server.
- **Properties:** *(none)*

#### `CmdBeep`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBeep, Grimoire`
- **Behavior:** Plays system beep Times times.
- **Properties:** `Times` (`int` = 10)

#### `CmdBlank`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBlank, Grimoire`
- **Behavior:** Empty visual spacer command (no-op).
- **Properties:** *(none)*

#### `CmdBlank2`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBlank2, Grimoire`
- **Behavior:** Text comment / divider line in command list (no-op).
- **Properties:** `Text` (`string`)

#### `CmdBlank3`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBlank3, Grimoire`
- **Behavior:** Styled comment/divider OR disabled command wrapper (stores serialized command JSON in DisabledCommandJson; IsDisabledCommand is read-only computed).
- **Properties:** `Text` (`string`), `Alpha` (`int`), `R` (`int`), `G` (`int`), `B` (`int`), `AlignLeft` (`bool`), `DisabledCommandJson` (`string`), `IsDisabledCommand` (`bool (read-only)`)

#### `CmdBotDelay`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdBotDelay, Grimoire`
- **Behavior:** Changes Configuration.BotDelay at runtime (ms).
- **Properties:** `Delay` (`int`)

#### `CmdChange`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdChange, Grimoire`
- **Behavior:** Changes displayed player name (Guild=false) or guild name (Guild=true) client-side.
- **Properties:** `Guild` (`bool`), `Text` (`string`)

#### `CmdClearTemp`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdClearTemp, Grimoire`
- **Behavior:** Clears temporary runtime variables (Tempvalues / Tempvariable).
- **Properties:** *(none)*

#### `CmdClientMessage`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdClientMessage, Grimoire`
- **Behavior:** Prints custom chat message in client UI.
- **Properties:** `Messages` (`string`), `IsWarning` (`bool` = false), `MsgType` (`string` = "server"), `SenderName` (`string` = "SERVER"), `HexColor` (`string`)

#### `CmdDelay`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdDelay, Grimoire`
- **Behavior:** Waits Delay milliseconds before executing next command.
- **Properties:** `Delay` (`int`)

#### `CmdGotoLabel`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdGotoLabel, Grimoire`
- **Behavior:** Jumps execution index to the matching CmdLabel with Name == Label.
- **Properties:** `Label` (`string`)

#### `CmdGotoPlayer`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdGotoPlayer, Grimoire`
- **Behavior:** Executes /goto PlayerName.
- **Properties:** `PlayerName` (`string`)

#### `CmdIndex`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdIndex, Grimoire`
- **Behavior:** Modifies bot command index directly. Type: 0=Up, 1=Down, 2=Goto.
- **Properties:** `Type` (`IndexCommand`), `Index` (`int`), `IndexString` (`string` = "")

#### `CmdInt`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdInt, Grimoire`
- **Behavior:** Modifies integer variable in Tempvalues. type: 0=Set, 1=Upper (+Value), 2=Lower (-Value).
- **Properties:** `type` (`Types`), `Int` (`string`), `Value` (`int`)

#### `CmdInt2`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdInt2, Grimoire`
- **Behavior:** Sets string/expression variable in Tempvariable (supports [var] interpolation and math).
- **Properties:** `IntKey` (`string`), `Value` (`string`)

#### `CmdLabel`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdLabel, Grimoire`
- **Behavior:** Jump target marker used by CmdGotoLabel.
- **Properties:** `Name` (`string`)

#### `CmdLoadBot`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdLoadBot, Grimoire`
- **Behavior:** Loads and starts another .gbot file (BotFileName / BotFilePath). Can pass drop list & skill preset.
- **Properties:** `BotFileName` (`string`), `BotFilePath` (`string`), `PassDropList` (`bool` = true), `PassSkillPreset` (`bool` = false)

#### `CmdLog`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdLog, Grimoire`
- **Behavior:** Writes Text to bot log (Debug / ModMessage options).
- **Properties:** `Text` (`string`), `Debug` (`bool` = false), `ModMessage` (`bool` = false)

#### `CmdLogout`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdLogout, Grimoire`
- **Behavior:** Logs out current character.
- **Properties:** *(none)*

#### `CmdPacket`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdPacket, Grimoire`
- **Behavior:** Sends raw XT/server (or client) Packet SpamTimes times with Delay ms.
- **Properties:** `Packet` (`string`), `SpamTimes` (`int` = 1), `Delay` (`int` = 1000), `ForClient` (`bool` = false), `Client` (`bool` = false)

#### `CmdPacketDelay`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdPacketDelay, Grimoire`
- **Behavior:** Sends raw Packet after Delay ms (Client=true sends to client instead of server).
- **Properties:** `Packet` (`string`), `Client` (`bool` = false), `Delay` (`int`)

#### `CmdPacketSpammer`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdPacketSpammer, Grimoire`
- **Behavior:** Controls built-in PacketSpammer (0=Add, 1=Remove, 2=Start, 3=Stop, 4=Clear, 5=Restart, 6=SetDelay).
- **Properties:** `Packet` (`string`), `Spammer` (`PacketSpammer`), `type` (`CommandType`), `Delay` (`int`)

#### `CmdPing`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdPing, Grimoire`
- **Behavior:** Plays Count beeps and optionally shows a MessageBox (PopMsg=true).
- **Properties:** `PopMsg` (`bool` = false), `Count` (`int` = 10)

#### `CmdProvoke`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdProvoke, Grimoire`
- **Behavior:** Sets Configuration.ProvokeMonsters = Set.
- **Properties:** `Set` (`bool`)

#### `CmdRestart`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdRestart, Grimoire`
- **Behavior:** Restarts the bot from index 0.
- **Properties:** *(none)*

#### `CmdReturn`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdReturn, Grimoire`
- **Behavior:** Returns to previously stored return index/position.
- **Properties:** *(none)*

#### `CmdSetFPS`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdSetFPS, Grimoire`
- **Behavior:** Sets Flash/Ruffle target FPS.
- **Properties:** `FPS` (`int`)

#### `CmdSpecialHandler`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdSpecialHandler, Grimoire`
- **Behavior:** Starts/stops/switches built-in boss handler (0=Start, 1=Stop, 2=Switch). Zones: 'Auto Zone - Ultradage', 'Auto Zone - Dark Carnax', 'Auto Zone - Astral Empyrean' (and P1/P2), 'Auto Zone - Queen Iona', 'Auto Zone - Colossal Vordred'.
- **Properties:** `Zone` (`string`), `Mode` (`SpecialMode`)

#### `CmdStop`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdStop, Grimoire`
- **Behavior:** Stops bot execution. KeepLagkiller=true preserves lag killer state.
- **Properties:** `KeepLagkiller` (`bool` = false)

#### `CmdTauntcycle`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdTauntcycle, Grimoire`
- **Behavior:** Starts/stops automated Loop Taunt cycle (type: 0=Start, 1=Stop). order <= 0 picks turn dynamically from World.PlayersInMap; >= 1 is fixed 1-based slot.
- **Properties:** `type` (`option`), `cycle` (`int` = 2), `target` (`string` = "*"), `second` (`int` = 14), `order` (`int` = -1)

#### `CmdToggleProvoke`
- `$type`: `Grimoire.Botting.Commands.Misc.CmdToggleProvoke, Grimoire`
- **Behavior:** Sets provoke mode: Type 0=Off, 1=On, any other integer=Toggle.
- **Properties:** `Type` (`int`)

### Category: Quest (4)

#### `CmdAcceptQuest`
- `$type`: `Grimoire.Botting.Commands.Quest.CmdAcceptQuest, Grimoire`
- **Behavior:** Accepts Quest (Quest.QuestID). ghostAccept=true sends acceptQuest XT packet directly.
- **Properties:** `Quest` (`Game.Data.Quest`), `ghostAccept` (`bool` = false)

#### `CmdAddQuestList`
- `$type`: `Grimoire.Botting.Commands.Quest.CmdAddQuestList, Grimoire`
- **Behavior:** Adds quest Id (optional ItemId select reward, SafeRelogin) to active auto-quest list.
- **Properties:** `Id` (`int`), `ItemId` (`string`), `SafeRelogin` (`bool`)

#### `CmdCompleteQuest`
- `$type`: `Grimoire.Botting.Commands.Quest.CmdCompleteQuest, Grimoire`
- **Behavior:** Turns in Quest (CompleteTry times). ReAccept=true re-accepts after turn-in; InBlank=true jumps to blank cell first.
- **Properties:** `Quest` (`Game.Data.Quest`), `CompleteTry` (`int` = 1), `ReAccept` (`bool` = false), `InBlank` (`bool` = false)

#### `CmdRemoveQuestList`
- `$type`: `Grimoire.Botting.Commands.Quest.CmdRemoveQuestList, Grimoire`
- **Behavior:** Removes quest Id from active auto-quest list.
- **Properties:** `Id` (`int`), `ItemId` (`string`), `SafeRelogin` (`bool`)

## 7. Statement Commands / IF Conditions (87)

All Statement Commands inherit `Tag`, `Text`, `Value1`, `Value2`, `Description1`, `Description2` from `StatementCommand`.
If **TRUE**, executes next command; if **FALSE**, skips next command.

### Tag: `Aura` (7)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdPlayerAuraEquals` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerAuraEquals, Grimoire` | Player aura value equals | - | - |
| `CmdPlayerAuraGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerAuraGreaterThan, Grimoire` | Player aura value greater than | - | - |
| `CmdPlayerAuraLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerAuraLessThan, Grimoire` | Player aura value less than | - | - |
| `CmdTargetAuraDuration` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetAuraDuration, Grimoire` | Monster (ID) Aura duration is less than | - | - |
| `CmdTargetAuraEquals` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetAuraEquals, Grimoire` | Target aura value equals | - | - |
| `CmdTargetAuraGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetAuraGreaterThan, Grimoire` | Target aura value greater than | - | - |
| `CmdTargetAuraLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetAuraLessThan, Grimoire` | Target aura value less than | - | - |

### Tag: `Item` (17)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdEquipped` | `Grimoire.Botting.Commands.Misc.Statements.CmdEquipped, Grimoire` | Is equipped | - | - |
| `CmdInBank` | `Grimoire.Botting.Commands.Misc.Statements.CmdInBank, Grimoire` | Is in bank | - | - |
| `CmdInBankOrInvent` | `Grimoire.Botting.Commands.Misc.Statements.CmdInBankOrInvent, Grimoire` | Is in bank or inventory | - | - |
| `CmdInHouse` | `Grimoire.Botting.Commands.Misc.Statements.CmdInHouse, Grimoire` | Is in house | - | - |
| `CmdInInventory` | `Grimoire.Botting.Commands.Misc.Statements.CmdInInventory, Grimoire` | Is in inventory | - | - |
| `CmdInTemp` | `Grimoire.Botting.Commands.Misc.Statements.CmdInTemp, Grimoire` | Is in temp inventory | - | - |
| `CmdIsMaxStack` | `Grimoire.Botting.Commands.Misc.Statements.CmdIsMaxStack, Grimoire` | Is max in inventory | - | - |
| `CmdIsNotMaxStack` | `Grimoire.Botting.Commands.Misc.Statements.CmdIsNotMaxStack, Grimoire` | Is not max in inventory | - | - |
| `CmdItemNotPickupable` | `Grimoire.Botting.Commands.Misc.Statements.CmdItemNotPickupable, Grimoire` | Has not dropped | - | - |
| `CmdItemPickupable` | `Grimoire.Botting.Commands.Misc.Statements.CmdItemPickupable, Grimoire` | Has dropped | - | - |
| `CmdListInInv` | `Grimoire.Botting.Commands.Misc.Statements.CmdListInInv, Grimoire` | All in List is in inventory | - | - |
| `CmdNotEquipped` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotEquipped, Grimoire` | Is not equipped | - | - |
| `CmdNotInBank` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotInBank, Grimoire` | Is not in bank | - | - |
| `CmdNotInBankAndInvent` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotInBankAndInvent, Grimoire` | Is not in bank and inventory | - | - |
| `CmdNotInHouse` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotInHouse, Grimoire` | Is not in house | - | - |
| `CmdNotInInventory` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotInInventory, Grimoire` | Is not in inventory | - | - |
| `CmdNotInTemp` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotInTemp, Grimoire` | Is not in temp | - | - |

### Tag: `Map` (4)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdCellIs` | `Grimoire.Botting.Commands.Misc.Statements.CmdCellIs, Grimoire` | Cell is | - | - |
| `CmdCellIsNot` | `Grimoire.Botting.Commands.Misc.Statements.CmdCellIsNot, Grimoire` | Cell is not | - | - |
| `CmdMapIs` | `Grimoire.Botting.Commands.Misc.Statements.CmdMapIs, Grimoire` | Map is | - | - |
| `CmdMapIsNot` | `Grimoire.Botting.Commands.Misc.Statements.CmdMapIsNot, Grimoire` | Map is not | - | - |

### Tag: `Misc` (12)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdIntEqualInt` | `Grimoire.Botting.Commands.Misc.Statements.CmdIntEqualInt, Grimoire` | Int is equal to Int | - | - |
| `CmdIntGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdIntGreaterThan, Grimoire` | Int Greater Than | - | - |
| `CmdIntIs` | `Grimoire.Botting.Commands.Misc.Statements.CmdIntIs, Grimoire` | Int is | - | - |
| `CmdIntIsNot` | `Grimoire.Botting.Commands.Misc.Statements.CmdIntIsNot, Grimoire` | Int is not | - | - |
| `CmdIntLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdIntLessThan, Grimoire` | Int Lesser Than | - | - |
| `CmdIntNotEqualInt` | `Grimoire.Botting.Commands.Misc.Statements.CmdIntNotEqualInt, Grimoire` | Int is not equal to Int | - | - |
| `CmdSetVar` | `Grimoire.Botting.Commands.Misc.Statements.CmdSetVar, Grimoire` | Set Temporary Variable | - | - |
| `CmdUpdateVar` | `Grimoire.Botting.Commands.Misc.Statements.CmdUpdateVar, Grimoire` | Update Temporary Variable | - | - |
| `CmdVarEqualVar` | `Grimoire.Botting.Commands.Misc.Statements.CmdVarEqualVar, Grimoire` | Var is equal to Var | - | - |
| `CmdVarIs` | `Grimoire.Botting.Commands.Misc.Statements.CmdVarIs, Grimoire` | Var is | - | - |
| `CmdVarIsNot` | `Grimoire.Botting.Commands.Misc.Statements.CmdVarIsNot, Grimoire` | Var is not | - | - |
| `CmdVarNotEqualVar` | `Grimoire.Botting.Commands.Misc.Statements.CmdVarNotEqualVar, Grimoire` | Var is not equal to Var | - | - |

### Tag: `Monster` (8)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdDelayedAnims` | `Grimoire.Botting.Commands.Misc.Statements.CmdDelayedAnims, Grimoire` | Delayed Anims | Animation message (or messages, comma-separated) | Skill to use (optional) |
| `CmdMonsterHealthGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdMonsterHealthGreaterThan, Grimoire` | Monster HP greater than | - | - |
| `CmdMonsterHealthLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdMonsterHealthLessThan, Grimoire` | Monster HP less than | - | - |
| `CmdMonsterInRoom` | `Grimoire.Botting.Commands.Misc.Statements.CmdMonsterInRoom, Grimoire` | Is in room | - | - |
| `CmdMonsterNotInRoom` | `Grimoire.Botting.Commands.Misc.Statements.CmdMonsterNotInRoom, Grimoire` | Is not in room | - | - |
| `CmdMonstersGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdMonstersGreaterThan, Grimoire` | Count is greater than | - | - |
| `CmdMonstersLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdMonstersLessThan, Grimoire` | Count is less than | - | - |
| `CmdSpecialAnims` | `Grimoire.Botting.Commands.Misc.Statements.CmdSpecialAnims, Grimoire` | Special Anims | Animation message (or messages, comma-separated) | Skill index to use (optional) |

### Tag: `Player` (12)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdPlayerInMyCellGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerInMyCellGreaterThan, Grimoire` | Player count is greater than [cell] | - | - |
| `CmdPlayerInMyCellLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerInMyCellLessThan, Grimoire` | Player count is less than [cell] | - | - |
| `CmdPlayerInRoom` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerInRoom, Grimoire` | Player is in room | - | - |
| `CmdPlayerIsInCell` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerIsInCell, Grimoire` | Player is in cell | - | - |
| `CmdPlayerIsInMyCell` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerIsInMyCell, Grimoire` | Player is in my cell | - | - |
| `CmdPlayerIsNotInCell` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerIsNotInCell, Grimoire` | Player is not in cell | - | - |
| `CmdPlayerIsNotInMyCell` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerIsNotInMyCell, Grimoire` | Player is not in my cell | - | - |
| `CmdPlayerNotInRoom` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayerNotInRoom, Grimoire` | Player is not in room | - | - |
| `CmdPlayersGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayersGreaterThan, Grimoire` | Count is greater than | - | - |
| `CmdPlayersHPGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayersHPGreaterThan, Grimoire` | Health is greater than | - | - |
| `CmdPlayersHPLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayersHPLessThan, Grimoire` | Health is less than | - | - |
| `CmdPlayersLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdPlayersLessThan, Grimoire` | Count is less than | - | - |

### Tag: `Quest` (6)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdQuestAvailable` | `Grimoire.Botting.Commands.Misc.Statements.CmdQuestAvailable, Grimoire` | Quest is available | - | - |
| `CmdQuestCompleted` | `Grimoire.Botting.Commands.Misc.Statements.CmdQuestCompleted, Grimoire` | Quest can be turned in | - | - |
| `CmdQuestInProgress` | `Grimoire.Botting.Commands.Misc.Statements.CmdQuestInProgress, Grimoire` | Quest is in progress | - | - |
| `CmdQuestNotAvailable` | `Grimoire.Botting.Commands.Misc.Statements.CmdQuestNotAvailable, Grimoire` | Quest is not available | - | - |
| `CmdQuestNotCompleted` | `Grimoire.Botting.Commands.Misc.Statements.CmdQuestNotCompleted, Grimoire` | Quest can not be turned in | - | - |
| `CmdQuestNotInProgress` | `Grimoire.Botting.Commands.Misc.Statements.CmdQuestNotInProgress, Grimoire` | Quest is not in progress | - | - |

### Tag: `This player` (21)

| Class | `$type` | `Text` | `Value1` | `Value2` |
| :--- | :--- | :--- | :--- | :--- |
| `CmdFactionRankGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdFactionRankGreaterThan, Grimoire` | Faction Rank is greater than | - | - |
| `CmdFactionRankLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdFactionRankLessThan, Grimoire` | Faction Rank is less than | - | - |
| `CmdGoldGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdGoldGreaterThan, Grimoire` | Gold is greater than | - | - |
| `CmdGoldLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdGoldLessThan, Grimoire` | Gold is less than | - | - |
| `CmdHasTarget` | `Grimoire.Botting.Commands.Misc.Statements.CmdHasTarget, Grimoire` | Is has target | - | - |
| `CmdHealthGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdHealthGreaterThan, Grimoire` | Health is greater than | - | - |
| `CmdHealthLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdHealthLessThan, Grimoire` | Health is less than | - | - |
| `CmdInCombat` | `Grimoire.Botting.Commands.Misc.Statements.CmdInCombat, Grimoire` | Is in combat | - | - |
| `CmdIsMember` | `Grimoire.Botting.Commands.Misc.Statements.CmdIsMember, Grimoire` | Is Member | - | - |
| `CmdIsNotMember` | `Grimoire.Botting.Commands.Misc.Statements.CmdIsNotMember, Grimoire` | Is Not Member | - | - |
| `CmdLevelGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdLevelGreaterThan, Grimoire` | Level is greater than | - | - |
| `CmdLevelIs` | `Grimoire.Botting.Commands.Misc.Statements.CmdLevelIs, Grimoire` | Level is | - | - |
| `CmdLevelLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdLevelLessThan, Grimoire` | Level is less than | - | - |
| `CmdManaGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdManaGreaterThan, Grimoire` | Mana is greater than | - | - |
| `CmdManaLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdManaLessThan, Grimoire` | Mana is less than | - | - |
| `CmdNameEquals` | `Grimoire.Botting.Commands.Misc.Statements.CmdNameEquals, Grimoire` | Name equals | - | - |
| `CmdNotHasTarget` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotHasTarget, Grimoire` | Is not has target | - | - |
| `CmdNotInCombat` | `Grimoire.Botting.Commands.Misc.Statements.CmdNotInCombat, Grimoire` | Not in combat | - | - |
| `CmdTargetHealthBetween` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetHealthBetween, Grimoire` | Target health between | - | - |
| `CmdTargetHealthGreaterThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetHealthGreaterThan, Grimoire` | Target health greater than | - | - |
| `CmdTargetHealthLessThan` | `Grimoire.Botting.Commands.Misc.Statements.CmdTargetHealthLessThan, Grimoire` | Target health less than | - | - |

## 8. Complete Minimal Valid .gbot Example

```json
{
  "$type": "Grimoire.Botting.Configuration, Grimoire",
  "Author": "GrimCodex",
  "Description": "Minimal farming template with conditional branch and skill rotation.",
  "Commands": {
    "$type": "System.Collections.Generic.List`1[[Grimoire.Botting.IBotCommand, Grimoire]], mscorlib",
    "$values": [
      {
        "$type": "Grimoire.Botting.Commands.Misc.CmdLabel, Grimoire",
        "Name": "START"
      },
      {
        "$type": "Grimoire.Botting.Commands.Misc.Statements.CmdMapIsNot, Grimoire",
        "Tag": "Map",
        "Text": "Map is not",
        "Value1": "battleon",
        "Value2": ""
      },
      {
        "$type": "Grimoire.Botting.Commands.Map.CmdJoin, Grimoire",
        "Map": "battleon-a",
        "Cell": "Enter",
        "Pad": "Spawn",
        "Try": 1
      },
      {
        "$type": "Grimoire.Botting.Commands.Combat.CmdShortHunt, Grimoire",
        "Map": "hydra-a",
        "Cell": "Rune2",
        "Pad": "Left",
        "Monster": "*",
        "ItemName": "Imp Flame",
        "ItemType": 1,
        "Quantity": "3",
        "DelayAfterKill": 500,
        "BlankFirst": true
      },
      {
        "$type": "Grimoire.Botting.Commands.Misc.CmdGotoLabel, Grimoire",
        "Label": "START"
      }
    ]
  },
  "Skills": {
    "$type": "System.Collections.Generic.List`1[[Grimoire.Game.Data.Skill, Grimoire]], mscorlib",
    "$values": [
      { "$type": "Grimoire.Game.Data.Skill, Grimoire", "Text": "Skill 1", "Index": "1" },
      { "$type": "Grimoire.Game.Data.Skill, Grimoire", "Text": "Skill 2", "Index": "2" },
      { "$type": "Grimoire.Game.Data.Skill, Grimoire", "Text": "Skill 3", "Index": "3", "Type": 1, "SType": 0, "SafeValue": 60 },
      { "$type": "Grimoire.Game.Data.Skill, Grimoire", "Text": "Skill 4", "Index": "4" }
    ]
  },
  "Drops": {
    "$type": "System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib",
    "$values": [ "Imp Flame" ]
  },
  "EnablePickup": true,
  "InfiniteAttackRange": true,
  "SkipCutscenes": true,
  "SkillDelay": 150,
  "BotDelay": 500
}
```

## 9. AI Generation Checklist

- [ ] Root has `"$type": "Grimoire.Botting.Configuration, Grimoire"`.
- [ ] Every list uses `{ "$type": "System.Collections.Generic.List`1[[...]], mscorlib", "$values": [...] }`.
- [ ] Every command/skill/quest object includes its exact `"$type"` from Sections 4, 6, or 7.
- [ ] Quest objects use `QuestID` (integer), NOT `Id`.
- [ ] `ItemType` is integer `0` (Items) or `1` (TempItems).
- [ ] Statements are immediately followed by the single command they guard (or a `CmdGotoLabel`).
- [ ] `CmdLabel` names match `CmdGotoLabel` labels exactly.
- [ ] Private rooms use `mapname-a` or `mapname-1e99`; statements like `CmdMapIsNot` compare against the base map name without room suffix (e.g., `"battleon"`).

