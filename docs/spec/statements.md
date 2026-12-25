# .gbot Statement Commands / IF Conditions (87)

Prefix for all `$type` values below: `Grimoire.Botting.Commands.Misc.Statements.<Class>, Grimoire`
Fields: `Tag`, `Text`, `Value1`, `Value2`. If TRUE runs next command; if FALSE skips next command.

## Tag: `Aura` (7)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdPlayerAuraEquals` | Player aura value equals | - | - |
| `CmdPlayerAuraGreaterThan` | Player aura value greater than | - | - |
| `CmdPlayerAuraLessThan` | Player aura value less than | - | - |
| `CmdTargetAuraDuration` | Monster (ID) Aura duration is less than | - | - |
| `CmdTargetAuraEquals` | Target aura value equals | - | - |
| `CmdTargetAuraGreaterThan` | Target aura value greater than | - | - |
| `CmdTargetAuraLessThan` | Target aura value less than | - | - |

## Tag: `Item` (17)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdEquipped` | Is equipped | - | - |
| `CmdInBank` | Is in bank | - | - |
| `CmdInBankOrInvent` | Is in bank or inventory | - | - |
| `CmdInHouse` | Is in house | - | - |
| `CmdInInventory` | Is in inventory | - | - |
| `CmdInTemp` | Is in temp inventory | - | - |
| `CmdIsMaxStack` | Is max in inventory | - | - |
| `CmdIsNotMaxStack` | Is not max in inventory | - | - |
| `CmdItemNotPickupable` | Has not dropped | - | - |
| `CmdItemPickupable` | Has dropped | - | - |
| `CmdListInInv` | All in List is in inventory | - | - |
| `CmdNotEquipped` | Is not equipped | - | - |
| `CmdNotInBank` | Is not in bank | - | - |
| `CmdNotInBankAndInvent` | Is not in bank and inventory | - | - |
| `CmdNotInHouse` | Is not in house | - | - |
| `CmdNotInInventory` | Is not in inventory | - | - |
| `CmdNotInTemp` | Is not in temp | - | - |

## Tag: `Map` (4)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdCellIs` | Cell is | - | - |
| `CmdCellIsNot` | Cell is not | - | - |
| `CmdMapIs` | Map is | - | - |
| `CmdMapIsNot` | Map is not | - | - |

## Tag: `Misc` (12)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdIntEqualInt` | Int is equal to Int | - | - |
| `CmdIntGreaterThan` | Int Greater Than | - | - |
| `CmdIntIs` | Int is | - | - |
| `CmdIntIsNot` | Int is not | - | - |
| `CmdIntLessThan` | Int Lesser Than | - | - |
| `CmdIntNotEqualInt` | Int is not equal to Int | - | - |
| `CmdSetVar` | Set Temporary Variable | - | - |
| `CmdUpdateVar` | Update Temporary Variable | - | - |
| `CmdVarEqualVar` | Var is equal to Var | - | - |
| `CmdVarIs` | Var is | - | - |
| `CmdVarIsNot` | Var is not | - | - |
| `CmdVarNotEqualVar` | Var is not equal to Var | - | - |

## Tag: `Monster` (8)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdDelayedAnims` | Delayed Anims | Animation message (or messages, comma-separated) | Skill to use (optional) |
| `CmdMonsterHealthGreaterThan` | Monster HP greater than | - | - |
| `CmdMonsterHealthLessThan` | Monster HP less than | - | - |
| `CmdMonsterInRoom` | Is in room | - | - |
| `CmdMonsterNotInRoom` | Is not in room | - | - |
| `CmdMonstersGreaterThan` | Count is greater than | - | - |
| `CmdMonstersLessThan` | Count is less than | - | - |
| `CmdSpecialAnims` | Special Anims | Animation message (or messages, comma-separated) | Skill index to use (optional) |

## Tag: `Player` (12)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdPlayerInMyCellGreaterThan` | Player count is greater than [cell] | - | - |
| `CmdPlayerInMyCellLessThan` | Player count is less than [cell] | - | - |
| `CmdPlayerInRoom` | Player is in room | - | - |
| `CmdPlayerIsInCell` | Player is in cell | - | - |
| `CmdPlayerIsInMyCell` | Player is in my cell | - | - |
| `CmdPlayerIsNotInCell` | Player is not in cell | - | - |
| `CmdPlayerIsNotInMyCell` | Player is not in my cell | - | - |
| `CmdPlayerNotInRoom` | Player is not in room | - | - |
| `CmdPlayersGreaterThan` | Count is greater than | - | - |
| `CmdPlayersHPGreaterThan` | Health is greater than | - | - |
| `CmdPlayersHPLessThan` | Health is less than | - | - |
| `CmdPlayersLessThan` | Count is less than | - | - |

## Tag: `Quest` (6)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdQuestAvailable` | Quest is available | - | - |
| `CmdQuestCompleted` | Quest can be turned in | - | - |
| `CmdQuestInProgress` | Quest is in progress | - | - |
| `CmdQuestNotAvailable` | Quest is not available | - | - |
| `CmdQuestNotCompleted` | Quest can not be turned in | - | - |
| `CmdQuestNotInProgress` | Quest is not in progress | - | - |

## Tag: `This player` (21)
| Class | Text | Value1 | Value2 |
| :--- | :--- | :--- | :--- |
| `CmdFactionRankGreaterThan` | Faction Rank is greater than | - | - |
| `CmdFactionRankLessThan` | Faction Rank is less than | - | - |
| `CmdGoldGreaterThan` | Gold is greater than | - | - |
| `CmdGoldLessThan` | Gold is less than | - | - |
| `CmdHasTarget` | Is has target | - | - |
| `CmdHealthGreaterThan` | Health is greater than | - | - |
| `CmdHealthLessThan` | Health is less than | - | - |
| `CmdInCombat` | Is in combat | - | - |
| `CmdIsMember` | Is Member | - | - |
| `CmdIsNotMember` | Is Not Member | - | - |
| `CmdLevelGreaterThan` | Level is greater than | - | - |
| `CmdLevelIs` | Level is | - | - |
| `CmdLevelLessThan` | Level is less than | - | - |
| `CmdManaGreaterThan` | Mana is greater than | - | - |
| `CmdManaLessThan` | Mana is less than | - | - |
| `CmdNameEquals` | Name equals | - | - |
| `CmdNotHasTarget` | Is not has target | - | - |
| `CmdNotInCombat` | Not in combat | - | - |
| `CmdTargetHealthBetween` | Target health between | - | - |
| `CmdTargetHealthGreaterThan` | Target health greater than | - | - |
| `CmdTargetHealthLessThan` | Target health less than | - | - |


