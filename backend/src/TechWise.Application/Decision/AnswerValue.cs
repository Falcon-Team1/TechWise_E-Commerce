using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TechWise.Application.Decision;

/// <summary>
/// A guided-answer value. Single-select, numeric, range, boolean and free-text questions send one
/// value; multi-select questions send several. The deterministic mapper receives the same shape for
/// every answer, while the question's semantics remain declared by <see cref="InterviewQuestion.Kind"/>.
/// </summary>
[JsonConverter(typeof(AnswerValueConverter))]
public sealed record AnswerValue(IReadOnlyList<string> Values)
{
    public static readonly AnswerValue Empty = new(Array.Empty<string>());

    public string? First =>
        Values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    public IReadOnlyList<string> NonEmpty =>
        Values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .ToList();
}

/// <summary>Accepts either a JSON string/number/boolean or an array of those values.</summary>
public sealed class AnswerValueConverter : JsonConverter<AnswerValue>
{
    public override AnswerValue Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return AnswerValue.Empty;
            case JsonTokenType.String:
                return new AnswerValue([reader.GetString() ?? string.Empty]);
            case JsonTokenType.Number:
                return new AnswerValue([reader.GetDecimal().ToString(CultureInfo.InvariantCulture)]);
            case JsonTokenType.True:
                return new AnswerValue(["true"]);
            case JsonTokenType.False:
                return new AnswerValue(["false"]);
            case JsonTokenType.StartArray:
            {
                var values = new List<string>();

                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    switch (reader.TokenType)
                    {
                        case JsonTokenType.String:
                            values.Add(reader.GetString() ?? string.Empty);
                            break;
                        case JsonTokenType.Number:
                            values.Add(reader.GetDecimal().ToString(CultureInfo.InvariantCulture));
                            break;
                        case JsonTokenType.True:
                            values.Add("true");
                            break;
                        case JsonTokenType.False:
                            values.Add("false");
                            break;
                        case JsonTokenType.Null:
                            break;
                        default:
                            throw new JsonException("An answer array may only contain scalar values.");
                    }
                }

                return new AnswerValue(values);
            }
            default:
                throw new JsonException("An answer must be a scalar value or an array of scalar values.");
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        AnswerValue value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(value);

        var values = value.NonEmpty;

        if (values.Count == 1)
        {
            writer.WriteStringValue(values[0]);
            return;
        }

        writer.WriteStartArray();
        foreach (var item in values)
        {
            writer.WriteStringValue(item);
        }
        writer.WriteEndArray();
    }
}
