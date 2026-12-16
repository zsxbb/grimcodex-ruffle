using Grimoire.Game;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc.Statements
{
    public class CmdIntIsNot : StatementCommand, IBotCommand
    {
        public CmdIntIsNot()
        {
            Tag = "Misc";
            Text = "Int is not";
        }

        public Task Execute(IBotEngine instance)
        {
            if (TryResolveIntValue(instance, Value1, out int actual) &&
                TryParseIntOperand(instance, Value2, out int expected) &&
                actual == expected)
            {
                instance.Index++;
            }
            return Task.FromResult<object>(null);
        }

        public override string ToString()
        {
            if (Value1 == null && Value2 == null)
                return Text;
            return $"{Value1} != {Value2}";
        }
    }
}