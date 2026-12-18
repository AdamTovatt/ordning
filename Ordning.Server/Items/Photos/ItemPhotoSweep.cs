using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Repositories;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Collects the photo files no item has, by comparing the store's files with the items' rows.
    /// </summary>
    public sealed class ItemPhotoSweep : IItemPhotoSweep
    {
        /// <summary>
        /// How long ago a file must have been stored before it may be collected. Far longer than an upload and the row update
        /// after it take, so a file whose row update is still under way is never collected.
        /// </summary>
        public static readonly TimeSpan MinimumAge = TimeSpan.FromHours(1);

        private readonly IItemPhotoStore _photoStore;
        private readonly IItemRepository _itemRepository;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<ItemPhotoSweep> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemPhotoSweep"/> class.
        /// </summary>
        /// <param name="photoStore">Where the items' photos are kept.</param>
        /// <param name="itemRepository">The items' rows, which name the photos the items have.</param>
        /// <param name="timeProvider">The clock a file's age is measured by.</param>
        /// <param name="logger">The logger.</param>
        public ItemPhotoSweep(IItemPhotoStore photoStore, IItemRepository itemRepository, TimeProvider timeProvider, ILogger<ItemPhotoSweep> logger)
        {
            _photoStore = photoStore;
            _itemRepository = itemRepository;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task SweepAsync(CancellationToken cancellationToken)
        {
            // The files are listed before the rows are read, so a row that comes to name a listed file before the read is
            // seen naming it.
            IReadOnlyList<StoredPhotoFile> files = await _photoStore.ListAsync(cancellationToken);
            IReadOnlySet<Guid> namedFileIds = await _itemRepository.GetPhotoFileIdsAsync();
            DateTimeOffset storedBefore = _timeProvider.GetUtcNow() - MinimumAge;

            int trashed = 0;
            int failed = 0;
            ByteShelfUnavailableException? firstFailure = null;
            foreach (StoredPhotoFile file in files)
            {
                if (namedFileIds.Contains(file.FileId) || file.StoredAt > storedBefore)
                {
                    continue;
                }

                try
                {
                    await _photoStore.DeleteAsync(file.FileId, cancellationToken);
                    trashed++;
                }
                catch (ByteShelfUnavailableException exception)
                {
                    // The other files are still collected; this one is tried again by the next sweep.
                    failed++;
                    firstFailure ??= exception;
                }
            }

            if (trashed > 0)
            {
                _logger.LogInformation("Moved {Count} photo files no item has to the shelf's trash.", trashed);
            }

            if (firstFailure != null)
            {
                _logger.LogWarning(firstFailure, "{Count} photo files no item has were not moved to the shelf's trash; the next sweep tries again. The first failure follows.", failed);
            }
        }
    }
}
