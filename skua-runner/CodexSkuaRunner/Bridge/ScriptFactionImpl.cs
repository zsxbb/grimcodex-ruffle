using System.Collections.Generic;
using Skua.Core.Interfaces;
using Skua.Core.Models.Factions;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptFactionImpl(ScriptInterfaceImpl bot) : IScriptFaction
	{
		public List<Faction> FactionList => JsonHelper.DeserializeList<Faction>(bot.Flash.GetGameObject("world.myAvatar.factions"));
	}
}
