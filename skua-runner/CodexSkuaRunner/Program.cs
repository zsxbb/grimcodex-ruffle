using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using CodexSkuaRunner.Bridge;
using CodexSkuaRunner.Compiler;
using CodexSkuaRunner.Ipc;
using CodexSkuaRunner.Runtime;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner
{
	internal static class Program
	{
		[STAThread]
		private static int Main(string[] args)
		{
			Console.OutputEncoding = Encoding.UTF8;
			string text = null;
			string text2 = null;
			string text3 = null;
			string text4 = null;
			bool flag = false;
			for (int i = 0; i < args.Length; i++)
			{
				switch (args[i])
				{
				case "--entry":
					if (i + 1 < args.Length)
					{
						text = args[++i];
					}
					break;
				case "--pipe":
					if (i + 1 < args.Length)
					{
						text2 = args[++i];
					}
					break;
				case "--scripts-root":
					if (i + 1 < args.Length)
					{
						text3 = args[++i];
					}
					break;
				case "--cache-dir":
					if (i + 1 < args.Length)
					{
						text4 = args[++i];
					}
					break;
				case "--compile-only":
					flag = true;
					break;
				}
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				Console.Error.WriteLine("Missing --entry <script.cs>");
				return 2;
			}
			text = Path.GetFullPath(text);
			if (!File.Exists(text))
			{
				Console.Error.WriteLine("Script file not found: " + text);
				return 2;
			}
			text3 = ((!string.IsNullOrWhiteSpace(text3)) ? Path.GetFullPath(text3) : InferScriptsRoot(text));
			text4 = ((!string.IsNullOrWhiteSpace(text4)) ? Path.GetFullPath(text4) : Path.Combine(text3, ".cache"));
			try
			{
				CompileResult compileResult = ScriptCompiler.Compile(text, text3, text4);
				if (!compileResult.Success || compileResult.Assembly == null)
				{
					Console.Error.WriteLine("[Skua Compile Error]");
					foreach (string error in compileResult.Errors)
					{
						Console.Error.WriteLine("  " + error);
					}
					return 3;
				}
				if (compileResult.CacheHit)
				{
					Console.WriteLine($"[Skua] Compiled (cache hit): {Path.GetFileName(text)} ({compileResult.SourceCount} file(s))");
				}
				else
				{
					Console.WriteLine($"[Skua] Compiled {Path.GetFileName(text)} ({compileResult.SourceCount} file(s), {compileResult.ElapsedMs} ms)");
				}
				if (flag)
				{
					return 0;
				}
				if (string.IsNullOrWhiteSpace(text2))
				{
					Console.Error.WriteLine("Missing --pipe <name> for execution.");
					return 2;
				}
				CancellationTokenSource cts = new CancellationTokenSource();
				try
				{
					Console.CancelKeyPress += (object? _, ConsoleCancelEventArgs e) =>
					{
						e.Cancel = true;
						cts.Cancel();
					};
					using IpcClient ipcClient = new IpcClient(text2, cts);
					ipcClient.ConnectAsync(TimeSpan.FromSeconds(10.0), cts.Token).GetAwaiter().GetResult();
					RunnerLogService runnerLogService = new RunnerLogService((string msg) =>
					{
						Console.WriteLine(msg);
					});
					RuntimeServices.Configure(runnerLogService, text3);
					ScriptInterfaceImpl bot = new ScriptInterfaceImpl(ipcClient, runnerLogService, text3, text, cts);
					try
					{
						typeof(IScriptInterface).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[1] { bot });
						ipcClient.EventReceived += (string evt, string? data) =>
						{
							switch (evt)
							{
							case "stop":
								bot.RequestStop();
								break;
							case "packet.server":
								if (data != null)
								{
									bot.DispatchServerPacket(data);
								}
								break;
							case "packet.client":
								if (data != null)
								{
									bot.DispatchClientPacket(data);
								}
								break;
							case "flash.call":
								if (data != null)
								{
									bot.DispatchFlashCall(data);
								}
								break;
							}
						};
						Type type = FindEntryType(compileResult.Assembly);
						if (type == null)
						{
							Console.Error.WriteLine("[Skua Runtime Error] Could not find a class with method ScriptMain(IScriptInterface).");
							return 4;
						}
						MethodInfo methodInfo = type.GetMethod("ScriptMain", new Type[1] { typeof(IScriptInterface) }) ?? type.GetMethod("ScriptMain", Type.EmptyTypes);
						if (methodInfo == null)
						{
							Console.Error.WriteLine("[Skua Runtime Error] ScriptMain signature not supported.");
							return 4;
						}
						object obj = Activator.CreateInstance(type);
						bot.LoadScriptOptions(obj, text3, text);
						Console.WriteLine("[Skua] Running " + type.Name + ".ScriptMain...");
						object[] parameters = ((methodInfo.GetParameters().Length != 1) ? Array.Empty<object>() : new object[1] { bot });
						methodInfo.Invoke(obj, parameters);
						Console.WriteLine("[Skua] Script stopped.");
						return 0;
					}
					finally
					{
						if (bot != null)
						{
							((IDisposable)bot).Dispose();
						}
					}
				}
				finally
				{
					if (cts != null)
					{
						((IDisposable)cts).Dispose();
					}
				}
			}
			catch (OperationCanceledException)
			{
				Console.WriteLine("[Skua] Script stopped.");
				return 0;
			}
			catch (TargetInvocationException ex2) when (ex2.InnerException is OperationCanceledException)
			{
				Console.WriteLine("[Skua] Script stopped.");
				return 0;
			}
			catch (TargetInvocationException ex3)
			{
				Exception ex4 = ex3.InnerException ?? ex3;
				Console.Error.WriteLine("[Skua Runtime Error] " + ex4.GetType().Name + ": " + ex4.Message);
				if (!string.IsNullOrWhiteSpace(ex4.StackTrace))
				{
					Console.Error.WriteLine(ex4.StackTrace);
				}
				return 1;
			}
			catch (Exception ex5)
			{
				Console.Error.WriteLine("[Skua Runtime Error] " + ex5.GetType().Name + ": " + ex5.Message);
				return 1;
			}
		}

		private static Type? FindEntryType(Assembly assembly)
		{
			Type[] types = assembly.GetTypes();
			foreach (Type type in types)
			{
				if (!type.IsAbstract && !type.IsInterface && type.GetMethod("ScriptMain", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public) != null && !type.Name.StartsWith("Core", StringComparison.OrdinalIgnoreCase))
				{
					return type;
				}
			}
			types = assembly.GetTypes();
			foreach (Type type2 in types)
			{
				if (!type2.IsAbstract && !type2.IsInterface && type2.GetMethod("ScriptMain", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public) != null)
				{
					return type2;
				}
			}
			return null;
		}

		private static string InferScriptsRoot(string entryPath)
		{
			string directoryName = Path.GetDirectoryName(entryPath);
			while (!string.IsNullOrEmpty(directoryName))
			{
				if (File.Exists(Path.Combine(directoryName, "CoreBots.cs")) || File.Exists(Path.Combine(directoryName, "scripts.json")))
				{
					return directoryName;
				}
				directoryName = Path.GetDirectoryName(directoryName);
			}
			return Path.GetDirectoryName(entryPath) ?? AppContext.BaseDirectory;
		}
	}
}
