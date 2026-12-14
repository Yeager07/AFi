using System.Text.Json;
using System.Text.Json.Serialization;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Serialization;

internal sealed class OcrPointJsonConverter : JsonConverter<OcrPoint>
{
    public override OcrPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray ||
            !reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out var x) ||
            !reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out var y) ||
            !reader.Read() || reader.TokenType != JsonTokenType.EndArray)
            throw new JsonException("Expected OCR coordinate pair [x,y].");

        return new OcrPoint(x, y);
    }

    public override void Write(Utf8JsonWriter writer, OcrPoint value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
