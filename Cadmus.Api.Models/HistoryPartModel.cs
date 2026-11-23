using Cadmus.Core.Storage;
using System;
using System.Text.Json;

namespace Cadmus.Api.Models;

/// <summary>
/// A history part with its content, as returned by the API.
/// </summary>
public sealed class HistoryPartModel
{
    /// <summary>
    /// The history part's ID.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// The ID of the part this history part refers to.
    /// </summary>
    public string ReferenceId { get; set; } = "";

    /// <summary>
    /// The ID of the part's item.
    /// </summary>
    public string? ItemId { get; set; }

    /// <summary>
    /// The part's type ID.
    /// </summary>
    public string? TypeId { get; set; }

    /// <summary>
    /// The part's role ID.
    /// </summary>
    public string? RoleId { get; set; }

    /// <summary>
    /// The part's creation time.
    /// </summary>
    public DateTime TimeCreated { get; set; }

    /// <summary>
    /// The part's creator ID.
    /// </summary>
    public string CreatorId { get; set; } = "";

    /// <summary>
    /// The time this version was saved.
    /// </summary>
    public DateTime TimeModified { get; set; }

    /// <summary>
    /// The ID of the user who saved this version.
    /// </summary>
    public string UserId { get; set; } = "";

    /// <summary>
    /// The edit status.
    /// </summary>
    public EditStatus Status { get; set; }

    /// <summary>
    /// The part as it was saved in this version.
    /// </summary>
    public JsonElement Part { get; set; }
}
