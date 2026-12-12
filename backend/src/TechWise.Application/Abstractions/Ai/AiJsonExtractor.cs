using System.Text.Json;

namespace TechWise.Application.Abstractions.Ai;

/// <summary>
/// Extracts the JSON object a model meant to return. Reasoning models often wrap the answer in
/// prose or repeat the requested shape before the real object, so a naive first-brace/last-brace
/// slice is not reliable. Every balanced top-level object is parsed and the one containing the most
/// expected properties wins, which keeps the caller's own validation in charge of the content.
/// </summary>
public static class AiJsonExtractor
{
    public static string Extract(string content, params string[] expectedProperties)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return content;
        }

        var text = content.Trim();
        var best = text;
        var bestScore = -1;
        var bestIndex = -1;

        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] != '{' || !TryReadObject(text, index, out var candidate))
            {
                continue;
            }

            if (!TryScore(candidate, expectedProperties, out var score))
            {
                continue;
            }

            // Prefer the object with the most expected properties. On a tie, prefer the later one:
            // reasoning usually precedes the answer, not follows it.
            if (score > bestScore || (score == bestScore && index > bestIndex))
            {
                best = candidate;
                bestScore = score;
                bestIndex = index;
            }

            index += candidate.Length - 1;
        }

        return best;
    }

    private static bool TryScore(string candidate, string[] expectedProperties, out int score)
    {
        score = 0;

        try
        {
            using var document = JsonDocument.Parse(candidate);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var property in expectedProperties)
            {
                if (document.RootElement.TryGetProperty(property, out _))
                {
                    score++;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryReadObject(string text, int start, out string candidate)
    {
        candidate = string.Empty;
        var depth = 0;
        var inString = false;
        var escaped = false;

        for (var index = start; index < text.Length; index++)
        {
            var character = text[index];

            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == '"')
                {
                    inString = false;
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    inString = true;
                    break;
                case '{':
                    depth++;
                    break;
                case '}':
                    depth--;

                    if (depth == 0)
                    {
                        candidate = text[start..(index + 1)];
                        return true;
                    }

                    break;
            }
        }

        return false;
    }
}
