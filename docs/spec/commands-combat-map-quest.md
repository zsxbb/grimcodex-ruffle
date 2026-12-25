# .gbot Action Commands: Combat, Map, Quest

Part of GrimCodex .gbot Specification. Always emit exact `$type` strings below.

## Combat (10)

- **`CmdAttack`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdAttack, Grimoire`
  - Attacks target monster once (optionally using skill if UseSkill is true). Supports variables in Monster.
  - Props: `Monster`(`string`), `UseSkill`(`bool`=false)
- **`CmdCancelTarget`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdCancelTarget, Grimoire`
  - Cancels current target. Set LeaveCombat=true to exit combat cleanly.
  - Props: `LeaveCombat`(`bool`)
- **`CmdFollow`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdFollow, Grimoire`
  - Follows PlayerName across maps/cells and attacks monsters. MaxGotoTry limits retries; WaitForever keeps trying.
  - Props: `PlayerName`(`string`), `KillPriority`(`string`=""), `MaxGotoTry`(`int`=5), `WaitForever`(`bool`=false), `AntiCounter`(`bool`=false)
- **`CmdKill`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdKill, Grimoire`
  - Kills Monster (use '*' for any monster in cell). KillPriority is comma-separated priority names.
  - Props: `Monster`(`string`), `KillPriority`(`string`=""), `AntiCounter`(`bool`=false)
- **`CmdKillFor`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdKillFor, Grimoire`
  - Repeatedly kills Monster until ItemName reaches Quantity. ItemType: 0=Items, 1=TempItems. Optional QuestId auto-accepts the quest.
  - Props: `Monster`(`string`), `ItemName`(`string`), `ItemType`(`ItemType`), `Quantity`(`string`), `KillPriority`(`string`=""), `AntiCounter`(`bool`=false), `QuestId`(`string`), `DelayAfterKill`(`int`=500)
- **`CmdQuestHunt`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdQuestHunt, Grimoire`
  - Auto-joins Map, hunts Monster for comma-separated ItemName/Quantity (optional Quest ID QID). Supports maxcell cycling and BlankFirst.
  - Props: `Map`(`string`), `Cell`(`string`), `Pad`(`string`), `Monster`(`string`), `ItemName`(`string`), `Quantity`(`string`), `QID`(`int`=0), `maxcell`(`int`=10), `BlankFirst`(`bool`=false)
- **`CmdRest`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdRest, Grimoire`
  - Rests player. Set Full=true to wait until HP/MP are 100%.
  - Props: `Full`(`bool`)
- **`CmdShortHunt`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdShortHunt, Grimoire`
  - All-in-one: skips if already collected; joins Map (supports -a private room), moves to Cell/Pad, kills Monster until ItemName/Quantity. ItemType: 0=Items, 1=TempItems.
  - Props: `Map`(`string`), `Cell`(`string`), `Pad`(`string`), `Monster`(`string`), `ItemName`(`string`), `ItemType`(`ItemType`=0), `Quantity`(`string`), `KillPriority`(`string`=""), `AntiCounter`(`bool`=false), `QuestId`(`string`), `DelayAfterKill`(`int`=50), `BlankFirst`(`bool`)
- **`CmdSkillSet`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdSkillSet, Grimoire`
  - Switches active skill preset by Name.
  - Props: `Name`(`string`)
- **`CmdUseSkill`** | `$type`: `Grimoire.Botting.Commands.Combat.CmdUseSkill, Grimoire`
  - Casts skill at Index ('0'-'4') on Monster. Wait=true waits for cooldown; Force=true bypasses checks.
  - Props: `Monster`(`string`="*"), `Index`(`string`), `Wait`(`bool`), `Force`(`bool`)

## Map (7)

- **`CmdJoin`** | `$type`: `Grimoire.Botting.Commands.Map.CmdJoin, Grimoire`
  - Joins AQW Map (e.g., 'battleon-1e99' or 'tercessuinotlim-a'), then jumps to Cell/Pad. MapSwf optional for custom SWFs.
  - Props: `Map`(`string`), `Cell`(`string`), `Pad`(`string`), `Try`(`int`=1), `MapSwf`(`string`="")
- **`CmdMoveToCell`** | `$type`: `Grimoire.Botting.Commands.Map.CmdMoveToCell, Grimoire`
  - Moves instantly to Cell and Pad in current map.
  - Props: `Cell`(`string`), `Pad`(`string`)
- **`CmdMoveToCell2`** | `$type`: `Grimoire.Botting.Commands.Map.CmdMoveToCell2, Grimoire`
  - Smart cell move targeting monster or cycling up to maxcell cells.
  - Props: `Cell`(`string`), `Pad`(`string`), `target`(`string`="*"), `stop`(`bool`=false), `maxcell`(`int`=5)
- **`CmdSetSpawn`** | `$type`: `Grimoire.Botting.Commands.Map.CmdSetSpawn, Grimoire`
  - Sets current cell/pad as respawn point.
  - Props: *(none)*
- **`CmdTravel`** | `$type`: `Grimoire.Botting.Commands.Map.CmdTravel, Grimoire`
  - Fast-travels to Map, Cell, Pad.
  - Props: `Map`(`string`), `Cell`(`string`), `Pad`(`string`)
- **`CmdWalk`** | `$type`: `Grimoire.Botting.Commands.Map.CmdWalk, Grimoire`
  - Walks player to X, Y coordinates (Wait ms). Type='Random' or coordinate mode.
  - Props: `X`(`string`), `Y`(`string`), `Wait`(`int`=5000), `Type`(`string`)
- **`CmdYulgar`** | `$type`: `Grimoire.Botting.Commands.Map.CmdYulgar, Grimoire`
  - Quickly joins Yulgar's Inn.
  - Props: *(none)*

## Quest (4)

- **`CmdAcceptQuest`** | `$type`: `Grimoire.Botting.Commands.Quest.CmdAcceptQuest, Grimoire`
  - Accepts Quest via nested `Quest` object (NOT flat `QuestId`!). `ghostAccept=true` sends acceptQuest XT packet directly.
  - Shape: `{"$type":"Grimoire.Botting.Commands.Quest.CmdAcceptQuest, Grimoire","Quest":{"$type":"Grimoire.Game.Data.Quest, Grimoire","QuestID":4849}}`
  - Props: `Quest`(`Game.Data.Quest`), `ghostAccept`(`bool`=false)
- **`CmdAddQuestList`** | `$type`: `Grimoire.Botting.Commands.Quest.CmdAddQuestList, Grimoire`
  - Adds quest Id (optional ItemId select reward, SafeRelogin) to active auto-quest list.
  - Props: `Id`(`int`), `ItemId`(`string`), `SafeRelogin`(`bool`)
- **`CmdCompleteQuest`** | `$type`: `Grimoire.Botting.Commands.Quest.CmdCompleteQuest, Grimoire`
  - Turns in Quest via nested `Quest` object (NOT flat `QuestId`!). `CompleteTry` times; `ReAccept=true` re-accepts; `InBlank=true` jumps to blank cell first.
  - Shape: `{"$type":"Grimoire.Botting.Commands.Quest.CmdCompleteQuest, Grimoire","Quest":{"$type":"Grimoire.Game.Data.Quest, Grimoire","QuestID":4849},"CompleteTry":1}`
  - Props: `Quest`(`Game.Data.Quest`), `CompleteTry`(`int`=1), `ReAccept`(`bool`=false), `InBlank`(`bool`=false)
- **`CmdRemoveQuestList`** | `$type`: `Grimoire.Botting.Commands.Quest.CmdRemoveQuestList, Grimoire`
  - Removes quest Id from active auto-quest list.
  - Props: `Id`(`int`), `ItemId`(`string`), `SafeRelogin`(`bool`)


