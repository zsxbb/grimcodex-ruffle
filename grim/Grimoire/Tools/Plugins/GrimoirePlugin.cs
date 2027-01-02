using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Grimoire.Tools.Plugins
{
    public class GrimoirePlugin
    {
        public static List<GrimoirePlugin> LoadedPlugins = new List<GrimoirePlugin>();

        private static readonly object _resolverLock = new object();
        private static bool _resolverInstalled = false;
        private static readonly HashSet<string> _pluginDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly string _pluginPath;

        private IGrimoirePlugin _plugin;

        public string Name
        {
            get;
        }

        public string Author => _plugin?.Author ?? string.Empty;

        public string Description => _plugin?.Description ?? string.Empty;

        public string LastError
        {
            get;
            private set;
        }

        public GrimoirePlugin(string dllFilePath)
        {
            _pluginPath = dllFilePath;
            Name = Path.GetFileName(dllFilePath);
        }

        private static void EnsureAssemblyResolver(string pluginPath)
        {
            lock (_resolverLock)
            {
                string dir = Path.GetDirectoryName(pluginPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    _pluginDirs.Add(dir);
                }

                if (_resolverInstalled)
                {
                    return;
                }

                _resolverInstalled = true;
                AppDomain.CurrentDomain.AssemblyResolve += OnPluginAssemblyResolve;
            }
        }

        private static Assembly OnPluginAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                AssemblyName requested = new AssemblyName(args.Name);
                string shortName = requested.Name;
                if (string.IsNullOrEmpty(shortName))
                {
                    return null;
                }

                // Resolve host references regardless of version or legacy "Grimoire" name
                Assembly host = Assembly.GetExecutingAssembly();
                if (shortName.Equals(host.GetName().Name, StringComparison.OrdinalIgnoreCase) ||
                    shortName.Equals("GrimCodex Ruffle", StringComparison.OrdinalIgnoreCase) ||
                    shortName.Equals("Grimoire", StringComparison.OrdinalIgnoreCase))
                {
                    return host;
                }

                // Check already loaded assemblies by short name (e.g. Costura-embedded DarkUI, Newtonsoft.Json)
                foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (loaded.GetName().Name.Equals(shortName, StringComparison.OrdinalIgnoreCase))
                    {
                        return loaded;
                    }
                }

                // Search plugin directories for sibling DLLs (with x86->AnyCPU IL compatibility)
                List<string> dirs;
                lock (_resolverLock)
                {
                    dirs = _pluginDirs.ToList();
                }

                foreach (string dir in dirs)
                {
                    string candidate = Path.Combine(dir, shortName + ".dll");
                    if (File.Exists(candidate))
                    {
                        return LoadPluginAssembly(candidate);
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        /// <summary>
        /// Loads a managed plugin assembly. When running as x64 and the DLL was compiled as x86-only
        /// pure MSIL (<c>COMIMAGE_FLAGS_ILONLY | COMIMAGE_FLAGS_32BITREQUIRED</c>), clears the
        /// 32-bit-required header bit in memory so legacy x86 Grimoire plugins run natively in x64.
        /// </summary>
        internal static Assembly LoadPluginAssembly(string dllPath)
        {
            try
            {
                return GrimoireSerializationBinder.RegisterCommands(Assembly.LoadFile(dllPath));
            }
            catch (BadImageFormatException) when (Environment.Is64BitProcess)
            {
                byte[] raw = File.ReadAllBytes(dllPath);
                if (TryStrip32BitRequiredFlag(raw))
                {
                    return GrimoireSerializationBinder.RegisterCommands(Assembly.Load(raw));
                }

                throw;
            }
        }

        /// <summary>
        /// Inspects a PE image in memory and, if it is a pure IL-only .NET assembly marked
        /// 32BITREQUIRED / 32BITPREFERRED, clears those bits in the CLR CorHeader so the
        /// 64-bit CLR can load it identically to an AnyCPU assembly.
        /// </summary>
        internal static bool TryStrip32BitRequiredFlag(byte[] pe)
        {
            const uint COMIMAGE_FLAGS_ILONLY = 0x00000001;
            const uint COMIMAGE_FLAGS_32BITREQUIRED = 0x00000002;
            const uint COMIMAGE_FLAGS_STRONGNAMESIGNED = 0x00000008;
            const uint COMIMAGE_FLAGS_32BITPREFERRED = 0x00020000;

            if (pe == null || pe.Length < 0x100)
                return false;

            // DOS "MZ" signature
            if (pe[0] != (byte)'M' || pe[1] != (byte)'Z')
                return false;

            int peOff = BitConverter.ToInt32(pe, 0x3C);
            if (peOff < 0 || peOff + 24 > pe.Length)
                return false;

            // "PE\0\0"
            if (pe[peOff] != (byte)'P' || pe[peOff + 1] != (byte)'E' || pe[peOff + 2] != 0 || pe[peOff + 3] != 0)
                return false;

            ushort numSections = BitConverter.ToUInt16(pe, peOff + 6);
            ushort optHeaderSize = BitConverter.ToUInt16(pe, peOff + 20);
            int optOff = peOff + 24;
            if (optOff + optHeaderSize > pe.Length || optHeaderSize < 128)
                return false;

            ushort magic = BitConverter.ToUInt16(pe, optOff);
            int dataDirOff;
            if (magic == 0x010B) // PE32
                dataDirOff = optOff + 96;
            else if (magic == 0x020B) // PE32+
                dataDirOff = optOff + 112;
            else
                return false;

            // CLR Runtime Header is DataDirectory[14]
            int clrDirOff = dataDirOff + 14 * 8;
            if (clrDirOff + 8 > pe.Length)
                return false;

            uint clrRva = BitConverter.ToUInt32(pe, clrDirOff);
            uint clrSize = BitConverter.ToUInt32(pe, clrDirOff + 4);
            if (clrRva == 0 || clrSize < 20)
                return false;

            // Map CLR RVA to file offset via section headers
            int secOff = optOff + optHeaderSize;
            int clrFileOff = -1;
            for (int i = 0; i < numSections; i++)
            {
                int s = secOff + i * 40;
                if (s + 40 > pe.Length)
                    break;

                uint virtualSize = BitConverter.ToUInt32(pe, s + 8);
                uint virtualAddr = BitConverter.ToUInt32(pe, s + 12);
                uint rawSize = BitConverter.ToUInt32(pe, s + 16);
                uint rawPtr = BitConverter.ToUInt32(pe, s + 20);
                uint span = Math.Max(virtualSize, rawSize);
                if (clrRva >= virtualAddr && clrRva < virtualAddr + span)
                {
                    clrFileOff = (int)(rawPtr + (clrRva - virtualAddr));
                    break;
                }
            }

            if (clrFileOff < 0 || clrFileOff + 20 > pe.Length)
                return false;

            // IMAGE_COR20_HEADER.Flags is at offset +16
            uint flags = BitConverter.ToUInt32(pe, clrFileOff + 16);
            if ((flags & COMIMAGE_FLAGS_ILONLY) == 0)
            {
                // Mixed-mode C++/CLI native x86 DLL cannot be run in x64
                return false;
            }

            if ((flags & (COMIMAGE_FLAGS_32BITREQUIRED | COMIMAGE_FLAGS_32BITPREFERRED)) == 0)
            {
                return false;
            }

            uint patchedFlags = flags & ~(COMIMAGE_FLAGS_32BITREQUIRED | COMIMAGE_FLAGS_32BITPREFERRED | COMIMAGE_FLAGS_STRONGNAMESIGNED);
            byte[] flagBytes = BitConverter.GetBytes(patchedFlags);
            Buffer.BlockCopy(flagBytes, 0, pe, clrFileOff + 16, 4);

            // Clear PE optional header checksum (offset +64 in OptionalHeader)
            if (optOff + 68 <= pe.Length)
            {
                pe[optOff + 64] = 0;
                pe[optOff + 65] = 0;
                pe[optOff + 66] = 0;
                pe[optOff + 67] = 0;
            }

            return true;
        }

        private Type[] TryGetTypes(Assembly asm)
        {
            try
            {
                return asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where((Type t) => t != null).ToArray();
            }
        }

        public bool Load()
        {
            try
            {
                if (!File.Exists(_pluginPath))
                {
                    LastError = "Could not find file: " + _pluginPath;
                    return false;
                }
                EnsureAssemblyResolver(_pluginPath);
                Assembly asm = LoadPluginAssembly(_pluginPath);
                Type[] source;
                if ((source = TryGetTypes(asm)) == null)
                {
                    LastError = "Unable to retrieve any types in the assembly.";
                    return false;
                }
                Type type;
                if ((type = source.FirstOrDefault((Type t) => t.IsDefined(typeof(GrimoirePluginEntry), inherit: true))) == null)
                {
                    LastError = "Could not find a class marked with the GrimoirePluginEntry attribute.";
                    return false;
                }
                _plugin = (IGrimoirePlugin)Activator.CreateInstance(type);
                _plugin.Load();
                LoadedPlugins.Add(this);
                return true;
            }
            catch (Exception ex)
            {
                LastError = "Failure! This is either not a Grimoire plugin, or its code does not conform to the Grimoire standard.\n" + ex.Message + "\n" + ex.StackTrace;
                Console.WriteLine("msg: " + ex.Message);
                Console.WriteLine("stack: " + ex.StackTrace);
                Console.WriteLine("strng: " + ex.ToString());
                return false;
            }
        }

        public bool Unload()
        {
            try
            {
                _plugin.Unload();
                LoadedPlugins.Remove(this);
                return true;
            }
            catch (Exception ex)
            {
                LastError = "Failed to unload plugin!\n" + ex.Message + "\n" + ex.StackTrace;
                return false;
            }
        }
    }
}