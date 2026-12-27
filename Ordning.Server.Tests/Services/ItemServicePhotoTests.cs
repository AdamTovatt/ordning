using ByteShelfClient;
using ByteShelfClient.InMemory;
using ByteShelfCommon;
using EasyReasy.Database;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Ordning.Server.ByteShelf;
using Ordning.Server.Database;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.Photos;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for how ItemService keeps items' photos, over ByteShelf's in-memory client.
    /// </summary>
    public class ItemServicePhotoTests : IAsyncLifetime
    {
        private readonly Guid _itemId = Guid.NewGuid();
        private readonly Guid _databaseId = Guid.NewGuid();

        private Mock<IItemRepository> MockItemRepository { get; } = new Mock<IItemRepository>(MockBehavior.Strict);
        private Mock<IDbSession> MockSession { get; } = new Mock<IDbSession>();
        private PhotoUrlSigner Signer { get; } = new PhotoUrlSigner(TestPhotoSettings.PhotoUrlSigningKey, new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.Zero)));
        private IShelfClient Shelf { get; set; } = null!;
        private ByteShelfItemPhotoStore Store { get; set; } = null!;

        public async Task InitializeAsync()
        {
            InMemoryByteShelfClient client = new InMemoryByteShelfClient();
            await client.CreateShelfAsync("ordning-test");
            Shelf = client.Shelf("ordning-test");
            Mock<IDatabaseIdentityRepository> databaseIdentity = new Mock<IDatabaseIdentityRepository>(MockBehavior.Strict);
            databaseIdentity.Setup(repository => repository.GetDatabaseIdAsync(null)).ReturnsAsync(_databaseId);
            Store = new ByteShelfItemPhotoStore(Shelf, databaseIdentity.Object);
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
            PhotoRowUpdate update = SetsPhoto();
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act
            Item result = await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            Guid stored = update.SetPhotoFileId();
            ShelfFile file = await Shelf.GetFileAsync(stored);
            Assert.StartsWith($"/{_databaseId}/items/{_itemId}.", file.Path);
            Assert.Equal("image/jpeg", file.ContentType);
            Assert.Equal(TestPhotos.Jpeg.Length, file.SizeBytes);
            AssertPhotoIs(stored, result.Photo);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemHasAPhoto_LeavesThePreviousFileForTheSweeper()
        {
            // Arrange
            using MemoryStream previous = new MemoryStream(TestPhotos.Png);
            Guid previousPhotoFileId = await Store.StoreAsync(_itemId, previous, PhotoFormat.Png, CancellationToken.None);
            ItemExists(true);
            PhotoRowUpdate update = SetsPhoto();
            using MemoryStream content = new MemoryStream(TestPhotos.Heic);

            // Act
            Item result = await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            AssertPhotoIs(update.SetPhotoFileId(), result.Photo);
            await AssertStillStoredAsync(previousPhotoFileId);
            Assert.Empty(await Shelf.GetTrashAsync());
        }

        [Fact]
        public async Task SetPhotoAsync_WhenNotAnImage_RefusesAndStoresNothing()
        {
            // Arrange
            using MemoryStream content = new MemoryStream("GIF89a, which is no photo an item may have"u8.ToArray());

            // Act & Assert
            InvalidItemInputException exception = await Assert.ThrowsAsync<InvalidItemInputException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            Assert.Equal("The photo must be a JPEG, PNG, WebP or HEIC/HEIF image.", exception.Message);
            Assert.Empty((await Shelf.ListAsync()).Files);
            Assert.Empty((await Shelf.ListAsync()).Directories);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemDoesNotExist_ThrowsNotFoundAndStoresNothing()
        {
            // Arrange
            ItemExists(false);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            await Assert.ThrowsAsync<ItemNotFoundException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            Assert.Empty((await Shelf.ListAsync()).Directories);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenItemIsDeletedWhileThePhotoIsStored_ThrowsNotFoundAndLeavesTheFileForTheSweeper()
        {
            // Arrange
            ItemExists(true);
            PhotoRowUpdate update = SetsPhoto(itemFound: false);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            await Assert.ThrowsAsync<ItemNotFoundException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            await AssertStillStoredAsync(update.SetPhotoFileId());
        }

        [Fact]
        public async Task SetPhotoAsync_WhenTheRowUpdateFails_ThrowsAndLeavesTheFileForTheSweeper()
        {
            // Arrange: the strict repository would refuse any read of the row, so the failure is all that comes out.
            ItemExists(true);
            PhotoRowUpdate update = SetPhotoFails();
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act & Assert
            TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() => CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None));
            Assert.Equal("The database did not answer.", exception.Message);
            await AssertStillStoredAsync(update.SetPhotoFileId());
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
            MockItemRepository.Verify(r => r.SetPhotoFileIdAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task SetPhotoAsync_WhenTheStreamIsPartlyRead_StoresFromWhereItWas()
        {
            // Arrange
            ItemExists(true);
            PhotoRowUpdate update = SetsPhoto();
            using MemoryStream content = new MemoryStream(new byte[] { 1, 2, 3 }.Concat(TestPhotos.WebP).ToArray());
            content.Position = 3;

            // Act
            await CreateService(Store).SetPhotoAsync(_itemId, content, CancellationToken.None);

            // Assert
            ShelfFile stored = await Shelf.GetFileAsync(update.SetPhotoFileId());
            Assert.Equal("image/webp", stored.ContentType);
            Assert.Equal(TestPhotos.WebP.Length, stored.SizeBytes);
        }

        [Fact]
        public async Task RemovePhotoAsync_WhenItemHasAPhoto_ClearsItAndLeavesTheFileForTheSweeper()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid photoFileId = await Store.StoreAsync(_itemId, content, PhotoFormat.Jpeg, CancellationToken.None);
            MockItemRepository
                .Setup(r => r.SetPhotoFileIdAsync(_itemId, null, null))
                .ReturnsAsync(ItemWithPhoto(photoFileId: null));

            // Act
            Item result = await CreateService(Store).RemovePhotoAsync(_itemId);

            // Assert
            Assert.Null(result.Photo);
            await AssertStillStoredAsync(photoFileId);
        }

        [Fact]
        public async Task RemovePhotoAsync_WhenItemDoesNotExist_ThrowsNotFound()
        {
            // Arrange
            MockItemRepository
                .Setup(r => r.SetPhotoFileIdAsync(_itemId, null, null))
                .ReturnsAsync((ItemDbModel?)null);

            // Act & Assert
            await Assert.ThrowsAsync<ItemNotFoundException>(() => CreateService(Store).RemovePhotoAsync(_itemId));
        }

        [Fact]
        public async Task DeleteItemAsync_WhenTheItemExists_NeverCallsThePhotoStore()
        {
            // Arrange: the strict store would refuse any call.
            MockItemRepository.Setup(r => r.DeleteAsync(_itemId, MockSession.Object)).ReturnsAsync(true);

            // Act
            await CreateService(new Mock<IItemPhotoStore>(MockBehavior.Strict).Object).DeleteItemAsync(_itemId);

            // Assert
            MockItemRepository.Verify(r => r.DeleteAsync(_itemId, MockSession.Object), Times.Once);
        }

        [Fact]
        public async Task OpenPhotoAsync_WhenTheStoreHasThePhoto_AnswersItForAsLongAsTheLinkIsValid()
        {
            // Arrange
            IssuedLink issued = ValidPreviewLink();
            using MemoryStream webp = new MemoryStream(TestPhotos.WebP);
            Mock<IItemPhotoStore> store = StoreAnswers(issued.PhotoFileId, new StoredPhoto("image/webp", webp));

            // Act
            PhotoReadResult result = await CreateService(store.Object).OpenPhotoAsync(issued.Link, CancellationToken.None);

            // Assert
            PhotoReady ready = Assert.IsType<PhotoReady>(result);
            Assert.Equal("image/webp", ready.Photo.ContentType);
            Assert.Same(webp, ready.Photo.Content);
            Assert.Equal(issued.ValidFor, ready.CacheFor);
        }

        [Fact]
        public async Task OpenPhotoAsync_WhenTheStoreIsStillMakingTheSize_AnswersNotReady()
        {
            // Arrange
            IssuedLink issued = ValidPreviewLink();
            Mock<IItemPhotoStore> store = StoreAnswers(issued.PhotoFileId, new StoredPhotoNotReady());

            // Act
            PhotoReadResult result = await CreateService(store.Object).OpenPhotoAsync(issued.Link, CancellationToken.None);

            // Assert
            Assert.IsType<PhotoNotReady>(result);
        }

        [Fact]
        public async Task OpenPhotoAsync_WhenTheStoreHasNoneOfTheSize_AnswersMissing()
        {
            // Arrange
            IssuedLink issued = ValidPreviewLink();
            Mock<IItemPhotoStore> store = StoreAnswers(issued.PhotoFileId, new StoredPhotoMissing());

            // Act
            PhotoReadResult result = await CreateService(store.Object).OpenPhotoAsync(issued.Link, CancellationToken.None);

            // Assert
            Assert.IsType<PhotoMissing>(result);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task OpenPhotoAsync_WhenTheItemNoLongerHasThePhoto_ReturnsMissingWithoutAskingByteShelf(bool itemHasAnotherPhoto)
        {
            // Arrange: the photo was replaced or removed, though its file may still be on the shelf.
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
            Mock<IDbSessionFactory> sessionFactory = new Mock<IDbSessionFactory>(MockBehavior.Strict);
            sessionFactory.Setup(f => f.CreateSessionWithTransactionAsync()).ReturnsAsync(MockSession.Object);
            return new ItemService(
                MockItemRepository.Object,
                new Mock<IItemEventRepository>(MockBehavior.Strict).Object,
                new ItemEventRecording(new Mock<IUserRepository>(MockBehavior.Strict).Object),
                new ItemPlacement(new Mock<ILocationRepository>(MockBehavior.Strict).Object),
                new ItemMapper(Signer),
                sessionFactory.Object,
                store,
                Signer);
        }

        private void ItemExists(bool exists)
        {
            MockItemRepository.Setup(r => r.ExistsAsync(_itemId, null)).ReturnsAsync(exists);
        }

        /// <summary>
        /// Issues a preview link for a new photo of the item, which the item's row still names.
        /// </summary>
        private IssuedLink ValidPreviewLink()
        {
            Guid photoFileId = Guid.NewGuid();
            SignedPhotoLink link = TestPhotoLinks.LinkFrom(Signer.Issue(_itemId, photoFileId).PreviewUrl);
            TimeSpan validFor = Signer.Verify(link) ?? throw new InvalidOperationException("The signer refused its own link.");
            MockItemRepository.Setup(r => r.GetPhotoFileIdAsync(_itemId, null)).ReturnsAsync(photoFileId);
            return new IssuedLink(link, photoFileId, validFor);
        }

        private static Mock<IItemPhotoStore> StoreAnswers(Guid photoFileId, StoredPhotoResult answer)
        {
            Mock<IItemPhotoStore> store = new Mock<IItemPhotoStore>(MockBehavior.Strict);
            store
                .Setup(s => s.OpenAsync(photoFileId, PhotoSize.Preview, It.IsAny<CancellationToken>()))
                .ReturnsAsync(answer);
            return store;
        }

        /// <summary>
        /// Sets up the row update that sets the item's photo, recording the photo it is set to; when
        /// <paramref name="itemFound"/> is false, the item is gone by then.
        /// </summary>
        private PhotoRowUpdate SetsPhoto(bool itemFound = true)
        {
            PhotoRowUpdate update = new PhotoRowUpdate();
            MockItemRepository
                .Setup(r => r.SetPhotoFileIdAsync(_itemId, It.IsAny<Guid?>(), null))
                .Callback((Guid _, Guid? photoFileId, IDbSession? _) => update.Record(photoFileId))
                .ReturnsAsync((Guid _, Guid? photoFileId, IDbSession? _) => itemFound ? ItemWithPhoto(photoFileId) : null);
            return update;
        }

        /// <summary>
        /// Sets up the row update that sets the item's photo to fail, recording the photo it was asked to set.
        /// </summary>
        private PhotoRowUpdate SetPhotoFails()
        {
            PhotoRowUpdate update = new PhotoRowUpdate();
            MockItemRepository
                .Setup(r => r.SetPhotoFileIdAsync(_itemId, It.IsAny<Guid?>(), null))
                .Callback((Guid _, Guid? photoFileId, IDbSession? _) => update.Record(photoFileId))
                .ThrowsAsync(new TimeoutException("The database did not answer."));
            return update;
        }

        private ItemDbModel ItemWithPhoto(Guid? photoFileId)
        {
            return new ItemDbModel
            {
                Id = _itemId,
                Name = "Item With Photo",
                Description = null,
                LocationId = "test-location",
                PropertiesJson = "{}",
                PhotoFileId = photoFileId,
                CreatedAt = DateTimeOffset.UnixEpoch,
                UpdatedAt = DateTimeOffset.UnixEpoch,
                TakenOutAt = null,
                TakeOutNote = null,
                LastSeq = 0,
            };
        }

        private void AssertPhotoIs(Guid photoFileId, ItemPhoto? photo)
        {
            ItemPhoto expected = Signer.Issue(_itemId, photoFileId);
            Assert.NotNull(photo);
            Assert.Equal(expected.ThumbnailUrl, photo.ThumbnailUrl);
            Assert.Equal(expected.PreviewUrl, photo.PreviewUrl);
        }

        private async Task AssertStillStoredAsync(Guid photoFileId)
        {
            // Throws not-found for a file that was never stored or was moved to the trash.
            ShelfFile file = await Shelf.GetFileAsync(photoFileId);
            Assert.Equal(photoFileId, file.Id);
        }

        private static ByteShelfUnavailableException Unavailable()
        {
            return new ByteShelfUnavailableException("ByteShelf could not be reached.", new HttpRequestException());
        }

        /// <summary>
        /// A link the signer issued for a photo the item's row names, and how long it is valid.
        /// </summary>
        private sealed record IssuedLink(SignedPhotoLink Link, Guid PhotoFileId, TimeSpan ValidFor);

        /// <summary>
        /// The photo file id the service asked the row update to set.
        /// </summary>
        private sealed class PhotoRowUpdate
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
