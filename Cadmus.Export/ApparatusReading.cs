using Cadmus.Philology.Parts;
using System;

namespace Cadmus.Export;

/// <summary>
/// Helper for getting the full reading of an apparatus entry. This is shared
/// by all the components dealing with apparatus, so that they treat entries
/// in the same way.
/// </summary>
public static class ApparatusReading
{
    /// <summary>
    /// The default separator between the text and an addition.
    /// </summary>
    public const string DEFAULT_SEPARATOR = " ";

    /// <summary>
    /// Gets the full reading of the specified entry. For an addition before
    /// or after the text, this includes the text itself; else it is just the
    /// value of the entry.
    /// </summary>
    /// <param name="entry">The apparatus entry.</param>
    /// <param name="text">The text the entry refers to.</param>
    /// <param name="separator">The separator between text and addition. This
    /// is not added when there is already a whitespace.</param>
    /// <returns>The reading, or null or empty if the entry has no value.
    /// </returns>
    /// <exception cref="ArgumentNullException">entry or text</exception>
    public static string? Get(ApparatusEntry entry, string text,
        string? separator = DEFAULT_SEPARATOR)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrEmpty(entry.Value)) return entry.Value;

        (string left, string right) = entry.Type switch
        {
            ApparatusEntryType.AdditionBefore => (entry.Value, text),
            ApparatusEntryType.AdditionAfter => (text, entry.Value),
            _ => (entry.Value, "")
        };
        if (left.Length == 0 || right.Length == 0) return left + right;

        return char.IsWhiteSpace(left[^1]) || char.IsWhiteSpace(right[0])
            ? left + right
            : left + separator + right;
    }
}
