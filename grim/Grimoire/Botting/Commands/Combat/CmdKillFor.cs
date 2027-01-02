using Grimoire.Botting.Commands.Item;
using Grimoire.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Combat
{
	public class CmdKillFor : IBotCommand
	{
		public string Monster
		{
			get;
			set;
		}

		public string ItemName
		{
			get;
			set;
		}

		public ItemType ItemType
		{
			get;
			set;
		}

		public string Quantity
		{
			get;
			set;
		}
		public string KillPriority { get; set; } = "";
		public bool AntiCounter { get; set; } = false;
		public string QuestId { get; set; }
		public int DelayAfterKill { get; set; } = 500;
		
		
		public async Task Execute(IBotEngine instance) => await Execute(instance, CancellationToken.None);
		public async Task Execute(IBotEngine instance, CancellationToken token)
		{
			string Monster = (instance.IsVar(this.Monster) ? Configuration.Tempvariable[instance.GetVar(this.Monster)] : this.Monster);
			string ItemName = ((instance.IsVar(this.ItemName) ? Configuration.Tempvariable[instance.GetVar(this.ItemName)] : this.ItemName)).Trim();

			BotData.BotState = BotData.State.Combat;
			CmdKill kill = new CmdKill {
				Monster = Monster,
				KillPriority = KillPriority,
				AntiCounter = AntiCounter
			};
			
			int id;
			if (int.TryParse(QuestId, out id))
			{
				while (instance.IsRunning && !token.IsCancellationRequested && !Player.Quests.IsInProgress(id))
				{
					Player.Quests.Accept(id);
					if (!await DelaySafe(1000, token)) return;
				}
				while (instance.IsRunning && 
						Player.IsLoggedIn && 
						Player.IsAlive && 
						!token.IsCancellationRequested &&
						!Player.Quests.CanComplete(id))
				{
					await kill.Execute(instance, token);
					if (!await DelaySafe(DelayAfterKill, token)) break;
				}
			}
			else
			{
				string[] itemsName = ItemName.Split(new char[] { ',' });

				string[] quantities = Quantity.Split(new char[] { ',' });

				if (ItemType == ItemType.Items)
				{
					while (instance.IsRunning && 
						Player.IsLoggedIn && 
						Player.IsAlive && !token.IsCancellationRequested &&
						!Enumerable.Range(0, itemsName.Length).All(i => Player.Inventory.ContainsItem(itemsName[i], i < quantities.Length ? quantities[i] : "1"))
						)
					{
						await kill.Execute(instance, token);
						if (!await DelaySafe(DelayAfterKill, token)) break;
					}
				}
				else
				{
					while (instance.IsRunning && 
						Player.IsLoggedIn && 
						Player.IsAlive && !token.IsCancellationRequested &&
						!Player.TempInventory.ContainsItem(ItemName, Quantity))
					{
						await kill.Execute(instance, token);
						if (!await DelaySafe(DelayAfterKill, token)) break;
					}
				}
				if (Player.HasTarget)
					Player.CancelTarget();
			}
		}

		private static async Task<bool> DelaySafe(int milliseconds, CancellationToken token)
		{
			if (token.IsCancellationRequested)
				return false;
			if (milliseconds <= 0)
				return true;
			try
			{
				await Task.Delay(milliseconds, token);
				return true;
			}
			catch (OperationCanceledException)
			{
				return false;
			}
		}

		public override string ToString()
		{
			string text;
			if (int.TryParse(QuestId, out _))
			{
				text = $"KFQuest: [{QuestId}] [{Monster}]";
			}
			else if (ItemType == ItemType.Items)
			{
				text = $"KFItems: [{ItemName} {Quantity}x] [{Monster}]";
			}
			else
			{
				text = $"KFTemps: [{ItemName} {Quantity}x] [{Monster}]";
			}

			return text;
		}
	}
}