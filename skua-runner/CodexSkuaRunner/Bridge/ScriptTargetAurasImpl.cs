using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Auras;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptTargetAurasImpl(ScriptInterfaceImpl bot) : IScriptTargetAuras, IScriptAuras
	{
		public List<Aura> Auras => JsonHelper.DeserializeList<Aura>(bot.Flash.GetGameObject("world.myAvatar.target.dataLeaf.auras"));

		public List<AuraSnapshot> Snapshots => new List<AuraSnapshot>();

		public AuraSnapshot? GetAuraSnapshot(string auraName)
		{
			return null;
		}

		public int GetAuraStacks(string auraName)
		{
			return (int)(GetAura(auraName)?.Value ?? 0f);
		}

		public float GetAuraRuleStacks(string auraName)
		{
			return GetAura(auraName)?.Value ?? 0f;
		}

		public bool HasActiveAura(string auraName)
		{
			return GetAura(auraName) != null;
		}

		public Aura? GetAura(string auraName)
		{
			return Auras.FirstOrDefault((Aura a) => string.Equals(a.Name, auraName, StringComparison.OrdinalIgnoreCase));
		}

		public float GetAuraValue(string auraName)
		{
			return GetAura(auraName)?.Value ?? 0f;
		}

		public bool HasAnyActiveAura(params string[] auraNames)
		{
			return auraNames.Any(HasActiveAura);
		}

		public string GetMonsterAura(string monsterName)
		{
			return string.Empty;
		}

		public string GetMonsterAura(int monID)
		{
			return string.Empty;
		}
	}
}
