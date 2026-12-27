using Skua.Core.Interfaces;

namespace Skua.Core.Options
{
	public class ScriptOptionContainer : OptionContainer, IScriptOptionContainer, IOptionContainer
	{
		public string Storage { get; set; } = string.Empty;
	}
}
