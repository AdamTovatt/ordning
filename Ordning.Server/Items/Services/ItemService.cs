using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Implementation of <see cref="IItemService"/> that provides item business logic operations. Each write
    /// command runs in one transaction of its own, which every repository call it makes shares, except setting a
    /// photo: it stores the photo on ByteShelf before it updates the row, and holds no transaction open across that.
    /// </summary>
    public class ItemService : IItemService
    {
        private const int MaxSearchLimit = 100;

        private readonly IItemRepository _itemRepository;
        private readonly IItemEventRepository _itemEventRepository;
        private readonly ILocationRepository _locationRepository;
        private readonly IUserRepository _userRepository;
        private readonly IDbSessionFactory _sessionFactory;
        private readonly IItemPhotoStore _photoStore;
        private readonly IPhotoUrlSigner _photoUrlSigner;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemService"/> class.
        /// </summary>
        /// <param name="itemRepository">The item repository for database access.</param>
        /// <param name="itemEventRepository">The items' histories.</param>
        /// <param name="locationRepository">The location repository for validation.</param>
        /// <param name="userRepository">The accounts, for who did what in an item's history.</param>
        /// <param name="sessionFactory">Opens the transaction each write command runs in.</param>
        /// <param name="photoStore">Where the items' photos are kept.</param>
        /// <param name="photoUrlSigner">Issues and verifies the URLs a browser gets a photo from.</param>
        public ItemService(
            IItemRepository itemRepository,
            IItemEventRepository itemEventRepository,
            ILocationRepository locationRepository,
            IUserRepository userRepository,
            IDbSessionFactory sessionFactory,
            IItemPhotoStore photoStore,
            IPhotoUrlSigner photoUrlSigner)
        {
            _itemRepository = itemRepository;
            _itemEventRepository = itemEventRepository;
            _locationRepository = locationRepository;
            _userRepository = userRepository;
            _sessionFactory = sessionFactory;
            _photoStore = photoStore;
            _photoUrlSigner = photoUrlSigner;
        }

        /// <inheritdoc />
        public async Task<Item> GetItemByIdAsync(Guid id)
        {
            ItemDbModel itemDbModel = await _itemRepository.GetByIdAsync(id) ?? throw new ItemNotFoundException(id);
            return ToItem(itemDbModel);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<Item>> GetAllItemsAsync()
        {
            IEnumerable<ItemDbModel> itemDbModels = await _itemRepository.GetAllAsync();
            return itemDbModels.Select(ToItem);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<Item>> GetItemsByLocationIdAsync(string locationId)
        {
            IEnumerable<ItemDbModel> itemDbModels = await _itemRepository.GetByLocationIdAsync(locationId);
            return itemDbModels.Select(ToItem);
        }

        /// <inheritdoc />
        public async Task<Item> CreateItemAsync(string name, string locationId, string? description = null, Dictionary<string, string>? properties = null)
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                await CheckItemsCanGoInAsync(locationId, session);

                ItemDbModel itemDbModel = await _itemRepository.CreateAsync(
                    id: Guid.NewGuid(),
                    name: name,
                    description: description,
                    locationId: locationId,
                    properties: properties,
                    session: session);

                await session.CommitAsync();
                return ToItem(itemDbModel);
            }
        }

        /// <inheritdoc />
        public async Task<Item> UpdateItemAsync(Guid id, string name, string? description = null, Dictionary<string, string>? properties = null)
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                bool updated = await _itemRepository.UpdateAsync(
                    id: id,
                    name: name,
                    description: description,
                    properties: properties,
                    session: session);

                if (!updated)
                {
                    throw new ItemNotFoundException(id);
                }

                // The update holds the row's lock until the commit, so the item is still there to read.
                ItemDbModel updatedItem = await _itemRepository.GetByIdAsync(id, session) ?? throw new ItemNotFoundException(id);

                await session.CommitAsync();
                return ToItem(updatedItem);
            }
        }

        /// <inheritdoc />
        public async Task DeleteItemAsync(Guid id)
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                // Its history goes with it (ON DELETE CASCADE): the one way an event is ever removed.
                if (!await _itemRepository.DeleteAsync(id, session))
                {
                    throw new ItemNotFoundException(id);
                }

                await session.CommitAsync();
            }
        }

        /// <inheritdoc />
        public async Task<Item> SetPhotoAsync(Guid id, Stream content, CancellationToken cancellationToken)
        {
            PhotoFormat format = await PhotoFormatDetector.DetectAsync(content, cancellationToken)
                ?? throw new InvalidItemInputException("The photo must be a JPEG, PNG, WebP or HEIC/HEIF image.");

            if (!await _itemRepository.ExistsAsync(id))
            {
                throw new ItemNotFoundException(id);
            }

            Guid photoFileId = await _photoStore.StoreAsync(id, content, format, cancellationToken);

            // Null when the item was deleted while its photo was being stored.
            ItemDbModel updated = await _itemRepository.SetPhotoFileIdAsync(id, photoFileId) ?? throw new ItemNotFoundException(id);
            return ToItem(updated);
        }

        /// <inheritdoc />
        public async Task<Item> RemovePhotoAsync(Guid id)
        {
            ItemDbModel updated = await _itemRepository.SetPhotoFileIdAsync(id, null) ?? throw new ItemNotFoundException(id);
            return ToItem(updated);
        }

        /// <inheritdoc />
        /// <remarks>
        /// The signature is checked first, so a forged link costs no database read. Then the item's row must still
        /// point at the link's file, so a replaced or removed photo is never served.
        /// </remarks>
        /// <exception cref="ByteShelfUnavailableException">ByteShelf did not answer.</exception>
        public async Task<PhotoReadResult> OpenPhotoAsync(SignedPhotoLink link, CancellationToken cancellationToken)
        {
            TimeSpan? validFor = _photoUrlSigner.Verify(link);
            if (validFor is not TimeSpan cacheFor)
            {
                return new PhotoLinkRefused();
            }

            Guid? currentPhotoFileId = await _itemRepository.GetPhotoFileIdAsync(link.ItemId);
            if (currentPhotoFileId != link.FileId)
            {
                return new PhotoMissing();
            }

            StoredPhotoResult stored = await _photoStore.OpenAsync(link.FileId, link.Size, cancellationToken);
            return stored switch
            {
                // A browser may keep the photo as long as the link it asked through stays valid.
                StoredPhoto photo => new PhotoReady(photo, cacheFor),
                StoredPhotoNotReady => new PhotoNotReady(),
                StoredPhotoMissing => new PhotoMissing(),
                _ => throw new InvalidOperationException($"Unexpected stored photo result: {stored.GetType().Name}."),
            };
        }

        /// <inheritdoc />
        public async Task<int> MoveItemsAsync(IEnumerable<Guid> itemIds, string newLocationId, Guid actorId)
        {
            Guid[] itemIdsArray = itemIds.Distinct().ToArray();
            if (itemIdsArray.Length == 0)
            {
                throw new InvalidItemInputException("At least one item ID must be provided.");
            }

            await using (IDbSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                User actor = await GetActorAsync(actorId, session);
                ItemEventLocation to = await CheckItemsCanGoInAsync(newLocationId, session);

                IReadOnlyList<ItemForWriteDbModel> items = await RequireForWriteAsync(itemIdsArray, session);

                // An item already in the location stays as it is, with nothing in its history.
                List<ItemForWriteDbModel> moving = items.Where(item => item.LocationId != newLocationId).ToList();
                Dictionary<string, ItemEventLocation> fromLocations = new Dictionary<string, ItemEventLocation>();
                foreach (ItemForWriteDbModel item in moving)
                {
                    if (!fromLocations.TryGetValue(item.LocationId, out ItemEventLocation? from))
                    {
                        from = await GetEventLocationAsync(item.LocationId, session)
                            // The item's location cannot be deleted while it is there (ON DELETE RESTRICT), so the
                            // item was moved away since it was read.
                            ?? throw new ItemChangedConcurrentlyException();
                        fromLocations[item.LocationId] = from;
                    }

                    if (!await _itemEventRepository.AppendMovedAsync(item.Id, item.NextSeq, from, to, actor, session))
                    {
                        throw new ItemChangedConcurrentlyException();
                    }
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
        public async Task<Item> TakeOutItemAsync(Guid id, string? note, Guid actorId)
        {
            string? checkedNote = ItemNote.Optional(note);

            return await AppendToHistoryAsync(id, actorId, async (item, actor, session) =>
            {
                if (item.TakenOutAt != null)
                {
                    throw new ItemAlreadyTakenOutException();
                }

                return await _itemEventRepository.AppendTakenOutAsync(id, item.NextSeq, checkedNote, actor, session);
            });
        }

        /// <inheritdoc />
        public async Task<Item> AddNoteAsync(Guid id, string? note, Guid actorId)
        {
            string checkedNote = ItemNote.Required(note);

            return await AppendToHistoryAsync(id, actorId, async (item, actor, session) =>
            {
                if (item.TakenOutAt == null)
                {
                    throw new ItemNotTakenOutException();
                }

                return await _itemEventRepository.AppendNoteAsync(id, item.NextSeq, checkedNote, actor, session);
            });
        }

        /// <inheritdoc />
        public async Task<Item> PutBackItemAsync(Guid id, Guid actorId)
        {
            return await AppendToHistoryAsync(id, actorId, async (item, actor, session) =>
            {
                if (item.TakenOutAt == null)
                {
                    throw new ItemNotTakenOutException();
                }

                return await _itemEventRepository.AppendPutBackAsync(id, item.NextSeq, actor, session);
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

        /// <inheritdoc />
        public async Task<(IEnumerable<Item> Results, int TotalCount)> SearchItemsAsync(string searchTerm, int offset, int limit)
        {
            if (offset < 0)
            {
                throw new InvalidItemInputException("Offset must be greater than or equal to zero.");
            }

            if (limit <= 0)
            {
                throw new InvalidItemInputException("Limit must be greater than zero.");
            }

            if (limit > MaxSearchLimit)
            {
                throw new InvalidItemInputException($"Limit cannot exceed {MaxSearchLimit}.");
            }

            // If search term is empty or whitespace, return all items with pagination
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                IEnumerable<ItemDbModel> allItems = await _itemRepository.GetAllAsync();
                List<ItemDbModel> allItemsList = allItems.ToList();
                int allItemsCount = allItemsList.Count;
                IEnumerable<ItemDbModel> paginatedItems = allItemsList.Skip(offset).Take(limit);
                IEnumerable<Item> allItemsResult = paginatedItems.Select(ToItem);

                return (allItemsResult, allItemsCount);
            }

            (IEnumerable<ItemDbModel> results, int totalCount) = await _itemRepository.SearchAsync(searchTerm, offset, limit);
            IEnumerable<Item> items = results.Select(ToItem);

            return (items, totalCount);
        }

        /// <summary>
        /// Appends one event to an item's history in a transaction of its own: reads the item, lets
        /// <paramref name="append"/> refuse or append after its last seq, and answers the item as it then is.
        /// </summary>
        /// <param name="id">The item's id.</param>
        /// <param name="actorId">The account of who does it.</param>
        /// <param name="append">Refuses what the item's state does not allow, or appends; false when another write got there first.</param>
        /// <returns>The item, with its new take-out state.</returns>
        private async Task<Item> AppendToHistoryAsync(Guid id, Guid actorId, Func<ItemForWriteDbModel, User, IDbSession, Task<bool>> append)
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                User actor = await GetActorAsync(actorId, session);
                ItemForWriteDbModel item = (await RequireForWriteAsync(new[] { id }, session))[0];

                if (!await append(item, actor, session))
                {
                    throw new ItemChangedConcurrentlyException();
                }

                // The event's foreign key holds the item's row until the commit, so it is still there to read.
                ItemDbModel updated = await _itemRepository.GetByIdAsync(id, session) ?? throw new ItemNotFoundException(id);

                await session.CommitAsync();
                return ToItem(updated);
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
        private async Task<IReadOnlyList<ItemForWriteDbModel>> RequireForWriteAsync(Guid[] ids, IDbSession session)
        {
            IReadOnlyList<ItemForWriteDbModel> items = await _itemRepository.GetForWriteAsync(ids, session);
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
        private async Task<User> GetActorAsync(Guid actorId, IDbSession session)
        {
            return await _userRepository.GetByIdAsync(actorId, session) ?? throw AuthenticatedUserException.AccountGone();
        }

        /// <summary>
        /// Checks that items can be put in a location: it exists and has no child locations.
        /// </summary>
        /// <param name="locationId">The location's id.</param>
        /// <param name="session">The write's session.</param>
        /// <returns>The location, as a move records it.</returns>
        /// <exception cref="InvalidItemInputException">The location does not exist or has child locations.</exception>
        private async Task<ItemEventLocation> CheckItemsCanGoInAsync(string locationId, IDbSession session)
        {
            ItemEventLocation location = await GetEventLocationAsync(locationId, session)
                ?? throw new InvalidItemInputException($"Location with ID '{locationId}' does not exist.");

            if (await _locationRepository.HasChildrenAsync(locationId, session))
            {
                throw new InvalidItemInputException("Items cannot be added to the selected location because it has child locations. Please select a more specific location.");
            }

            return location;
        }

        private async Task<ItemEventLocation?> GetEventLocationAsync(string locationId, IDbSession session)
        {
            LocationDbModel? location = await _locationRepository.GetByIdAsync(locationId, session);
            return location == null ? null : new ItemEventLocation { Id = location.Id, Name = location.Name };
        }

        /// <summary>
        /// Converts a database model to an item, issuing its photo's URLs when it has a photo. The one place an item's
        /// <see cref="Item.Photo"/> is set.
        /// </summary>
        private Item ToItem(ItemDbModel itemDbModel)
        {
            ItemPhoto? photo = itemDbModel.PhotoFileId is Guid photoFileId ? _photoUrlSigner.Issue(itemDbModel.Id, photoFileId) : null;
            return itemDbModel.ToDomainItem(photo);
        }
    }
}
