using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skua.Core.Models.Items;

namespace Skua.Core.Models.Converters;

public class QuestRewardConverter : JsonConverter
{
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(List<ItemBase>);
    }

    public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return new List<ItemBase>();

        var result = new List<ItemBase>();
        if (reader.TokenType == JsonToken.StartArray)
        {
            var arr = JArray.Load(reader);
            foreach (var token in arr)
            {
                try
                {
                    var item = token.ToObject<ItemBase>(serializer);
                    if (item != null) result.Add(item);
                }
                catch { }
            }
            return result;
        }

        if (reader.TokenType == JsonToken.StartObject)
        {
            var outer = JObject.Load(reader);
            foreach (var group in outer.Properties())
            {
                if (group.Value is JObject innerObj)
                {
                    foreach (var entry in innerObj.Properties())
                    {
                        try
                        {
                            var item = entry.Value.ToObject<ItemBase>(serializer);
                            if (item != null) result.Add(item);
                        }
                        catch { }
                    }
                }
                else if (group.Value is JArray innerArr)
                {
                    foreach (var entry in innerArr)
                    {
                        try
                        {
                            var item = entry.ToObject<ItemBase>(serializer);
                            if (item != null) result.Add(item);
                        }
                        catch { }
                    }
                }
            }
            return result;
        }

        JToken.Load(reader);
        return result;
    }

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        serializer.Serialize(writer, value);
    }
}
