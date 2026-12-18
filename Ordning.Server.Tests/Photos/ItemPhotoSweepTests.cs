using EasyReasy.Database;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for ItemPhotoSweep, which collects the photo files no item has.
    /// </summary>
    public class ItemPhotoSweepTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.Zero);

        private Mock<IItemPhotoStore> MockStore { get; } = new Mock<IItemPhotoStore>(MockBehavior.Strict);
        private Mock<IItemRepository> MockItemRepository { get; } = new Mock<IItemRepository>(MockBehavior.Strict);
        private ItemPhotoSweep Sweep { get; }

        public ItemPhotoSweepTests()
        {
            Sweep = new ItemPhotoSweep(MockStore.Object, MockItemRepository.Object, new FakeTimeProvider(Now), NullLogger<ItemPhotoSweep>.Instance);
        }

        [Fact]
        public async Task SweepAsync_WhenNoItemHasAFileOldEnough_TrashesIt()
        {
            // Arrange
            StoredPhotoFile orphan = FileStoredAgo(ItemPhotoSweep.MinimumAge);
            StoreHolds(orphan);
            ItemsName();
            TrashesFine(orphan);

            // Act
            await Sweep.SweepAsync(CancellationToken.None);

            // Assert
            MockStore.Verify(s => s.DeleteAsync(orphan.FileId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task SweepAsync_WhenAnItemHasTheFile_KeepsIt()
        {
            // Arrange
            StoredPhotoFile named = FileStoredAgo(TimeSpan.FromDays(30));
            StoreHolds(named);
            ItemsName(named.FileId);

            // Act
            await Sweep.SweepAsync(CancellationToken.None);

            // Assert
            MockStore.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SweepAsync_WhenAFileNoItemHasIsNotOldEnough_KeepsIt()
        {
            // Arrange: just stored, so the row update that names it may still be under way.
            StoredPhotoFile recent = FileStoredAgo(ItemPhotoSweep.MinimumAge - TimeSpan.FromSeconds(1));
            StoreHolds(recent);
            ItemsName();

            // Act
            await Sweep.SweepAsync(CancellationToken.None);

            // Assert
            MockStore.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SweepAsync_Always_ListsTheFilesBeforeReadingWhichOnesItemsHave()
        {
            // Arrange: a row that names a file between the two reads is then seen naming it.
            List<string> calls = new List<string>();
            MockStore
                .Setup(s => s.ListAsync(It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("list"))
                .ReturnsAsync(Array.Empty<StoredPhotoFile>());
            MockItemRepository
                .Setup(r => r.GetPhotoFileIdsAsync(null))
                .Callback(() => calls.Add("read rows"))
                .ReturnsAsync(new HashSet<Guid>());

            // Act
            await Sweep.SweepAsync(CancellationToken.None);

            // Assert
            Assert.Equal(new[] { "list", "read rows" }, calls);
        }

        [Fact]
        public async Task SweepAsync_WhenOneFileIsNotTrashed_StillTrashesTheOthers()
        {
            // Arrange
            StoredPhotoFile stuck = FileStoredAgo(TimeSpan.FromDays(1));
            StoredPhotoFile other = FileStoredAgo(TimeSpan.FromDays(1));
            StoreHolds(stuck, other);
            ItemsName();
            MockStore
                .Setup(s => s.DeleteAsync(stuck.FileId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ByteShelfUnavailableException("ByteShelf failed: database is locked.", new HttpRequestException()));
            TrashesFine(other);

            // Act
            await Sweep.SweepAsync(CancellationToken.None);

            // Assert
            MockStore.Verify(s => s.DeleteAsync(other.FileId, It.IsAny<CancellationToken>()), Times.Once);
        }

        private static StoredPhotoFile FileStoredAgo(TimeSpan age)
        {
            return new StoredPhotoFile { FileId = Guid.NewGuid(), StoredAt = Now - age };
        }

        private void StoreHolds(params StoredPhotoFile[] files)
        {
            MockStore.Setup(s => s.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(files);
        }

        private void ItemsName(params Guid[] fileIds)
        {
            MockItemRepository.Setup(r => r.GetPhotoFileIdsAsync(It.IsAny<IDbSession?>())).ReturnsAsync(fileIds.ToHashSet());
        }

        private void TrashesFine(StoredPhotoFile file)
        {
            MockStore.Setup(s => s.DeleteAsync(file.FileId, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        }
    }
}
