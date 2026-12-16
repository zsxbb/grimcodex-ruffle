using Grimoire.Game;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc.Statements
{
    public class CmdIntGreaterThan : StatementCommand, IBotCommand
    {
        public CmdIntGreaterThan()
        {
            Tag = "Misc";
            Text = "Int Greater Than";
        }

        public Task Execute(IBotEngine instance)
        {
            if (!TryResolveIntValue(instance, Value1, out int actual) ||
                !TryParseIntOperand(instance, Value2, out int expected) ||
                actual < expected)
            {
                instance.Index++;
            }
            return Task.FromResult<object>(null);
        }

        public override string ToString()
        {
            if (Value1 == null && Value2 == null)
                return Text;
            return $"{Value1} >= {Value2}";
        }
    }
}