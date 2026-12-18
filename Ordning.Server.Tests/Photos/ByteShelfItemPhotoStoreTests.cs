using System.Net;
using ByteShelfClient;
using ByteShelfClient.InMemory;
using ByteShelfCommon;
using Moq;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Photos;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for ByteShelfItemPhotoStore, over ByteShelf's in-memory client and, for what it does not model, a mocked shelf.
    /// </summary>
    public class ByteShelfItemPhotoStoreTests : IAsyncLifetime
    {
        private const string ShelfName = "ordning-test";

        private IShelfClient Shelf { get; set; } = null!;
        private ByteShelfItemPhotoStore Store { get; set; } = null!;

        public async Task InitializeAsync()
        {
            InMemoryByteShelfClient client = new InMemoryByteShelfClient();
            await client.CreateShelfAsync(ShelfName);
            Shelf = client.Shelf(ShelfName);
            Store = new ByteShelfItemPhotoStore(Shelf);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task StoreAsync_Always_KeepsThePhotoUnderItsItemWithItsType()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();
            using MemoryStream content = new MemoryStream(TestPhotos.Heic);

            // Act
            Guid fileId = await Store.StoreAsync(itemId, content, PhotoFormat.Heic, CancellationToken.None);

            // Assert
            ShelfFile stored = await Shelf.GetFileAsync(fileId);
            Assert.Matches($"^/items/{itemId}/[0-9a-f-]{{36}}\\.heic$", stored.Path);
            Assert.Equal("image/heic", stored.ContentType);
            Assert.Equal(TestPhotos.Heic, await ReadAllAsync(fileId));
        }

        [Fact]
        public async Task StoreAsync_TwiceForOneItem_KeepsBoth()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();
            using MemoryStream first = new MemoryStream(TestPhotos.Jpeg);
            using MemoryStream second = new MemoryStream(TestPhotos.Png);

            // Act
            Guid firstFileId = await Store.StoreAsync(itemId, first, PhotoFormat.Jpeg, CancellationToken.None);
            Guid secondFileId = await Store.StoreAsync(itemId, second, PhotoFormat.Png, CancellationToken.None);

            // Assert
            Assert.NotEqual(firstFileId, secondFileId);
            Assert.Equal(TestPhotos.Jpeg, await ReadAllAsync(firstFileId));
            Assert.Equal(TestPhotos.Png, await ReadAllAsync(secondFileId));
        }

        [Fact]
        public async Task DeleteAsync_Always_MovesThePhotoToTheTrash()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid fileId = await Store.StoreAsync(Guid.NewGuid(), content, PhotoFormat.Jpeg, CancellationToken.None);

            // Act
            await Store.DeleteAsync(fileId, CancellationToken.None);

            // Assert
            ByteShelfException exception = await Assert.ThrowsAsync<ByteShelfException>(() => Shelf.GetFileAsync(fileId));
            Assert.True(exception.IsNotFound);
            Assert.Single(await Shelf.GetTrashAsync());
        }

        [Fact]
        public async Task DeleteAsync_WhenGoneAlready_DoesNothing()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid fileId = await Store.StoreAsync(Guid.NewGuid(), content, PhotoFormat.Jpeg, CancellationToken.None);
            await Store.DeleteAsync(fileId, CancellationToken.None);

            // Act
            await Store.DeleteAsync(fileId, CancellationToken.None);
            await Store.DeleteAsync(Guid.NewGuid(), CancellationToken.None);

            // Assert
            Assert.Single(await Shelf.GetTrashAsync());
        }

        [Fact]
        public async Task OpenAsync_WhenByteShelfHasNoneOfTheSize_AnswersMissing()
        {
            // Arrange: the in-memory client makes no derived files.
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid fileId = await Store.StoreAsync(Guid.NewGuid(), content, PhotoFormat.Jpeg, CancellationToken.None);

            // Act
            PhotoReadResult result = await Store.OpenAsync(fileId, PhotoSize.Thumbnail, TimeSpan.FromHours(1), CancellationToken.None);

            // Assert
            Assert.IsType<PhotoMissing>(result);
        }

        [Theory]
        [InlineData(PhotoSize.Thumbnail, DerivedKind.Thumbnail)]
        [InlineData(PhotoSize.Preview, DerivedKind.Preview)]
        public async Task OpenAsync_WhenTheSizeIsMade_AnswersItForAsLongAsAsked(PhotoSize size, DerivedKind kind)
        {
            // Arrange
            Guid fileId = Guid.NewGuid();
            using MemoryStream webp = new MemoryStream(TestPhotos.WebP);
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.OpenDerivedAsync(It.Is<EntryReference>(r => r.Id == fileId), kind, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DerivedFileContent("image/webp", webp));

            // Act
            PhotoReadResult result = await new ByteShelfItemPhotoStore(shelf.Object).OpenAsync(fileId, size, TimeSpan.FromHours(3), CancellationToken.None);

            // Assert
            PhotoReady ready = Assert.IsType<PhotoReady>(result);
            Assert.Equal("image/webp", ready.ContentType);
            Assert.Same(webp, ready.Content);
            Assert.Equal(TimeSpan.FromHours(3), ready.CacheFor);
        }

        [Fact]
        public async Task OpenAsync_WhenTheSizeIsStillBeingMade_AnswersNotReady()
        {
            // Arrange
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.OpenDerivedAsync(It.IsAny<EntryReference>(), It.IsAny<DerivedKind>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ByteShelfException("Still being made.", ErrorCodes.NotReady, HttpStatusCode.Conflict));

            // Act
            PhotoReadResult result = await new ByteShelfItemPhotoStore(shelf.Object).OpenAsync(Guid.NewGuid(), PhotoSize.Thumbnail, TimeSpan.FromHours(1), CancellationToken.None);

            // Assert
            Assert.IsType<PhotoNotReady>(result);
        }

        [Theory]
        [MemberData(nameof(Failures))]
        public async Task StoreAsync_WhenByteShelfFails_ThrowsByteShelfUnavailableNamingTheShelf(string description, Exception failure)
        {
            // Arrange
            _ = description;
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<UploadOptions?>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(failure);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);

            // Act
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => new ByteShelfItemPhotoStore(shelf.Object).StoreAsync(Guid.NewGuid(), content, PhotoFormat.Jpeg, CancellationToken.None));

            // Assert
            Assert.Contains(ShelfName, exception.Message);
            Assert.Same(failure, exception.InnerException);
        }

        [Theory]
        [MemberData(nameof(Failures))]
        public async Task DeleteAsync_WhenByteShelfFails_ThrowsByteShelfUnavailableNamingTheShelf(string description, Exception failure)
        {
            // Arrange
            _ = description;
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.DeleteFileAsync(It.IsAny<EntryReference>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(failure);

            // Act
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => new ByteShelfItemPhotoStore(shelf.Object).DeleteAsync(Guid.NewGuid(), CancellationToken.None));

            // Assert
            Assert.Contains(ShelfName, exception.Message);
            Assert.Same(failure, exception.InnerException);
        }

        [Theory]
        [MemberData(nameof(Failures))]
        public async Task OpenAsync_WhenByteShelfFails_ThrowsByteShelfUnavailableNamingTheShelf(string description, Exception failure)
        {
            // Arrange
            _ = description;
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.OpenDerivedAsync(It.IsAny<EntryReference>(), It.IsAny<DerivedKind>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(failure);

            // Act
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => new ByteShelfItemPhotoStore(shelf.Object).OpenAsync(Guid.NewGuid(), PhotoSize.Thumbnail, TimeSpan.FromHours(1), CancellationToken.None));

            // Assert
            Assert.Contains(ShelfName, exception.Message);
            Assert.Same(failure, exception.InnerException);
        }

        [Fact]
        public async Task OpenAsync_WhenTheCallerCancels_LetsTheCancellationThrough()
        {
            // Arrange
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.OpenDerivedAsync(It.IsAny<EntryReference>(), It.IsAny<DerivedKind>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TaskCanceledException());

            // Act & Assert
            await Assert.ThrowsAsync<TaskCanceledException>(() => new ByteShelfItemPhotoStore(shelf.Object).OpenAsync(Guid.NewGuid(), PhotoSize.Thumbnail, TimeSpan.FromHours(1), cancellation.Token));
        }

        /// <summary>
        /// Each failure with a description, which names the case in the theory's display name.
        /// </summary>
        public static TheoryData<string, Exception> Failures()
        {
            return new TheoryData<string, Exception>
            {
                { "the key refused", new ByteShelfException("No.", ErrorCodes.InvalidCredentials, HttpStatusCode.Unauthorized) },
                { "the shelf full", new ByteShelfException("Full.", ErrorCodes.QuotaExceeded, HttpStatusCode.RequestEntityTooLarge) },
                { "a server error", new ByteShelfException("Broken.", null, HttpStatusCode.InternalServerError) },
                { "not reached", new HttpRequestException("Connection refused.") },
                { "timed out", new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.") },
            };
        }

        private static Mock<IShelfClient> MockShelf()
        {
            Mock<IShelfClient> shelf = new Mock<IShelfClient>(MockBehavior.Strict);
            shelf.Setup(s => s.Name).Returns(ShelfName);
            return shelf;
        }

        private async Task<byte[]> ReadAllAsync(Guid fileId)
        {
            await using Stream stream = await Shelf.OpenReadAsync(fileId);
            using MemoryStream copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            return copy.ToArray();
        }
    }
}
