using Newtonsoft.Json;

namespace Skua.Core.Models.Converters;

public class StringBoolConverter : JsonConverter
{
    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        writer.WriteValue(((bool)value) ? "1" : "0");
    }

    public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
    {
        if (reader.Value is bool b) return b;
        string? s = reader.Value?.ToString();
        return s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase);
    }

    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(bool);
    }
}