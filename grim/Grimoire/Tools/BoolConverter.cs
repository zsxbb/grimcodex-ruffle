using Newtonsoft.Json;
using System;

namespace Grimoire.Tools
{
    public class BoolConverter : JsonConverter
    {
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            writer.WriteValue(((bool)value) ? 1 : 0);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.Value == null)
                return false;
            if (reader.Value is bool b)
                return b;
            string val = reader.Value.ToString().Trim().ToLowerInvariant();
            return val == "1" || val == "true";
        }

        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(bool);
        }
    }
}