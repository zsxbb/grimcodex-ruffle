using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Skua.Core.Models.Converters;

public class DictionaryListConverter<TKey, TVal> : JsonConverter where TKey : notnull
{
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(List<TVal>);
    }

    public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return new List<TVal>();

        if (reader.TokenType == JsonToken.StartArray)
        {
            var arr = JArray.Load(reader);
            var list = new List<TVal>(arr.Count);
            foreach (var token in arr)
            {
                try
                {
                    var item = token.ToObject<TVal>(serializer);
                    if (item != null) list.Add(item);
                }
                catch { }
            }
            return list;
        }

        if (reader.TokenType == JsonToken.StartObject)
        {
            var obj = JObject.Load(reader);
            var list = new List<TVal>(obj.Count);
            foreach (var prop in obj.Properties())
            {
                try
                {
                    var item = prop.Value.ToObject<TVal>(serializer);
                    if (item != null) list.Add(item);
                }
                catch { }
            }
            return list;
        }

        JToken.Load(reader);
        return new List<TVal>();
    }

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        serializer.Serialize(writer, value);
    }
}
