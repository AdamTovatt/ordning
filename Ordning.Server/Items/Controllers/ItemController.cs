using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ordning.Server.Auth;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Services;
using Ordning.Server.Middleware;
using Ordning.Server.RateLimiting;
using Ordning.Server.Search;

namespace Ordning.Server.Items.Controllers
{
    /// <summary>
    /// Controller for managing items.
    /// </summary>
    [ApiController]
    [Route(ItemRoutes.Controller)]
    [EnableRateLimiting(RateLimitPolicies.Lenient)]
    public class ItemController : ControllerBase
    {
        private readonly IItemService _itemService;
        private readonly IItemHistoryService _itemHistoryService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemController"/> class.
        /// </summary>
        /// <param name="itemService">The item service.</param>
        /// <param name="itemHistoryService">The items' histories: take-outs, notes, put-backs and moves.</param>
        public ItemController(IItemService itemService, IItemHistoryService itemHistoryService)
        {
            _itemService = itemService;
            _itemHistoryService = itemHistoryService;
        }

        /// <summary>
        /// Gets all items.
        /// </summary>
        /// <returns>A collection of all items.</returns>
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IEnumerable<Item>), 200)]
        public async Task<ActionResult<IEnumerable<Item>>> GetAllItems()
        {
            IEnumerable<Item> items = await _itemService.GetAllItemsAsync();
            return Ok(items);
        }

        /// <summary>
        /// Gets an item by its unique identifier.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item if found; otherwise, 404 Not Found.</returns>
        [HttpGet("{id}")]
        [Authorize]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(404)]
        public async Task<ActionResult<Item>> GetItemById(Guid id)
        {
            Item item = await _itemService.GetItemByIdAsync(id);
            return Ok(item);
        }

        /// <summary>
        /// Gets all items in a specific location.
        /// </summary>
        /// <param name="locationId">The unique identifier of the location.</param>
        /// <returns>A collection of items in the specified location.</returns>
        [HttpGet("location/{locationId}")]
        [Authorize]
        [ProducesResponseType(typeof(IEnumerable<Item>), 200)]
        public async Task<ActionResult<IEnumerable<Item>>> GetItemsByLocation(string locationId)
        {
            IEnumerable<Item> items = await _itemService.GetItemsByLocationIdAsync(locationId);
            return Ok(items);
        }

        /// <summary>
        /// Creates a new item, and records who added it, and where, as the first event of its history.
        /// </summary>
        /// <param name="request">The item creation request.</param>
        /// <returns>The created item.</returns>
        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.Strict)]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(Item), 201)]
        [ProducesResponseType(400)]
        public async Task<ActionResult<Item>> CreateItem([FromBody] CreateItemRequest request)
        {
            Item item = await _itemService.CreateItemAsync(
                name: request.Name,
                locationId: request.LocationId,
                actorId: HttpContext.GetUserGuid(),
                description: request.Description,
                properties: request.Properties);

            return CreatedAtAction(nameof(GetItemById), new { id = item.Id }, item);
        }

        /// <summary>
        /// Updates an existing item.
        /// </summary>
        /// <param name="id">The unique identifier of the item to update.</param>
        /// <param name="request">The item update request.</param>
        /// <returns>The updated item.</returns>
        [HttpPut("{id}")]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        public async Task<ActionResult<Item>> UpdateItem(Guid id, [FromBody] UpdateItemRequest request)
        {
            Item item = await _itemService.UpdateItemAsync(
                id: id,
                name: request.Name,
                description: request.Description,
                properties: request.Properties);

            return Ok(item);
        }

        /// <summary>
        /// Deletes an item.
        /// </summary>
        /// <param name="id">The unique identifier of the item to delete.</param>
        /// <returns>204 No Content if deleted; otherwise, 404 Not Found.</returns>
        [HttpDelete("{id}")]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(204)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> DeleteItem(Guid id)
        {
            await _itemService.DeleteItemAsync(id);
            return NoContent();
        }

        /// <summary>
        /// Sets an item's photo, in place of any it has: a JPEG, PNG, WebP or HEIC/HEIF image.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="photo">The photo.</param>
        /// <param name="cancellationToken">Fires when the caller goes away.</param>
        /// <returns>The item with its new photo.</returns>
        [HttpPut(ItemRoutes.Photo)]
        [EnableRateLimiting(RateLimitPolicies.Strict)]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [Consumes("multipart/form-data")]
        [ReadFormBeforeBinding]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        [ProducesResponseType(413)]
        [ProducesResponseType(502)]
        public async Task<ActionResult<Item>> SetItemPhoto(Guid id, IFormFile photo, CancellationToken cancellationToken)
        {
            await using Stream content = photo.OpenReadStream();
            Item item = await _itemService.SetPhotoAsync(id, content, cancellationToken);
            return Ok(item);
        }

        /// <summary>
        /// Removes an item's photo.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item without a photo.</returns>
        [HttpDelete(ItemRoutes.Photo)]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(404)]
        public async Task<ActionResult<Item>> RemoveItemPhoto(Guid id)
        {
            Item item = await _itemService.RemovePhotoAsync(id);
            return Ok(item);
        }

        /// <summary>
        /// Serves an item's photo in one size, through a URL from the item's <c>photo</c>. It needs no JWT, since a browser's
        /// <c>img</c> sends none; the URL's signature authorizes the request instead.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="size">The size, <c>thumbnail</c> or <c>preview</c>.</param>
        /// <param name="file">The ByteShelf file id the URL was issued for.</param>
        /// <param name="expires">When the URL expires, in seconds since the Unix epoch.</param>
        /// <param name="signature">The URL's signature.</param>
        /// <param name="cancellationToken">Fires when the caller goes away.</param>
        /// <returns>The photo; 503 with Retry-After while ByteShelf is still making it.</returns>
        [HttpGet(ItemRoutes.PhotoOfSize)]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.Photos)]
        [SkipGlobalRateLimit]
        // Left out of the API description, so the client's generated types offer no way to build a photo URL of its own.
        [ApiExplorerSettings(IgnoreApi = true)]
        public async Task<IActionResult> GetItemPhoto(
            Guid id,
            string size,
            [FromQuery(Name = ItemRoutes.PhotoFileQuery)] Guid file,
            [FromQuery(Name = ItemRoutes.PhotoExpiresQuery)] long expires,
            [FromQuery(Name = ItemRoutes.PhotoSignatureQuery)] string signature,
            CancellationToken cancellationToken)
        {
            if (PhotoSizes.Parse(size) is not PhotoSize photoSize)
            {
                return NotFound();
            }

            SignedPhotoLink link = new SignedPhotoLink
            {
                ItemId = id,
                Size = photoSize,
                FileId = file,
                Expires = expires,
                Signature = signature,
            };

            PhotoReadResult result = await _itemService.OpenPhotoAsync(link, cancellationToken);
            switch (result)
            {
                case PhotoReady ready:
                    // The URL names the file, so it changes when the photo does: what it served never goes stale.
                    Response.Headers.CacheControl = $"private, max-age={(long)ready.CacheFor.TotalSeconds}, immutable";
                    return File(ready.Photo.Content, ready.Photo.ContentType);

                case PhotoNotReady:
                    Response.Headers.RetryAfter = ((long)PhotoNotReady.RetryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                    Response.Headers.CacheControl = "no-store";
                    return StatusCode(StatusCodes.Status503ServiceUnavailable);

                case PhotoMissing:
                    return NotFound();

                case PhotoLinkRefused:
                    return StatusCode(StatusCodes.Status403Forbidden);

                default:
                    throw new InvalidOperationException($"Unexpected photo read result: {result.GetType().Name}.");
            }
        }

        /// <summary>
        /// Moves one or more items to a new location.
        /// </summary>
        /// <param name="request">The move items request.</param>
        /// <returns>The number of items that were moved.</returns>
        [HttpPost("move")]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(int), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        [ProducesResponseType(409)]
        public async Task<ActionResult<int>> MoveItems([FromBody] MoveItemsRequest request)
        {
            int movedCount = await _itemHistoryService.MoveItemsAsync(
                itemIds: request.ItemIds,
                newLocationId: request.NewLocationId,
                actorId: HttpContext.GetUserGuid());

            return Ok(movedCount);
        }

        /// <summary>
        /// Takes an item out of its usual location, to somewhere outside Ordning. It keeps its location.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="request">Why it is taken out, if said, and the item's last seq as the caller saw it.</param>
        /// <returns>The item, now out; 409 when it is out already, or its history has gone on since.</returns>
        [HttpPost("{id}/take-out")]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        [ProducesResponseType(409)]
        public async Task<ActionResult<Item>> TakeOutItem(Guid id, [FromBody] TakeOutItemRequest request)
        {
            Item item = await _itemHistoryService.TakeOutItemAsync(id, request.Note, request.ExpectedSeq, HttpContext.GetUserGuid());
            return Ok(item);
        }

        /// <summary>
        /// Gives a taken-out item a new note, which becomes its current one.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="request">The note, and the item's last seq as the caller saw it.</param>
        /// <returns>The item, with its new note; 409 when it is not out, or its history has gone on since.</returns>
        [HttpPost("{id}/notes")]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        [ProducesResponseType(409)]
        public async Task<ActionResult<Item>> AddItemNote(Guid id, [FromBody] AddItemNoteRequest request)
        {
            Item item = await _itemHistoryService.AddNoteAsync(id, request.Note, request.ExpectedSeq, HttpContext.GetUserGuid());
            return Ok(item);
        }

        /// <summary>
        /// Puts a taken-out item back in its usual location.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="request">The item's last seq as the caller saw it.</param>
        /// <returns>The item, now back; 409 when it is not out, or its history has gone on since.</returns>
        [HttpPost("{id}/put-back")]
        [Authorize(Roles = UserRole.WriteOrAdmin)]
        [ProducesResponseType(typeof(Item), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        [ProducesResponseType(409)]
        public async Task<ActionResult<Item>> PutBackItem(Guid id, [FromBody] PutBackItemRequest request)
        {
            Item item = await _itemHistoryService.PutBackItemAsync(id, request.ExpectedSeq, HttpContext.GetUserGuid());
            return Ok(item);
        }

        /// <summary>
        /// Gets an item's history: its <c>added</c> event, when it has one, and every take-out, note, put-back and
        /// move, newest first.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item's events.</returns>
        [HttpGet("{id}/history")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ItemEvent>), 200)]
        [ProducesResponseType(404)]
        public async Task<ActionResult<IReadOnlyList<ItemEvent>>> GetItemHistory(Guid id)
        {
            IReadOnlyList<ItemEvent> history = await _itemHistoryService.GetItemHistoryAsync(id);
            return Ok(history);
        }

        /// <summary>
        /// Searches items using full-text search with relevance ranking.
        /// If the search query is empty or whitespace, returns all items.
        /// </summary>
        /// <param name="q">The search term to match against item names, descriptions, properties and the notes in their histories.</param>
        /// <param name="offset">The number of results to skip for pagination. Defaults to 0.</param>
        /// <param name="limit">The maximum number of results to return. Defaults to 20, maximum 100.</param>
        /// <returns>Search results with pagination metadata.</returns>
        [HttpGet("search")]
        [Authorize]
        [ProducesResponseType(typeof(SearchResponse<Item>), 200)]
        [ProducesResponseType(400)]
        public async Task<ActionResult<SearchResponse<Item>>> SearchItems([FromQuery] string? q = null, [FromQuery] int offset = 0, [FromQuery] int limit = 20)
        {
            (IEnumerable<Item> results, int totalCount) = await _itemService.SearchItemsAsync(q ?? string.Empty, offset, limit);

            SearchResponse<Item> response = new SearchResponse<Item>
            {
                Results = results,
                TotalCount = totalCount,
                Offset = offset,
                Limit = limit,
                HasMore = offset + limit < totalCount
            };

            return Ok(response);
        }
    }
}
