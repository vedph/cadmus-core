using System;

namespace Cadmus.Core.Storage;

/// <summary>
/// A history part with its raw content, i.e. the JSON code representing
/// the part as it was saved. Unlike <see cref="HistoryPart{T}"/>, this does
/// not require the part to be instantiated from its type, so it can be used
/// for any part, including parts whose type is not known to the caller.
/// </summary>
public class HistoryPartContent
{
    /// <summary>
    /// Gets the history part's information.
    /// </summary>
    public HistoryPartInfo Info { get; }

    /// <summary>
    /// Gets the JSON code representing the part.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HistoryPartContent"/>
    /// class.
    /// </summary>
    /// <param name="info">The history part's information.</param>
    /// <param name="content">The JSON code representing the part.</param>
    /// <exception cref="ArgumentNullException">info or content</exception>
    public HistoryPartContent(HistoryPartInfo info, string content)
    {
        Info = info ?? throw new ArgumentNullException(nameof(info));
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>
    /// Converts to string.
    /// </summary>
    /// <returns>String.</returns>
    public override string ToString()
    {
        return Info.ToString();
    }
}
