using EasyReasy.Database;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for ItemService's reads, creating, changing, deleting and searching. Its photos are in
    /// ItemServicePhotoTests, and the items' histories in ItemHistoryServiceTests.
    /// </summary>
    public class ItemServiceTests : ItemServiceTestBase
    {
        private static readonly Guid PhotographedItemId = Guid.NewGuid();

        private Mock<IPhotoUrlSigner> MockPhotoUrlSigner { get; } = new Mock<IPhotoUrlSigner>(MockBehavior.Strict);
        private ItemService Service { get; }

        public ItemServiceTests()
        {
            Service = new ItemService(
                MockItems.Object,
                MockEvents.Object,
                new ItemEventRecording(MockUsers.Object),
                new ItemPlacement(MockLocations.Object),
                new ItemMapper(MockPhotoUrlSigner.Object),
                MockSessionFactory.Object,
                new Mock<IItemPhotoStore>(MockBehavior.Strict).Object,
                MockPhotoUrlSigner.Object);
        }

        /// <summary>Each way the service reads items, as the item lists and the item's page do.</summary>
        public static TheoryData<string, Func<IItemService, Task<IEnumerable<Item>>>> ItemReads { get; } = new TheoryData<string, Func<IItemService, Task<IEnumerable<Item>>>>
        {
            { "by id", async service => new[] { await service.GetItemByIdAsync(PhotographedItemId) } },
            { "all", service => service.GetAllItemsAsync() },
            { "by location", service => service.GetItemsByLocationIdAsync(Shelf) },
            { "by search", async service => (await service.SearchItemsAsync("drill", 0, 10)).Results },
        };

        [Theory]
        [MemberData(nameof(ItemReads))]
        public async Task ItemReads_ForAnItemWithAPhoto_ReturnTheUrlsSignedForIt(string _, Func<IItemService, Task<IEnumerable<Item>>> readItems)
        {
            // Arrange
            Guid photoFileId = Guid.NewGuid();
            ItemDbModel photographed = Row(PhotographedItemId, Shelf, photoFileId: photoFileId);
            ItemPhoto signed = new ItemPhoto { ThumbnailUrl = "/thumbnail-signed-for-it", PreviewUrl = "/preview-signed-for-it" };
            MockPhotoUrlSigner.Setup(s => s.Issue(PhotographedItemId, photoFileId)).Returns(signed);
            MockItems.Setup(r => r.GetByIdAsync(PhotographedItemId, null)).ReturnsAsync(photographed);
            MockItems.Setup(r => r.GetAllAsync(null)).ReturnsAsync(new[] { photographed });
            MockItems.Setup(r => r.GetByLocationIdAsync(Shelf, null)).ReturnsAsync(new[] { photographed });
            MockItems.Setup(r => r.SearchAsync("drill", 0, 10, null)).ReturnsAsync((new[] { photographed }, 1));

            // Act
            IEnumerable<Item> items = await readItems(Service);

            // Assert
            Item item = Assert.Single(items);
            Assert.Same(signed, item.Photo);
        }

        [Fact]
        public async Task GetItemByIdAsync_WhenItemExists_ReturnsItsColumns()
        {
            ItemDbModel row = Row(Guid.NewGuid(), Shelf, lastSeq: 4, description: "A claw hammer", propertiesJson: "{\"weight\":\"500g\"}");
            MockItems.Setup(r => r.GetByIdAsync(row.Id, null)).ReturnsAsync(row);

            Item result = await Service.GetItemByIdAsync(row.Id);

            Assert.Equal(row.Id, result.Id);
            Assert.Equal("Hammer", result.Name);
            Assert.Equal("A claw hammer", result.Description);
            Assert.Equal(Shelf, result.LocationId);
            Assert.Equal("500g", result.Properties["weight"]);
            Assert.Equal(Created, result.CreatedAt);
            Assert.Null(result.TakeOut);
            Assert.Equal(4, result.LastSeq);
        }

        [Fact]
        public async Task GetItemByIdAsync_WhenItemIsTakenOut_CarriesWhenAndItsNote()
        {
            ItemDbModel row = Row(Guid.NewGuid(), Shelf, takenOutAt: TakenOut, takeOutNote: "Lent to Bea");
            MockItems.Setup(r => r.GetByIdAsync(row.Id, null)).ReturnsAsync(row);

            Item result = await Service.GetItemByIdAsync(row.Id);

            Assert.NotNull(result.TakeOut);
            Assert.Equal(TakenOut, result.TakeOut.TakenOutAt);
            Assert.Equal("Lent to Bea", result.TakeOut.Note);
            Assert.Equal(Shelf, result.LocationId);
        }

        [Fact]
        public async Task GetItemByIdAsync_WhenItemDoesNotExist_ThrowsItemNotFound()
        {
            MockItems.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), null)).ReturnsAsync((ItemDbModel?)null);

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.GetItemByIdAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task GetAllItemsAsync_WhenItemsExist_ReturnsEveryOne()
        {
            MockItems.Setup(r => r.GetAllAsync(null)).ReturnsAsync(new[] { Row(Guid.NewGuid(), Shelf), Row(Guid.NewGuid(), Garage) });

            Assert.Equal(2, (await Service.GetAllItemsAsync()).Count());
        }

        [Fact]
        public async Task GetItemsByLocationIdAsync_WhenTheLocationHasItems_ReturnsThem()
        {
            MockItems.Setup(r => r.GetByLocationIdAsync(Shelf, null)).ReturnsAsync(new[] { Row(Guid.NewGuid(), Shelf), Row(Guid.NewGuid(), Shelf) });

            Assert.Equal(2, (await Service.GetItemsByLocationIdAsync(Shelf)).Count());
        }

        [Fact]
        public async Task CreateItemAsync_WhenTheLocationTakesItems_CreatesTheItemAppendsItsAddedEventAndCommits()
        {
            GivenLocation(Shelf, "Top shelf");
            Dictionary<string, string> properties = new Dictionary<string, string> { { "weight", "500g" } };
            Guid id = Guid.NewGuid();
            MockItems
                .Setup(r => r.CreateAsync(It.IsAny<Guid>(), "Hammer", "A claw hammer", Shelf, properties, MockSession.Object))
                .ReturnsAsync(Row(id, Shelf));
            MockItems.Setup(r => r.GetByIdAsync(id, MockSession.Object)).ReturnsAsync(Row(id, Shelf, lastSeq: 1));

            Item result = await Service.CreateItemAsync("Hammer", Shelf, Actor.Id, "A claw hammer", properties);

            Assert.Equal(id, result.Id);
            Assert.Equal(1, result.LastSeq);
            MockEvents.Verify(r => r.AppendAddedAsync(
                id,
                It.Is<ItemEventLocation>(to => to.Id == Shelf && to.Name == "Top shelf"),
                Actor,
                MockSession.Object), Times.Once);
            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task CreateItemAsync_WhenTheLocationCannotTakeItems_RefusesAndCreatesNothing()
        {
            // Which locations take items is ItemPlacement's, tested in ItemPlacementTests.
            GivenLocation(Garage, "Garage", hasChildren: true);

            await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.CreateItemAsync("Hammer", Garage, Actor.Id));

            VerifyNothingCreated();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task CreateItemAsync_WhenTheAccountIsGone_ThrowsAccountGoneAndCreatesNothing()
        {
            GivenLocation(Shelf, "Shelf");

            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.CreateItemAsync("Hammer", Shelf, Guid.NewGuid()));

            VerifyNothingCreated();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task CreateItemAsync_WhenAppendingTheAddedEventFails_CommitsNeitherTheItemNorItsHistory()
        {
            GivenLocation(Shelf, "Shelf");
            Guid id = Guid.NewGuid();
            MockItems
                .Setup(r => r.CreateAsync(It.IsAny<Guid>(), "Hammer", null, Shelf, null, MockSession.Object))
                .ReturnsAsync(Row(id, Shelf));
            InvalidOperationException failure = new InvalidOperationException("The append failed.");
            MockEvents
                .Setup(r => r.AppendAddedAsync(id, It.IsAny<ItemEventLocation>(), Actor, MockSession.Object))
                .ThrowsAsync(failure);

            InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateItemAsync("Hammer", Shelf, Actor.Id));

            Assert.Same(failure, thrown);
            VerifyNotCommitted();
        }

        [Fact]
        public async Task CreateItemAsync_WhenTheItemCannotBeReadBack_ThrowsAndCommitsNothing()
        {
            // The insert's own transaction cannot lose the row, so this is a fault, not a refusal.
            GivenLocation(Shelf, "Shelf");
            Guid id = Guid.NewGuid();
            MockItems
                .Setup(r => r.CreateAsync(It.IsAny<Guid>(), "Hammer", null, Shelf, null, MockSession.Object))
                .ReturnsAsync(Row(id, Shelf));
            MockItems.Setup(r => r.GetByIdAsync(id, MockSession.Object)).ReturnsAsync((ItemDbModel?)null);

            InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateItemAsync("Hammer", Shelf, Actor.Id));

            Assert.Contains(id.ToString(), thrown.Message);
            MockEvents.Verify(r => r.AppendAddedAsync(id, It.IsAny<ItemEventLocation>(), Actor, MockSession.Object), Times.Once);
            VerifyNotCommitted();
        }

        [Fact]
        public async Task UpdateItemAsync_WhenTheItemExists_UpdatesAndAnswersItAsStored()
        {
            Guid id = Guid.NewGuid();
            ItemDbModel updated = Row(id, Shelf, name: "Sledgehammer");
            MockItems.Setup(r => r.UpdateAsync(id, "Sledgehammer", null, null, MockSession.Object)).ReturnsAsync(true);
            MockItems.Setup(r => r.GetByIdAsync(id, MockSession.Object)).ReturnsAsync(updated);

            Item result = await Service.UpdateItemAsync(id, "Sledgehammer");

            Assert.Equal("Sledgehammer", result.Name);
            VerifyCommitted();
        }

        [Fact]
        public async Task UpdateItemAsync_WhenTheItemDoesNotExist_ThrowsItemNotFound()
        {
            Guid id = Guid.NewGuid();
            MockItems.Setup(r => r.UpdateAsync(id, "Hammer", null, null, MockSession.Object)).ReturnsAsync(false);

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.UpdateItemAsync(id, "Hammer"));

            VerifyNotCommitted();
        }

        [Fact]
        public async Task DeleteItemAsync_WhenTheItemExists_DeletesItAndCommits()
        {
            Guid id = Guid.NewGuid();
            MockItems.Setup(r => r.DeleteAsync(id, MockSession.Object)).ReturnsAsync(true);

            await Service.DeleteItemAsync(id);

            VerifyCommitted();
        }

        [Fact]
        public async Task DeleteItemAsync_WhenTheItemDoesNotExist_ThrowsItemNotFound()
        {
            Guid id = Guid.NewGuid();
            MockItems.Setup(r => r.DeleteAsync(id, MockSession.Object)).ReturnsAsync(false);

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.DeleteItemAsync(id));

            VerifyNotCommitted();
        }

        [Fact]
        public async Task SearchItemsAsync_WithATerm_AnswersTheRepositorysPageAndTotal()
        {
            MockItems.Setup(r => r.SearchAsync("hammer", 0, 20, null)).ReturnsAsync((new[] { Row(Guid.NewGuid(), Shelf), Row(Guid.NewGuid(), Shelf) }, 7));

            (IEnumerable<Item> results, int totalCount) = await Service.SearchItemsAsync("hammer", 0, 20);

            Assert.Equal(2, results.Count());
            Assert.Equal(7, totalCount);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task SearchItemsAsync_WithNoTerm_PagesThroughEveryItem(string term)
        {
            ItemDbModel[] all = Enumerable.Range(0, 10).Select(_ => Row(Guid.NewGuid(), Shelf)).ToArray();
            MockItems.Setup(r => r.GetAllAsync(null)).ReturnsAsync(all);

            (IEnumerable<Item> results, int totalCount) = await Service.SearchItemsAsync(term, 2, 3);

            Assert.Equal(all.Skip(2).Take(3).Select(row => row.Id), results.Select(item => item.Id));
            Assert.Equal(10, totalCount);
            MockItems.Verify(r => r.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Theory]
        [InlineData(-1, 20, "Offset must be greater than or equal to zero.")]
        [InlineData(0, 0, "Limit must be greater than zero.")]
        [InlineData(0, 101, "Limit cannot exceed 100.")]
        public async Task SearchItemsAsync_WhenThePageIsOutOfRange_RefusesWithoutSearching(int offset, int limit, string message)
        {
            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.SearchItemsAsync("hammer", offset, limit));

            Assert.Equal(message, refusal.Message);
            MockItems.Verify(r => r.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        private void VerifyNothingCreated()
        {
            MockItems.Verify(r => r.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<Dictionary<string, string>?>(), It.IsAny<IDbSession?>()), Times.Never);
            MockEvents.Verify(r => r.AppendAddedAsync(It.IsAny<Guid>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), It.IsAny<IDbSession>()), Times.Never);
        }
    }
}
