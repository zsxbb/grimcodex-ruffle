using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Grimoire.Tools.Plugins
{
	public class PluginManager
	{
		public string LastError { get; private set; }

		public bool Load(string path)
		{
			GrimoirePlugin grimoirePlugin = null;
			if (File.Exists(path))
			{
				grimoirePlugin = new GrimoirePlugin(path);
				if (grimoirePlugin.Load())
				{
					this.LoadedPlugins.Add(grimoirePlugin);
					return true;
				}
			}
			this.LastError = ((grimoirePlugin != null) ? grimoirePlugin.LastError : null);
			return false;
		}

		public bool Unload(GrimoirePlugin plugin)
		{
			if (plugin.Unload())
			{
				this.LoadedPlugins.Remove(plugin);
				return true;
			}
			this.LastError = plugin.LastError;
			return false;
		}

		public bool LoadRange(string[] paths)
		{
			if (paths == null || paths.Length == 0)
				return true;

			bool allLoaded = true;
			foreach (string path in paths)
			{
				if (string.IsNullOrEmpty(path) || !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
					continue;
				if (!this.Load(path))
					allLoaded = false;
			}
			return allLoaded;
		}

		public bool UnloadAll()
		{
			bool allUnloaded = true;
			foreach (GrimoirePlugin plugin in this.LoadedPlugins.ToList())
			{
				if (!plugin.Unload())
					allUnloaded = false;
			}
			this.LoadedPlugins.Clear();
			return allUnloaded;
		}

		public List<GrimoirePlugin> LoadedPlugins = new List<GrimoirePlugin>();
	}
}
