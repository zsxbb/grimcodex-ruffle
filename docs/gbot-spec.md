# GrimCodex .gbot Specification (AI Master Index)

Authoritative reference from `grim/Grimoire/` (153 commands: 66 actions + 87 IF statements, 51 config keys, 11 enums).
This index is intentionally compact so web-browse tools never truncate it. **Fetch the module URL(s) below before writing commands from that category:**

| Module | Covers | Raw URL |
| :--- | :--- | :--- |
| Combat, Map & Quest | 10 Combat + 7 Map + 4 Quest actions | https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/docs/spec/commands-combat-map-quest.md |
| Item | 13 Item actions (Buy, Equip, Bank, Drop) | https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/docs/spec/commands-item.md |
| Misc | 32 Misc actions (Label, Delay, Packet, Taunt, Var) | https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/docs/spec/commands-misc.md |
| Statements (IF) | All 87 IF conditions grouped by Tag | https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/docs/spec/statements.md |
| Configuration | All 51 root `Configuration` keys | https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/docs/spec/config.md |

## 1. Serialization Rules (Newtonsoft.Json, TypeNameHandling.All)
1. Root MUST have `"$type": "Grimoire.Botting.Configuration, Grimoire"`.
2. Every `List<T>` MUST be wrapped with `$type` + `$values`:
   - `Commands`: `System.Collections.Generic.List`1[[Grimoire.Botting.IBotCommand, Grimoire]], mscorlib`
   - `Skills`: `System.Collections.Generic.List`1[[Grimoire.Game.Data.Skill, Grimoire]], mscorlib`
   - `Quests`: `System.Collections.Generic.List`1[[Grimoire.Game.Data.Quest, Grimoire]], mscorlib`
   - `Boosts`: `System.Collections.Generic.List`1[[Grimoire.Game.Data.InventoryItem, Grimoire]], mscorlib`
   - `Drops` / `NotifyUponDrop` / `Items`: `System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib`
3. Every command/skill/quest/item object MUST include its exact `"$type"` ending in `, Grimoire`.
4. Omit null/default fields. Serialize enums as integers. Strict JSON (no trailing commas/comments).

## 2. Execution, Variables & Special Features
- **Loop:** Runs `Commands[0..N-1]` sequentially, then wraps to `0`.
- **IF Statements:** TRUE executes next command; FALSE skips next command. Use `CmdGotoLabel` to guard multiple lines.
- **Vars & Math:** `{PLAYERNAME}`, `[var]` (up to 5 nested depths via `CmdInt`/`CmdInt2`), pure math computed via `DataTable.Compute`.
- **Packet Tokens (`CmdPacket`/`CmdPacketDelay`):** `{ROOM_ID}`, `{ROOM_NUMBER}`, `{GETMAP}`, `PLAYERNAME`, `1e<digits>` (random 1001-99999), `--` -> `-`.
- **Multi-Skill-Set:** Add a `Skill` with `Type: 2` (Label) + `Text: "BOSS"`, switch with `CmdSkillSet` (`Name: "BOSS"`).
- **Built-in `AutoZone` / `CmdSpecialHandler`:** `Auto Zone - Ultradage`, `Dark Carnax`, `Astral Empyrean` (+ `P1`/`P2`), `Queen Iona`, `Colossal Vordred`.
- **Disabled Command:** `CmdBlank3` with `DisabledCommandJson` (`IsDisabledCommand` is read-only).
- **Room Suffix:** `CmdJoin`/`CmdShortHunt` accept `map-a`; `CmdMapIs`/`CmdMapIsNot` compare base map name only (`map`).

## 3. Nested Objects
- **`Skill`** (`Grimoire.Game.Data.Skill, Grimoire`): `Text`, `Index` (`"0"`-`"4"`), `Type` (`0` Normal/`1` Safe/`2` Label), `SType` (`0` <=/`1` >=/`2` ==), `IsSafeMp`, `SafeValue` (0-100), `waitCd`, `aura` (`>=`,`<=`,`=`,`!=`).
- **`Quest`** (`Grimoire.Game.Data.Quest, Grimoire`): **`QuestID`** (int, NOT `Id`!), `ItemId` (`"-1"` auto-select), `CompleteInBlank`, `SafeRelogin`, `Text`.
- **`InventoryItem`** (`Grimoire.Game.Data.InventoryItem, Grimoire`, for `Boosts`): **`ItemID`** (int), **`sName`** (string), `iQty`, `iEnh`, `CharItemId`.
- **`Server`** (`Grimoire.Game.Data.Server, Grimoire`): `sName`, `sIP`, `iPort`.

## 4. Enums (Integers)
- **`ItemType`:** 0 = Items (permanent inventory), 1 = TempItems (temporary quest drop)
- **`EquipType`:** 0 = None, 1 = Helm, 2 = Cape, 3 = Armor, 4 = Class, 5 = Pet, 6 = Weapon, 7 = Offhand, 8 = Ground
- **`Skill.SkillType`:** 0 = Normal, 1 = Safe (triggers only when HP/MP meets SafeValue condition), 2 = Label (visual label row)
- **`Skill.SafeType`:** 0 = LowerThan (<=), 1 = GreaterThan (>=), 2 = Equals (==)
- **`CmdWhitelist.State`:** 0 = On, 1 = Off, 2 = Toggle, 3 = Add, 4 = Remove
- **`CmdBackgroundPacket.Action`:** 0 = ADD, 1 = STOP
- **`CmdIndex.IndexCommand`:** 0 = Up, 1 = Down, 2 = Goto
- **`CmdInt.Types`:** 0 = Set, 1 = Upper (+Value), 2 = Lower (-Value)
- **`CmdPacketSpammer.CommandType`:** 0 = Add, 1 = Remove, 2 = Start, 3 = Stop, 4 = Clear, 5 = Restart, 6 = SetDelay
- **`CmdSpecialHandler.SpecialMode`:** 0 = Start, 1 = Stop, 2 = Switch
- **`CmdTauntcycle.option`:** 0 = Start, 1 = Stop

## 5. Checklist
- Root `$type` = `Grimoire.Botting.Configuration, Grimoire`; all lists use `$type` + `$values`.
- Fetch module URLs above so you NEVER guess a class name or property.
- `Quest` uses `QuestID`; `InventoryItem` uses `ItemID`/`sName`; `ItemType` is `0` (Items) or `1` (TempItems).
- `CmdLabel.Name` matches `CmdGotoLabel.Label`.

