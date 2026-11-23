using System;
using System.Text.Json;
using System.Threading.Tasks;
using Cadmus.Api.Models;
using Cadmus.Core;
using Cadmus.Core.Storage;
using Fusi.Tools.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cadmus.Api.Controllers;

/// <summary>
/// Edit history controller. This provides read-only access to the history
/// of items and parts. Every time an item or part is saved, its saved state
/// is stored in history; so, the history of an item or part is the list of
/// all its saved states, the newest being the current one. To restore a
/// state, just save it again as the item or part, using the usual items
/// and parts endpoints.
/// </summary>
[Authorize]
[ApiController]
public sealed class HistoryController : ControllerBase
{
    private readonly IRepositoryProvider _repositoryProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="HistoryController"/>
    /// class.
    /// </summary>
    /// <param name="repositoryProvider">The repository provider.</param>
    /// <exception cref="ArgumentNullException">repositoryProvider</exception>
    public HistoryController(IRepositoryProvider repositoryProvider)
    {
        _repositoryProvider = repositoryProvider ??
            throw new ArgumentNullException(nameof(repositoryProvider));
    }

    /// <summary>
    /// Gets the specified page of the history of the item with the specified
    /// ID, sorted by time (newest first).
    /// </summary>
    /// <param name="id">The item's ID.</param>
    /// <param name="filter">The filter.</param>
    /// <returns>Page of history items.</returns>
    [HttpGet("api/items/{id}/history")]
    [Produces("application/json")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<DataPage<HistoryItemInfo>>> GetItemHistory(
        [FromRoute] string id,
        [FromQuery] HistoryFilterModel filter)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        ICadmusRepository repository = _repositoryProvider.CreateRepository();
        DataPage<HistoryItemInfo> page = await repository.GetHistoryItemsAsync(
            new HistoryItemFilter
            {
                ReferenceId = id,
                PageNumber = filter.PageNumber,
                PageSize = filter.PageSize,
                MinModified = filter.MinModified,
                MaxModified = filter.MaxModified,
                UserId = filter.UserId,
                Status = filter.Status
            });
        return Ok(page);
    }

    /// <summary>
    /// Gets the history item with the specified ID.
    /// </summary>
    /// <param name="id">The history item's ID (not the item's ID).</param>
    /// <returns>History item.</returns>
    [HttpGet("api/history/items/{id}")]
    [Produces("application/json")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<HistoryItem>> GetHistoryItem(
        [FromRoute] string id)
    {
        ICadmusRepository repository = _repositoryProvider.CreateRepository();
        HistoryItem? item = await repository.GetHistoryItemAsync(id);
        if (item == null) return NotFound();
        return Ok(item);
    }

    /// <summary>
    /// Gets the specified page of the history of the part with the specified
    /// ID, sorted by time (newest first).
    /// </summary>
    /// <param name="id">The part's ID.</param>
    /// <param name="filter">The filter.</param>
    /// <returns>Page of history parts.</returns>
    [HttpGet("api/parts/{id}/history")]
    [Produces("application/json")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<DataPage<HistoryPartInfo>>> GetPartHistory(
        [FromRoute] string id,
        [FromQuery] HistoryFilterModel filter)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        ICadmusRepository repository = _repositoryProvider.CreateRepository();
        DataPage<HistoryPartInfo> page = await repository.GetHistoryPartsAsync(
            new HistoryPartFilter
            {
                ReferenceId = id,
                PageNumber = filter.PageNumber,
                PageSize = filter.PageSize,
                MinModified = filter.MinModified,
                MaxModified = filter.MaxModified,
                UserId = filter.UserId,
                Status = filter.Status
            });
        return Ok(page);
    }

    /// <summary>
    /// Gets the history part with the specified ID, with the part as it was
    /// saved in its <c>part</c> property.
    /// </summary>
    /// <param name="id">The history part's ID (not the part's ID).</param>
    /// <returns>History part.</returns>
    [HttpGet("api/history/parts/{id}")]
    [Produces("application/json")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<HistoryPartModel>> GetHistoryPart(
        [FromRoute] string id)
    {
        ICadmusRepository repository = _repositoryProvider.CreateRepository();
        HistoryPartContent? content =
            await repository.GetHistoryPartContentAsync(id);
        if (content == null) return NotFound();

        JsonElement part;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(
                ItemController.AdjustPartJson(content.Content));
            part = doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            return BadRequest("Invalid JSON format for history part with ID " +
                $"{id}: {ex.Message}");
        }

        HistoryPartInfo info = content.Info;
        return Ok(new HistoryPartModel
        {
            Id = info.Id,
            ReferenceId = info.ReferenceId,
            ItemId = info.ItemId,
            TypeId = info.TypeId,
            RoleId = info.RoleId,
            TimeCreated = info.TimeCreated,
            CreatorId = info.CreatorId,
            TimeModified = info.TimeModified,
            UserId = info.UserId,
            Status = info.Status,
            Part = part
        });
    }
}
