using System.Net;
using ByteShelfClient;
using ByteShelfClient.InMemory;
using ByteShelfCommon;
using Moq;
using Ordning.Server.ByteShelf;
using Ordning.Server.Database;
using Ordning.Server.Items.Photos;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for ByteShelfItemPhotoStore, over ByteShelf's in-memory client and, for what it does not model, a mocked shelf.
    /// </summary>
    public class ByteShelfItemPhotoStoreTests : IAsyncLifetime
    {
        private const string ShelfName = "ordning-test";

        private static readonly Guid DatabaseId = Guid.NewGuid();

        private IShelfClient Shelf { get; set; } = null!;
        private ByteShelfItemPhotoStore Store { get; set; } = null!;

        public async Task InitializeAsync()
        {
            InMemoryByteShelfClient client = new InMemoryByteShelfClient();
            await client.CreateShelfAsync(ShelfName);
            Shelf = client.Shelf(ShelfName);
            Store = StoreOn(Shelf);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task StoreAsync_Always_KeepsThePhotoInTheDatabasesDirectoryNamedForItsItemWithItsType()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();
            using MemoryStream content = new MemoryStream(TestPhotos.Heic);

            // Act
            Guid fileId = await Store.StoreAsync(itemId, content, PhotoFormat.Heic, CancellationToken.None);

            // Assert
            ShelfFile stored = await Shelf.GetFileAsync(fileId);
            Assert.Matches($"^/{DatabaseId}/items/{itemId}\\.[0-9a-f-]{{36}}\\.heic$", stored.Path);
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
        public async Task ListAsync_WhenNoPhotoWasStored_ListsNone()
        {
            // Act
            IReadOnlyList<StoredPhotoFile> result = await Store.ListAsync(CancellationToken.None);

            // Assert
            Assert.Empty(result);
        }

        [Fact]
        public async Task ListAsync_WhenPhotosWereStored_ListsEachWithWhenItWasStored()
        {
            // Arrange
            using MemoryStream first = new MemoryStream(TestPhotos.Jpeg);
            using MemoryStream second = new MemoryStream(TestPhotos.Png);
            Guid firstFileId = await Store.StoreAsync(Guid.NewGuid(), first, PhotoFormat.Jpeg, CancellationToken.None);
            Guid secondFileId = await Store.StoreAsync(Guid.NewGuid(), second, PhotoFormat.Png, CancellationToken.None);

            // Act
            IReadOnlyList<StoredPhotoFile> result = await Store.ListAsync(CancellationToken.None);

            // Assert
            Assert.Equal(2, result.Count);
            foreach (Guid fileId in new[] { firstFileId, secondFileId })
            {
                StoredPhotoFile listed = Assert.Single(result, file => file.FileId == fileId);
                Assert.Equal((await Shelf.GetFileAsync(fileId)).CreatedAt, listed.StoredAt);
            }
        }

        [Fact]
        public async Task ListAsync_WhenTheShelfHoldsOtherFiles_ListsOnlyThisDatabasesPhotos()
        {
            // Arrange: another database's photo, with this database's photos' own name; and files outside any photo directory.
            Guid itemId = Guid.NewGuid();
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid fileId = await Store.StoreAsync(itemId, content, PhotoFormat.Jpeg, CancellationToken.None);
            string name = (await Shelf.GetFileAsync(fileId)).Name;
            await UploadAsync($"/{Guid.NewGuid()}/items/{name}");
            await UploadAsync($"/items/{name}");
            await UploadAsync($"/{DatabaseId}/{name}");
            await UploadAsync($"/{DatabaseId}/items-old/{name}");

            // Act
            IReadOnlyList<StoredPhotoFile> result = await Store.ListAsync(CancellationToken.None);

            // Assert
            Assert.Equal(fileId, Assert.Single(result).FileId);
        }

        [Fact]
        public async Task ListAsync_WhenTheListingTakesSeveralPages_ListsEveryPage()
        {
            // Arrange
            ShelfFile first = ListedFile();
            ShelfFile second = ListedFile();
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .SetupSequence(s => s.ListTreeAsync(It.Is<TreeQuery?>(q => q != null && q.After == null), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Page(first, nextCursor: "after-the-first"))
                .ThrowsAsync(new InvalidOperationException("The first page was asked for again instead of the next."));
            shelf
                .Setup(s => s.ListTreeAsync(It.Is<TreeQuery?>(q => q != null && q.After == "after-the-first"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Page(second, nextCursor: null));

            // Act
            IReadOnlyList<StoredPhotoFile> result = await StoreOn(shelf.Object).ListAsync(CancellationToken.None);

            // Assert
            Assert.Equal(new[] { first.Id, second.Id }, result.Select(file => file.FileId));
        }

        [Fact]
        public async Task OpenAsync_WhenByteShelfHasNoneOfTheSize_AnswersMissing()
        {
            // Arrange: the in-memory client makes no derived files.
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            Guid fileId = await Store.StoreAsync(Guid.NewGuid(), content, PhotoFormat.Jpeg, CancellationToken.None);

            // Act
            StoredPhotoResult result = await Store.OpenAsync(fileId, PhotoSize.Thumbnail, CancellationToken.None);

            // Assert
            Assert.IsType<StoredPhotoMissing>(result);
        }

        [Theory]
        [InlineData(PhotoSize.Thumbnail, DerivedKind.Thumbnail)]
        [InlineData(PhotoSize.Preview, DerivedKind.Preview)]
        public async Task OpenAsync_WhenTheSizeIsMade_AnswersIt(PhotoSize size, DerivedKind kind)
        {
            // Arrange
            Guid fileId = Guid.NewGuid();
            using MemoryStream webp = new MemoryStream(TestPhotos.WebP);
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.OpenDerivedAsync(It.Is<EntryReference>(r => r.Id == fileId), kind, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DerivedFileContent("image/webp", webp));

            // Act
            StoredPhotoResult result = await StoreOn(shelf.Object).OpenAsync(fileId, size, CancellationToken.None);

            // Assert
            StoredPhoto photo = Assert.IsType<StoredPhoto>(result);
            Assert.Equal("image/webp", photo.ContentType);
            Assert.Same(webp, photo.Content);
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
            StoredPhotoResult result = await StoreOn(shelf.Object).OpenAsync(Guid.NewGuid(), PhotoSize.Thumbnail, CancellationToken.None);

            // Assert
            Assert.IsType<StoredPhotoNotReady>(result);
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
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => StoreOn(shelf.Object).StoreAsync(Guid.NewGuid(), content, PhotoFormat.Jpeg, CancellationToken.None));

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
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => StoreOn(shelf.Object).DeleteAsync(Guid.NewGuid(), CancellationToken.None));

            // Assert
            Assert.Contains(ShelfName, exception.Message);
            Assert.Same(failure, exception.InnerException);
        }

        [Theory]
        [MemberData(nameof(Failures))]
        public async Task ListAsync_WhenByteShelfFails_ThrowsByteShelfUnavailableNamingTheShelf(string description, Exception failure)
        {
            // Arrange
            _ = description;
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.ListTreeAsync(It.IsAny<TreeQuery?>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(failure);

            // Act
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => StoreOn(shelf.Object).ListAsync(CancellationToken.None));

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
            ByteShelfUnavailableException exception = await Assert.ThrowsAsync<ByteShelfUnavailableException>(() => StoreOn(shelf.Object).OpenAsync(Guid.NewGuid(), PhotoSize.Thumbnail, CancellationToken.None));

            // Assert
            Assert.Contains(ShelfName, exception.Message);
            Assert.Same(failure, exception.InnerException);
        }

        [Fact]
        public async Task OpenAsync_WhenTheCallerCancels_LetsTheCancellationThrough()
        {
            // Arrange
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            Mock<IShelfClient> shelf = MockShelf();
            shelf
                .Setup(s => s.OpenDerivedAsync(It.IsAny<EntryReference>(), It.IsAny<DerivedKind>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TaskCanceledException());

            // Act & Assert
            await Assert.ThrowsAsync<TaskCanceledException>(() => StoreOn(shelf.Object).OpenAsync(Guid.NewGuid(), PhotoSize.Thumbnail, cancellation.Token));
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

        private static ByteShelfItemPhotoStore StoreOn(IShelfClient shelf)
        {
            Mock<IDatabaseIdentityRepository> databaseIdentity = new Mock<IDatabaseIdentityRepository>(MockBehavior.Strict);
            databaseIdentity.Setup(repository => repository.GetDatabaseIdAsync(null)).ReturnsAsync(DatabaseId);
            return new ByteShelfItemPhotoStore(shelf, databaseIdentity.Object);
        }

        private static Mock<IShelfClient> MockShelf()
        {
            Mock<IShelfClient> shelf = new Mock<IShelfClient>(MockBehavior.Strict);
            shelf.Setup(s => s.Name).Returns(ShelfName);
            return shelf;
        }

        private static ShelfFile ListedFile()
        {
            Guid id = Guid.NewGuid();
            string name = $"{Guid.NewGuid()}.{Guid.NewGuid()}.jpg";
            return new ShelfFile
            {
                Id = id,
                ShelfId = Guid.Empty,
                DirectoryId = Guid.Empty,
                Path = $"/{DatabaseId}/items/{name}",
                Name = name,
                ContentType = "image/jpeg",
                SizeBytes = TestPhotos.Jpeg.Length,
                Sha256 = string.Empty,
                CreatedAt = DateTimeOffset.UnixEpoch,
                UpdatedAt = DateTimeOffset.UnixEpoch,
                Encrypted = false,
            };
        }

        private static DirectoryTree Page(ShelfFile file, string? nextCursor)
        {
            return new DirectoryTree
            {
                Directory = new ShelfDirectory
                {
                    Id = Guid.Empty,
                    ShelfId = Guid.Empty,
                    Path = $"/{DatabaseId}/items",
                    Name = "items",
                    CreatedAt = DateTimeOffset.UnixEpoch,
                    Encrypted = false,
                },
                Directories = Array.Empty<ShelfDirectory>(),
                Files = new[] { file },
                NextCursor = nextCursor,
            };
        }

        private async Task UploadAsync(string path)
        {
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            await Shelf.UploadAsync(path, content);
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
