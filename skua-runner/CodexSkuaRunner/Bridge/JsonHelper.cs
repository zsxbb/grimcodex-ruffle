using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace CodexSkuaRunner.Bridge
{
	internal static class JsonHelper
	{
		public static List<T> DeserializeList<T>(string? raw)
		{
			if (string.IsNullOrWhiteSpace(raw) || raw == "null")
			{
				return new List<T>();
			}
			try
			{
				string text = raw.Trim();
				if (text.StartsWith('['))
				{
					return JsonConvert.DeserializeObject<List<T>>(text) ?? new List<T>();
				}
				if (text.StartsWith('{'))
				{
					Dictionary<string, T> dictionary = JsonConvert.DeserializeObject<Dictionary<string, T>>(text);
					return (dictionary != null) ? dictionary.Values.ToList() : new List<T>();
				}
				return new List<T>();
			}
			catch
			{
				return new List<T>();
			}
		}
	}
}
