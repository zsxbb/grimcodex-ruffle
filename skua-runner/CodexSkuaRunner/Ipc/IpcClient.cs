using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CodexSkuaRunner.Ipc
{
	public sealed class IpcClient : IDisposable
	{
		private readonly NamedPipeClientStream _pipe;

		private readonly CancellationTokenSource _rootCts;

		private readonly CancellationTokenSource _readerCts = new CancellationTokenSource();

		private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);

		private readonly ConcurrentDictionary<long, TaskCompletionSource<JToken?>> _pending = new ConcurrentDictionary<long, TaskCompletionSource<JToken>>();

		private StreamReader? _reader;

		private StreamWriter? _writer;

		private Task? _readLoopTask;

		private long _nextId;

		private int _disposed;

		public bool IsConnected
		{
			get
			{
				if (_pipe.IsConnected)
				{
					return Volatile.Read(in _disposed) == 0;
				}
				return false;
			}
		}

		public event Action<string, string?>? EventReceived;

		public IpcClient(string pipeName, CancellationTokenSource rootCts)
		{
			_rootCts = rootCts;
			_pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
		}

		public async Task ConnectAsync(TimeSpan timeout, CancellationToken ct)
		{
			using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timeoutCts.CancelAfter(timeout);
			await _pipe.ConnectAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
			UTF8Encoding encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
			_reader = new StreamReader(_pipe, encoding, detectEncodingFromByteOrderMarks: false, 16384, leaveOpen: true);
			_writer = new StreamWriter(_pipe, encoding, 16384, leaveOpen: true)
			{
				AutoFlush = true,
				NewLine = "\n"
			};
			_readLoopTask = Task.Run(() => ReadLoopAsync(_readerCts.Token));
		}

		private async Task ReadLoopAsync(CancellationToken ct)
		{
			try
			{
				while (!ct.IsCancellationRequested && _reader != null)
				{
					string text = await _reader.ReadLineAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
					if (text == null)
					{
						break;
					}
					if (text.Length == 0)
					{
						continue;
					}
					JObject jObject;
					try
					{
						jObject = JObject.Parse(text);
					}
					catch
					{
						continue;
					}
					if (jObject.TryGetValue("event", out JToken value))
					{
						string arg = value.Value<string>() ?? "";
						JToken? jToken = jObject["data"];
						string arg2 = ((jToken != null && jToken.Type == JTokenType.String) ? jObject["data"].Value<string>() : jObject["data"]?.ToString(Formatting.None));
						try
						{
							EventReceived?.Invoke(arg, arg2);
						}
						catch
						{
						}
					}
					else
					{
						if (!jObject.TryGetValue("id", out JToken value2))
						{
							continue;
						}
						long key = value2.Value<long>();
						if (_pending.TryRemove(key, out TaskCompletionSource<JToken> value3))
						{
							JToken? jToken2 = jObject["ok"];
							if (jToken2 != null && jToken2.Value<bool>())
							{
								value3.TrySetResult(jObject["result"]);
								continue;
							}
							TaskCompletionSource<JToken> taskCompletionSource = value3;
							JToken? jToken3 = jObject["error"];
							taskCompletionSource.TrySetException(new InvalidOperationException(((jToken3 != null) ? jToken3.Value<string>() : null) ?? "IPC error"));
						}
					}
				}
			}
			catch (OperationCanceledException)
			{
			}
			catch (IOException)
			{
			}
			finally
			{
				CancelAllPending();
				if (!_rootCts.IsCancellationRequested)
				{
					try
					{
						_rootCts.Cancel();
					}
					catch
					{
					}
				}
			}
		}

		private void CancelAllPending()
		{
			foreach (KeyValuePair<long, TaskCompletionSource<JToken>> item in _pending)
			{
				if (_pending.TryRemove(item.Key, out TaskCompletionSource<JToken> value))
				{
					value.TrySetCanceled();
				}
			}
		}

		public JToken? Call(string method, object? parameters = null, int timeoutMs = 15000)
		{
			return CallAsync(method, parameters, timeoutMs).GetAwaiter().GetResult();
		}

		public T? Call<T>(string method, object? parameters = null, int timeoutMs = 15000)
		{
			JToken jToken = Call(method, parameters, timeoutMs);
			if (jToken == null || jToken.Type == JTokenType.Null)
			{
				return default;
			}
			try
			{
				return jToken.ToObject<T>();
			}
			catch
			{
				if (typeof(T) == typeof(string))
				{
					return (T)(object)jToken.ToString();
				}
				return default;
			}
		}

		public void TrySendFireAndForget(string method, object? parameters = null)
		{
			if (!IsConnected || _writer == null)
			{
				return;
			}
            _ = WriteNotificationAsync(method, parameters);
        }

        private async Task WriteNotificationAsync(string method, object? parameters)
        {
				try
				{
					string payload = JsonConvert.SerializeObject(new
					{
						id = 0,
						method = method,
						@params = parameters
					}, Formatting.None);
					if (!await _writeLock.WaitAsync(1000).ConfigureAwait(false)) return;
					try
					{
						if (_writer != null && IsConnected)
						{
							await _writer.WriteLineAsync(payload).ConfigureAwait(continueOnCapturedContext: false);
						}
					}
					finally
					{
						_writeLock.Release();
					}
				}
				catch
				{
				}
		}

		public async Task<JToken?> CallAsync(string method, object? parameters = null, int timeoutMs = 15000)
		{
			if (!IsConnected || _writer == null)
			{
				throw new OperationCanceledException("IPC disconnected.");
			}
			long id = Interlocked.Increment(ref _nextId);
			TaskCompletionSource<JToken?> tcs = new TaskCompletionSource<JToken>(TaskCreationOptions.RunContinuationsAsynchronously);
			_pending[id] = tcs;
			string payload = JsonConvert.SerializeObject(new
			{
				id = id,
				method = method,
				@params = parameters
			}, Formatting.None);
			try
			{
				await _writeLock.WaitAsync(_rootCts.Token).ConfigureAwait(continueOnCapturedContext: false);
				try
				{
					await _writer.WriteLineAsync(payload).ConfigureAwait(continueOnCapturedContext: false);
				}
				finally
				{
					_writeLock.Release();
				}
				using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(_rootCts.Token);
				timeoutCts.CancelAfter(timeoutMs);
				using (timeoutCts.Token.Register(() =>
				{
					if (_pending.TryRemove(id, out TaskCompletionSource<JToken> value2))
					{
						value2.TrySetCanceled();
					}
				}))
				{
					return await tcs.Task.ConfigureAwait(continueOnCapturedContext: false);
				}
			}
			catch
			{
				_pending.TryRemove(id, out TaskCompletionSource<JToken> _);
				throw;
			}
		}

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) != 0)
			{
				return;
			}
			try
			{
				_readerCts.Cancel();
			}
			catch
			{
			}
			CancelAllPending();
			try
			{
				_writer?.Dispose();
			}
			catch
			{
			}
			try
			{
				_reader?.Dispose();
			}
			catch
			{
			}
			try
			{
				_pipe.Dispose();
			}
			catch
			{
			}
			try
			{
				_writeLock.Dispose();
			}
			catch
			{
			}
			try
			{
				_readerCts.Dispose();
			}
			catch
			{
			}
		}
	}
}
