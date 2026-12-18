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
        public async Task SwapPhotoAsync_WhenItemHasNoPhoto_SetsItAndAnswersNoPreviousPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();

                // Act
                ItemPhotoSwapDbModel? result = await Repository.SwapPhotoAsync(itemId, photoFileId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(itemId, result.Id);
                Assert.Equal(photoFileId, result.PhotoFileId);
                Assert.Null(result.PreviousPhotoFileId);

                ItemDbModel? retrieved = await Repository.GetByIdAsync(itemId, session);
                Assert.NotNull(retrieved);
                Assert.Equal(photoFileId, retrieved.PhotoFileId);
            }
        }

        [Fact]
        public async Task SwapPhotoAsync_WhenItemHasPhoto_ReplacesItAndAnswersThePreviousPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid firstPhotoFileId = Guid.NewGuid();
                Guid secondPhotoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, firstPhotoFileId, session);

                // Act
                ItemPhotoSwapDbModel? result = await Repository.SwapPhotoAsync(itemId, secondPhotoFileId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(secondPhotoFileId, result.PhotoFileId);
                Assert.Equal(firstPhotoFileId, result.PreviousPhotoFileId);
            }
        }

        [Fact]
        public async Task SwapPhotoAsync_WithNoPhoto_ClearsItAndAnswersThePreviousPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, photoFileId, session);

                // Act
                ItemPhotoSwapDbModel? result = await Repository.SwapPhotoAsync(itemId, null, session);

                // Assert
                Assert.NotNull(result);
                Assert.Null(result.PhotoFileId);
                Assert.Equal(photoFileId, result.PreviousPhotoFileId);

                ItemDbModel? retrieved = await Repository.GetByIdAsync(itemId, session);
                Assert.NotNull(retrieved);
                Assert.Null(retrieved.PhotoFileId);
            }
        }

        [Fact]
        public async Task SwapPhotoAsync_WhenItemDoesNotExist_ReturnsNull()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Act
                ItemPhotoSwapDbModel? result = await Repository.SwapPhotoAsync(Guid.NewGuid(), Guid.NewGuid(), session);

                // Assert
                Assert.Null(result);
            }
        }

        [Fact]
        public async Task SwapPhotoAsync_WhenAnotherSwapHoldsTheItem_WaitsAndAnswersThePhotoThatSwapSet()
        {
            // Two transactions of their own, so the item must be committed for both to see it, and removed after.
            Guid itemId = await CreateItemAsync(session: null);
            try
            {
                Guid firstPhotoFileId = Guid.NewGuid();
                Guid secondPhotoFileId = Guid.NewGuid();

                await using IDbSession firstSession = await SessionFactory.CreateSessionWithTransactionAsync();
                await using IDbSession secondSession = await SessionFactory.CreateSessionWithTransactionAsync();

                ItemPhotoSwapDbModel? first = await Repository.SwapPhotoAsync(itemId, firstPhotoFileId, firstSession);
                Task<ItemPhotoSwapDbModel?> second = Repository.SwapPhotoAsync(itemId, secondPhotoFileId, secondSession);

                // Proves the two swaps overlap, which any update of the row makes the second wait for. What the row lock
                // (FOR UPDATE) guards is the previous photo the second swap returns, asserted below.
                await Task.Delay(TimeSpan.FromMilliseconds(500));
                Assert.False(second.IsCompleted);

                await firstSession.CommitAsync();
                ItemPhotoSwapDbModel? secondResult = await second;
                await secondSession.CommitAsync();

                Assert.NotNull(first);
                Assert.Null(first.PreviousPhotoFileId);
                Assert.NotNull(secondResult);
                Assert.Equal(firstPhotoFileId, secondResult.PreviousPhotoFileId);
                Assert.Equal(secondPhotoFileId, secondResult.PhotoFileId);
            }
            finally
            {
                ItemDbModel? item = await Repository.DeleteAsync(itemId);
                if (item != null)
                {
                    await LocationRepository.DeleteAsync(item.LocationId);
                }
            }
        }

        [Fact]
        public async Task DeleteAsync_WhenItemHasPhoto_AnswersItsPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, photoFileId, session);

                // Act
                ItemDbModel? result = await Repository.DeleteAsync(itemId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(photoFileId, result.PhotoFileId);
            }
        }

        [Fact]
        public async Task GetByIdAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, photoFileId, session);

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
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, photoFileId, session);

                // Act
                IEnumerable<ItemDbModel> result = await Repository.GetAllAsync(session);

                // Assert
                Assert.Equal(photoFileId, Assert.Single(result, i => i.Id == itemId).PhotoFileId);
            }
        }

        [Fact]
        public async Task GetByLocationIdAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                ItemPhotoSwapDbModel? swapped = await Repository.SwapPhotoAsync(itemId, photoFileId, session);
                Assert.NotNull(swapped);

                // Act
                IEnumerable<ItemDbModel> result = await Repository.GetByLocationIdAsync(swapped.LocationId, session);

                // Assert
                Assert.Equal(photoFileId, Assert.Single(result).PhotoFileId);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenItemHasPhoto_ReturnsItsPhoto()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session, "Photographed zebrastripe");
                Guid photoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, photoFileId, session);

                // Act
                (IEnumerable<ItemDbModel> result, int _) = await Repository.SearchAsync("zebrastripe", 0, 10, session);

                // Assert
                Assert.Equal(photoFileId, Assert.Single(result, i => i.Id == itemId).PhotoFileId);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdAsync_WhenItemHasPhoto_ReturnsIt()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Arrange
                Guid itemId = await CreateItemAsync(session);
                Guid photoFileId = Guid.NewGuid();
                await Repository.SwapPhotoAsync(itemId, photoFileId, session);

                // Act
                Guid? result = await Repository.GetPhotoFileIdAsync(itemId, session);

                // Assert
                Assert.Equal(photoFileId, result);
            }
        }

        [Fact]
        public async Task GetPhotoFileIdAsync_WhenItemHasNoPhoto_ReturnsNull()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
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
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Act
                Guid? result = await Repository.GetPhotoFileIdAsync(Guid.NewGuid(), session);

                // Assert
                Assert.Null(result);
            }
        }

        private async Task<Guid> CreateItemAsync(IDbSession? session, string name = "Item With Photo")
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
