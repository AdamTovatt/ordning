using EasyReasy.Database;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Users.Models;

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
        private readonly ItemEventRecording _recording;
        private readonly ItemPlacement _placement;
        private readonly ItemMapper _mapper;
        private readonly IDbSessionFactory _sessionFactory;
        private readonly IItemPhotoStore _photoStore;
        private readonly IPhotoUrlSigner _photoUrlSigner;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemService"/> class.
        /// </summary>
        /// <param name="itemRepository">The item repository for database access.</param>
        /// <param name="itemEventRepository">The items' histories, which creating an item starts.</param>
        /// <param name="recording">Who adds an item, and the location it is added to, as its history records them.</param>
        /// <param name="placement">Which locations items can be created in.</param>
        /// <param name="mapper">Turns the items read into the items answered with.</param>
        /// <param name="sessionFactory">Opens the transaction each write command runs in.</param>
        /// <param name="photoStore">Where the items' photos are kept.</param>
        /// <param name="photoUrlSigner">Verifies the URLs a browser gets a photo from.</param>
        public ItemService(
            IItemRepository itemRepository,
            IItemEventRepository itemEventRepository,
            ItemEventRecording recording,
            ItemPlacement placement,
            ItemMapper mapper,
            IDbSessionFactory sessionFactory,
            IItemPhotoStore photoStore,
            IPhotoUrlSigner photoUrlSigner)
        {
            _itemRepository = itemRepository;
            _itemEventRepository = itemEventRepository;
            _recording = recording;
            _placement = placement;
            _mapper = mapper;
            _sessionFactory = sessionFactory;
            _photoStore = photoStore;
            _photoUrlSigner = photoUrlSigner;
        }

        /// <inheritdoc />
        public async Task<Item> GetItemByIdAsync(Guid id)
        {
            ItemDbModel itemDbModel = await _itemRepository.GetByIdAsync(id) ?? throw new ItemNotFoundException(id);
            return _mapper.ToItem(itemDbModel);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<Item>> GetAllItemsAsync()
        {
            IEnumerable<ItemDbModel> itemDbModels = await _itemRepository.GetAllAsync();
            return itemDbModels.Select(_mapper.ToItem);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<Item>> GetItemsByLocationIdAsync(string locationId)
        {
            IEnumerable<ItemDbModel> itemDbModels = await _itemRepository.GetByLocationIdAsync(locationId);
            return itemDbModels.Select(_mapper.ToItem);
        }

        /// <inheritdoc />
        public async Task<Item> CreateItemAsync(string name, string locationId, Guid actorId, string? description = null, Dictionary<string, string>? properties = null)
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionWithTransactionAsync())
            {
                User actor = await _recording.GetActorAsync(actorId, session);
                ItemEventLocation addedTo = ItemEventRecording.AsRecorded(await _placement.RequireCanHoldItemsAsync(locationId, session));

                ItemDbModel created = await _itemRepository.CreateAsync(
                    id: Guid.NewGuid(),
                    name: name,
                    description: description,
                    locationId: locationId,
                    properties: properties,
                    session: session);

                await _itemEventRepository.AppendAddedAsync(created.Id, addedTo, actor, session);

                // Read again for the history's one event, which the insert's row was read before. The item is in
                // this transaction alone until the commit, so it is still there to read.
                ItemDbModel itemDbModel = await _itemRepository.GetByIdAsync(created.Id, session)
                    ?? throw new InvalidOperationException($"Item {created.Id}, inserted in this transaction, is gone.");

                await session.CommitAsync();
                return _mapper.ToItem(itemDbModel);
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
                return _mapper.ToItem(updatedItem);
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
            return _mapper.ToItem(updated);
        }

        /// <inheritdoc />
        public async Task<Item> RemovePhotoAsync(Guid id)
        {
            ItemDbModel updated = await _itemRepository.SetPhotoFileIdAsync(id, null) ?? throw new ItemNotFoundException(id);
            return _mapper.ToItem(updated);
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
                IEnumerable<Item> allItemsResult = paginatedItems.Select(_mapper.ToItem);

                return (allItemsResult, allItemsCount);
            }

            (IEnumerable<ItemDbModel> results, int totalCount) = await _itemRepository.SearchAsync(searchTerm, offset, limit);
            IEnumerable<Item> items = results.Select(_mapper.ToItem);

            return (items, totalCount);
        }
    }
}
