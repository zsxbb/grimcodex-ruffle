using System;
using System.Collections.Generic;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptLiteImpl(IFlashUtil flash) : IScriptLite
	{
		private static readonly HashSet<string> PreservedUserSettings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"bFreezeMons",
			"bDisMonAnim",
			"bDisSelfAnim",
			"bDisWepAnim",
			"bDisSkillAnim",
			"bDisAuraAnim",
			"bInvisMons"
		};
		public bool CharacterSelectScreen
		{
			get
			{
				return Get("bCharSelect");
			}
			set
			{
				Set("bCharSelect", value);
			}
		}

		public bool CustomDropsUI
		{
			get
			{
				return Get("bCustomDrops");
			}
			set
			{
				Set("bCustomDrops", value);
			}
		}

		public bool QuestLogTurnIns
		{
			get
			{
				return Get("bQuestLogTurnIns");
			}
			set
			{
				Set("bQuestLogTurnIns", value);
			}
		}

		public bool BattlePets
		{
			get
			{
				return Get("bBattlepet");
			}
			set
			{
				Set("bBattlepet", value);
			}
		}

		public bool StaticPlayerArt
		{
			get
			{
				return Get("bStaticArt");
			}
			set
			{
				Set("bStaticArt", value);
			}
		}

		public bool ChatFilter
		{
			get
			{
				return Get("bChatFilter");
			}
			set
			{
				Set("bChatFilter", value);
			}
		}

		public bool ChatUI
		{
			get
			{
				return Get("bChatUI");
			}
			set
			{
				Set("bChatUI", value);
			}
		}

		public bool AurasUI
		{
			get
			{
				return Get("bAuras");
			}
			set
			{
				Set("bAuras", value);
			}
		}

		public bool ColorSets
		{
			get
			{
				return Get("bColorSets");
			}
			set
			{
				Set("bColorSets", value);
			}
		}

		public bool DraggableDrops
		{
			get
			{
				return Get("bDraggableDrops");
			}
			set
			{
				Set("bDraggableDrops", value);
			}
		}

		public bool DisableChatScrolling
		{
			get
			{
				return Get("bDisChatScroll");
			}
			set
			{
				Set("bDisChatScroll", value);
			}
		}

		public bool DisableDamageNumbers
		{
			get
			{
				return Get("bDisDmgNumbers");
			}
			set
			{
				Set("bDisDmgNumbers", value);
			}
		}

		public bool DisableSoundFx
		{
			get
			{
				return Get("bDisSoundFX");
			}
			set
			{
				Set("bDisSoundFX", value);
			}
		}

		public bool DisableQuestPopup
		{
			get
			{
				return Get("bDisQPopup");
			}
			set
			{
				Set("bDisQPopup", value);
			}
		}

		public bool DisableQuestTracker
		{
			get
			{
				return Get("bDisQTracker");
			}
			set
			{
				Set("bDisQTracker", value);
			}
		}

		public bool QuestPinner
		{
			get
			{
				return Get("bQuestPinner");
			}
			set
			{
				Set("bQuestPinner", value);
			}
		}

		public bool QuestProgressNotifications
		{
			get
			{
				return Get("bQProgNotif");
			}
			set
			{
				Set("bQProgNotif", value);
			}
		}

		public bool VisualSkillCooldowns
		{
			get
			{
				return Get("bVisSkillCD");
			}
			set
			{
				Set("bVisSkillCD", value);
			}
		}

		public bool HideGroundItems
		{
			get
			{
				return Get("bHideGround");
			}
			set
			{
				Set("bHideGround", value);
			}
		}

		public bool HideHealingBubbles
		{
			get
			{
				return Get("bHideHealBubbles");
			}
			set
			{
				Set("bHideHealBubbles", value);
			}
		}

		public bool DisableAuraAnimations
		{
			get
			{
				return Get("bDisAuraAnim");
			}
			set
			{
				Set("bDisAuraAnim", value);
			}
		}

		public bool HidePlayerNames
		{
			get
			{
				return Get("bHideNames");
			}
			set
			{
				Set("bHideNames", value);
			}
		}

		public bool Debugger
		{
			get
			{
				return Get("bDebugger");
			}
			set
			{
				Set("bDebugger", value);
			}
		}

		public bool DebugPacket
		{
			get
			{
				return Get("bDebugPacket");
			}
			set
			{
				Set("bDebugPacket", value);
			}
		}

		public bool DisableDamageStrobe
		{
			get
			{
				return Get("bDisDmgStrobe");
			}
			set
			{
				Set("bDisDmgStrobe", value);
			}
		}

		public bool DisableMonsterAnimation
		{
			get
			{
				return Get("bDisMonAnim");
			}
			set
			{
				Set("bDisMonAnim", value);
			}
		}

		public bool DisableRedWarning
		{
			get
			{
				return Get("bDisRedWarning");
			}
			set
			{
				Set("bDisRedWarning", value);
			}
		}

		public bool DisableSelfAnimation
		{
			get
			{
				return Get("bDisSelfAnim");
			}
			set
			{
				Set("bDisSelfAnim", value);
			}
		}

		public bool DisableSkillAnimation
		{
			get
			{
				return Get("bDisSkillAnim");
			}
			set
			{
				Set("bDisSkillAnim", value);
			}
		}

		public bool DisableWeaponAnimation
		{
			get
			{
				return Get("bDisWepAnim");
			}
			set
			{
				Set("bDisWepAnim", value);
			}
		}

		public bool QuantityWarnings
		{
			get
			{
				return Get("bQtyWarnings");
			}
			set
			{
				Set("bQtyWarnings", value);
			}
		}

		public bool FreezeMonsterPosition
		{
			get
			{
				return Get("bFreezeMons");
			}
			set
			{
				Set("bFreezeMons", value);
			}
		}

		public bool HidePlayers
		{
			get
			{
				return Get("bHidePlayers");
			}
			set
			{
				Set("bHidePlayers", value);
			}
		}

		public bool HideUI
		{
			get
			{
				return Get("bHideUI");
			}
			set
			{
				Set("bHideUI", value);
			}
		}

		public bool InvisibleMonsters
		{
			get
			{
				return Get("bInvisMons");
			}
			set
			{
				Set("bInvisMons", value);
			}
		}

		public bool ReacceptQuest
		{
			get
			{
				return Get("bReaccept");
			}
			set
			{
				Set("bReaccept", value);
			}
		}

		public bool ShowNameTags
		{
			get
			{
				return Get("bShowNameTags");
			}
			set
			{
				Set("bShowNameTags", value);
			}
		}

		public bool ShowShadows
		{
			get
			{
				return Get("bShowShadows");
			}
			set
			{
				Set("bShowShadows", value);
			}
		}

		public bool HideGuildNamesOnly
		{
			get
			{
				return Get("bHideGuildOnly");
			}
			set
			{
				Set("bHideGuildOnly", value);
			}
		}

		public bool HideYourNameOnly
		{
			get
			{
				return Get("bHideMyNameOnly");
			}
			set
			{
				Set("bHideMyNameOnly", value);
			}
		}

		public bool ShowYourGroundItemOnly
		{
			get
			{
				return Get("bShowMyGroundOnly");
			}
			set
			{
				Set("bShowMyGroundOnly", value);
			}
		}

		public bool ShowYourAuraAnimationOnly
		{
			get
			{
				return Get("bShowMyAuraOnly");
			}
			set
			{
				Set("bShowMyAuraOnly", value);
			}
		}

		public bool ShowMonsterType
		{
			get
			{
				return Get("bShowMonType");
			}
			set
			{
				Set("bShowMonType", value);
			}
		}

		public bool SmoothBackground
		{
			get
			{
				return Get("bSmoothBG");
			}
			set
			{
				Set("bSmoothBG", value);
			}
		}

		public bool UntargetDead
		{
			get
			{
				return Get("bUntargetDead");
			}
			set
			{
				Set("bUntargetDead", value);
			}
		}

		public bool UntargetSelf
		{
			get
			{
				return Get("bUntargetSelf");
			}
			set
			{
				Set("bUntargetSelf", value);
			}
		}

		private bool Get(string key)
		{
			return flash.GetGameObject("litePreference.data." + key, def: false);
		}

		private void Set(string key, bool val)
		{
			if (PreservedUserSettings.Contains(key))
			{
				return;
			}
			flash.SetGameObject("litePreference.data." + key, val);
		}

		public T? Get<T>(string optionName)
		{
			return flash.GetGameObject<T>("litePreference.data." + optionName);
		}

		public void Set<T>(string optionName, T value)
		{
			if (value != null && !PreservedUserSettings.Contains(optionName))
			{
				flash.SetGameObject("litePreference.data." + optionName, value);
			}
		}
	}
}
