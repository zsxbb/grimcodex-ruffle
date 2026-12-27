using System;
using System.Drawing;
using System.Linq;
using Newtonsoft.Json.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;
using Skua.Core.Models.Monsters;
using Skua.Core.Models.Players;
using Skua.Core.Models.Skills;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptPlayerImpl(ScriptInterfaceImpl bot) : IScriptPlayer
	{
		public string Guild => bot.Flash.GetGameObject<string>("world.myAvatar.objData.guild.Name") ?? string.Empty;

		public int ID
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["playerId"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int? num2 = num;
				return num2.GetValueOrDefault();
			}
		}

		public int XP => bot.Flash.GetGameObject("world.myAvatar.objData.intExp", 0);

		public int RequiredXP => bot.Flash.GetGameObject("world.myAvatar.objData.intExpToLevel", 0);

		public int AccessLevel { get; set; }

		public string Cell
		{
			get
			{
				JObject? jObject = Snap();
				object obj;
				if (jObject == null)
				{
					obj = null;
				}
				else
				{
					JToken? jToken = jObject["cell"];
					obj = ((jToken != null) ? jToken.Value<string>() : null);
				}
				if (obj == null)
				{
					obj = "Enter";
				}
				return (string)obj;
			}
		}

		public string Pad
		{
			get
			{
				JObject? jObject = Snap();
				object obj;
				if (jObject == null)
				{
					obj = null;
				}
				else
				{
					JToken? jToken = jObject["pad"];
					obj = ((jToken != null) ? jToken.Value<string>() : null);
				}
				if (obj == null)
				{
					obj = "Spawn";
				}
				return (string)obj;
			}
		}

		public string ServerIP => string.Empty;

		public int State
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["state"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				return num ?? 1;
			}
		}

		public bool LoggedIn
		{
			get
			{
				JObject? jObject = Snap();
				bool? flag;
				if (jObject == null)
				{
					flag = null;
				}
				else
				{
					JToken? jToken = jObject["loggedIn"];
					flag = ((jToken != null) ? new bool?(jToken.Value<bool>()) : ((bool?)null));
				}
				bool? flag2 = flag;
				return flag2 == true;
			}
		}

		public bool Playing
		{
			get
			{
				if (LoggedIn)
				{
					return State > 0;
				}
				return false;
			}
		}

		public string Username
		{
			get
			{
				JObject? jObject = Snap();
				object obj;
				if (jObject == null)
				{
					obj = null;
				}
				else
				{
					JToken? jToken = jObject["username"];
					obj = ((jToken != null) ? jToken.Value<string>() : null);
				}
				if (obj == null)
				{
					obj = string.Empty;
				}
				return (string)obj;
			}
		}

		public string Password => string.Empty;

		public bool Kicked => false;

		public bool IsMember
		{
			get
			{
				JObject? jObject = Snap();
				bool? flag;
				if (jObject == null)
				{
					flag = null;
				}
				else
				{
					JToken? jToken = jObject["isMember"];
					flag = ((jToken != null) ? new bool?(jToken.Value<bool>()) : ((bool?)null));
				}
				bool? flag2 = flag;
				return flag2 == true;
			}
		}

		public int Health
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["hp"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int? num2 = num;
				return num2.GetValueOrDefault();
			}
		}

		public int MaxHealth
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["maxHp"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				return num ?? 1;
			}
		}

		public int Mana
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["mp"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int? num2 = num;
				return num2.GetValueOrDefault();
			}
		}

		public int MaxMana
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["maxMp"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				return num ?? 100;
			}
		}

		public int Level
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["level"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				return num ?? 1;
			}
		}

		public int Gold
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["gold"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int? num2 = num;
				return num2.GetValueOrDefault();
			}
		}

		public int Coins
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["coins"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int? num2 = num;
				return num2.GetValueOrDefault();
			}
		}

		public InventoryItem? CurrentClass => bot.Inventory.Items.FirstOrDefault((InventoryItem i) => i.Equipped && i.Category == ItemCategory.Class);

		public int CurrentClassRank => CurrentClass?.Quantity ?? 1;

		public Monster? Target
		{
			get
			{
				JObject? jObject = Snap();
				int? num;
				if (jObject == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = jObject["targetId"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int tid = num ?? (-1);
				if (tid > 0)
				{
					return bot.Monsters.CurrentMonsters.FirstOrDefault((Monster m) => m.MapID == tid);
				}
				return null;
			}
		}

		public bool HasTarget
		{
			get
			{
				JObject? jObject = Snap();
				bool? flag;
				if (jObject == null)
				{
					flag = null;
				}
				else
				{
					JToken? jToken = jObject["hasTarget"];
					flag = ((jToken != null) ? new bool?(jToken.Value<bool>()) : ((bool?)null));
				}
				bool? flag2 = flag;
				return flag2 == true;
			}
		}

		public bool Loaded => LoggedIn;

		public bool AFK => false;

		public Point Position => new Point(bot.Flash.GetGameObject("world.myAvatar.pMC.x", 0), bot.Flash.GetGameObject("world.myAvatar.pMC.y", 0));

		public int X => Position.X;

		public int Y => Position.Y;

		public int WalkSpeed
		{
			get
			{
				return 8;
			}
			set
			{
			}
		}

		public int Scale { get; set; } = 1;

		public bool InCombat => State == 2;

		public bool Alive => State > 0;

		public string CurrentClassName => CurrentClass?.Name ?? string.Empty;

		public SkillInfo[] Skills => Array.Empty<SkillInfo>();

		public PlayerStats? Stats => null;

		public bool Resting => false;

		private JObject? Snap()
		{
			return bot.GetSnapshot();
		}

		public void Rest(bool full = false)
		{
			bot.Send.Packet($"%xt%zm%restRequest%{bot.Map.RoomID}%%");
			if (full)
			{
				bot.Wait.ForFullyRested(15);
			}
		}

		public void WalkTo(int x, int y, int speed = 8)
		{
			bot.Flash.CallGameFunction("world.myAvatar.pMC.walkTo", x, y, speed);
		}

		public void SetSpawnPoint()
		{
			bot.Flash.CallGameFunction("world.myAvatar.setSpawnPoint");
		}

		public void SetSpawnPoint(string cell, string pad)
		{
			bot.Flash.CallGameFunction("world.setSpawnPoint", cell, pad);
		}

		public void Logout()
		{
			bot.Flash.CallGameFunction("logout");
		}

		public void Toggle()
		{
		}

		public void LoadBank(bool waitForLoad = true)
		{
			bot.Bank.Load(waitForLoad);
		}

		public void Goto(string name)
		{
			bot.Send.Packet("%xt%zm%cmd%1%goto%" + name + "%");
		}

		public int[] GetEquippedItemIds()
		{
			return (from i in bot.Inventory.Items
				where i.Equipped
				select i.ID).ToArray();
		}

		public bool UseBoost(int id)
		{
			bot.Boosts.UseBoost(id);
			return true;
		}
	}
}
