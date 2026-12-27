using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using CodexSkuaRunner.Ipc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class FlashUtilImpl : IFlashUtil, IDisposable
	{
		private sealed class FlashObjectImpl<T>(FlashUtilImpl flash, string path) : IFlashObject<T>, IDisposable
		{
			public IFlashUtil FlashUtil { get; init; } = flash;

			public int ID { get; } = path.GetHashCode();

			public T? Value
			{
				get
				{
					return flash.GetGameObject<T>(path);
				}
				set
				{
					if (value != null)
					{
						flash.SetGameObject(path, value);
					}
				}
			}

			public IFlashObject<R> GetChild<R>(string childPath)
			{
				return new FlashObjectImpl<R>(flash, path + "." + childPath);
			}

			public void ClearChild(string childPath)
			{
				flash.SetGameObject(path + "." + childPath, "null");
			}

			public IFlashArray<T> ToArray()
			{
				return new FlashArrayImpl<T>(flash, path);
			}

			public void Dispose()
			{
			}
		}

		private sealed class FlashArrayImpl<T>(FlashUtilImpl flash, string path) : IFlashArray<T>
		{
			public IFlashObject<T> Get(int index)
			{
				return new FlashObjectImpl<T>(flash, $"{path}[{index}]");
			}

			public void Set(int index, T value)
			{
				if (value != null)
				{
					flash.SetGameObject($"{path}[{index}]", value);
				}
			}
		}

		private readonly IpcClient _ipc;

		private int _disposed;

		public event FlashCallHandler? FlashCall;

		public FlashUtilImpl(IpcClient ipc)
		{
			_ipc = ipc;
		}

		public void InitializeFlash()
		{
		}

		internal void RaiseFlashCall(string function, object[] args)
		{
			try
			{
				FlashCall?.Invoke(function, args);
			}
			catch
			{
			}
		}

		public string? Call(string function, params object[] args)
		{
			if (Volatile.Read(in _disposed) != 0)
			{
				return null;
			}
			if (string.Equals(function, "callGameFunction", StringComparison.OrdinalIgnoreCase) &&
				args != null && args.Length > 0 &&
				string.Equals(args[0]?.ToString(), "world.toggleMonsters", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			try
			{
				JToken jToken = _ipc.Call("flash.call", new
				{
					function = function,
					args = (args ?? Array.Empty<object>())
				});
				if (jToken == null || jToken.Type == JTokenType.Null)
				{
					return null;
				}
				if (jToken.Type == JTokenType.String)
				{
					string text = jToken.Value<string>() ?? string.Empty;
					if (text.Length >= 2 && text[0] == '"')
					{
						if (text[text.Length - 1] == '"')
						{
							try
							{
								return JsonConvert.DeserializeObject<string>(text) ?? text;
							}
							catch
							{
								return text.Trim('"');
							}
						}
					}
					return text;
				}
				return jToken.ToString(Formatting.None);
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch
			{
				return null;
			}
		}

		public T? Call<T>(string function, params object[] args)
		{
			string text = Call(function, args);
			if (string.IsNullOrEmpty(text))
			{
				return default;
			}
			try
			{
				Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
				if (type == typeof(string))
				{
					return (T)(object)text;
				}
				if (type == typeof(bool))
				{
					if (bool.TryParse(text.Trim('"'), out var result))
					{
						return (T)(object)result;
					}
					if (text == "1")
					{
						return (T)(object)true;
					}
					if (text == "0")
					{
						return (T)(object)false;
					}
				}
				if (type.IsPrimitive || type == typeof(decimal))
				{
					return (T)Convert.ChangeType(text.Trim('"'), type, CultureInfo.InvariantCulture);
				}
				return JsonConvert.DeserializeObject<T>(text);
			}
			catch
			{
				return default;
			}
		}

		public object? Call(string function, Type type, params object[] args)
		{
			string text = Call(function, args);
			if (text == null)
			{
				return null;
			}
			try
			{
				Type type2 = Nullable.GetUnderlyingType(type) ?? type;
				if (type2 == typeof(string))
				{
					return text;
				}
				if (type2 == typeof(bool))
				{
					if (bool.TryParse(text.Trim('"'), out var result))
					{
						return result;
					}
					return text == "1";
				}
				if (type2.IsPrimitive || type2 == typeof(decimal))
				{
					return Convert.ChangeType(text.Trim('"'), type2, CultureInfo.InvariantCulture);
				}
				return JsonConvert.DeserializeObject(text, type);
			}
			catch
			{
				return null;
			}
		}

		public object FromFlashXml(XElement el)
		{
			double result;
			return el.Name.LocalName switch
			{
				"true" => (object)true, 
				"false" => false, 
				"number" => double.TryParse(el.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : 0.0, 
				"string" => el.Value, 
				"null" => "", 
				_ => el.Value, 
			};
		}

		public IFlashObject<T> CreateFlashObject<T>(string path)
		{
			return new FlashObjectImpl<T>(this, path);
		}

		public string? GetGameObject(string path)
		{
			if (path.Contains('['))
			{
				string text = path.Split(new char[3] { '"', '[', ']' }, StringSplitOptions.RemoveEmptyEntries).Last();
				string text2 = path.Split('[')[0];
				return Call("getGameObjectKey", text2, text);
			}
			return Call("getGameObject", path);
		}

		public T? GetGameObject<T>(string path, T? def = default(T?))
		{
			if (typeof(T) == typeof(bool) && path.StartsWith("uoPref.", StringComparison.OrdinalIgnoreCase))
			{
				return (T)(object)false;
			}
			string gameObject = GetGameObject(path);
			if (string.IsNullOrEmpty(gameObject) || gameObject == "null")
			{
				return def;
			}
			try
			{
				if (typeof(T) == typeof(string))
				{
					return (T)(object)((gameObject.StartsWith('"') && gameObject.EndsWith('"')) ? (JsonConvert.DeserializeObject<string>(gameObject) ?? "") : gameObject);
				}
				T val = JsonConvert.DeserializeObject<T>(gameObject);
				return (val != null) ? val : def;
			}
			catch
			{
				return def;
			}
		}

		public bool IsNull(string path)
		{
			JToken? jToken = _ipc.Call("flash.isNull", new { path }, 10000);
			if (jToken == null)
			{
				return true;
			}
			return jToken.Value<bool>();
		}

		public void SetGameObject(string path, object value)
		{
			if (path.Contains('['))
			{
				string text = path.Split(new char[3] { '"', '[', ']' }, StringSplitOptions.RemoveEmptyEntries).Last();
				string text2 = path.Split('[')[0];
				Call("setGameObjectKey", text2, text, value);
			}
			else
			{
				_ipc.TrySendFireAndForget("flash.setGameObject", new { path, value });
			}
		}

		public void Dispose()
		{
			Interlocked.Exchange(ref _disposed, 1);
		}
	}
}
