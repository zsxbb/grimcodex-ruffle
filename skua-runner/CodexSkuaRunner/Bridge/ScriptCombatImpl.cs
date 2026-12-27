using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptCombatImpl(ScriptInterfaceImpl bot) : IScriptCombat
	{
		public bool EnableCounterHandler { get; set; }

		public bool StopAttacking { get; set; }

		public void ApproachTarget()
		{
			bot.Flash.CallGameFunction("world.approachTarget");
		}

		public bool Attack(int id)
		{
			if (StopAttacking)
			{
				return false;
			}
			bool result = bot.Ipc.Call<bool>("combat.attack", new { id }, 5000);
			bot.InvalidateSnapshot();
			return result;
		}

		public bool Attack(string name)
		{
			if (StopAttacking)
			{
				return false;
			}
			bool result = bot.Ipc.Call<bool>("combat.attack", new { name }, 5000);
			bot.InvalidateSnapshot();
			return result;
		}

		public bool SelectMonster(int id)
		{
			return Attack(id);
		}

		public bool SelectMonster(string name)
		{
			return Attack(name);
		}

		public bool AttackPlayer(string name)
		{
			bool result = bot.Ipc.Call<bool>("combat.attack", new { name }, 5000);
			bot.InvalidateSnapshot();
			return result;
		}

		public void CancelAutoAttack()
		{
			bot.Ipc.TrySendFireAndForget("combat.cancel");
			bot.InvalidateSnapshot();
		}

		public void CancelTarget()
		{
			bot.Ipc.TrySendFireAndForget("combat.cancel");
			bot.InvalidateSnapshot();
		}

		public void Exit()
		{
			CancelAutoAttack();
			bot.Map.Jump(bot.Player.Cell, bot.Player.Pad, autoCorrect: false, clientOnly: true);
		}

		public void UntargetSelf()
		{
			CancelTarget();
		}
	}
}
