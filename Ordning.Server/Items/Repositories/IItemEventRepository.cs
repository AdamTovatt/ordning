using EasyReasy.Database;
using Ordning.Server.Items.Models;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// Data access for items' histories, the <c>item_event</c> table, which nothing else writes. Events are only
    /// ever appended, one kind per method, so no event can be written without what its kind needs.
    /// </summary>
    /// <remarks>
    /// Each append to an existing item's history takes the seq to append at, the item's
    /// <see cref="ItemDbModel.NextSeq"/> as <see cref="IItemRepository.GetForWriteAsync"/> read it, and throws
    /// <see cref="Exceptions.ItemChangedConcurrentlyException"/>, appending nothing, when another write got there
    /// first: it appended at that seq, or deleted the item. PostgreSQL has then ended the session's transaction,
    /// which can only be rolled back, so the refusal is thrown here rather than left for the caller to decide on.
    /// <see cref="AppendAddedAsync"/> takes no seq: it starts a new item's history, at seq 1.
    /// </remarks>
    public interface IItemEventRepository : IRepository
    {
        /// <summary>
        /// Gets an item's history, newest first.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The item's events by seq, highest first; empty for an item with no history, or no item.</returns>
        Task<IReadOnlyList<ItemEventDbModel>> GetHistoryAsync(Guid itemId, IDbSession? session = null);

        /// <summary>
        /// Appends a new item's <c>added</c> event, the first of its history, at seq 1, with the location it was added
        /// to as it is named now.
        /// </summary>
        /// <param name="itemId">The item's id, inserted in <paramref name="session"/>'s transaction.</param>
        /// <param name="to">The location the item is added to.</param>
        /// <param name="actor">Who adds it.</param>
        /// <param name="session">The session that inserted the item, with its transaction.</param>
        Task AppendAddedAsync(Guid itemId, ItemEventLocation to, User actor, IDbSession session);

        /// <summary>
        /// Appends a take-out.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="seq">The event's place in the item's history.</param>
        /// <param name="note">Why it is taken out, checked already; null for no note.</param>
        /// <param name="actor">Who takes it out.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        Task AppendTakenOutAsync(Guid itemId, int seq, string? note, User actor, IDbSession session);

        /// <summary>
        /// Appends a new note for a taken-out item.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="seq">The event's place in the item's history.</param>
        /// <param name="note">The note, checked already.</param>
        /// <param name="actor">Who gives it.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        Task AppendNoteAsync(Guid itemId, int seq, string note, User actor, IDbSession session);

        /// <summary>
        /// Appends a put-back.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="seq">The event's place in the item's history.</param>
        /// <param name="actor">Who puts it back.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        Task AppendPutBackAsync(Guid itemId, int seq, User actor, IDbSession session);

        /// <summary>
        /// Appends a move, with both locations as they are named now.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="seq">The event's place in the item's history.</param>
        /// <param name="from">The location the item is moved from.</param>
        /// <param name="to">The location the item is moved to.</param>
        /// <param name="actor">Who moves it.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        Task AppendMovedAsync(Guid itemId, int seq, ItemEventLocation from, ItemEventLocation to, User actor, IDbSession session);
    }
}
