# .gbot Root Configuration Properties (51)

Omit properties you want to leave at default (`DefaultValueHandling.Ignore`).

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

