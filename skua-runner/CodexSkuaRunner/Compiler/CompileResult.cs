using System.Collections.Generic;
using System.Reflection;

namespace CodexSkuaRunner.Compiler
{
	public sealed record CompileResult(bool Success, Assembly? Assembly, bool CacheHit, int SourceCount, long ElapsedMs, List<string> Errors);
}
