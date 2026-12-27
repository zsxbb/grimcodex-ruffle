using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace CodexSkuaRunner.Compiler
{
	public static class ScriptCompiler
	{
		private const int MaxCacheFiles = 40;

		private const string GlobalUsingsSource = "global using System;\nglobal using System.Collections.Generic;\nglobal using System.IO;\nglobal using System.Linq;\nglobal using System.Net.Http;\nglobal using System.Threading;\nglobal using System.Threading.Tasks;\nglobal using MethodInvoker = System.Windows.Forms.MethodInvoker;";

		private static readonly Regex IncludeRegex = new Regex("^\\s*//\\s*cs_include\\s+(.+?)\\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

		private static readonly Regex CommentBlockRegex = new Regex("/\\*.*?\\*/", RegexOptions.Compiled | RegexOptions.Singleline);

		public static CompileResult Compile(string entryPath, string scriptsRoot, string cacheDir)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			List<string> list = new List<string>();
			List<string> list2 = new List<string>();
			HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			CollectSources(entryPath, scriptsRoot, visited, list2, list);
			if (list.Count > 0)
			{
				return new CompileResult(Success: false, null, CacheHit: false, list2.Count, stopwatch.ElapsedMilliseconds, list);
			}
			Directory.CreateDirectory(cacheDir);
			string text = ComputeBundleHash(list2);
			string text2 = Path.Combine(cacheDir, "skua_" + text + ".dll");
			if (File.Exists(text2))
			{
				try
				{
					File.SetLastWriteTimeUtc(text2, DateTime.UtcNow);
					Assembly assembly = LoadAssembly(text2);
					return new CompileResult(Success: true, assembly, CacheHit: true, list2.Count, stopwatch.ElapsedMilliseconds, list);
				}
				catch
				{
					try
					{
						File.Delete(text2);
					}
					catch
					{
					}
				}
			}
			CSharpParseOptions options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
			List<SyntaxTree> list3 = new List<SyntaxTree>(list2.Count + 1) { CSharpSyntaxTree.ParseText("global using System;\nglobal using System.Collections.Generic;\nglobal using System.IO;\nglobal using System.Linq;\nglobal using System.Net.Http;\nglobal using System.Threading;\nglobal using System.Threading.Tasks;\nglobal using MethodInvoker = System.Windows.Forms.MethodInvoker;", options, "__GlobalUsings.g.cs", Encoding.UTF8) };
			foreach (string item in list2)
			{
				string text3 = File.ReadAllText(item, Encoding.UTF8);
				list3.Add(CSharpSyntaxTree.ParseText(text3, options, item, Encoding.UTF8));
			}
			List<MetadataReference> references = CollectReferences();
			CSharpCompilationOptions options2 = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, reportSuppressedDiagnostics: false, null, null, null, null, OptimizationLevel.Release);
			CSharpCompilation compilation = CSharpCompilation.Create("SkuaScript_" + text.Substring(0, 12), list3, references, options2);
			string text4 = text2 + ".tmp";
			EmitResult emitResult = compilation.Emit(text4);
			if (!emitResult.Success)
			{
				try
				{
					if (File.Exists(text4))
					{
						File.Delete(text4);
					}
				}
				catch
				{
				}
				foreach (Diagnostic item2 in emitResult.Diagnostics.Where((Diagnostic d) => d.Severity == DiagnosticSeverity.Error).Take(40))
				{
					FileLinePositionSpan lineSpan = item2.Location.GetLineSpan();
					string value = (string.IsNullOrEmpty(lineSpan.Path) ? "" : Path.GetFileName(lineSpan.Path));
					int value2 = lineSpan.StartLinePosition.Line + 1;
					int value3 = lineSpan.StartLinePosition.Character + 1;
					list.Add($"{value}({value2},{value3}): {item2.Id}: {item2.GetMessage()}");
				}
				return new CompileResult(Success: false, null, CacheHit: false, list2.Count, stopwatch.ElapsedMilliseconds, list);
			}
			File.Move(text4, text2, overwrite: true);
			PruneCache(cacheDir);
			Assembly assembly2 = LoadAssembly(text2);
			return new CompileResult(Success: true, assembly2, CacheHit: false, list2.Count, stopwatch.ElapsedMilliseconds, list);
		}

		private static Assembly LoadAssembly(string dllPath)
		{
			return AssemblyLoadContext.Default.LoadFromAssemblyPath(dllPath);
		}

		private static void CollectSources(string filePath, string scriptsRoot, HashSet<string> visited, List<string> ordered, List<string> errors)
		{
			string fullPath = Path.GetFullPath(filePath);
			if (!visited.Add(fullPath))
			{
				return;
			}
			if (!File.Exists(fullPath))
			{
				errors.Add("Missing included file: " + fullPath);
				return;
			}
			string input = File.ReadAllText(fullPath, Encoding.UTF8);
			string input2 = CommentBlockRegex.Replace(input, string.Empty);
			foreach (Match item in IncludeRegex.Matches(input2))
			{
				string text = item.Groups[1].Value.Trim().Trim('"', '\'');
				if (!string.IsNullOrWhiteSpace(text))
				{
					string text2 = ResolveIncludePath(text, Path.GetDirectoryName(fullPath) ?? scriptsRoot, scriptsRoot);
					if (!File.Exists(text2))
					{
						errors.Add($"Cannot resolve //cs_include '{text}' from {Path.GetFileName(fullPath)} (checked {text2})");
					}
					else
					{
						CollectSources(text2, scriptsRoot, visited, ordered, errors);
					}
				}
			}
			ordered.Add(fullPath);
		}

		private static string ResolveIncludePath(string raw, string currentDir, string scriptsRoot)
		{
			string text = raw.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
			if (Path.IsPathRooted(text) && File.Exists(text))
			{
				return Path.GetFullPath(text);
			}
			string text2 = text;
			if (text2.StartsWith("Scripts" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
			{
				string text3 = text2;
				int length = ("Scripts" + Path.DirectorySeparatorChar).Length;
				text2 = text3.Substring(length, text3.Length - length);
			}
			string[] array = new string[4]
			{
				Path.Combine(scriptsRoot, text2),
				Path.Combine(scriptsRoot, text),
				Path.Combine(currentDir, text),
				Path.Combine(currentDir, text2)
			};
			string[] array2 = array;
			foreach (string path in array2)
			{
				if (File.Exists(path))
				{
					return Path.GetFullPath(path);
				}
			}
			return Path.GetFullPath(array[0]);
		}

		private static string ComputeBundleHash(List<string> files)
		{
			using SHA256 sHA = SHA256.Create();
			byte[] bytes = Encoding.UTF8.GetBytes($"CodexSkuaRunner-v1|{typeof(ScriptCompiler).Assembly.ManifestModule.ModuleVersionId}\n");
			sHA.TransformBlock(bytes, 0, bytes.Length, null, 0);
			foreach (string item in files.OrderBy((string f) => f, StringComparer.OrdinalIgnoreCase))
			{
				byte[] bytes2 = Encoding.UTF8.GetBytes(item.ToLowerInvariant() + "\n");
				sHA.TransformBlock(bytes2, 0, bytes2.Length, null, 0);
				byte[] array = File.ReadAllBytes(item);
				sHA.TransformBlock(array, 0, array.Length, null, 0);
			}
			sHA.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
			return Convert.ToHexString(sHA.Hash).ToLowerInvariant().Substring(0, 24);
		}

		private static List<MetadataReference> CollectReferences()
		{
			HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<MetadataReference> refs = new List<MetadataReference>();
			string[] array;
			if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string text)
			{
				array = text.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < array.Length; i++)
				{
					TryAdd(array[i]);
				}
			}
			string baseDirectory = AppContext.BaseDirectory;
			array = new string[7] { "Skua.Core.Interfaces.dll", "Skua.Core.Models.dll", "Skua.Core.Utils.dll", "Newtonsoft.Json.dll", "CommunityToolkit.Mvvm.dll", "Microsoft.Extensions.DependencyInjection.Abstractions.dll", "CodexSkuaRunner.dll" };
			foreach (string path in array)
			{
				TryAdd(Path.Combine(baseDirectory, path));
			}
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (Assembly assembly in assemblies)
			{
				if (!assembly.IsDynamic)
				{
					TryAdd(assembly.Location);
				}
			}
			return refs;
			void TryAdd(string? text2)
			{
				if (!string.IsNullOrWhiteSpace(text2) && File.Exists(text2))
				{
					string fullPath = Path.GetFullPath(text2);
					if (added.Add(fullPath))
					{
						try
						{
							refs.Add(MetadataReference.CreateFromFile(fullPath));
						}
						catch
						{
						}
					}
				}
			}
		}

		private static void PruneCache(string cacheDir)
		{
			try
			{
				foreach (FileInfo item in (from f in new DirectoryInfo(cacheDir).GetFiles("skua_*.dll")
					orderby f.LastWriteTimeUtc descending
					select f).Skip(40).ToList())
				{
					try
					{
						item.Delete();
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
		}
	}
}
