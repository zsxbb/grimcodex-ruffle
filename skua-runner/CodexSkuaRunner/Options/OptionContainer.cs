using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skua.Core.Interfaces;

namespace Skua.Core.Options
{
	public class OptionContainer : IOptionContainer
	{
		private readonly Dictionary<string, object?> _values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

		public Dictionary<string, List<IOption>> MultipleOptions { get; set; } = new Dictionary<string, List<IOption>>(StringComparer.OrdinalIgnoreCase);

		public List<IOption> Options { get; set; } = new List<IOption>();

		public string OptionsFile { get; set; } = string.Empty;

		public List<string> ResetOptions { get; } = new List<string>();

		public Dictionary<IOption, string> OptionValues => Options.ToDictionary((IOption o) => o, (IOption o) => GetDirect(o));

		public string GetDirect(IOption? option)
		{
			if (option == null)
			{
				return string.Empty;
			}
			if (!_values.TryGetValue(option.Name, out object value) || value == null)
			{
				return option.DefaultValue?.ToString() ?? string.Empty;
			}
			return value.ToString() ?? string.Empty;
		}

		public T? Get<T>(IOption? option) where T : IConvertible
		{
			if (option == null)
			{
				return default;
			}
			if (_values.TryGetValue(option.Name, out object value) && value != null)
			{
				return ConvertValue<T>(value);
			}
			if (option.DefaultValue != null)
			{
				return ConvertValue<T>(option.DefaultValue);
			}
			return default;
		}

		public T? Get<T>(string name) where T : IConvertible
		{
			if (_values.TryGetValue(name, out object value) && value != null)
			{
				return ConvertValue<T>(value);
			}
			IOption option = Options.FirstOrDefault((IOption o) => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
			if (option != null && option.DefaultValue != null)
			{
				return ConvertValue<T>(option.DefaultValue);
			}
			return default;
		}

		public T? Get<T>(string category, string name) where T : IConvertible
		{
			return Get<T>(name);
		}

		public void Set(string name, object value)
		{
			_values[name] = value;
		}

		public void Set(string category, string name, object value)
		{
			_values[name] = value;
		}

		public void Set<T>(IOption? option, T value)
		{
			if (option != null)
			{
				_values[option.Name] = value;
			}
		}

		public void Load()
		{
			ResetOptions.Clear();
			if (string.IsNullOrWhiteSpace(OptionsFile) || !File.Exists(OptionsFile))
			{
				return;
			}
			try
			{
				foreach (JProperty item in JObject.Parse(File.ReadAllText(OptionsFile)).Properties())
				{
					_values[item.Name] = ((item.Value.Type == JTokenType.Null) ? null : item.Value.ToObject<object>());
				}
			}
			catch
			{
			}
		}

		public void Save()
		{
			if (string.IsNullOrWhiteSpace(OptionsFile))
			{
				return;
			}
			try
			{
				string directoryName = Path.GetDirectoryName(OptionsFile);
				if (!string.IsNullOrEmpty(directoryName))
				{
					Directory.CreateDirectory(directoryName);
				}
				Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
				foreach (IOption item in Options.Where((IOption o) => !o.Transient))
				{
					dictionary[item.Name] = (_values.TryGetValue(item.Name, out object value) ? value : item.DefaultValue);
				}
				foreach (KeyValuePair<string, object> value2 in _values)
				{
					if (!dictionary.ContainsKey(value2.Key))
					{
						dictionary[value2.Key] = value2.Value;
					}
				}
				File.WriteAllText(OptionsFile, JsonConvert.SerializeObject(dictionary, Formatting.Indented));
			}
			catch
			{
			}
		}

		public void SetDefaults()
		{
			_values.Clear();
			foreach (IOption option in Options)
			{
				_values[option.Name] = option.DefaultValue;
			}
		}

		public void Configure()
		{
		}

		private static T? ConvertValue<T>(object value)
		{
			if (value is T)
			{
				return (T)value;
			}
			if (value is JToken jToken)
			{
				try
				{
					return jToken.ToObject<T>();
				}
				catch
				{
				}
			}
			Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
			if (type.IsEnum)
			{
				if (value is string value2 && Enum.TryParse(type, value2, ignoreCase: true, out object result))
				{
					return (T)result;
				}
				return (T)Enum.ToObject(type, Convert.ToInt32(value));
			}
			try
			{
				return (T)Convert.ChangeType(value, type);
			}
			catch
			{
				return default;
			}
		}
	}
}
