using System.IO;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Skua.Core.Interfaces;
using Skua.Core.Models;

namespace CodexSkuaRunner.Runtime
{
	public static class RuntimeServices
	{
		public static void Configure(ILogService logService, string scriptsRoot)
		{
			EnsureSkuaDirectories();
			ServiceCollection services = new ServiceCollection();
			services.AddSingleton(logService);
			((IServiceCollection)services).AddSingleton((IQuestDataLoaderService)new QuestDataLoaderServiceImpl(scriptsRoot));
			((IServiceCollection)services).AddSingleton((IThemeService)new StubThemeService());
			Ioc.Default.ConfigureServices(services.BuildServiceProvider());
		}

		private static void EnsureSkuaDirectories()
		{
			string[] dirs = new[]
			{
				ClientFileSources.SkuaDIR,
				ClientFileSources.SkuaScriptsDIR,
				ClientFileSources.SkuaOptionsDIR,
				ClientFileSources.SkuaThemesDIR,
				ClientFileSources.SkuaPluginsDIR
			};
			foreach (string dir in dirs)
			{
				try
				{
					if (!string.IsNullOrWhiteSpace(dir))
						Directory.CreateDirectory(dir);
				}
				catch
				{
				}
			}
		}
	}
}
