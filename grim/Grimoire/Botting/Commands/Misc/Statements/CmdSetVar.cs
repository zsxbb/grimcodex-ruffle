using Grimoire.Game;
using Grimoire.Game.Data;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc.Statements
{
    public class CmdSetVar : StatementCommand, IBotCommand
    {
        public CmdSetVar()
        {
            Tag = "Misc";
            Text = "Set Temporary Variable";
        }

		public bool skipScan
		{
			get;
			set;
		} = false;
		
        public Task Execute(IBotEngine instance)
        {
            //var list = Player.Inventory.Items;
            //foreach (var item in list)
            //{
            //    Console.WriteLine($"[{item.Id}] {item.Name} ({item.Category}) {item.IsEquipped}");
            //}
            switch (Value1)
            {
                case "{weapon}":
                    Value2 = Player.Inventory.Items.FirstOrDefault
                    (i => InventoryItem.Weapons.Contains(i.Category) && i.IsEquipped)?.Name ?? "Error";
                    break;
                case "{class}":
                    Value2 = Player.Inventory.Items.FirstOrDefault
                    (i => i.Category == "Class" && i.IsEquipped)?.Name;
                    break;
                case "{nr10}":
                    Value2 = Player.Inventory.Items.FirstOrDefault
                    (i => i.Category == "Class" && i.Quantity < 300_000)?.Name ?? "Error";
                    break;
                case "{helm}":
                    Value2 = Player.Inventory.Items.FirstOrDefault
                    (i => i.Category == "Helm" && i.IsEquipped)?.Name ?? "Error";
                    break;
                case "{cape}":
                    Value2 = Player.Inventory.Items.FirstOrDefault
                    (i => i.Category == "Cape" && i.IsEquipped)?.Name ?? "Error";
                    break;
                default:
                    break;
            }
            string key = NormalizeVarKey(Value1);
            if (string.IsNullOrEmpty(key))
                return Task.FromResult<object>(null);

            string RealString = Value2 ?? string.Empty;
            if (RealString.ContainsIgnoreCase(".qty"))
            {
                string itemName = Regex.Replace(RealString, @"\.qty", "", RegexOptions.IgnoreCase).Trim();
                if (itemName.IndexOf('[') >= 0 && !skipScan)
                    itemName = instance.ResolveVars(itemName);
                int invQty = Player.Inventory.Items.FirstOrDefault(i => itemName.EqualsIgnoreCase(i.Name))?.Quantity ?? 0;
                int tempQty = Player.TempInventory.Items.FirstOrDefault(i => itemName.EqualsIgnoreCase(i.Name))?.Quantity ?? 0;
                RealString = (invQty > 0 ? invQty : tempQty).ToString();
            }
            else if ((RealString.Contains("[") || RealString.Contains("{PLAYERNAME}")) && !skipScan)
            {
                RealVar = instance.ResolveVars(RealString);
                RealString = RealVar;
            }

            Configuration.Tempvariable[key] = RealString;

            return Task.FromResult<object>(null);
        }
        private string RealVar;
        public override string ToString()
        {
            if (Value1 == null && Value2 == null)
                return Text;
            if (!string.IsNullOrEmpty(RealVar))
            {
                return $"Variable {Value1}:{Value2} => {RealVar}";
            }
            return $"Variable {Value1}: {Value2}";
        }
    }
}