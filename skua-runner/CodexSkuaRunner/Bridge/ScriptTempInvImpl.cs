using System.Collections.Generic;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptTempInvImpl(ScriptInterfaceImpl bot) : IScriptTempInv, ICheckInventory<ItemBase>, IItemContainer<ItemBase>
	{
		public List<ItemBase> Items => JsonHelper.DeserializeList<ItemBase>(bot.Flash.GetGameObject("world.myAvatar.tempitems"));
	}
}
