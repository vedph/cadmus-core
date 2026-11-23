using Cadmus.Core.Storage;
using System;
using System.ComponentModel.DataAnnotations;

namespace Cadmus.Api.Models;

/// <summary>
/// Filter for the history of a single item or part. The reference ID
/// (i.e. the ID of the item or part) is provided by the route.
/// </summary>
public sealed class HistoryFilterModel
{
    /// <summary>
    /// The page number (1-N).
    /// </summary>
    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; }

    /// <summary>
    /// The page size (1-100).
    /// </summary>
    [Range(1, 100)]
    public int PageSize { get; set; }

    /// <summary>
    /// The minimum modified time (inclusive).
    /// </summary>
    public DateTime? MinModified { get; set; }

    /// <summary>
    /// The maximum modified time (inclusive).
    /// </summary>
    public DateTime? MaxModified { get; set; }

    /// <summary>
    /// The optional user ID to match.
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>
    /// The optional edit status to match.
    /// </summary>
    public EditStatus? Status { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HistoryFilterModel"/>
    /// class.
    /// </summary>
    public HistoryFilterModel()
    {
        PageNumber = 1;
        PageSize = 20;
    }
}
