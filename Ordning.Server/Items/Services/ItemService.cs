using System.Collections.Generic;
using System.Linq;
using EasyReasy.Database;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Implementation of <see cref="IItemService"/> that provides item business logic operations.
    /// </summary>
    public class ItemService : IItemService
    {
        private readonly IItemRepository _itemRepository;
        private readonly ILocationRepository _locationRepository;
        private readonly IItemPhotoStore _photoStore;
        private readonly IPhotoUrlSigner _photoUrlSigner;
        private readonly ILogger<ItemService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemService"/> class.
        /// </summary>
        /// <param name="itemRepository">The item repository for database access.</param>
        /// <param name="locationRepository">The location repository for validation.</param>
        /// <param name="photoStore">Where the items' photos are kept.</param>
        /// <param name="photoUrlSigner">Issues and verifies the URLs a browser gets a photo from.</param>
        /// <param name="logger">The logger.</param>
        public ItemService(IItemRepository itemRepository, ILocationRepository locationRepository, IItemPhotoStore photoStore, IPhotoUrlSigner photoUrlSigner, ILogger<ItemService> logger)
        {
            _itemRepository = itemRepository;
            _locationRepository = locationRepository;
            _photoStore = photoStore;
            _photoUrlSigner = photoUrlSigner;
            _logger = logger;
        }

        /// <summary>
        /// Gets an item by its unique identifier.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item if found; otherwise, null.</returns>
        public async Task<Item?> GetItemByIdAsync(Guid id)
        {
            ItemDbModel? itemDbModel = await _itemRepository.GetByIdAsync(id);
            if (itemDbModel == null)
            {
                return null;
            }

            return ToItem(itemDbModel);
        }

        /// <summary>
        /// Gets all items in the system.
        /// </summary>
        /// <returns>A collection of all items.</returns>
        public async Task<IEnumerable<Item>> GetAllItemsAsync()
        {
            IEnumerable<ItemDbModel> itemDbModels = await _itemRepository.GetAllAsync();
            return itemDbModels.Select(ToItem);
        }

        /// <summary>
        /// Gets all items in a specific location.
        /// </summary>
        /// <param name="locationId">The unique identifier of the location.</param>
        /// <returns>A collection of items in the specified location.</returns>
        public async Task<IEnumerable<Item>> GetItemsByLocationIdAsync(string locationId)
        {
            IEnumerable<ItemDbModel> itemDbModels = await _itemRepository.GetByLocationIdAsync(locationId);
            return itemDbModels.Select(ToItem);
        }

        /// <summary>
        /// Creates a new item in the system.
        /// </summary>
        /// <param name="name">The name of the item.</param>
        /// <param name="locationId">The location identifier where the item is stored.</param>
        /// <param name="description">The description of the item. Defaults to null.</param>
        /// <param name="properties">The optional properties of the item as key/value pairs. Defaults to null.</param>
        /// <returns>The created item.</returns>
        /// <exception cref="ArgumentException">Thrown when the location does not exist.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the location does not exist or when the location has child locations.</exception>
        public async Task<Item> CreateItemAsync(string name, string locationId, string? description = null, Dictionary<string, string>? properties = null)
        {
            bool locationExists = await _locationRepository.ExistsAsync(locationId);
            if (!locationExists)
            {
                throw new InvalidOperationException($"Location with ID '{locationId}' does not exist.");
            }

            bool hasChildren = await _locationRepository.HasChildrenAsync(locationId);
            if (hasChildren)
            {
                throw new InvalidOperationException("Items cannot be added to the selected location because it has child locations. Please select a more specific location.");
            }

            Guid itemId = Guid.NewGuid();
            ItemDbModel itemDbModel = await _itemRepository.CreateAsync(
                id: itemId,
                name: name,
                description: description,
                locationId: locationId,
                properties: properties);

            return ToItem(itemDbModel);
        }

        /// <summary>
        /// Updates an existing item in the system.
        /// </summary>
        /// <param name="id">The unique identifier of the item to update.</param>
        /// <param name="name">The new name of the item.</param>
        /// <param name="description">The new description of the item. Defaults to null.</param>
        /// <param name="properties">The new properties of the item as key/value pairs. Defaults to null.</param>
        /// <returns>The updated item.</returns>
        /// <exception cref="ArgumentException">Thrown when the item does not exist.</exception>
        public async Task<Item> UpdateItemAsync(Guid id, string name, string? description = null, Dictionary<string, string>? properties = null)
        {
            ItemDbModel? existingItem = await _itemRepository.GetByIdAsync(id);
            if (existingItem == null)
            {
                throw new ArgumentException($"Item with ID '{id}' does not exist.", nameof(id));
            }

            bool updated = await _itemRepository.UpdateAsync(
                id: id,
                name: name,
                description: description,
                properties: properties);

            if (!updated)
            {
                throw new ArgumentException($"Failed to update item with ID '{id}'.", nameof(id));
            }

            ItemDbModel? updatedItem = await _itemRepository.GetByIdAsync(id);
            if (updatedItem == null)
            {
                throw new InvalidOperationException($"Item with ID '{id}' was updated but could not be retrieved.");
            }

            return ToItem(updatedItem);
        }

        /// <summary>
        /// Deletes an item from the system, and then its photo, if it has one.
        /// </summary>
        /// <param name="id">The unique identifier of the item to delete.</param>
        /// <returns>True if the item was found and deleted; otherwise, false.</returns>
        public async Task<bool> DeleteItemAsync(Guid id)
        {
            ItemDbModel? deleted = await _itemRepository.DeleteAsync(id);
            if (deleted == null)
            {
                return false;
            }

            if (deleted.PhotoFileId is Guid photoFileId)
            {
                await DeletePhotoFileAsync(id, photoFileId);
            }

            return true;
        }

        /// <summary>
        /// Sets an item's photo, replacing any it has. The photo is uploaded before the item's row is updated, so the row
        /// never points at a file that was not stored. The previous photo's file is deleted last.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="content">The photo's bytes, read from the stream's current position to its end. The stream must be seekable.</param>
        /// <param name="cancellationToken">Cancels the upload. Once the photo is stored, the row is updated even if the caller has gone.</param>
        /// <returns>The item with its new photo, if it was found; otherwise, null.</returns>
        /// <exception cref="ArgumentException">The photo is not a JPEG, PNG, WebP or HEIC/HEIF image.</exception>
        /// <exception cref="ByteShelfUnavailableException">ByteShelf did not store the photo.</exception>
        public async Task<Item?> SetPhotoAsync(Guid id, Stream content, CancellationToken cancellationToken)
        {
            PhotoFormat? format = await PhotoFormatDetector.DetectAsync(content, cancellationToken);
            if (format == null)
            {
                // No parameter name: the message is shown to whoever chose the photo, who has no use for one.
                throw new ArgumentException("The photo must be a JPEG, PNG, WebP or HEIC/HEIF image.");
            }

            bool itemExists = await _itemRepository.ExistsAsync(id);
            if (!itemExists)
            {
                return null;
            }

            Guid photoFileId = await _photoStore.StoreAsync(id, content, format, cancellationToken);

            ItemPhotoSwapDbModel? swapped;
            try
            {
                swapped = await _itemRepository.SwapPhotoAsync(id, photoFileId);
            }
            catch
            {
                // The update may have committed with only its answer lost, so the file is deleted only if the row
                // does not point at it.
                await DeletePhotoFileUnlessNamedAsync(id, photoFileId);
                throw;
            }

            if (swapped == null)
            {
                // The item was deleted while its photo was being stored.
                await DeletePhotoFileAsync(id, photoFileId);
                return null;
            }

            if (swapped.PreviousPhotoFileId is Guid previousPhotoFileId)
            {
                await DeletePhotoFileAsync(id, previousPhotoFileId);
            }

            return ToItem(swapped);
        }

        /// <summary>
        /// Removes an item's photo: the item's row is cleared first, then the photo's file is deleted.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <returns>The item without a photo, if it was found; otherwise, null.</returns>
        public async Task<Item?> RemovePhotoAsync(Guid id)
        {
            ItemPhotoSwapDbModel? swapped = await _itemRepository.SwapPhotoAsync(id, null);
            if (swapped == null)
            {
                return null;
            }

            if (swapped.PreviousPhotoFileId is Guid previousPhotoFileId)
            {
                await DeletePhotoFileAsync(id, previousPhotoFileId);
            }

            return ToItem(swapped);
        }

        /// <summary>
        /// Opens the photo a signed link points at. The signature is checked first, so a forged link costs no database read.
        /// Then the item's row must still point at the link's file: a replaced or removed photo is never served, even when
        /// deleting its file failed.
        /// </summary>
        /// <param name="link">What the request for the photo carries.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns><see cref="PhotoReady"/>, <see cref="PhotoNotReady"/>, <see cref="PhotoMissing"/> or <see cref="PhotoLinkRefused"/>.</returns>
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

            return await _photoStore.OpenAsync(link.FileId, link.Size, cacheFor, cancellationToken);
        }

        /// <summary>
        /// Moves one or more items to a new location.
        /// </summary>
        /// <param name="itemIds">The unique identifiers of the items to move.</param>
        /// <param name="newLocationId">The unique identifier of the new location.</param>
        /// <returns>The number of items that were moved.</returns>
        /// <exception cref="ArgumentException">Thrown when any item does not exist or when the new location does not exist.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the new location does not exist or when the location has child locations.</exception>
        public async Task<int> MoveItemsAsync(IEnumerable<Guid> itemIds, string newLocationId)
        {
            Guid[] itemIdsArray = itemIds.ToArray();
            if (itemIdsArray.Length == 0)
            {
                throw new ArgumentException("At least one item ID must be provided.", nameof(itemIds));
            }

            bool locationExists = await _locationRepository.ExistsAsync(newLocationId);
            if (!locationExists)
            {
                throw new InvalidOperationException($"Location with ID '{newLocationId}' does not exist.");
            }

            bool hasChildren = await _locationRepository.HasChildrenAsync(newLocationId);
            if (hasChildren)
            {
                throw new InvalidOperationException("Items cannot be added to the selected location because it has child locations. Please select a more specific location.");
            }

            foreach (Guid itemId in itemIdsArray)
            {
                bool itemExists = await _itemRepository.ExistsAsync(itemId);
                if (!itemExists)
                {
                    throw new ArgumentException($"Item with ID '{itemId}' does not exist.", nameof(itemIds));
                }
            }

            int movedCount = await _itemRepository.MoveItemsAsync(itemIdsArray, newLocationId);
            return movedCount;
        }

        /// <summary>
        /// Searches items using full-text search with relevance ranking.
        /// If the search term is empty or whitespace, returns all items with pagination.
        /// </summary>
        /// <param name="searchTerm">The search term to match against item names, descriptions, and properties.</param>
        /// <param name="offset">The number of results to skip for pagination.</param>
        /// <param name="limit">The maximum number of results to return.</param>
        /// <returns>A tuple containing the matching items and the total count of matches.</returns>
        /// <exception cref="ArgumentException">Thrown when pagination parameters are invalid.</exception>
        public async Task<(IEnumerable<Item> Results, int TotalCount)> SearchItemsAsync(string searchTerm, int offset, int limit)
        {
            if (offset < 0)
            {
                throw new ArgumentException("Offset must be greater than or equal to zero.", nameof(offset));
            }

            if (limit <= 0)
            {
                throw new ArgumentException("Limit must be greater than zero.", nameof(limit));
            }

            if (limit > 100)
            {
                throw new ArgumentException("Limit cannot exceed 100.", nameof(limit));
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
        /// Converts a database model to an item, issuing its photo's URLs when it has a photo. The one place an item's
        /// <see cref="Item.Photo"/> is set.
        /// </summary>
        private Item ToItem(ItemDbModel itemDbModel)
        {
            ItemPhoto? photo = itemDbModel.PhotoFileId is Guid photoFileId ? _photoUrlSigner.Issue(itemDbModel.Id, photoFileId) : null;
            return itemDbModel.ToDomainItem(photo);
        }

        /// <summary>
        /// Deletes a photo file that no row points at any more. If the delete fails, the item is still as the caller asked and
        /// the file only stays on the shelf, so the failure is logged rather than failing the request.
        /// </summary>
        private async Task DeletePhotoFileAsync(Guid itemId, Guid photoFileId)
        {
            try
            {
                // Not the request's token: the row no longer points at the file, so the delete finishes even if the caller
                // has gone.
                await _photoStore.DeleteAsync(photoFileId, CancellationToken.None);
            }
            catch (ByteShelfUnavailableException exception)
            {
                _logger.LogWarning(exception, "The photo file {PhotoFileId} of item {ItemId} was not deleted and stays on the shelf.", photoFileId, itemId);
            }
        }

        /// <summary>
        /// Deletes a just-stored photo file after updating the row failed, unless the row points at it after all (the update
        /// committed but its answer was lost). If the row cannot be read either, the file stays on the shelf: deleting a
        /// file the row may point at would break the item's photo.
        /// </summary>
        private async Task DeletePhotoFileUnlessNamedAsync(Guid itemId, Guid photoFileId)
        {
            Guid? currentPhotoFileId;
            try
            {
                currentPhotoFileId = await _itemRepository.GetPhotoFileIdAsync(itemId);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Whether item {ItemId} points at the photo file {PhotoFileId} is unknown, so the file stays on the shelf.", itemId, photoFileId);
                return;
            }

            if (currentPhotoFileId != photoFileId)
            {
                await DeletePhotoFileAsync(itemId, photoFileId);
            }
        }
    }
}
