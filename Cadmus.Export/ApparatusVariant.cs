using System.Collections.Generic;

namespace Cadmus.Export;

/// <summary>
/// An element of the apparatus got from one or more entries of the same
/// fragment. Usually there is an element for each entry; but there can be
/// more than one entry when their variants, found in the same witness,
/// affect different words of the text.
/// </summary>
/// <param name="EntryIndexes">The indexes of the source entries in the
/// fragment.</param>
/// <param name="Text">The full reading, or null or empty for an omission.
/// </param>
/// <param name="Witnesses">The IDs of the witnesses having this reading.
/// For an element got from a single entry, these can be less than those of
/// the entry.</param>
/// <seealso cref="ApparatusVariantBuilder"/>
public sealed record ApparatusVariant(IReadOnlyList<int> EntryIndexes,
    string? Text, IReadOnlyCollection<string> Witnesses)
{
    /// <summary>
    /// Gets a value indicating whether this is got from more entries.
    /// </summary>
    public bool IsCombined => EntryIndexes.Count > 1;
}
