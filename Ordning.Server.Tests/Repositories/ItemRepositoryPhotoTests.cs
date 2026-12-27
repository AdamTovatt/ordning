using EasyReasy.Database;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for how ItemRepository keeps an item's photo.
    /// </summary>
    public class ItemRepositoryPhotoTests : RepositoryTestBase
    {
        private ItemRepository Repository { get; set; } = null!;
        private LocationRepository LocationRepository { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Repository = new ItemRepository(TestDatabaseManager.DataSource, SessionFactory);
            LocationRepository = new LocationRepository(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task SetPhotoFileIdAsync_WhenItemHasNoPhoto_SetsIt()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();

                // Act
                ItemDbModel? result = await Repository.SetPhotoFileIdAsync(itemId, photoFileId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(itemId, result.Id);
                Assert.Equal(photoFileId, result.PhotoFileId);

                ItemDbModel? retrieved = await Repository.GetByIdAsync(itemId, session);
                Assert.NotNull(retrieved);
                Assert.Equal(photoFileId, retrieved.PhotoFileId);
            }
        }

        [Fact]
        public async Task SetPhotoFileIdAsync_WhenItemHasAPhoto_ReplacesIt()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                await Repository.SetPhotoFileIdAsync(itemId, Guid.NewGuid(), session);
                Guid secondPhotoFileId = Guid.NewGuid();

                // Act
                ItemDbModel? result = await Repository.SetPhotoFileIdAsync(itemId, secondPhotoFileId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(secondPhotoFileId, result.PhotoFileId);
            }
        }

        [Fact]
        public async Task SetPhotoFileIdAsync_WithNoPhoto_ClearsIt()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                await Repository.SetPhotoFileIdAsync(itemId, Guid.NewGuid(), session);

                // Act
                ItemDbModel? result = await Repository.SetPhotoFileIdAsync(itemId, null, session);

                // Assert
                Assert.NotNull(result);
                Assert.Null(result.PhotoFileId);

                ItemDbModel? retrieved = await Repository.GetByIdAsync(itemId, session);
                Assert.NotNull(retrieved);
                Assert.Null(retrieved.PhotoFileId);
            }
        }

        [Fact]
        public async Task SetPhotoFileIdAsync_WhenItemDoesNotExist_ReturnsNull()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Act
                ItemDbModel? result = await Repository.SetPhotoFileIdAsync(Guid.NewGuid(), Guid.NewGuid(), session);

                // Assert
                Assert.Null(result);
            }
        }

        [Fact]
        public async Task GetByIdAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SetPhotoFileIdAsync(itemId, photoFileId, session);

                // Act
                ItemDbModel? result = await Repository.GetByIdAsync(itemId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(photoFileId, result.PhotoFileId);
            }
        }

        [Fact]
        public async Task GetAllAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SetPhotoFileIdAsync(itemId, photoFileId, session);

                // Act
                IEnumerable<ItemDbModel> result = await Repository.GetAllAsync(session);

                // Assert
                Assert.Equal(photoFileId, Assert.Single(result, i => i.Id == itemId).PhotoFileId);
            }
        }

        [Fact]
        public async Task GetByLocationIdAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                ItemDbModel? updated = await Repository.SetPhotoFileIdAsync(itemId, photoFileId, session);
                Assert.NotNull(updated);

                // Act
                IEnumerable<ItemDbModel> result = await Repository.GetByLocationIdAsync(updated.LocationId, session);

                // Assert
                Assert.Equal(photoFileId, Assert.Single(result).PhotoFileId);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session, "Photographed zebrastripe");
                Guid photoFileId = Guid.NewGuid();
                await Repository.SetPhotoFileIdAsync(itemId, photoFileId, session);

                // Act
                (IEnumerable<ItemDbModel> result, int _) = await Repository.SearchAsync("zebrastripe", 0, 10, session);

                // Assert
                Assert.Equal(photoFileId, Assert.Single(result, i => i.Id == itemId).PhotoFileId);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdAsync_WhenItemHasPhoto_ReturnsIt()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SetPhotoFileIdAsync(itemId, photoFileId, session);

                // Act
                Guid? result = await Repository.GetPhotoFileIdAsync(itemId, session);

                // Assert
                Assert.Equal(photoFileId, result);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdAsync_WhenItemHasNoPhoto_ReturnsNull()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);

                // Act
                Guid? result = await Repository.GetPhotoFileIdAsync(itemId, session);

                // Assert
                Assert.Null(result);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdAsync_WhenItemDoesNotExist_ReturnsNull()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Act
                Guid? result = await Repository.GetPhotoFileIdAsync(Guid.NewGuid(), session);

                // Assert
                Assert.Null(result);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdsAsync_WhenItemsHavePhotos_ReturnsEachOfThem()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid firstPhotoFileId = Guid.NewGuid();
                Guid secondPhotoFileId = Guid.NewGuid();
                await Repository.SetPhotoFileIdAsync(await CreateItemAsync(session), firstPhotoFileId, session);
                await Repository.SetPhotoFileIdAsync(await CreateItemAsync(session), secondPhotoFileId, session);
                await CreateItemAsync(session, "Item Without Photo");

                // Act
                IReadOnlySet<Guid> result = await Repository.GetPhotoFileIdsAsync(session);

                // Assert
                Assert.Contains(firstPhotoFileId, result);
                Assert.Contains(secondPhotoFileId, result);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdsAsync_WhenAPhotoWasReplaced_LeavesTheReplacedOneOut()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid replacedPhotoFileId = Guid.NewGuid();
                Guid currentPhotoFileId = Guid.NewGuid();
                await Repository.SetPhotoFileIdAsync(itemId, replacedPhotoFileId, session);
                await Repository.SetPhotoFileIdAsync(itemId, currentPhotoFileId, session);

                // Act
                IReadOnlySet<Guid> result = await Repository.GetPhotoFileIdsAsync(session);

                // Assert
                Assert.DoesNotContain(replacedPhotoFileId, result);
                Assert.Contains(currentPhotoFileId, result);
            }
        }

        private async Task<Guid> CreateItemAsync(IDbSession session, string name = "Item With Photo")
        {
            string locationId = $"test-location-{Guid.NewGuid()}";
            await LocationRepository.CreateAsync(
                id: locationId,
                name: "Test Location",
                description: null,
                parentLocationId: null,
                session: session);

            Guid itemId = Guid.NewGuid();
            await Repository.CreateAsync(
                id: itemId,
                name: name,
                description: null,
                locationId: locationId,
                properties: null,
                session: session);

            return itemId;
        }
    }
}
