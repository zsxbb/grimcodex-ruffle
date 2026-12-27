using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Runtime
{
	public static class RuntimeServices
	{
		public static void Configure(ILogService logService, string scriptsRoot)
		{
			ServiceCollection services = new ServiceCollection();
			services.AddSingleton(logService);
			((IServiceCollection)services).AddSingleton((IQuestDataLoaderService)new QuestDataLoaderServiceImpl(scriptsRoot));
			((IServiceCollection)services).AddSingleton((IThemeService)new StubThemeService());
			Ioc.Default.ConfigureServices(services.BuildServiceProvider());
		}
	}
}
