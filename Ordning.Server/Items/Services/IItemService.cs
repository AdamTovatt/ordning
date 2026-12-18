using Ordning.Server.Auth;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Service interface for item business logic operations. What it refuses, it refuses with a
    /// <see cref="Refusals.RefusalException"/> (<c>Items/Exceptions</c>).
    /// </summary>
    public interface IItemService
    {
        /// <summary>
        /// Gets an item by its unique identifier.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        Task<Item> GetItemByIdAsync(Guid id);

        /// <summary>
        /// Gets all items in the system.
        /// </summary>
        /// <returns>A collection of all items.</returns>
        Task<IEnumerable<Item>> GetAllItemsAsync();

        /// <summary>
        /// Gets all items whose usual location is a specific location, taken-out ones included.
        /// </summary>
        /// <param name="locationId">The unique identifier of the location.</param>
        /// <returns>A collection of items in the specified location.</returns>
        Task<IEnumerable<Item>> GetItemsByLocationIdAsync(string locationId);

        /// <summary>
        /// Creates a new item in the system.
        /// </summary>
        /// <param name="name">The name of the item.</param>
        /// <param name="locationId">The location identifier where the item is stored.</param>
        /// <param name="description">The description of the item. Defaults to null.</param>
        /// <param name="properties">The optional properties of the item as key/value pairs. Defaults to null.</param>
        /// <returns>The created item.</returns>
        /// <exception cref="InvalidItemInputException">The location does not exist or has child locations.</exception>
        Task<Item> CreateItemAsync(string name, string locationId, string? description = null, Dictionary<string, string>? properties = null);

        /// <summary>
        /// Updates an existing item in the system.
        /// </summary>
        /// <param name="id">The unique identifier of the item to update.</param>
        /// <param name="name">The new name of the item.</param>
        /// <param name="description">The new description of the item. Defaults to null.</param>
        /// <param name="properties">The new properties of the item as key/value pairs. Defaults to null.</param>
        /// <returns>The updated item.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        Task<Item> UpdateItemAsync(Guid id, string name, string? description = null, Dictionary<string, string>? properties = null);

        /// <summary>
        /// Deletes an item from the system, and its history with it.
        /// </summary>
        /// <param name="id">The unique identifier of the item to delete.</param>
        /// <returns>A task that completes when the item is deleted.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        Task DeleteItemAsync(Guid id);

        /// <summary>
        /// Sets an item's photo, replacing any it has. The photo is uploaded before the item's row is updated, so the row
        /// never points at a file that was not stored.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="content">The photo's bytes, read from the stream's current position to its end. The stream must be seekable.</param>
        /// <param name="cancellationToken">Cancels the upload. Once the photo is stored, the row is updated even if the caller has gone.</param>
        /// <returns>The item with its new photo.</returns>
        /// <exception cref="InvalidItemInputException">The photo is not a JPEG, PNG, WebP or HEIC/HEIF image.</exception>
        /// <exception cref="ItemNotFoundException">The item does not exist, or was deleted while its photo was stored.</exception>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not store the photo.</exception>
        Task<Item> SetPhotoAsync(Guid id, Stream content, CancellationToken cancellationToken);

        /// <summary>
        /// Removes an item's photo.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item without a photo.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        Task<Item> RemovePhotoAsync(Guid id);

        /// <summary>
        /// Opens the photo a signed link points at, if the server issued the link and the item still has that photo.
        /// </summary>
        /// <param name="link">What the request for the photo carries.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns><see cref="PhotoReady"/>, <see cref="PhotoNotReady"/>, <see cref="PhotoMissing"/> or <see cref="PhotoLinkRefused"/>.</returns>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not answer.</exception>
        Task<PhotoReadResult> OpenPhotoAsync(SignedPhotoLink link, CancellationToken cancellationToken);

        /// <summary>
        /// Moves one or more items to a new location, which becomes their usual one, and records the move in each
        /// one's history. A taken-out item stays out. An item already in the location is left as it is.
        /// </summary>
        /// <param name="itemIds">The unique identifiers of the items to move.</param>
        /// <param name="newLocationId">The unique identifier of the new location.</param>
        /// <param name="actorId">The signed-in account that moves them.</param>
        /// <returns>The number of items that were moved.</returns>
        /// <exception cref="InvalidItemInputException">No item is given, or the location does not exist or has child locations.</exception>
        /// <exception cref="ItemNotFoundException">One of the items does not exist.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">Another write to one of the items got there first.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<int> MoveItemsAsync(IEnumerable<Guid> itemIds, string newLocationId, Guid actorId);

        /// <summary>
        /// Takes an item out of its usual location, to somewhere outside Ordning. It keeps its location.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="note">Why it is taken out; optional.</param>
        /// <param name="actorId">The signed-in account that takes it out.</param>
        /// <returns>The item, now out.</returns>
        /// <exception cref="InvalidItemInputException">The note is too long.</exception>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        /// <exception cref="ItemAlreadyTakenOutException">The item is out already.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">Another write to the item got there first.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<Item> TakeOutItemAsync(Guid id, string? note, Guid actorId);

        /// <summary>
        /// Gives a taken-out item a new note, which becomes its current one. The old note stays in its history.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="note">The note.</param>
        /// <param name="actorId">The signed-in account that gives it.</param>
        /// <returns>The item, with its new note.</returns>
        /// <exception cref="InvalidItemInputException">The note is missing, blank or too long.</exception>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        /// <exception cref="ItemNotTakenOutException">The item is not out.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">Another write to the item got there first.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<Item> AddNoteAsync(Guid id, string? note, Guid actorId);

        /// <summary>
        /// Puts a taken-out item back in its usual location.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="actorId">The signed-in account that puts it back.</param>
        /// <returns>The item, now in its usual location.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        /// <exception cref="ItemNotTakenOutException">The item is not out.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">Another write to the item got there first.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<Item> PutBackItemAsync(Guid id, Guid actorId);

        /// <summary>
        /// Gets an item's history, newest first.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <returns>The item's events.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        Task<IReadOnlyList<ItemEvent>> GetItemHistoryAsync(Guid id);

        /// <summary>
        /// Searches items using full-text search with relevance ranking.
        /// If the search term is empty or whitespace, returns all items with pagination.
        /// </summary>
        /// <param name="searchTerm">The search term to match against item names, descriptions, properties and the notes in their histories.</param>
        /// <param name="offset">The number of results to skip for pagination.</param>
        /// <param name="limit">The maximum number of results to return.</param>
        /// <returns>A tuple containing the matching items and the total count of matches.</returns>
        /// <exception cref="InvalidItemInputException">The pagination parameters are invalid.</exception>
        Task<(IEnumerable<Item> Results, int TotalCount)> SearchItemsAsync(string searchTerm, int offset, int limit);
    }
}
