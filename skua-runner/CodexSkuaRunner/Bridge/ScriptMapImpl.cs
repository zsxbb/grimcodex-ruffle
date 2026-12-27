using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;
using Skua.Core.Models.Players;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptMapImpl(ScriptInterfaceImpl bot) : IScriptMap
	{
		public string LastMap { get; set; } = string.Empty;

		public bool Loading
		{
			get
			{
				JObject? snapshot = bot.GetSnapshot();
				bool? flag;
				if (snapshot == null)
				{
					flag = null;
				}
				else
				{
					JToken? jToken = snapshot["mapLoaded"];
					flag = ((jToken != null) ? new bool?(jToken.Value<bool>()) : ((bool?)null));
				}
				bool? flag2 = flag;
				return flag2 != true;
			}
		}

		public string FilePath { get; set; } = string.Empty;

		public string FileName => bot.Flash.GetGameObject<string>("world.strMapFileName") ?? string.Empty;

		public string Name
		{
			get
			{
				JObject? snapshot = bot.GetSnapshot();
				object obj;
				if (snapshot == null)
				{
					obj = null;
				}
				else
				{
					JToken? jToken = snapshot["map"];
					obj = ((jToken != null) ? jToken.Value<string>() : null);
				}
				if (obj == null)
				{
					obj = string.Empty;
				}
				return (string)obj;
			}
		}

		public string FullName
		{
			get
			{
				JObject? snapshot = bot.GetSnapshot();
				object obj;
				if (snapshot == null)
				{
					obj = null;
				}
				else
				{
					JToken? jToken = snapshot["fullMap"];
					obj = ((jToken != null) ? jToken.Value<string>() : null);
				}
				if (obj == null)
				{
					obj = string.Empty;
				}
				return (string)obj;
			}
		}

		public bool Loaded
		{
			get
			{
				JObject? snapshot = bot.GetSnapshot();
				bool? flag;
				if (snapshot == null)
				{
					flag = null;
				}
				else
				{
					JToken? jToken = snapshot["mapLoaded"];
					flag = ((jToken != null) ? new bool?(jToken.Value<bool>()) : ((bool?)null));
				}
				bool? flag2 = flag;
				return flag2 == true;
			}
		}

		public int RoomID
		{
			get
			{
				JObject? snapshot = bot.GetSnapshot();
				int? num;
				if (snapshot == null)
				{
					num = null;
				}
				else
				{
					JToken? jToken = snapshot["areaId"];
					num = ((jToken != null) ? new int?(jToken.Value<int>()) : ((int?)null));
				}
				int? num2 = num;
				return num2.GetValueOrDefault();
			}
		}

		public int PlayerCount => PlayerNames?.Count ?? 0;

		public List<string> Cells => bot.GetSnapshot()?["cells"]?.ToObject<List<string>>() ?? new List<string>();

		public List<string>? PlayerNames => bot.Flash.GetGameObject<List<string>>("world.areaUsers");

		public List<PlayerInfo>? Players => JsonHelper.DeserializeList<PlayerInfo>(bot.Flash.Call("getPlayers"));

		public List<PlayerInfo>? CellPlayers => Players?.Where((PlayerInfo p) => string.Equals(p.Cell, bot.Player.Cell, StringComparison.OrdinalIgnoreCase)).ToList();

		public void Reload()
		{
			string fullName = FullName;
			if (!string.IsNullOrWhiteSpace(fullName))
			{
				Join(fullName, "Enter", "Spawn", ignoreCheck: true);
			}
		}

		public void Join(string map, string cell = "Enter", string pad = "Spawn", bool ignoreCheck = false, bool autoCorrect = true)
		{
			if (string.IsNullOrWhiteSpace(map))
			{
				return;
			}
			string text = map.Trim();
			if (!text.Contains('-') && bot.Options.PrivateRooms)
			{
				text = $"{text}-{((bot.Options.PrivateNumber > 0) ? bot.Options.PrivateNumber : 100000)}";
			}
			string text2 = text.Split('-')[0];
			if (!ignoreCheck && string.Equals(Name, text2, StringComparison.OrdinalIgnoreCase))
			{
				if (!string.Equals(bot.Player.Cell, cell, StringComparison.OrdinalIgnoreCase))
				{
					Jump(cell, pad, autoCorrect);
				}
				return;
			}
			LastMap = text2;
			int warnSeq = bot.JoinWarningSeq;
			bot.Ipc.Call("map.join", new
			{
				map = text,
				cell = cell,
				pad = pad,
				ignoreCheck = ignoreCheck
			});
			bot.InvalidateSnapshot();
			bot.Wait.ForTrue(() =>
				(bot.Map.Loaded && string.Equals(bot.Map.Name, text2, StringComparison.OrdinalIgnoreCase)) ||
				bot.HasJoinWarningSince(warnSeq), 20, 150);
			if (!bot.HasJoinWarningSince(warnSeq) &&
				string.Equals(Name, text2, StringComparison.OrdinalIgnoreCase) &&
				!string.Equals(bot.Player.Cell, cell, StringComparison.OrdinalIgnoreCase))
			{
				Jump(cell, pad, autoCorrect);
			}
		}

		public void JoinPacket(string map, string cell = "Enter", string pad = "Spawn")
		{
			bot.Send.Packet($"%xt%zm%cmd%1%tfer%{bot.Player.Username}%{map}%{cell}%{pad}%");
		}

		public void Jump(string cell, string pad, bool autoCorrect = true, bool clientOnly = false)
		{
			bot.Ipc.Call("map.jump", new { cell, pad, autoCorrect, clientOnly }, 10000);
			bot.InvalidateSnapshot();
			if (bot.Options.SafeTimings)
			{
				bot.Wait.ForCellChange(cell);
			}
		}

		public void GetMapItem(int id)
		{
			bot.Send.Packet($"%xt%zm%getMapItem%{RoomID}%{id}%");
		}

		public PlayerInfo? GetPlayer(string username)
		{
			return Players?.FirstOrDefault((PlayerInfo p) => string.Equals(p.Name, username, StringComparison.OrdinalIgnoreCase));
		}

		public void JumpCorrectPad(string cell, string pad = "Left")
		{
			Jump(cell, pad);
		}

		public List<MapItem>? FindMapItems(bool forceRefresh = false)
		{
			return null;
		}

		public void ClearMapItemsCache(string? specificMap = null)
		{
		}
	}
}
