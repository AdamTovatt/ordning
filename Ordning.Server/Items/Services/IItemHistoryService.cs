using Ordning.Server.Auth;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// The writes to items' histories, and reading them: taking an item out, giving it a new note, putting it back,
    /// and moving items. The <c>added</c> event that starts the history of each item created is
    /// <see cref="IItemService.CreateItemAsync"/>'s; items created before the kind existed have none. What it
    /// refuses, it refuses with a <see cref="Refusals.RefusalException"/> (<c>Items/Exceptions</c>).
    /// </summary>
    public interface IItemHistoryService
    {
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
        /// <exception cref="ItemChangedConcurrentlyException">Another write to one of the items got there first, and again when the move tried once more.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<int> MoveItemsAsync(IEnumerable<Guid> itemIds, string newLocationId, Guid actorId);

        /// <summary>
        /// Takes an item out of its usual location, to somewhere outside Ordning. It keeps its location.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="note">Why it is taken out; optional.</param>
        /// <param name="expectedSeq">The item's <see cref="Item.LastSeq"/> as the caller last saw it.</param>
        /// <param name="actorId">The signed-in account that takes it out.</param>
        /// <returns>The item, now out.</returns>
        /// <exception cref="InvalidItemInputException">The note is too long.</exception>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">The item's history has gone on since <paramref name="expectedSeq"/>, or another write to it got there first.</exception>
        /// <exception cref="ItemAlreadyTakenOutException">The item is out already.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<Item> TakeOutItemAsync(Guid id, string? note, int expectedSeq, Guid actorId);

        /// <summary>
        /// Gives a taken-out item a new note, which becomes its current one. The old note stays in its history.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="note">The note.</param>
        /// <param name="expectedSeq">The item's <see cref="Item.LastSeq"/> as the caller last saw it.</param>
        /// <param name="actorId">The signed-in account that gives it.</param>
        /// <returns>The item, with its new note.</returns>
        /// <exception cref="InvalidItemInputException">The note is missing, blank or too long.</exception>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">The item's history has gone on since <paramref name="expectedSeq"/>, or another write to it got there first.</exception>
        /// <exception cref="ItemNotTakenOutException">The item is not out.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<Item> AddNoteAsync(Guid id, string? note, int expectedSeq, Guid actorId);

        /// <summary>
        /// Puts a taken-out item back in its usual location.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="expectedSeq">The item's <see cref="Item.LastSeq"/> as the caller last saw it.</param>
        /// <param name="actorId">The signed-in account that puts it back.</param>
        /// <returns>The item, now in its usual location.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        /// <exception cref="ItemChangedConcurrentlyException">The item's history has gone on since <paramref name="expectedSeq"/>, or another write to it got there first.</exception>
        /// <exception cref="ItemNotTakenOutException">The item is not out.</exception>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        Task<Item> PutBackItemAsync(Guid id, int expectedSeq, Guid actorId);

        /// <summary>
        /// Gets an item's history, newest first.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <returns>The item's events.</returns>
        /// <exception cref="ItemNotFoundException">The item does not exist.</exception>
        Task<IReadOnlyList<ItemEvent>> GetItemHistoryAsync(Guid id);
    }
}
