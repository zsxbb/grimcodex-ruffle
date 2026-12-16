using Grimoire.Game;
using System;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc.Statements
{
	public class CmdVarNotEqualVar : StatementCommand, IBotCommand
	{
		public CmdVarNotEqualVar()
		{
			Tag = "Misc";
			Text = "Var is not equal to Var";
		}

		public Task Execute(IBotEngine instance)
		{
			if (TryResolveVarComparisonOperands(instance, Value1, Value2, out string v1, out string v2) &&
				string.Equals(v1, v2, StringComparison.OrdinalIgnoreCase))
			{
				instance.Index++;
			}
			return Task.FromResult<object>(null);
		}

		public override string ToString()
		{
			if (Value1 == null && Value2 == null)
				return Text;
			return $"{Value1} != {Value2} [Var]";
		}
	}
}
