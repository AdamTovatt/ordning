using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Implementation of <see cref="IItemHistoryService"/>. Each write runs in one transaction of its own, which
    /// every repository call it makes shares: it reads the items it writes to, then appends after each one's last
    /// seq (Items.md, Writes).
    /// </summary>
    public class ItemHistoryService : IItemHistoryService
    {
        private readonly IItemRepository _itemRepository;
        private readonly IItemEventRepository _itemEventRepository;
        private readonly IUserRepository _userRepository;
        private readonly ILocationRepository _locationRepository;
        private readonly ItemPlacement _placement;
        private readonly ItemMapper _mapper;
        private readonly IDbSessionFactory _sessionFactory;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemHistoryService"/> class.
        /// </summary>
        /// <param name="itemRepository">The items.</param>
        /// <param name="itemEventRepository">The items' histories.</param>
        /// <param name="userRepository">The accounts, for who did what in an item's history.</param>
        /// <param name="locationRepository">The locations, for where a move records an item came from.</param>
        /// <param name="placement">Which locations items can be moved to.</param>
        /// <param name="mapper">Turns the items read into the items answered with.</param>
        /// <param name="sessionFactory">Opens the transaction each write runs in.</param>
        public ItemHistoryService(
            IItemRepository itemRepository,
            IItemEventRepository itemEventRepository,
            IUserRepository userRepository,
            ILocationRepository locationRepository,
            ItemPlacement placement,
            ItemMapper mapper,
            IDbSessionFactory sessionFactory)
        {
            _itemRepository = itemRepository;
            _itemEventRepository = itemEventRepository;
            _userRepository = userRepository;
            _locationRepository = locationRepository;
            _placement = placement;
            _mapper = mapper;
            _sessionFactory = sessionFactory;
        }

        /// <inheritdoc />
        public async Task<int> MoveItemsAsync(IEnumerable<Guid> itemIds, string newLocationId, Guid actorId)
        {
            Guid[] itemIdsArray = itemIds.Distinct().ToArray();
            if (itemIdsArray.Length == 0)
            {
                throw new InvalidItemInputException("At least one item ID must be provided.");
            }

            try
            {
                return await MoveOnceAsync(itemIdsArray, newLocationId, actorId);
            }
            catch (ItemChangedConcurrentlyException)
            {
                // A move sends no seq: what it asks for does not depend on what it read, so a write that got to one
                // of its items between its read and its append changed nothing it meant. It reads them again and
                // moves them, once; losing a second time is refused.
                return await MoveOnceAsync(itemIdsArray, newLocationId, actorId);
            }
        }

        /// <summary>
        /// Moves items in a transaction of its own: reads them, appends a <c>moved</c> event after each one's last
        /// seq, and moves them.
        /// </summary>
        /// <param name="itemIds">The items' ids, each once.</param>
        /// <param name="newLocationId">The location to move them to.</param>
        /// <param name="actorId">The account of who moves them.</param>
        /// <returns>How many moved.</returns>
        /// <exception cref="ItemChangedConcurrentlyException">Another write got to one of the items first.</exception>
        private async Task<int> MoveOnceAsync(Guid[] itemIds, string newLocationId, Guid actorId)
        {
            await using (IDbTransactionSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                User actor = await GetActorAsync(actorId, session);
                ItemEventLocation to = AsRecorded(await _placement.RequireCanHoldItemsAsync(newLocationId, session));

                IReadOnlyList<ItemDbModel> items = await RequireForWriteAsync(itemIds, session);

                // An item already in the location stays as it is, with nothing in its history.
                List<ItemDbModel> moving = items.Where(item => item.LocationId != newLocationId).ToList();
                Dictionary<string, ItemEventLocation> fromLocations = new Dictionary<string, ItemEventLocation>();
                foreach (ItemDbModel item in moving)
                {
                    if (!fromLocations.TryGetValue(item.LocationId, out ItemEventLocation? from))
                    {
                        LocationDbModel fromLocation = await _locationRepository.GetByIdAsync(item.LocationId, session)
                            // The item's location cannot be deleted while it is there (ON DELETE RESTRICT), so the
                            // item was moved away since it was read.
                            ?? throw new ItemChangedConcurrentlyException();
                        from = AsRecorded(fromLocation);
                        fromLocations[item.LocationId] = from;
                    }

                    await _itemEventRepository.AppendMovedAsync(item.Id, item.NextSeq, from, to, actor, session);
                }

                if (moving.Count > 0)
                {
                    await _itemRepository.MoveItemsAsync(moving.Select(item => item.Id), newLocationId, session);
                }

                await session.CommitAsync();
                return moving.Count;
            }
        }

        /// <inheritdoc />
        public async Task<Item> TakeOutItemAsync(Guid id, string? note, int expectedSeq, Guid actorId)
        {
            string? checkedNote = ItemNote.Optional(note);

            return await AppendToHistoryAsync(id, expectedSeq, actorId, async (item, actor, session) =>
            {
                if (item.TakenOutAt != null)
                {
                    throw new ItemAlreadyTakenOutException();
                }

                await _itemEventRepository.AppendTakenOutAsync(id, item.NextSeq, checkedNote, actor, session);
            });
        }

        /// <inheritdoc />
        public async Task<Item> AddNoteAsync(Guid id, string? note, int expectedSeq, Guid actorId)
        {
            string checkedNote = ItemNote.Required(note);

            return await AppendToHistoryAsync(id, expectedSeq, actorId, async (item, actor, session) =>
            {
                if (item.TakenOutAt == null)
                {
                    throw new ItemNotTakenOutException();
                }

                await _itemEventRepository.AppendNoteAsync(id, item.NextSeq, checkedNote, actor, session);
            });
        }

        /// <inheritdoc />
        public async Task<Item> PutBackItemAsync(Guid id, int expectedSeq, Guid actorId)
        {
            return await AppendToHistoryAsync(id, expectedSeq, actorId, async (item, actor, session) =>
            {
                if (item.TakenOutAt == null)
                {
                    throw new ItemNotTakenOutException();
                }

                await _itemEventRepository.AppendPutBackAsync(id, item.NextSeq, actor, session);
            });
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<ItemEvent>> GetItemHistoryAsync(Guid id)
        {
            if (!await _itemRepository.ExistsAsync(id))
            {
                throw new ItemNotFoundException(id);
            }

            IReadOnlyList<ItemEventDbModel> events = await _itemEventRepository.GetHistoryAsync(id);
            return events.Select(itemEvent => itemEvent.ToDomainEvent()).ToList();
        }

        /// <summary>
        /// Appends one event to an item's history in a transaction of its own: reads the item, refuses unless its
        /// history is the one the caller saw, lets <paramref name="append"/> refuse or append after its last seq,
        /// and answers the item as it then is.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="expectedSeq">The item's last seq as the caller saw it.</param>
        /// <param name="actorId">The account of who does it.</param>
        /// <param name="append">Refuses what the item's state does not allow, or appends.</param>
        /// <returns>The item, with its new take-out state.</returns>
        private async Task<Item> AppendToHistoryAsync(Guid id, int expectedSeq, Guid actorId, Func<ItemDbModel, User, IDbTransactionSession, Task> append)
        {
            await using (IDbTransactionSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                User actor = await GetActorAsync(actorId, session);
                ItemDbModel item = (await RequireForWriteAsync(new[] { id }, session))[0];

                // Before append, which checks the item's state and appends in one step. The state alone cannot refuse
                // a caller who saw an older history: that history may have come back round to the state the write
                // needs, as a put-back's has when someone else took the item out once more. Checked first, it also
                // tells such a caller that, rather than refusing over a state their page never showed them.
                if (item.LastSeq != expectedSeq)
                {
                    throw new ItemChangedConcurrentlyException();
                }

                await append(item, actor, session);

                // The event's foreign key holds the item's row until the commit, so it is still there to read.
                ItemDbModel updated = await _itemRepository.GetByIdAsync(id, session) ?? throw new ItemNotFoundException(id);

                await session.CommitAsync();
                return _mapper.ToItem(updated);
            }
        }

        /// <summary>
        /// Reads items for a write to their histories (<see cref="IItemRepository.GetForWriteAsync"/>), refusing
        /// unless every one exists.
        /// </summary>
        /// <param name="ids">The items' ids, each once.</param>
        /// <param name="session">The write's session.</param>
        /// <returns>The items, by id.</returns>
        /// <exception cref="ItemNotFoundException">One of the items does not exist.</exception>
        private async Task<IReadOnlyList<ItemDbModel>> RequireForWriteAsync(Guid[] ids, IDbTransactionSession session)
        {
            IReadOnlyList<ItemDbModel> items = await _itemRepository.GetForWriteAsync(ids, session);
            if (items.Count < ids.Length)
            {
                HashSet<Guid> found = items.Select(item => item.Id).ToHashSet();
                throw new ItemNotFoundException(ids.First(id => !found.Contains(id)));
            }

            return items;
        }

        /// <summary>
        /// The account that does a write, as its history records it.
        /// </summary>
        /// <param name="actorId">The signed-in account's id.</param>
        /// <param name="session">The write's session.</param>
        /// <returns>The account.</returns>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        private async Task<User> GetActorAsync(Guid actorId, IDbTransactionSession session)
        {
            return await _userRepository.GetByIdAsync(actorId, session) ?? throw AuthenticatedUserException.AccountGone();
        }

        /// <summary>
        /// A location as a move records it: its id, and its name as it is now.
        /// </summary>
        /// <param name="location">The location.</param>
        /// <returns>The location, as recorded.</returns>
        private static ItemEventLocation AsRecorded(LocationDbModel location)
        {
            return new ItemEventLocation { Id = location.Id, Name = location.Name };
        }
    }
}
