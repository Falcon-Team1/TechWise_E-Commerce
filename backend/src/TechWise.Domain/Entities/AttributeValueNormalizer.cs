namespace TechWise.Domain.Entities;

/// <summary>
/// Derives the canonical matching key stored in <see cref="ProductFact.NormalizedValue"/>.
/// <para>
/// Normalisation is deliberately conservative: it trims, collapses internal whitespace, and
/// lower-cases. It never shortens a phrase, removes units, or maps a value to a different concept,
/// so a filter can still only match something the source actually recorded.
/// </para>
/// </summary>
public static class AttributeValueNormalizer
{
    /// <summary>Maximum stored length, aligned with the EF mapping.</summary>
    public const int MaxLength = 400;

    /// <summary>Normalises a recorded text value, or returns <c>null</c> when it is blank.</summary>
    public static string? NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var collapsed = string.Join(
            ' ',
            value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        if (collapsed.Length == 0)
        {
            return null;
        }

        var normalized = collapsed.ToLowerInvariant();
        return normalized.Length <= MaxLength ? normalized : normalized[..MaxLength];
    }

    /// <summary>Normalises a recorded boolean into the same key space as text values.</summary>
    public static string? NormalizeBoolean(bool? value) =>
        value is null ? null : value.Value ? "true" : "false";

    /// <summary>Chooses the matching key for a fact from its typed columns.</summary>
    public static string? ForFact(string? textValue, bool? booleanValue) =>
        NormalizeText(textValue) ?? NormalizeBoolean(booleanValue);

    /// <summary>True when two recorded values match under the same normalisation rules.</summary>
    public static bool Matches(string? recorded, string? candidate) =>
        string.Equals(NormalizeText(recorded), NormalizeText(candidate), StringComparison.Ordinal);
}
