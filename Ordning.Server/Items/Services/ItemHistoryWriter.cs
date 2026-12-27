using EasyReasy.Database;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// One write's appends to items' histories: in its transaction, as the account that does it. Made by
    /// <see cref="ItemHistoryWriterFactory"/>, which refuses an account that is gone. Each append takes an item as the
    /// write read it and appends after its last seq, and takes the locations as the write read them and records each
    /// with its name as it is now, so neither a seq nor a recorded location is ever made up by a caller.
    /// </summary>
    public class ItemHistoryWriter
    {
        private readonly IItemEventRepository _itemEventRepository;
        private readonly User _actor;
        private readonly IDbSession _session;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemHistoryWriter"/> class.
        /// </summary>
        /// <param name="itemEventRepository">The items' histories.</param>
        /// <param name="actor">The account that does the write.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        public ItemHistoryWriter(IItemEventRepository itemEventRepository, User actor, IDbSession session)
        {
            _itemEventRepository = itemEventRepository;
            _actor = actor;
            _session = session;
        }

        /// <summary>
        /// Appends a new item's <c>added</c> event, the first of its history.
        /// </summary>
        /// <param name="item">The item, as the write inserted it.</param>
        /// <param name="location">The location it was added to, as the write read it.</param>
        /// <returns>A task that completes when the event is appended.</returns>
        public async Task AppendAddedAsync(ItemDbModel item, LocationDbModel location)
        {
            await _itemEventRepository.AppendAddedAsync(item.Id, AsRecorded(location), _actor, _session);
        }

        /// <summary>
        /// Appends a take-out.
        /// </summary>
        /// <param name="item">The item, as <see cref="IItemRepository.GetForWriteAsync"/> read it.</param>
        /// <param name="note">Why it is taken out, checked already; null for no note.</param>
        /// <returns>A task that completes when the event is appended.</returns>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        public async Task AppendTakenOutAsync(ItemDbModel item, string? note)
        {
            await _itemEventRepository.AppendTakenOutAsync(item.Id, item.NextSeq, note, _actor, _session);
        }

        /// <summary>
        /// Appends a new note for a taken-out item.
        /// </summary>
        /// <param name="item">The item, as <see cref="IItemRepository.GetForWriteAsync"/> read it.</param>
        /// <param name="note">The note, checked already.</param>
        /// <returns>A task that completes when the event is appended.</returns>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        public async Task AppendNoteAsync(ItemDbModel item, string note)
        {
            await _itemEventRepository.AppendNoteAsync(item.Id, item.NextSeq, note, _actor, _session);
        }

        /// <summary>
        /// Appends a put-back.
        /// </summary>
        /// <param name="item">The item, as <see cref="IItemRepository.GetForWriteAsync"/> read it.</param>
        /// <returns>A task that completes when the event is appended.</returns>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        public async Task AppendPutBackAsync(ItemDbModel item)
        {
            await _itemEventRepository.AppendPutBackAsync(item.Id, item.NextSeq, _actor, _session);
        }

        /// <summary>
        /// Appends a move.
        /// </summary>
        /// <param name="item">The item, as <see cref="IItemRepository.GetForWriteAsync"/> read it.</param>
        /// <param name="from">The location it is moved from, as the write read it.</param>
        /// <param name="to">The location it is moved to, as the write read it.</param>
        /// <returns>A task that completes when the event is appended.</returns>
        /// <exception cref="Exceptions.ItemChangedConcurrentlyException">Another write got there first.</exception>
        public async Task AppendMovedAsync(ItemDbModel item, LocationDbModel from, LocationDbModel to)
        {
            await _itemEventRepository.AppendMovedAsync(item.Id, item.NextSeq, AsRecorded(from), AsRecorded(to), _actor, _session);
        }

        private static ItemEventLocation AsRecorded(LocationDbModel location)
        {
            return new ItemEventLocation { Id = location.Id, Name = location.Name };
        }
    }
}
