using Cadmus.Philology.Parts;
using System;
using System.Globalization;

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
    /// Determines whether the specified entry provides a reading. This is
    /// true for all the entries except for those which are just a note.
    /// </summary>
    /// <param name="entry">The apparatus entry.</param>
    /// <returns>True if the entry is a reading.</returns>
    /// <exception cref="ArgumentNullException">entry</exception>
    public static bool IsReading(ApparatusEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsAccepted || entry.Type != ApparatusEntryType.Note;
    }

    /// <summary>
    /// Gets the full reading of the specified entry. For an addition before
    /// or after the text, this includes the text itself; else it is just the
    /// value of the entry. When the entry has a subrange, only its tokens are
    /// affected, and the rest of the text is included as it is. A subrange
    /// which is not valid or does not fit the text is ignored.
    /// </summary>
    /// <param name="entry">The apparatus entry.</param>
    /// <param name="text">The text the entry refers to.</param>
    /// <param name="separator">The separator between text and addition. This
    /// is not added when there is already a whitespace.</param>
    /// <returns>The reading, or null or empty if the entry has no value and
    /// refers to the whole text.</returns>
    /// <exception cref="ArgumentNullException">entry or text</exception>
    public static string? Get(ApparatusEntry entry, string text,
        string? separator = DEFAULT_SEPARATOR)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(text);

        if (!TryGetSubrange(entry.Subrange, text, out int start, out int end))
            return GetReading(entry, text, separator);

        return Join(text[..start],
            GetReading(entry, text[start..end], separator) ?? "",
            text[end..]);
    }

    /// <summary>
    /// Locates the portion of text corresponding to a subrange.
    /// </summary>
    /// <param name="subrange">The subrange: the ordinal number of a token
    /// (1=first), or two ordinals separated by a dash.</param>
    /// <param name="text">The text, whose tokens are separated by
    /// whitespaces.</param>
    /// <param name="start">The start index of the portion.</param>
    /// <param name="end">The end index (exclusive) of the portion.</param>
    /// <returns>False if there is no subrange, or it is not valid, or it
    /// does not fit the text.</returns>
    internal static bool TryGetSubrange(string? subrange, string text,
        out int start, out int end)
    {
        start = end = 0;
        if (string.IsNullOrWhiteSpace(subrange)) return false;

        string[] bounds = subrange.Split('-');
        if (bounds.Length > 2 ||
            !TryParseOrdinal(bounds[0], out int first) ||
            !TryParseOrdinal(bounds[^1], out int last) ||
            last < first)
        {
            return false;
        }

        int ordinal = 0, i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }
            if (++ordinal == first) start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
            if (ordinal == last)
            {
                end = i;
                return true;
            }
        }
        return false;
    }

    private static bool TryParseOrdinal(string text, out int value) =>
        int.TryParse(text.Trim(), NumberStyles.None,
            CultureInfo.InvariantCulture, out value) && value > 0;

    /// <summary>
    /// Joins a reading with the text around it, without doubling spaces.
    /// </summary>
    private static string Join(string before, string reading, string after)
    {
        // when nothing is left between spaces, one of them is enough
        if (reading.Length == 0)
        {
            return before.Length == 0
                ? after.TrimStart()
                : before.TrimEnd() + after;
        }

        if (before.Length > 0 && char.IsWhiteSpace(before[^1]))
            reading = reading.TrimStart();
        if (after.Length > 0 && char.IsWhiteSpace(after[0]))
            reading = reading.TrimEnd();
        return before + reading + after;
    }

    private static string? GetReading(ApparatusEntry entry, string text,
        string? separator)
    {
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
