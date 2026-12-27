using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
			string text = raw.Trim();
			try
			{
				if (text.StartsWith('['))
				{
					return JsonConvert.DeserializeObject<List<T>>(text) ?? new List<T>();
				}
				if (text.StartsWith('{'))
				{
					Dictionary<string, T>? dictionary = JsonConvert.DeserializeObject<Dictionary<string, T>>(text);
					return (dictionary != null) ? dictionary.Values.ToList() : new List<T>();
				}
				return new List<T>();
			}
			catch
			{
				return DeserializePerElement<T>(text);
			}
		}

		private static List<T> DeserializePerElement<T>(string text)
		{
			var result = new List<T>();
			try
			{
				if (text.StartsWith('['))
				{
					foreach (JToken token in JArray.Parse(text))
					{
						try
						{
							T? item = token.ToObject<T>();
							if (item != null) result.Add(item);
						}
						catch { }
					}
				}
				else if (text.StartsWith('{'))
				{
					foreach (JProperty prop in JObject.Parse(text).Properties())
					{
						try
						{
							T? item = prop.Value.ToObject<T>();
							if (item != null) result.Add(item);
						}
						catch { }
					}
				}
			}
			catch { }
			return result;
		}
	}
}
