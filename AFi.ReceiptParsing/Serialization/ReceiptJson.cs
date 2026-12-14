using System.Text.Json;
using System.Text.Json.Serialization;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Serialization;

/// <summary>Единые параметры JSON-контракта для адаптеров и тестов.</summary>
public static class ReceiptJson
{
    public static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            NumberHandling = JsonNumberHandling.Strict
        };
        options.Converters.Add(new OcrPointJsonConverter());
        options.Converters.Add(new JsonStringEnumConverter<ReceiptType>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
