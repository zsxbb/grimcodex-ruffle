using System;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc.Statements
{
    public class CmdVarIs : StatementCommand, IBotCommand
    {
        public CmdVarIs()
        {
            Tag = "Misc";
            Text = "Var is";
        }

        public Task Execute(IBotEngine instance)
        {
            if (!TryResolveVariable(Value1, out string actual))
            {
                instance.Index++;
                return Task.FromResult<object>(null);
            }

            string expected = ResolveLiteralOrVar(instance, Value2);
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                instance.Index++;
            }
            return Task.FromResult<object>(null);
        }

        public override string ToString()
        {
            if (Value1 == null && Value2 == null)
                return Text;
            return $"{Value1} == {Value2} (Var)";
        }
    }
}

