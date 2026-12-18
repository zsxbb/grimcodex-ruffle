using Newtonsoft.Json;
using System;
using System.Globalization;

namespace Grimoire.Tools
{
    /// <summary>
    /// Deserializes JSON integers leniently, accepting whole-number floats (e.g. "1000000000.0")
    /// emitted by Ruffle AVM2 for integers outside the 29-bit int range, numeric strings, and nulls.
    /// </summary>
    public class LenientIntConverter : JsonConverter
    {
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            writer.WriteValue(value ?? 0);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null || reader.TokenType == JsonToken.Undefined || reader.Value == null)
                return 0;

            if (reader.Value is long l)
                return ClampToInt(l);

            if (reader.Value is int i)
                return i;

            if (reader.Value is double d)
                return ClampToInt(d);

            if (reader.Value is decimal dec)
                return ClampToInt((double)dec);

            return Parse(reader.Value.ToString(), 0);
        }

        public static int Parse(string raw, int fallback = 0)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;

            string trimmed = raw.Trim().Trim('"');
            if (string.IsNullOrEmpty(trimmed) ||
                trimmed.Equals("null", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("undefined", StringComparison.OrdinalIgnoreCase))
            {
                return fallback;
            }

            if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedLong))
                return ClampToInt(parsedLong);

            if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double parsedDouble))
                return ClampToInt(parsedDouble);

            return fallback;
        }

        public static bool TryParse(string raw, out int result)
        {
            result = 0;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string trimmed = raw.Trim().Trim('"');
            if (string.IsNullOrEmpty(trimmed) ||
                trimmed.Equals("null", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("undefined", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedLong))
            {
                result = ClampToInt(parsedLong);
                return true;
            }

            if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double parsedDouble) &&
                !double.IsNaN(parsedDouble) && !double.IsInfinity(parsedDouble))
            {
                result = ClampToInt(parsedDouble);
                return true;
            }

            return false;
        }

        private static int ClampToInt(long value)
        {
            if (value >= int.MaxValue) return int.MaxValue;
            if (value <= int.MinValue) return int.MinValue;
            return (int)value;
        }

        private static int ClampToInt(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return 0;
            double truncated = Math.Truncate(value);
            if (truncated >= int.MaxValue) return int.MaxValue;
            if (truncated <= int.MinValue) return int.MinValue;
            return (int)truncated;
        }

        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(int);
        }
    }
}
