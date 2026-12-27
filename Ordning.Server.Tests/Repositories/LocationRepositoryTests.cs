using EasyReasy.Database;
using Ordning.Server.Database;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for LocationRepository.
    /// </summary>
    public class LocationRepositoryTests : RepositoryTestBase
    {
        private LocationRepository Repository { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Repository = new LocationRepository(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task GetByIdAsync_WhenLocationExists_ReturnsLocation()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = "test-location";
                string name = "Test Location";
                string description = "Test Description";

                LocationDbModel createdLocation = await Repository.CreateAsync(
                    id: id,
                    name: name,
                    description: description,
                    parentLocationId: null,
                    session: session);

                // Act
                LocationDbModel? result = await Repository.GetByIdAsync(id, session);

                // Assert
                Assert.NotNull(result);
                Assert.Equal(createdLocation.Id, result.Id);
                Assert.Equal(name, result.Name);
                Assert.Equal(description, result.Description);
                Assert.Null(result.ParentLocationId);
                Assert.NotEqual(default(DateTimeOffset), result.CreatedAt);
                Assert.NotEqual(default(DateTimeOffset), result.UpdatedAt);
                Assert.Equal(createdLocation.CreatedAt, result.CreatedAt);
                Assert.Equal(createdLocation.UpdatedAt, result.UpdatedAt);
            }
        }

        [Fact]
        public async Task GetByIdAsync_WhenLocationDoesNotExist_ReturnsNull()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = "nonexistent-location";

                // Act
                LocationDbModel? result = await Repository.GetByIdAsync(id, session);

                // Assert
                Assert.Null(result);
            }
        }

        [Fact]
        public async Task CreateAsync_WhenValidData_CreatesLocation()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = "new-location";
                string name = "New Location";
                string description = "New Description";

                // Act
                LocationDbModel result = await Repository.CreateAsync(
                    id: id,
                    name: name,
                    description: description,
                    parentLocationId: null,
                    session: session);

                // Assert
                Assert.Equal(id, result.Id);
                Assert.Equal(name, result.Name);
                Assert.Equal(description, result.Description);
                Assert.Null(result.ParentLocationId);
                Assert.NotEqual(default(DateTimeOffset), result.CreatedAt);
                Assert.NotEqual(default(DateTimeOffset), result.UpdatedAt);
                Assert.True(result.CreatedAt <= DateTimeOffset.UtcNow);
                Assert.True(result.UpdatedAt <= DateTimeOffset.UtcNow);
                Assert.True(result.CreatedAt >= DateTimeOffset.UtcNow.AddSeconds(-5));
                Assert.True(result.UpdatedAt >= DateTimeOffset.UtcNow.AddSeconds(-5));

                // Verify can retrieve by ID
                LocationDbModel? retrieved = await Repository.GetByIdAsync(id, session);
                Assert.NotNull(retrieved);
                Assert.Equal(result.Id, retrieved.Id);
                Assert.Equal(result.CreatedAt, retrieved.CreatedAt);
                Assert.Equal(result.UpdatedAt, retrieved.UpdatedAt);
            }
        }

        [Fact]
        public async Task CreateAsync_WhenValidDataWithParent_CreatesLocationWithParent()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string parentId = $"parent-location-{Guid.NewGuid()}";
                string parentName = "Parent Location";

                LocationDbModel parent = await Repository.CreateAsync(
                    id: parentId,
                    name: parentName,
                    description: null,
                    parentLocationId: null,
                    session: session);

                string childId = $"child-location-{Guid.NewGuid()}";
                string childName = "Child Location";

                // Act
                LocationDbModel result = await Repository.CreateAsync(
                    id: childId,
                    name: childName,
                    description: null,
                    parentLocationId: parentId,
                    session: session);

                // Assert
                Assert.Equal(childId, result.Id);
                Assert.Equal(childName, result.Name);
                Assert.Equal(parentId, result.ParentLocationId);

                // Verify can retrieve by ID
                LocationDbModel? retrieved = await Repository.GetByIdAsync(childId, session);
                Assert.NotNull(retrieved);
                Assert.Equal(parentId, retrieved.ParentLocationId);
            }
        }

        [Fact]
        public async Task GetAllAsync_WhenLocationsExist_ReturnsAllLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id1 = $"location-1-{Guid.NewGuid()}";
                string id2 = $"location-2-{Guid.NewGuid()}";
                string id3 = $"location-3-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: id1,
                    name: "Location 1",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: id2,
                    name: "Location 2",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: id3,
                    name: "Location 3",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetAllAsync(session);

                // Assert
                Assert.Contains(result, l => l.Id == id1);
                Assert.Contains(result, l => l.Id == id2);
                Assert.Contains(result, l => l.Id == id3);
                Assert.True(result.Count() >= 3);

                // Verify ordering by name
                List<LocationDbModel> resultList = result.Where(l => l.Id == id1 || l.Id == id2 || l.Id == id3).ToList();
                Assert.Equal(3, resultList.Count);
                Assert.Equal("Location 1", resultList[0].Name);
                Assert.Equal("Location 2", resultList[1].Name);
                Assert.Equal("Location 3", resultList[2].Name);
            }
        }

        [Fact]
        public async Task GetChildrenAsync_WhenChildrenExist_ReturnsChildren()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string parentId = $"parent-location-{Guid.NewGuid()}";
                string child1Id = $"child-1-{Guid.NewGuid()}";
                string child2Id = $"child-2-{Guid.NewGuid()}";
                string otherId = $"other-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: parentId,
                    name: "Parent Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: child1Id,
                    name: "Child 1",
                    description: null,
                    parentLocationId: parentId,
                    session: session);

                await Repository.CreateAsync(
                    id: child2Id,
                    name: "Child 2",
                    description: null,
                    parentLocationId: parentId,
                    session: session);

                await Repository.CreateAsync(
                    id: otherId,
                    name: "Other Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetChildrenAsync(parentId, session);

                // Assert
                Assert.Equal(2, result.Count());
                Assert.Contains(result, l => l.Id == child1Id);
                Assert.Contains(result, l => l.Id == child2Id);
                Assert.DoesNotContain(result, l => l.Id == otherId);

                // Verify ordering by name
                List<LocationDbModel> resultList = result.ToList();
                Assert.Equal("Child 1", resultList[0].Name);
                Assert.Equal("Child 2", resultList[1].Name);
            }
        }

        [Fact]
        public async Task GetChildrenAsync_WhenNoChildren_ReturnsEmpty()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string parentId = $"parent-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: parentId,
                    name: "Parent Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetChildrenAsync(parentId, session);

                // Assert
                Assert.Empty(result);
            }
        }

        [Fact]
        public async Task GetChildrenAsync_WhenParentDoesNotExist_ReturnsEmpty()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string nonExistentParentId = $"nonexistent-parent-{Guid.NewGuid()}";

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetChildrenAsync(nonExistentParentId, session);

                // Assert
                Assert.NotNull(result);
                Assert.Empty(result);
            }
        }

        [Fact]
        public async Task HasChildrenAsync_WhenChildrenExist_ReturnsTrue()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string parentId = $"parent-location-{Guid.NewGuid()}";
                string child1Id = $"child-1-{Guid.NewGuid()}";
                string child2Id = $"child-2-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: parentId,
                    name: "Parent Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: child1Id,
                    name: "Child 1",
                    description: null,
                    parentLocationId: parentId,
                    session: session);

                await Repository.CreateAsync(
                    id: child2Id,
                    name: "Child 2",
                    description: null,
                    parentLocationId: parentId,
                    session: session);

                // Act
                bool result = await Repository.HasChildrenAsync(parentId, session);

                // Assert
                Assert.True(result);
            }
        }

        [Fact]
        public async Task HasChildrenAsync_WhenNoChildren_ReturnsFalse()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string parentId = $"parent-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: parentId,
                    name: "Parent Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                bool result = await Repository.HasChildrenAsync(parentId, session);

                // Assert
                Assert.False(result);
            }
        }

        [Fact]
        public async Task HasChildrenAsync_WhenLocationDoesNotExist_ReturnsFalse()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string nonExistentId = $"nonexistent-location-{Guid.NewGuid()}";

                // Act
                bool result = await Repository.HasChildrenAsync(nonExistentId, session);

                // Assert
                Assert.False(result);
            }
        }

        [Fact]
        public async Task UpdateAsync_WhenLocationExists_UpdatesLocation()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = "update-location";
                string originalName = "Original Name";
                string originalDescription = "Original Description";

                LocationDbModel originalLocation = await Repository.CreateAsync(
                    id: id,
                    name: originalName,
                    description: originalDescription,
                    parentLocationId: null,
                    session: session);

                DateTimeOffset originalCreatedAt = originalLocation.CreatedAt;
                DateTimeOffset originalUpdatedAt = originalLocation.UpdatedAt;

                // Wait a small amount to ensure timestamp difference
                await Task.Delay(100);

                string newName = "Updated Name";
                string newDescription = "Updated Description";

                // Act
                bool result = await Repository.UpdateAsync(
                    id: id,
                    name: newName,
                    description: newDescription,
                    parentLocationId: null,
                    session: session);

                // Assert
                Assert.True(result);

                // Verify location was updated
                LocationDbModel? retrieved = await Repository.GetByIdAsync(id, session);
                Assert.NotNull(retrieved);
                Assert.Equal(newName, retrieved.Name);
                Assert.Equal(newDescription, retrieved.Description);
                Assert.Equal(originalCreatedAt, retrieved.CreatedAt);
                Assert.True(retrieved.UpdatedAt >= originalUpdatedAt);
            }
        }

        [Fact]
        public async Task UpdateAsync_WhenUpdatingParent_UpdatesParent()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string parent1Id = $"parent-1-{Guid.NewGuid()}";
                string parent2Id = $"parent-2-{Guid.NewGuid()}";
                string childId = $"child-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: parent1Id,
                    name: "Parent 1",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: parent2Id,
                    name: "Parent 2",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: childId,
                    name: "Child Location",
                    description: null,
                    parentLocationId: parent1Id,
                    session: session);

                // Act
                bool result = await Repository.UpdateAsync(
                    id: childId,
                    name: "Child Location",
                    description: null,
                    parentLocationId: parent2Id,
                    session: session);

                // Assert
                Assert.True(result);

                // Verify parent was updated
                LocationDbModel? retrieved = await Repository.GetByIdAsync(childId, session);
                Assert.NotNull(retrieved);
                Assert.Equal(parent2Id, retrieved.ParentLocationId);
            }
        }

        [Fact]
        public async Task UpdateAsync_WhenLocationDoesNotExist_ReturnsFalse()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string nonExistentId = "nonexistent-location";
                string name = "Some Name";

                // Act
                bool result = await Repository.UpdateAsync(
                    id: nonExistentId,
                    name: name,
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Assert
                Assert.False(result);
            }
        }

        [Fact]
        public async Task DeleteAsync_WhenLocationExists_DeletesLocation()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = "delete-location";
                string name = "Delete Location";

                await Repository.CreateAsync(
                    id: id,
                    name: name,
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                bool result = await Repository.DeleteAsync(id, session);

                // Assert
                Assert.True(result);

                // Verify location was deleted
                LocationDbModel? retrieved = await Repository.GetByIdAsync(id, session);
                Assert.Null(retrieved);
            }
        }

        [Fact]
        public async Task DeleteAsync_WhenLocationDoesNotExist_ReturnsFalse()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string nonExistentId = "nonexistent-location";

                // Act
                bool result = await Repository.DeleteAsync(nonExistentId, session);

                // Assert
                Assert.False(result);
            }
        }

        [Fact]
        public async Task DeleteAsync_WhenLocationHasChildren_ThrowsDatabaseConstraintViolationException()
        {
            // Arrange - use unique IDs to avoid conflicts with other tests
            string parentId = $"parent-location-{Guid.NewGuid()}";
            string childId = $"child-location-{Guid.NewGuid()}";

            await using (IDbTransactionSession createSession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                await Repository.CreateAsync(
                    id: parentId,
                    name: "Parent Location",
                    description: null,
                    parentLocationId: null,
                    session: createSession);

                await Repository.CreateAsync(
                    id: childId,
                    name: "Child Location",
                    description: null,
                    parentLocationId: parentId,
                    session: createSession);

                await createSession.CommitAsync();
            }

            // Act & Assert - deletion should fail with user-friendly message
            await using (IDbTransactionSession deleteSession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                DatabaseConstraintViolationException exception = await Assert.ThrowsAsync<DatabaseConstraintViolationException>(async () =>
                {
                    await Repository.DeleteAsync(parentId, deleteSession);
                });

                Assert.Contains("child locations", exception.Message);
            }

            // Verify parent still exists (deletion was prevented) - use new session
            await using (IDbTransactionSession verifySession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                LocationDbModel? parent = await Repository.GetByIdAsync(parentId, verifySession);
                Assert.NotNull(parent);

                // Verify child still exists with parent reference
                LocationDbModel? child = await Repository.GetByIdAsync(childId, verifySession);
                Assert.NotNull(child);
                Assert.Equal(parentId, child.ParentLocationId);
            }
        }

        [Fact]
        public async Task DeleteAsync_WhenLocationHasItems_ThrowsDatabaseConstraintViolationException()
        {
            // Arrange
            string locationId = $"location-{Guid.NewGuid()}";
            Guid itemId = Guid.NewGuid();

            ItemRepository itemRepository = new ItemRepository(TestDatabaseManager.DataSource, SessionFactory);

            await using (IDbTransactionSession createSession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                await Repository.CreateAsync(
                    id: locationId,
                    name: "Location",
                    description: null,
                    parentLocationId: null,
                    session: createSession);

                await itemRepository.CreateAsync(
                    id: itemId,
                    name: "Item",
                    description: null,
                    locationId: locationId,
                    properties: null,
                    session: createSession);

                await createSession.CommitAsync();
            }

            // Act & Assert - deletion should fail with user-friendly message
            await using (IDbTransactionSession deleteSession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                DatabaseConstraintViolationException exception = await Assert.ThrowsAsync<DatabaseConstraintViolationException>(async () =>
                {
                    await Repository.DeleteAsync(locationId, deleteSession);
                });

                Assert.Contains("contains items", exception.Message);
            }

            // Verify location still exists (deletion was prevented)
            await using (IDbTransactionSession verifySession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                LocationDbModel? location = await Repository.GetByIdAsync(locationId, verifySession);
                Assert.NotNull(location);
            }
        }

        [Fact]
        public async Task CreateAsync_WhenParentDoesNotExist_ThrowsDatabaseConstraintViolationException()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = $"location-{Guid.NewGuid()}";
                string name = "Location";
                string invalidParentId = "nonexistent-parent";

                // Act & Assert
                DatabaseConstraintViolationException exception = await Assert.ThrowsAsync<DatabaseConstraintViolationException>(async () =>
                {
                    await Repository.CreateAsync(
                        id: id,
                        name: name,
                        description: null,
                        parentLocationId: invalidParentId,
                        session: session);
                });

                Assert.Contains("Parent location does not exist", exception.Message);
            }
        }

        [Fact]
        public async Task UpdateAsync_WhenParentDoesNotExist_ThrowsDatabaseConstraintViolationException()
        {
            // Arrange
            string locationId = $"location-{Guid.NewGuid()}";
            string invalidParentId = "nonexistent-parent";

            await using (IDbTransactionSession createSession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                await Repository.CreateAsync(
                    id: locationId,
                    name: "Location",
                    description: null,
                    parentLocationId: null,
                    session: createSession);

                await createSession.CommitAsync();
            }

            // Act & Assert
            await using (IDbTransactionSession updateSession = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                DatabaseConstraintViolationException exception = await Assert.ThrowsAsync<DatabaseConstraintViolationException>(async () =>
                {
                    await Repository.UpdateAsync(
                        id: locationId,
                        name: "Location",
                        description: null,
                        parentLocationId: invalidParentId,
                        session: updateSession);
                });

                Assert.Contains("Parent location does not exist", exception.Message);
            }
        }

        [Fact]
        public async Task ExistsAsync_WhenLocationExists_ReturnsTrue()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string id = "exists-location";

                await Repository.CreateAsync(
                    id: id,
                    name: "Exists Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                bool result = await Repository.ExistsAsync(id, session);

                // Assert
                Assert.True(result);
            }
        }

        [Fact]
        public async Task ExistsAsync_WhenLocationDoesNotExist_ReturnsFalse()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string nonExistentId = "nonexistent-location";

                // Act
                bool result = await Repository.ExistsAsync(nonExistentId, session);

                // Assert
                Assert.False(result);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenSearchTermMatchesName_ReturnsMatchingLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string locationId1 = $"garage-{Guid.NewGuid()}";
                string locationId2 = $"basement-{Guid.NewGuid()}";
                string locationId3 = $"attic-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: locationId1,
                    name: "Garage",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId2,
                    name: "Basement",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId3,
                    name: "Garage Attic",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("garage", 0, 10, session);

                // Assert
                Assert.True(totalCount >= 2);
                List<LocationDbModel> resultsList = results.ToList();
                Assert.Contains(resultsList, l => l.Id == locationId1);
                Assert.Contains(resultsList, l => l.Id == locationId3);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenSearchTermMatchesDescription_ReturnsMatchingLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string locationId1 = $"location-1-{Guid.NewGuid()}";
                string locationId2 = $"location-2-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: locationId1,
                    name: "Storage Room",
                    description: "Main storage area",
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId2,
                    name: "Workshop",
                    description: "Tool storage",
                    parentLocationId: null,
                    session: session);

                // Act
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("storage", 0, 10, session);

                // Assert
                Assert.True(totalCount >= 2);
                List<LocationDbModel> resultsList = results.ToList();
                Assert.Contains(resultsList, l => l.Id == locationId1);
                Assert.Contains(resultsList, l => l.Id == locationId2);
            }
        }

        [Fact]
        public async Task SearchAsync_WithPagination_ReturnsCorrectPage()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Create multiple locations with same search term
                for (int i = 0; i < 5; i++)
                {
                    await Repository.CreateAsync(
                        id: $"room-{i}-{Guid.NewGuid()}",
                        name: $"Room {i}",
                        description: null,
                        parentLocationId: null,
                        session: session);
                }

                // Act
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("room", 2, 2, session);

                // Assert
                Assert.True(totalCount >= 5);
                Assert.Equal(2, results.Count());
            }
        }

        [Fact]
        public async Task SearchAsync_WhenSearchTermIsPrefixOfWord_ReturnsMatchingLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string locationId1 = $"garage-{Guid.NewGuid()}";
                string locationId2 = $"basement-{Guid.NewGuid()}";
                string locationId3 = $"garden-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: locationId1,
                    name: "Garage",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId2,
                    name: "Basement",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId3,
                    name: "Garden Shed",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act - search for "gar" which should match "Garage" and "Garden Shed"
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("gar", 0, 10, session);

                // Assert
                Assert.True(totalCount >= 2, $"Expected at least 2 results, but got {totalCount}");
                List<LocationDbModel> resultsList = results.ToList();
                Assert.Contains(resultsList, l => l.Id == locationId1);
                Assert.Contains(resultsList, l => l.Id == locationId3);
                Assert.DoesNotContain(resultsList, l => l.Id == locationId2);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenSearchTermIsPrefixInDescription_ReturnsMatchingLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string locationId1 = $"location-1-{Guid.NewGuid()}";
                string locationId2 = $"location-2-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: locationId1,
                    name: "Storage Room",
                    description: "Main storage area for gardening tools",
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId2,
                    name: "Workshop",
                    description: "Tool storage area",
                    parentLocationId: null,
                    session: session);

                // Act - search for "garden" which should match "gardening"
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("garden", 0, 10, session);

                // Assert
                Assert.True(totalCount >= 1, $"Expected at least 1 result, but got {totalCount}");
                List<LocationDbModel> resultsList = results.ToList();
                Assert.Contains(resultsList, l => l.Id == locationId1);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenSearchTermMatchesId_ReturnsMatchingLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string locationId1 = $"garage-main-{Guid.NewGuid()}";
                string locationId2 = $"basement-{Guid.NewGuid()}";
                string locationId3 = $"garage-aux-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: locationId1,
                    name: "Main Garage",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId2,
                    name: "Basement",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId3,
                    name: "Auxiliary Garage",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act - search for "garage-main" which should match the ID
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("garage-main", 0, 10, session);

                // Assert
                Assert.True(totalCount >= 1, $"Expected at least 1 result, but got {totalCount}");
                List<LocationDbModel> resultsList = results.ToList();
                Assert.Contains(resultsList, l => l.Id == locationId1);
            }
        }

        [Fact]
        public async Task SearchAsync_WhenSearchTermIsPrefixOfId_ReturnsMatchingLocations()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string locationId1 = $"location-abc-{Guid.NewGuid()}";
                string locationId2 = $"location-xyz-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: locationId1,
                    name: "Location ABC",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: locationId2,
                    name: "Location XYZ",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act - search for "location-abc" which should match the ID prefix
                (IEnumerable<LocationDbModel> results, int totalCount) = await Repository.SearchAsync("location-abc", 0, 10, session);

                // Assert
                Assert.True(totalCount >= 1, $"Expected at least 1 result, but got {totalCount}");
                List<LocationDbModel> resultsList = results.ToList();
                Assert.Contains(resultsList, l => l.Id == locationId1);
            }
        }

        [Fact]
        public async Task GetFullPathAsync_WhenLocationIsRoot_ReturnsSingleLocation()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string rootId = $"root-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: rootId,
                    name: "Root Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetFullPathAsync(rootId, session);

                // Assert
                List<LocationDbModel> resultList = result.ToList();
                Assert.Single(resultList);
                Assert.Equal(rootId, resultList[0].Id);
                Assert.Equal("Root Location", resultList[0].Name);
                Assert.Null(resultList[0].ParentLocationId);
            }
        }

        [Fact]
        public async Task GetFullPathAsync_WhenLocationHasParent_ReturnsPathFromRoot()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string rootId = $"root-location-{Guid.NewGuid()}";
                string childId = $"child-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: rootId,
                    name: "Root Location",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: childId,
                    name: "Child Location",
                    description: null,
                    parentLocationId: rootId,
                    session: session);

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetFullPathAsync(childId, session);

                // Assert
                List<LocationDbModel> resultList = result.ToList();
                Assert.Equal(2, resultList.Count);
                Assert.Equal(rootId, resultList[0].Id);
                Assert.Equal("Root Location", resultList[0].Name);
                Assert.Null(resultList[0].ParentLocationId);
                Assert.Equal(childId, resultList[1].Id);
                Assert.Equal("Child Location", resultList[1].Name);
                Assert.Equal(rootId, resultList[1].ParentLocationId);
            }
        }

        [Fact]
        public async Task GetFullPathAsync_WhenLocationHasMultipleLevels_ReturnsFullPath()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string rootId = $"root-location-{Guid.NewGuid()}";
                string level1Id = $"level1-location-{Guid.NewGuid()}";
                string level2Id = $"level2-location-{Guid.NewGuid()}";
                string level3Id = $"level3-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: rootId,
                    name: "Root",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: level1Id,
                    name: "Level 1",
                    description: null,
                    parentLocationId: rootId,
                    session: session);

                await Repository.CreateAsync(
                    id: level2Id,
                    name: "Level 2",
                    description: null,
                    parentLocationId: level1Id,
                    session: session);

                await Repository.CreateAsync(
                    id: level3Id,
                    name: "Level 3",
                    description: null,
                    parentLocationId: level2Id,
                    session: session);

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetFullPathAsync(level3Id, session);

                // Assert
                List<LocationDbModel> resultList = result.ToList();
                Assert.Equal(4, resultList.Count);
                Assert.Equal(rootId, resultList[0].Id);
                Assert.Equal("Root", resultList[0].Name);
                Assert.Equal(level1Id, resultList[1].Id);
                Assert.Equal("Level 1", resultList[1].Name);
                Assert.Equal(level2Id, resultList[2].Id);
                Assert.Equal("Level 2", resultList[2].Name);
                Assert.Equal(level3Id, resultList[3].Id);
                Assert.Equal("Level 3", resultList[3].Name);
            }
        }

        [Fact]
        public async Task GetFullPathAsync_WhenLocationDoesNotExist_ReturnsEmptyCollection()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string nonExistentId = $"nonexistent-location-{Guid.NewGuid()}";

                // Act
                IEnumerable<LocationDbModel> result = await Repository.GetFullPathAsync(nonExistentId, session);

                // Assert
                Assert.Empty(result);
            }
        }

        [Fact]
        public async Task GetFullPathAsync_WhenMultipleBranchesExist_ReturnsCorrectPath()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string rootId = $"root-location-{Guid.NewGuid()}";
                string branch1Id = $"branch1-location-{Guid.NewGuid()}";
                string branch2Id = $"branch2-location-{Guid.NewGuid()}";
                string branch1ChildId = $"branch1-child-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: rootId,
                    name: "Root",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: branch1Id,
                    name: "Branch 1",
                    description: null,
                    parentLocationId: rootId,
                    session: session);

                await Repository.CreateAsync(
                    id: branch2Id,
                    name: "Branch 2",
                    description: null,
                    parentLocationId: rootId,
                    session: session);

                await Repository.CreateAsync(
                    id: branch1ChildId,
                    name: "Branch 1 Child",
                    description: null,
                    parentLocationId: branch1Id,
                    session: session);

                // Act - get path for branch1ChildId
                IEnumerable<LocationDbModel> result = await Repository.GetFullPathAsync(branch1ChildId, session);

                // Assert
                List<LocationDbModel> resultList = result.ToList();
                Assert.Equal(3, resultList.Count);
                Assert.Equal(rootId, resultList[0].Id);
                Assert.Equal(branch1Id, resultList[1].Id);
                Assert.Equal(branch1ChildId, resultList[2].Id);
                Assert.DoesNotContain(resultList, l => l.Id == branch2Id);
            }
        }

        [Fact]
        public async Task GetFullPathAsync_WhenUsedWithSession_UsesSameConnection()
        {
            // Arrange
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string rootId = $"root-location-{Guid.NewGuid()}";
                string childId = $"child-location-{Guid.NewGuid()}";

                await Repository.CreateAsync(
                    id: rootId,
                    name: "Root",
                    description: null,
                    parentLocationId: null,
                    session: session);

                await Repository.CreateAsync(
                    id: childId,
                    name: "Child",
                    description: null,
                    parentLocationId: rootId,
                    session: session);

                // Act - pass the same session to ensure it uses the same connection
                IEnumerable<LocationDbModel> result = await Repository.GetFullPathAsync(childId, session);

                // Assert
                List<LocationDbModel> resultList = result.ToList();
                Assert.Equal(2, resultList.Count);
                Assert.Equal(rootId, resultList[0].Id);
                Assert.Equal(childId, resultList[1].Id);
            }
        }
    }
}
