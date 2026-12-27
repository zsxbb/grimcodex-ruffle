using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Auras;

namespace CodexSkuaRunner.Bridge
{
	public sealed class UltraBossHelperImpl(ScriptInterfaceImpl bot) : IUltraBossHelper
	{
		public bool IsCounterAttackEnabled { get; private set; }

		public bool IsCounterAttackActive => false;

		public void EnableCounterAttack()
		{
			IsCounterAttackEnabled = true;
		}

		public void DisableCounterAttack()
		{
			IsCounterAttackEnabled = false;
		}

		public void SetAttacksStopped(bool shouldStop)
		{
			bot.Combat.StopAttacking = shouldStop;
		}

		public (bool hasPositive, bool hasNegative, bool hasReversed) AnalyzeChargeMechanics(IScriptSelfAuras auras, string positiveChargeName, string negativeChargeName, string? reversedSuffix = null)
		{
			bool item = auras.HasActiveAura(positiveChargeName);
			bool item2 = auras.HasActiveAura(negativeChargeName);
			bool item3 = !string.IsNullOrEmpty(reversedSuffix) && (auras.HasActiveAura(positiveChargeName + reversedSuffix) || auras.HasActiveAura(negativeChargeName + reversedSuffix));
			return (hasPositive: item, hasNegative: item2, hasReversed: item3);
		}

		public bool CheckAuraThreshold(IScriptSelfAuras auras, string auraName, int threshold, string comparison = ">=")
		{
			int auraStacks = auras.GetAuraStacks(auraName);
			return comparison switch
			{
				">" => auraStacks > threshold, 
				">=" => auraStacks >= threshold, 
				"<" => auraStacks < threshold, 
				"<=" => auraStacks <= threshold, 
				"==" => auraStacks == threshold, 
				_ => auraStacks >= threshold, 
			};
		}

		public List<Aura> GetAurasMatchingPattern(List<Aura> auras, string namePattern)
		{
			return auras.Where((Aura a) => a.Name.Contains(namePattern, StringComparison.OrdinalIgnoreCase)).ToList();
		}

		public bool ShouldUseSkill(IScriptSelfAuras selfAuras, Dictionary<string, Func<float, bool>> conditions)
		{
			return conditions.All((KeyValuePair<string, Func<float, bool>> kv) => kv.Value(selfAuras.GetAuraValue(kv.Key)));
		}

		public bool ShouldUseSkill(IScriptTargetAuras targetAuras, Dictionary<string, Func<float, bool>> conditions)
		{
			return conditions.All((KeyValuePair<string, Func<float, bool>> kv) => kv.Value(targetAuras.GetAuraValue(kv.Key)));
		}
	}
}
