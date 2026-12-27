using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Skua.Core.Interfaces;
using Skua.Core.Models.Quests;

namespace CodexSkuaRunner.Runtime
{
	public sealed class QuestDataLoaderServiceImpl : IQuestDataLoaderService
	{
		private readonly string _scriptsRoot;

		private readonly Dictionary<string, List<QuestData>> _cache = new Dictionary<string, List<QuestData>>(StringComparer.OrdinalIgnoreCase);

		public QuestDataLoaderServiceImpl(string scriptsRoot)
		{
			_scriptsRoot = scriptsRoot;
		}

		public Task<List<QuestData>> GetFromFileAsync(string fileName)
		{
			lock (_cache)
			{
				if (_cache.TryGetValue(fileName, out List<QuestData> value))
				{
					return Task.FromResult(value);
				}
			}
			string path = (Path.IsPathRooted(fileName) ? fileName : Path.Combine(_scriptsRoot, fileName));
			if (!File.Exists(path))
			{
				return Task.FromResult(new List<QuestData>());
			}
			try
			{
				List<QuestData> list = JsonConvert.DeserializeObject<List<QuestData>>(File.ReadAllText(path)) ?? new List<QuestData>();
				lock (_cache)
				{
					_cache[fileName] = list;
				}
				return Task.FromResult(list);
			}
			catch
			{
				return Task.FromResult(new List<QuestData>());
			}
		}

		public Task<List<QuestData>> UpdateAsync(string fileName, bool all, IProgress<string>? progress, CancellationToken token)
		{
			return GetFromFileAsync(fileName);
		}

		public Task<List<QuestData>> UpdateRangeAsync(string fileName, int startId, int endId, IProgress<string>? progress, CancellationToken token)
		{
			return GetFromFileAsync(fileName);
		}

		public void ClearCache()
		{
			lock (_cache)
			{
				_cache.Clear();
			}
		}
	}
}
