# .gbot Action Commands: Item

Part of GrimCodex .gbot Specification. Always emit exact `$type` strings below.

## Item (13)

- **`CmdBankSwap`** | `$type`: `Grimoire.Botting.Commands.Item.CmdBankSwap, Grimoire`
  - Swaps BankItemName (from bank) with InventoryItemName (in inventory).
  - Props: `BankItemName`(`string`), `InventoryItemName`(`string`)
- **`CmdBankTransfer`** | `$type`: `Grimoire.Botting.Commands.Item.CmdBankTransfer, Grimoire`
  - Moves ItemName between inventory and bank. TransferFromBank=true pulls from bank to inventory.
  - Props: `TransferFromBank`(`bool`), `ItemName`(`string`)
- **`CmdBuy`** | `$type`: `Grimoire.Botting.Commands.Item.CmdBuy, Grimoire`
  - Buys item from ShopId. Set ByID=true to buy by ItemId/ShopItemId; SafeRelogin=true relogs if needed.
  - Props: `ShopId`(`int`), `ItemName`(`string`), `ItemId`(`int`), `ShopItemId`(`int`), `Qty`(`int`=1), `ByID`(`bool`=false), `SafeRelogin`(`bool`)
- **`CmdBuyBack`** | `$type`: `Grimoire.Botting.Commands.Item.CmdBuyBack, Grimoire`
  - Attempts to buy back AC-tagged ItemName from AQW BuyBack page up to PageNumberCap.
  - Props: `ItemName`(`string`), `PageNumberCap`(`int`)
- **`CmdBuyFast`** | `$type`: `Grimoire.Botting.Commands.Item.CmdBuyFast, Grimoire`
  - Fast-buys ItemName (Qty) from currently loaded shop.
  - Props: `ItemName`(`string`), `Qty`(`int`=1)
- **`CmdEquip`** | `$type`: `Grimoire.Botting.Commands.Item.CmdEquip, Grimoire`
  - Equips ItemName. Set Safe=true to exit combat / check ownership before equipping.
  - Props: `ItemName`(`string`), `Safe`(`bool`)
- **`CmdEquipSet`** | `$type`: `Grimoire.Botting.Commands.Item.CmdEquipSet, Grimoire`
  - Equips a saved equipment set by ItemName.
  - Props: `ItemName`(`string`)
- **`CmdGetDrop`** | `$type`: `Grimoire.Botting.Commands.Item.CmdGetDrop, Grimoire`
  - Picks up dropped item by ItemName (or '*' / ID).
  - Props: `ItemName`(`string`)
- **`CmdLoad`** | `$type`: `Grimoire.Botting.Commands.Item.CmdLoad, Grimoire`
  - Loads shop with ShopId.
  - Props: `ShopId`(`int`)
- **`CmdLoadTravel`** | `$type`: `Grimoire.Botting.Commands.Item.CmdLoadTravel, Grimoire`
  - Loads shop with ShopId while moving/traveling (useful for non-combat shop triggers).
  - Props: `ShopId`(`int`)
- **`CmdMapItem`** | `$type`: `Grimoire.Botting.Commands.Item.CmdMapItem, Grimoire`
  - Picks up a map item (quest ground pickup) by numeric ItemId.
  - Props: `ItemId`(`int`)
- **`CmdSell`** | `$type`: `Grimoire.Botting.Commands.Item.CmdSell, Grimoire`
  - Sells ItemName with quantity Qty (string, supports variables).
  - Props: `ItemName`(`string`), `Qty`(`string`="1")
- **`CmdWhitelist`** | `$type`: `Grimoire.Botting.Commands.Item.CmdWhitelist, Grimoire`
  - Modifies drop whitelist at runtime. state: 0=On, 1=Off, 2=Toggle, 3=Add, 4=Remove.
  - Props: `ItemName`(`string`), `state`(`State`)


