using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// Reads an Odoo text field of the order status answer without ever failing: a string as it is, a number as its
/// invariant text, and <c>false</c>, <c>null</c>, <c>true</c>, an object or an array as null. One field of an
/// unexpected shape must not keep the whole answer unread (the progress and the shipments both depend on it).
/// </summary>
public class OdooTextJsonConverter : JsonConverter<string>
{
    public override bool HandleNull => true;

    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                return reader.TryGetDecimal(out var number)
                    ? number.ToString(CultureInfo.InvariantCulture)
                    : reader.GetDouble().ToString(CultureInfo.InvariantCulture);
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        if (value == null)
            writer.WriteBooleanValue(false);
        else
            writer.WriteStringValue(value);
    }
}

/// <summary>
/// Reads an Odoo number of the order status answer without ever failing: a number, a string holding an invariant
/// number, or null for anything else (<c>false</c>, <c>null</c>, an object, an array).
/// </summary>
public class OdooNumberJsonConverter : JsonConverter<decimal?>
{
    public override bool HandleNull => true;

    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                if (reader.TryGetDecimal(out var number))
                    return number;
                return null;
            case JsonTokenType.String:
                return decimal.TryParse(reader.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : null;
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is decimal number)
            writer.WriteNumberValue(number);
        else
            writer.WriteBooleanValue(false);
    }
}

/// <summary>
/// Reads a list of the order status answer without ever failing: an array as a list, anything else (<c>false</c>,
/// <c>null</c>, an object, a value) as an empty list. A string element reads as <see cref="OdooTextJsonConverter"/>
/// does, and one that reads as null is dropped; an element of a list of objects that is not an object is skipped.
/// </summary>
public class OdooListJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(List<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var elementType = typeToConvert.GetGenericArguments()[0];
        if (elementType == typeof(string))
            return new OdooTextListJsonConverter();

        return (JsonConverter)Activator.CreateInstance(typeof(OdooObjectListJsonConverter<>).MakeGenericType(elementType));
    }

    /// <summary>
    /// A list of texts: each element read leniently, empty ones dropped.
    /// </summary>
    protected class OdooTextListJsonConverter : JsonConverter<List<string>>
    {
        private static readonly OdooTextJsonConverter TextConverter = new();

        public override bool HandleNull => true;

        public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var list = new List<string>();
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                reader.Skip();
                return list;
            }

            if (reader.TokenType != JsonTokenType.StartArray)
                return list;

            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                var text = TextConverter.Read(ref reader, typeof(string), options);
                if (!string.IsNullOrEmpty(text))
                    list.Add(text);
            }

            return list;
        }

        public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var text in value ?? new List<string>())
                writer.WriteStringValue(text);
            writer.WriteEndArray();
        }
    }

    /// <summary>
    /// A list of objects: each object read with its class's own (lenient) fields, any other element skipped.
    /// </summary>
    protected class OdooObjectListJsonConverter<T> : JsonConverter<List<T>>
    {
        public override bool HandleNull => true;

        public override List<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var list = new List<T>();
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                reader.Skip();
                return list;
            }

            if (reader.TokenType != JsonTokenType.StartArray)
                return list;

            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType == JsonTokenType.StartObject)
                {
                    var item = JsonSerializer.Deserialize<T>(ref reader, options);
                    if (item != null)
                        list.Add(item);
                }
                else if (reader.TokenType == JsonTokenType.StartArray)
                    reader.Skip();
            }

            return list;
        }

        public override void Write(Utf8JsonWriter writer, List<T> value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var item in value ?? new List<T>())
                JsonSerializer.Serialize(writer, item, options);
            writer.WriteEndArray();
        }
    }
}

/// <summary>
/// Reads a nested object of the order status answer without ever failing: an object with its class's own (lenient)
/// fields, anything else (<c>false</c>, <c>null</c>, a value, an array) as null.
/// </summary>
public class OdooObjectJsonConverter<T> : JsonConverter<T> where T : class
{
    public override bool HandleNull => true;

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartObject)
            return JsonSerializer.Deserialize<T>(ref reader, options);

        if (reader.TokenType == JsonTokenType.StartArray)
            reader.Skip();

        return null;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        if (value == null)
            writer.WriteBooleanValue(false);
        else
            JsonSerializer.Serialize(writer, value, options);
    }
}
