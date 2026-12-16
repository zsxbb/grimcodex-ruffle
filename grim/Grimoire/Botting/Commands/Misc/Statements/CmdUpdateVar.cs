using Grimoire.Game;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc.Statements
{
    public class CmdUpdateVar : StatementCommand, IBotCommand
    {
        public CmdUpdateVar()
        {
            Tag = "Misc";
            Text = "Update Temporary Variable";
        }

        public Task Execute(IBotEngine instance)
        {
            string key = NormalizeVarKey(Value1);
            if (!string.IsNullOrEmpty(key) && Configuration.Tempvariable.ContainsKey(key))
                Configuration.Tempvariable[key] = ResolveLiteralOrVar(instance, Value2);
            else
                instance.Index++;

            return Task.FromResult<object>(null);
        }

        public override string ToString()
        {
            if (Value1 == null && Value2 == null)
                return Text;
            return $"Update Variable {Value1}: {Value2}";
        }
    }
}