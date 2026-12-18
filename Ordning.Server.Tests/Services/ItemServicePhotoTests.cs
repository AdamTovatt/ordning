using ByteShelfClient;
using ByteShelfClient.InMemory;
using ByteShelfCommon;
using EasyReasy.Database;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.Photos;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for how ItemService keeps items' photos, over ByteShelf's in-memory client.
    /// </summary>
    public class ItemServicePhotoTests : IAsyncLifetime
    {
        private readonly Guid _itemId = Guid.NewGuid();

        private Mock<IItemRepository> MockItemRepository { get; } = new Mock<IItemRepository>(MockBehavior.Strict);
        private PhotoUrlSigner Signer { get; } = new PhotoUrlSigner("a-photo-url-signing-key-for-the-tests-of-it", new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.Zero)));
        private IShelfClient Shelf { get; set; } = null!;
        private ByteShelfItemPhotoStore Store { get; set; } = null!;

        public async Task InitializeAsync()
        {
            InMemoryByteShelfClient client = new InMemoryByteShelfClient();
            await client.CreateShelfAsync("ordning-test");
            Shelf = client.Shelf("ordning-test");
            Store = new ByteShelfItemPhotoStore(Shelf);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemHasNoPhoto_StoresItAndThenNamesIt()
        {
            // Arrange
            ItemExists(true);
            PhotoSwap swap = SwapsPhoto(previousPhotoFileId: null);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act
            Item? result = await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Guid stored = swap.SetPhotoFileId();
            ShelfFile file = await Shelf.GetFileAsync(stored);
            Assert.StartsWith($"/items/{_itemId}/", file.Path);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.Equal(TestPhotos.Jpeg.Length, file.SizeBytes);
            AssertPhotoIs(stored, result.Photo);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemHasAPhoto_DeletesThePreviousOneLast()
        {
            // Arrange
            using MemoryStream previous = new MemoryStream(TestPhotos.Png);
            Guid previousPhotoFileId = await Store.StoreAsync(_itemId, previous, PhotoFormat.Png, CancellationToken.None);
            ItemExists(true);
            PhotoSwap swap = SwapsPhoto(previousPhotoFileId);
            using MemoryStream content = new MemoryStream(TestPhotos.Heic);

            // Act
            Item? result = await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            AssertPhotoIs(swap.SetPhotoFileId(), result.Photo);
            await AssertDeletedAsync(previousPhotoFileId);
            Assert.Single(await Shelf.GetTrashAsync());
        }

        [Fact]
        public async Task SetPhotoAsync_WhenNotAnImage_RefusesAndStoresNothing()
        {
            // Arrange
            using MemoryStream content = new MemoryStream("GIF89a, which is no photo an item may have"u8.ToArray());

            // Act & Assert
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            Assert.Equal("The photo must be a JPEG, PNG, WebP or HEIC/HEIF image.", exception.Message);
            Assert.Empty((await Shelf.ListAsync()).Files);
            Assert.Empty((await Shelf.ListAsync()).Directories);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemDoesNotExist_ReturnsNullAndStoresNothing()
        {
            // Arrange
            ItemExists(false);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act
            Item? result = await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            Assert.Null(result);
            Assert.Empty((await Shelf.ListAsync()).Directories);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemIsDeletedWhileThePhotoIsStored_DeletesThePhotoAndReturnsNull()
        {
            // Arrange
            ItemExists(true);
            PhotoSwap swap = SwapsPhoto(previousPhotoFileId: null, itemFound: false);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act
            Item? result = await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            Assert.Null(result);
            await AssertDeletedAsync(swap.SetPhotoFileId());
        }

        [Fact]
        public async Task SetPhotoAsync_WhenTheRowUpdateFailsAndTheRowDoesNotNameThePhoto_DeletesThePhotoAndThrows()
        {
            // Arrange
            ItemExists(true);
            PhotoSwap swap = SwapFails();
            MockItemRepository.Setup(r => r.GetPhotoFileIdAsync(_itemId, null)).ReturnsAsync((Guid?)null);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            await Assert.ThrowsAsync<TimeoutException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            await AssertDeletedAsync(swap.SetPhotoFileId());
        }

        [Fact]
        public async Task SetPhotoAsync_WhenTheRowUpdateCommittedButItsAnswerWasLost_KeepsThePhotoAndThrows()
        {
            // Arrange
            ItemExists(true);
            PhotoSwap swap = SwapFails();
            MockItemRepository.Setup(r => r.GetPhotoFileIdAsync(_itemId, null)).ReturnsAsync(() => swap.SetPhotoFileId());
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            await Assert.ThrowsAsync<TimeoutException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            ShelfFile kept = await Shelf.GetFileAsync(swap.SetPhotoFileId());
            Assert.Equal("image/jpeg", kept.ContentType);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenTheRowUpdateFailsAndTheRowCannotBeRead_KeepsThePhotoAndThrows()
        {
            // Arrange
            ItemExists(true);
            PhotoSwap swap = SwapFails();
            MockItemRepository.Setup(r => r.GetPhotoFileIdAsync(_itemId, null)).ThrowsAsync(new TimeoutException("Still no database."));
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            Assert.Equal("The database did not answer.", exception.Message);
            await Shelf.GetFileAsync(swap.SetPhotoFileId());
        }

        [Fact]
        public async Task SetPhotoAsync_WhenByteShelfDoesNotStoreThePhoto_LeavesTheItemAsItWas()
        {
            // Arrange
            ItemExists(true);
            Mock<IItemPhotoStore> store = new Mock<IItemPhotoStore>(MockBehavior.Strict);
            store
                .Setup(s => s.StoreAsync(_itemId, It.IsAny<Stream>(), PhotoFormat.Jpeg, It.IsAny<CancellationToken>()))
                .ThrowsAsync(Unavailable());
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => CreateService(store.Object).SetPhotoAsync(_itemId, content, CancellationToken.None));
            MockItemRepository.Verify(r => r.SwapPhotoAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenThePreviousPhotoIsNotDeleted_StillReturnsTheItemWithItsNewPhoto()
        {
            // Arrange
            Guid newPhotoFileId = Guid.NewGuid();
            Guid previousPhotoFileId = Guid.NewGuid();
            ItemExists(true);
            MockItemRepository
                .Setup(r => r.SwapPhotoAsync(_itemId, newPhotoFileId, null))
                .ReturnsAsync(Swapped(newPhotoFileId, previousPhotoFileId));
            Mock<IItemPhotoStore> store = new Mock<IItemPhotoStore>(MockBehavior.Strict);
            store
                .Setup(s => s.StoreAsync(_itemId, It.IsAny<Stream>(), PhotoFormat.Jpeg, It.IsAny<CancellationToken>()))
                .ReturnsAsync(newPhotoFileId);
            store
                .Setup(s => s.DeleteAsync(previousPhotoFileId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(Unavailable());
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act
            Item? result = await CreateService(store.Object).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            AssertPhotoIs(newPhotoFileId, result.Photo);
            store.Verify(s => s.DeleteAsync(previousPhotoFileId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenTheStreamIsPartlyRead_StoresFromWhereItWas()
        {
            // Arrange
            ItemExists(true);
            PhotoSwap swap = SwapsPhoto(previousPhotoFileId: null);
            using MemoryStream content = new MemoryStream(new byte[] { 1, 2, 3 }.Concat(TestPhotos.WebP).ToArray());
            content.Position = 3;

            // Act
            await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            ShelfFile stored = await Shelf.GetFileAsync(swap.SetPhotoFileId());
            Assert.Equal("image/webp", stored.ContentType);
            Assert.Equal(TestPhotos.WebP.Length, stored.SizeBytes);
        }

        [Fact]
        public async Task RemovePhotoAsync_WhenItemHasAPhoto_ClearsItAndThenDeletesIt()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid photoFileId = await Store.StoreAsync(_itemId, content, PhotoFormat.Jpeg, CancellationToken.None);
            MockItemRepository
                .Setup(r => r.SwapPhotoAsync(_itemId, null, null))
                .ReturnsAsync(Swapped(photoFileId: null, previousPhotoFileId: photoFileId));

            // Act
            Item? result = await CreateService(Store).RemovePhotoAsync(_itemId);

            // Assert
            Assert.NotNull(result);
            Assert.Null(result.Photo);
            await AssertDeletedAsync(photoFileId);
        }

        [Fact]
        public async Task RemovePhotoAsync_WhenItemHasNoPhoto_DeletesNothing()
        {
            // Arrange
            MockItemRepository
                .Setup(r => r.SwapPhotoAsync(_itemId, null, null))
                .ReturnsAsync(Swapped(photoFileId: null, previousPhotoFileId: null));

            // Act
            Item? result = await CreateService(new Mock<IItemPhotoStore>(MockBehavior.Strict).Object).RemovePhotoAsync(_itemId);

            // Assert
            Assert.NotNull(result);
            Assert.Null(result.Photo);
        }

        [Fact]
        public async Task RemovePhotoAsync_WhenItemDoesNotExist_ReturnsNull()
        {
            // Arrange
            MockItemRepository
                .Setup(r => r.SwapPhotoAsync(_itemId, null, null))
                .ReturnsAsync((ItemPhotoSwapDbModel?)null);

            // Act
            Item? result = await CreateService(Store).RemovePhotoAsync(_itemId);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public async Task DeleteItemAsync_WhenItemHasAPhoto_DeletesItAfterTheItem()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid photoFileId = await Store.StoreAsync(_itemId, content, PhotoFormat.Jpeg, CancellationToken.None);
            MockItemRepository
                .Setup(r => r.DeleteAsync(_itemId, null))
                .ReturnsAsync(Swapped(photoFileId, previousPhotoFileId: null));

            // Act
            bool result = await CreateService(Store).DeleteItemAsync(_itemId);

            // Assert
            Assert.True(result);
            await AssertDeletedAsync(photoFileId);
        }

        [Fact]
        public async Task DeleteItemAsync_WhenThePhotoIsNotDeleted_StillReturnsTheItemDeleted()
        {
            // Arrange
            Guid photoFileId = Guid.NewGuid();
            MockItemRepository
                .Setup(r => r.DeleteAsync(_itemId, null))
                .ReturnsAsync(Swapped(photoFileId, previousPhotoFileId: null));
            Mock<IItemPhotoStore> store = new Mock<IItemPhotoStore>(MockBehavior.Strict);
            store
                .Setup(s => s.DeleteAsync(photoFileId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(Unavailable());

            // Act
            bool result = await CreateService(store.Object).DeleteItemAsync(_itemId);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public async Task OpenPhotoAsync_WhenTheItemStillHasThePhoto_OpensItsFileInItsSize()
        {
            // Arrange
            Guid photoFileId = Guid.NewGuid();
            SignedPhotoLink link = TestPhotoLinks.LinkFrom(Signer.Issue(_itemId, photoFileId).PreviewUrl);
            TimeSpan? validFor = Signer.Verify(link);
            Assert.NotNull(validFor);
            MockItemRepository.Setup(r => r.GetPhotoFileIdAsync(_itemId, null)).ReturnsAsync(photoFileId);
            PhotoNotReady notReady = new PhotoNotReady();
            Mock<IItemPhotoStore> store = new Mock<IItemPhotoStore>(MockBehavior.Strict);
            store
                .Setup(s => s.OpenAsync(photoFileId, PhotoSize.Preview, validFor.Value, It.IsAny<CancellationToken>()))
                .ReturnsAsync(notReady);

            // Act
            PhotoReadResult result = await CreateService(store.Object).OpenPhotoAsync(link, CancellationToken.None);

            // Assert
            Assert.Same(notReady, result);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task OpenPhotoAsync_WhenTheItemNoLongerHasThePhoto_ReturnsMissingWithoutAskingByteShelf(bool itemHasAnotherPhoto)
        {
            // Arrange: the photo was replaced or removed, but deleting its file failed, so ByteShelf would still serve it.
            SignedPhotoLink link = TestPhotoLinks.LinkFrom(Signer.Issue(_itemId, Guid.NewGuid()).ThumbnailUrl);
            MockItemRepository
                .Setup(r => r.GetPhotoFileIdAsync(_itemId, null))
                .ReturnsAsync(itemHasAnotherPhoto ? Guid.NewGuid() : null);

            // Act
            PhotoReadResult result = await CreateService(new Mock<IItemPhotoStore>(MockBehavior.Strict).Object).OpenPhotoAsync(link, CancellationToken.None);

            // Assert
            Assert.IsType<PhotoMissing>(result);
        }

        [Fact]
        public async Task OpenPhotoAsync_WithAChangedUrl_RefusesWithoutReadingTheRowOrAskingByteShelf()
        {
            // Arrange
            SignedPhotoLink issued = TestPhotoLinks.LinkFrom(Signer.Issue(_itemId, Guid.NewGuid()).ThumbnailUrl);
            SignedPhotoLink otherFile = new SignedPhotoLink
            {
                ItemId = issued.ItemId,
                Size = issued.Size,
                FileId = Guid.NewGuid(),
                Expires = issued.Expires,
                Signature = issued.Signature,
            };

            // Act
            PhotoReadResult result = await CreateService(new Mock<IItemPhotoStore>(MockBehavior.Strict).Object).OpenPhotoAsync(otherFile, CancellationToken.None);

            // Assert
            Assert.IsType<PhotoLinkRefused>(result);
        }

        private ItemService CreateService(IItemPhotoStore store)
        {
            return new ItemService(
                MockItemRepository.Object,
                new Mock<ILocationRepository>(MockBehavior.Strict).Object,
                store,
                Signer,
                NullLogger<ItemService>.Instance);
        }

        private void ItemExists(bool exists)
        {
            MockItemRepository.Setup(r => r.ExistsAsync(_itemId, null)).ReturnsAsync(exists);
        }

        /// <summary>
        /// Sets up the row update that sets the item's photo, recording the photo it is set to; when
        /// <paramref name="itemFound"/> is false, the item is gone by then.
        /// </summary>
        private PhotoSwap SwapsPhoto(Guid? previousPhotoFileId, bool itemFound = true)
        {
            PhotoSwap swap = new PhotoSwap();
            MockItemRepository
                .Setup(r => r.SwapPhotoAsync(_itemId, It.IsAny<Guid?>(), null))
                .Callback((Guid _, Guid? photoFileId, IDbSession? _) => swap.Record(photoFileId))
                .ReturnsAsync((Guid _, Guid? photoFileId, IDbSession? _) => itemFound ? Swapped(photoFileId, previousPhotoFileId) : null);
            return swap;
        }

        /// <summary>
        /// Sets up the row update that sets the item's photo to fail, recording the photo it was asked to set.
        /// </summary>
        private PhotoSwap SwapFails()
        {
            PhotoSwap swap = new PhotoSwap();
            MockItemRepository
                .Setup(r => r.SwapPhotoAsync(_itemId, It.IsAny<Guid?>(), null))
                .Callback((Guid _, Guid? photoFileId, IDbSession? _) => swap.Record(photoFileId))
                .ThrowsAsync(new TimeoutException("The database did not answer."));
            return swap;
        }

        private ItemPhotoSwapDbModel Swapped(Guid? photoFileId, Guid? previousPhotoFileId)
        {
            return new ItemPhotoSwapDbModel
            {
                Id = _itemId,
                Name = "Item With Photo",
                LocationId = "test-location",
                PhotoFileId = photoFileId,
                PreviousPhotoFileId = previousPhotoFileId,
            };
        }

        private void AssertPhotoIs(Guid photoFileId, ItemPhoto? photo)
        {
            ItemPhoto expected = Signer.Issue(_itemId, photoFileId);
            Assert.NotNull(photo);
            Assert.Equal(expected.ThumbnailUrl, photo.ThumbnailUrl);
            Assert.Equal(expected.PreviewUrl, photo.PreviewUrl);
        }

        private async Task AssertDeletedAsync(Guid photoFileId)
        {
            ByteShelfException exception = await Assert.ThrowsAsync<ByteShelfException>(() => Shelf.GetFileAsync(photoFileId));
            Assert.True(exception.IsNotFound);
        }

        private static ByteShelfUnavailableException Unavailable()
        {
            return new ByteShelfUnavailableException("ByteShelf could not be reached.", new HttpRequestException());
        }

        /// <summary>
        /// The photo file id the service asked the row update to set.
        /// </summary>
        private sealed class PhotoSwap
        {
            private Guid? _photoFileId;

            public void Record(Guid? photoFileId)
            {
                _photoFileId = photoFileId;
            }

            public Guid SetPhotoFileId()
            {
                return _photoFileId ?? throw new InvalidOperationException("The service never asked the row to name a photo.");
            }
        }
    }
}
