using Newtonsoft.Json.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Grimoire.Botting;
using Grimoire.Game.Data;
using System;
using System.Text.RegularExpressions;

namespace Grimoire.Tools
{
    public sealed class GrimoireSerializationBinder : DefaultSerializationBinder
    {
        public static readonly GrimoireSerializationBinder Instance = new GrimoireSerializationBinder();
        private static readonly string CurrentAssemblyName = typeof(GrimoireSerializationBinder).Assembly.GetName().Name;
        // Resolve only preselected types from the running client. Never load an assembly
        // or construct a generic type from a name supplied by a configuration file.
        private static readonly Regex Metadata = new Regex(
            @",\s*(?:Version|Culture|PublicKeyToken)=[^,\]]+", RegexOptions.IgnoreCase);
        private static readonly Dictionary<string, Type> Allowed = BuildAllowed();

        private static string Key(string assembly, string name)
        {
            string simple = (assembly ?? "").Split(',')[0].Trim();
            if (simple == CurrentAssemblyName) simple = "Grimoire";
            return simple + "|" + Metadata.Replace(name, "").Replace(", " + CurrentAssemblyName, ", Grimoire");
        }

        private static Dictionary<string, Type> BuildAllowed()
        {
            var types = new Dictionary<string, Type>(StringComparer.Ordinal);
            void Add(Type t) => types[Key(t.Assembly.GetName().Name, t.FullName)] = t;
            Add(typeof(Configuration));
            Add(typeof(Skill));
            Add(typeof(Quest));
            Add(typeof(InventoryItem));
            Add(typeof(Server));
            Add(typeof(UI.SetItem));
            Add(typeof(UI.Item));
            Add(typeof(List<UI.ISetInterface>));
            Add(typeof(List<IBotCommand>));
            Add(typeof(List<Skill>));
            Add(typeof(List<Quest>));
            Add(typeof(List<InventoryItem>));
            Add(typeof(List<string>));
            Add(typeof(Dictionary<string, string>));
            Add(typeof(Botting.Commands.Misc.Statements.StatementCommand));
            Add(typeof(List<Botting.Commands.Misc.Statements.StatementCommand>));
            Type[] local;
            try { local = typeof(IBotCommand).Assembly.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException ex) { local = ex.Types; }
            foreach (var type in local)
                if (type != null && type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters &&
                    type.Namespace?.StartsWith("Grimoire.Botting.Commands.", StringComparison.Ordinal) == true &&
                    typeof(IBotCommand).IsAssignableFrom(type))
                    Add(type);
            return types;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Type> PluginCommands =
            new System.Collections.Concurrent.ConcurrentDictionary<string, Type>(StringComparer.Ordinal);

        internal static System.Reflection.Assembly RegisterCommands(System.Reflection.Assembly assembly)
        {
            Type[] types;
            try { types = assembly.GetExportedTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException ex) { types = ex.Types; }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return assembly; }
            foreach (var type in types)
            {
                if (type == null || !type.IsClass || type.IsAbstract || type.ContainsGenericParameters ||
                    !typeof(IBotCommand).IsAssignableFrom(type)) continue;
                PluginCommands[Key(assembly.GetName().Name, type.FullName)] = type;
            }
            return assembly;
        }

        public override Type BindToType(string assemblyName, string typeName)
        {
            if (typeName != null && typeName.Length <= 2048 && assemblyName?.Length <= 512 &&
                (Allowed.TryGetValue(Key(assemblyName, typeName), out var type) ||
                 PluginCommands.TryGetValue(Key(assemblyName, typeName), out type)))
                return type;
            throw new JsonSerializationException("Unsupported configuration type.");
        }

        public override void BindToName(Type serializedType, out string assemblyName, out string typeName)
        {
            base.BindToName(serializedType, out assemblyName, out typeName);
            if (string.Equals(assemblyName, CurrentAssemblyName, StringComparison.OrdinalIgnoreCase))
            {
                assemblyName = "Grimoire";
            }
            if (!string.IsNullOrEmpty(typeName) && typeName.IndexOf(CurrentAssemblyName, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                typeName = typeName.Replace(", " + CurrentAssemblyName, ", Grimoire");
            }
        }
    }

    // Preserve an unavailable command as JSON so editing unrelated steps is lossless.
    public sealed class BotCommandConverter : JsonConverter
    {
        public override bool CanConvert(Type type) => typeof(IBotCommand).IsAssignableFrom(type);

        public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
        {
            var dates = reader.DateParseHandling;
            JObject raw;
            try
            {
                reader.DateParseHandling = DateParseHandling.None;
                raw = JObject.Load(reader);
            }
            finally { reader.DateParseHandling = dates; }
            try
            {
                return raw.ToObject<IBotCommand>(serializer) ?? new PendingCommand(raw);
            }
            catch (JsonSerializationException) { return new PendingCommand(raw); }
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value is PendingCommand command) command.Raw.WriteTo(writer);
            else serializer.Serialize(writer, value);
        }

        private sealed class PendingCommand : IBotCommand
        {
            internal readonly JObject Raw;
            internal PendingCommand(JObject raw) { Raw = raw; }
            public override string ToString() => "[Unavailable] " + (Raw["$type"]?.ToString() ?? "Command");
            public Task Execute(IBotEngine instance)
            {
                var settings = new JsonSerializerSettings
                {
                    TypeNameHandling = TypeNameHandling.All,
                    SerializationBinder = GrimoireSerializationBinder.Instance
                };
                try
                {
                    var resolved = Raw.ToObject<IBotCommand>(JsonSerializer.Create(settings));
                    if (resolved != null) return resolved.Execute(instance);
                }
                catch (JsonSerializationException ex) { System.Diagnostics.Debug.WriteLine(ex); }
                instance.Stop();
                Grimoire.UI.LogForm.ExistingInstance?.AppendDebug(ToString());
                throw new InvalidOperationException(ToString());
            }
        }
    }
}
