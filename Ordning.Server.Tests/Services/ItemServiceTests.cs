using EasyReasy.Database;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for ItemService. The take-out state its writes are decided on, and the race they guard against,
    /// are tested against the database in ItemServiceIntegrationTests and ItemRepositoryTests.
    /// </summary>
    public class ItemServiceTests
    {
        private const string Shelf = "shelf";
        private const string Garage = "garage";

        private static readonly DateTimeOffset Created = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        private static readonly DateTimeOffset TakenOut = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        private static readonly Guid PhotographedItemId = Guid.NewGuid();

        private Mock<IItemRepository> MockItems { get; } = new Mock<IItemRepository>();
        private Mock<IItemEventRepository> MockEvents { get; } = new Mock<IItemEventRepository>();
        private Mock<ILocationRepository> MockLocations { get; } = new Mock<ILocationRepository>();
        private Mock<IUserRepository> MockUsers { get; } = new Mock<IUserRepository>();
        private Mock<IDbSessionFactory> MockSessionFactory { get; } = new Mock<IDbSessionFactory>();
        private Mock<IDbSession> MockSession { get; } = new Mock<IDbSession>();
        private Mock<IPhotoUrlSigner> MockPhotoUrlSigner { get; } = new Mock<IPhotoUrlSigner>(MockBehavior.Strict);
        private ItemService Service { get; }
        private User Actor { get; } = new User { Id = Guid.NewGuid(), Email = "ada@example.com", DisplayName = "Ada", Roles = new[] { UserRole.Write } };

        public ItemServiceTests()
        {
            MockSessionFactory.Setup(f => f.CreateSessionWithTransactionAsync()).ReturnsAsync(MockSession.Object);
            MockUsers.Setup(r => r.GetByIdAsync(Actor.Id, MockSession.Object)).ReturnsAsync(Actor);
            Service = new ItemService(
                MockItems.Object,
                MockEvents.Object,
                MockLocations.Object,
                MockUsers.Object,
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
        public async Task ItemReads_ForAnItemWithAPhoto_ReturnTheUrlsSignedForIt(string read, Func<IItemService, Task<IEnumerable<Item>>> readItems)
        {
            // Arrange
            Guid photoFileId = Guid.NewGuid();
            ItemDbModel photographed = Row(PhotographedItemId, Shelf);
            photographed.PhotoFileId = photoFileId;
            ItemPhoto signed = new ItemPhoto(thumbnailUrl: "/thumbnail-signed-for-it", previewUrl: "/preview-signed-for-it");
            MockPhotoUrlSigner.Setup(s => s.Issue(PhotographedItemId, photoFileId)).Returns(signed);
            MockItems.Setup(r => r.GetByIdAsync(PhotographedItemId, null)).ReturnsAsync(photographed);
            MockItems.Setup(r => r.GetAllAsync(null)).ReturnsAsync(new[] { photographed });
            MockItems.Setup(r => r.GetByLocationIdAsync(Shelf, null)).ReturnsAsync(new[] { photographed });
            MockItems.Setup(r => r.SearchAsync("drill", 0, 10, null)).ReturnsAsync((new[] { photographed }, 1));

            // Act
            IEnumerable<Item> items = await readItems(Service);

            // Assert
            Item item = Assert.Single(items);
            Assert.True(ReferenceEquals(signed, item.Photo), $"Read {read}, the item came back without the URLs signed for its photo.");
        }

        [Fact]
        public async Task GetItemByIdAsync_WhenItemExists_ReturnsItsColumns()
        {
            ItemDbModel row = Row(Guid.NewGuid(), Shelf);
            row.Description = "A claw hammer";
            row.PropertiesJson = "{\"weight\":\"500g\"}";
            MockItems.Setup(r => r.GetByIdAsync(row.Id, null)).ReturnsAsync(row);

            Item result = await Service.GetItemByIdAsync(row.Id);

            Assert.Equal(row.Id, result.Id);
            Assert.Equal("Hammer", result.Name);
            Assert.Equal("A claw hammer", result.Description);
            Assert.Equal(Shelf, result.LocationId);
            Assert.Equal("500g", result.Properties["weight"]);
            Assert.Equal(Created, result.CreatedAt);
            Assert.Null(result.TakeOut);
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
        public async Task CreateItemAsync_WhenTheLocationTakesItems_CreatesTheItemAndCommits()
        {
            GivenLocation(Shelf, "Shelf");
            Dictionary<string, string> properties = new Dictionary<string, string> { { "weight", "500g" } };
            MockItems
                .Setup(r => r.CreateAsync(It.IsAny<Guid>(), "Hammer", "A claw hammer", Shelf, properties, MockSession.Object))
                .ReturnsAsync(Row(Guid.NewGuid(), Shelf));

            Item result = await Service.CreateItemAsync("Hammer", Shelf, "A claw hammer", properties);

            Assert.Equal(Shelf, result.LocationId);
            VerifyCommitted();
        }

        [Fact]
        public async Task CreateItemAsync_WhenTheLocationDoesNotExist_RefusesAndCreatesNothing()
        {
            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.CreateItemAsync("Hammer", "nowhere"));

            Assert.Equal("Location with ID 'nowhere' does not exist.", refusal.Message);
            VerifyNothingCreated();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task CreateItemAsync_WhenTheLocationHasChildLocations_RefusesAndCreatesNothing()
        {
            GivenLocation(Garage, "Garage", hasChildren: true);

            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.CreateItemAsync("Hammer", Garage));

            Assert.Contains("has child locations", refusal.Message);
            VerifyNothingCreated();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task UpdateItemAsync_WhenTheItemExists_UpdatesAndAnswersItAsStored()
        {
            Guid id = Guid.NewGuid();
            ItemDbModel updated = Row(id, Shelf);
            updated.Name = "Sledgehammer";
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
        public async Task MoveItemsAsync_WhenItemsMove_RecordsEachMoveWithBothLocationsAsNamedNowInOneTransaction()
        {
            GivenLocation(Shelf, "Top shelf");
            GivenLocation(Garage, "Garage");
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            ItemForWriteDbModel drill = WriteRow(Shelf, lastSeq: 3, takenOutAt: TakenOut);
            GivenForWrite(hammer, drill);
            GivenAppendsSucceed();

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id, drill.Id }, Garage, Actor.Id);

            Assert.Equal(2, moved);
            VerifyMovedEvent(hammer.Id, seq: 1);
            VerifyMovedEvent(drill.Id, seq: 4);
            MockItems.Verify(r => r.MoveItemsAsync(It.Is<IEnumerable<Guid>>(ids => ids.ToHashSet().SetEquals(new[] { hammer.Id, drill.Id })), Garage, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemIsAlreadyThere_LeavesItAsItIsAndDoesNotCountIt()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            ItemForWriteDbModel drill = WriteRow(Garage, lastSeq: 0);
            GivenForWrite(hammer, drill);
            GivenAppendsSucceed();

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id, drill.Id }, Garage, Actor.Id);

            Assert.Equal(1, moved);
            MockEvents.Verify(r => r.AppendMovedAsync(drill.Id, It.IsAny<int>(), It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), It.IsAny<IDbSession>()), Times.Never);
            MockItems.Verify(r => r.MoveItemsAsync(It.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { hammer.Id })), Garage, MockSession.Object), Times.Once);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemIsGivenTwice_MovesItOnce()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            GivenAppendsSucceed();

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id, hammer.Id }, Garage, Actor.Id);

            Assert.Equal(1, moved);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenNoItemIsGiven_RefusesWithoutOpeningATransaction()
        {
            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.MoveItemsAsync(Array.Empty<Guid>(), Garage, Actor.Id));

            Assert.Equal("At least one item ID must be provided.", refusal.Message);
            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Never);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenTheLocationDoesNotExist_RefusesAndMovesNothing()
        {
            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.MoveItemsAsync(new[] { Guid.NewGuid() }, "nowhere", Actor.Id));

            Assert.Equal("Location with ID 'nowhere' does not exist.", refusal.Message);
            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenTheLocationHasChildLocations_RefusesAndMovesNothing()
        {
            GivenLocation(Garage, "Garage", hasChildren: true);

            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.MoveItemsAsync(new[] { Guid.NewGuid() }, Garage, Actor.Id));

            Assert.Contains("has child locations", refusal.Message);
            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemDoesNotExist_ThrowsItemNotFoundNamingItAndMovesNothing()
        {
            GivenLocation(Garage, "Garage");
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            Guid missing = Guid.NewGuid();
            GivenForWrite(hammer);

            ItemNotFoundException refusal = await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.MoveItemsAsync(new[] { hammer.Id, missing }, Garage, Actor.Id));

            Assert.Contains(missing.ToString(), refusal.Message);
            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemsLocationIsGoneSinceItWasRead_ThrowsChangedConcurrentlyAndMovesNothing()
        {
            // Its location cannot be deleted while the item is in it, so the item was moved away meanwhile.
            GivenLocation(Garage, "Garage");
            MockLocations.Setup(r => r.GetByIdAsync(Shelf, MockSession.Object)).ReturnsAsync((LocationDbModel?)null);
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            GivenAppendsSucceed();

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.MoveItemsAsync(new[] { hammer.Id }, Garage, Actor.Id));

            MockEvents.Verify(r => r.AppendMovedAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), It.IsAny<IDbSession>()), Times.Never);
            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnotherWriteAppendedFirst_ThrowsChangedConcurrentlyAndCommitsNothing()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            MockEvents
                .Setup(r => r.AppendMovedAsync(hammer.Id, 1, It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), Actor, MockSession.Object))
                .ReturnsAsync(false);

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.MoveItemsAsync(new[] { hammer.Id }, Garage, Actor.Id));

            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenTheAccountIsGone_ThrowsAccountGone()
        {
            GivenLocation(Garage, "Garage");

            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.MoveItemsAsync(new[] { Guid.NewGuid() }, Garage, Guid.NewGuid()));

            VerifyNothingMoved();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheItemIsIn_AppendsAtTheNextSeqWithTheNoteTrimmedAndAnswersTheItemAsStored()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 2);
            GivenForWrite(hammer);
            GivenAppendsSucceed();
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf, takenOutAt: TakenOut, takeOutNote: "Lent to Bea"));

            Item result = await Service.TakeOutItemAsync(hammer.Id, "  Lent to Bea ", Actor.Id);

            Assert.Equal("Lent to Bea", result.TakeOut?.Note);
            MockEvents.Verify(r => r.AppendTakenOutAsync(hammer.Id, 3, "Lent to Bea", Actor, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task TakeOutItemAsync_WithNoNote_AppendsATakeOutWithoutOne(string? note)
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            GivenAppendsSucceed();
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf, takenOutAt: TakenOut));

            await Service.TakeOutItemAsync(hammer.Id, note, Actor.Id);

            MockEvents.Verify(r => r.AppendTakenOutAsync(hammer.Id, 1, null, Actor, MockSession.Object), Times.Once);
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheItemIsOutAlready_RefusesAndAppendsNothing()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 1, takenOutAt: TakenOut);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemAlreadyTakenOutException>(() => Service.TakeOutItemAsync(hammer.Id, null, Actor.Id));

            VerifyNothingAppended();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheNoteIsTooLong_RefusesWithoutOpeningATransaction()
        {
            await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.TakeOutItemAsync(Guid.NewGuid(), new string('a', ItemNote.MaxLength + 1), Actor.Id));

            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Never);
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheItemDoesNotExist_ThrowsItemNotFound()
        {
            GivenForWrite();

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.TakeOutItemAsync(Guid.NewGuid(), null, Actor.Id));

            VerifyNothingAppended();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenAnotherWriteAppendedFirst_ThrowsChangedConcurrentlyAndCommitsNothing()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            MockEvents.Setup(r => r.AppendTakenOutAsync(hammer.Id, 1, null, Actor, MockSession.Object)).ReturnsAsync(false);

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.TakeOutItemAsync(hammer.Id, null, Actor.Id));

            VerifyNotCommitted();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheAccountIsGone_ThrowsAccountGone()
        {
            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.TakeOutItemAsync(Guid.NewGuid(), null, Guid.NewGuid()));

            VerifyNothingAppended();
        }

        [Fact]
        public async Task AddNoteAsync_WhenTheItemIsOut_AppendsTheNoteAtTheNextSeq()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 4, takenOutAt: TakenOut);
            GivenForWrite(hammer);
            GivenAppendsSucceed();
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf, takenOutAt: TakenOut, takeOutNote: "Bea has it"));

            Item result = await Service.AddNoteAsync(hammer.Id, "Bea has it", Actor.Id);

            Assert.Equal("Bea has it", result.TakeOut?.Note);
            MockEvents.Verify(r => r.AppendNoteAsync(hammer.Id, 5, "Bea has it", Actor, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task AddNoteAsync_WhenTheItemIsNotOut_RefusesAndAppendsNothing()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 2);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemNotTakenOutException>(() => Service.AddNoteAsync(hammer.Id, "Bea has it", Actor.Id));

            VerifyNothingAppended();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("  ")]
        public async Task AddNoteAsync_WithNoNote_RefusesWithoutOpeningATransaction(string? note)
        {
            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.AddNoteAsync(Guid.NewGuid(), note, Actor.Id));

            Assert.Equal("A note is required.", refusal.Message);
            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Never);
        }

        [Fact]
        public async Task PutBackItemAsync_WhenTheItemIsOut_AppendsAPutBackAtTheNextSeq()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 2, takenOutAt: TakenOut);
            GivenForWrite(hammer);
            GivenAppendsSucceed();
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf));

            Item result = await Service.PutBackItemAsync(hammer.Id, Actor.Id);

            Assert.Null(result.TakeOut);
            MockEvents.Verify(r => r.AppendPutBackAsync(hammer.Id, 3, Actor, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task PutBackItemAsync_WhenTheItemIsNotOut_RefusesAndAppendsNothing()
        {
            ItemForWriteDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemNotTakenOutException>(() => Service.PutBackItemAsync(hammer.Id, Actor.Id));

            VerifyNothingAppended();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task GetItemHistoryAsync_WhenTheItemHasHistory_AnswersItsEventsInTheRepositorysOrder()
        {
            Guid id = Guid.NewGuid();
            MockItems.Setup(r => r.ExistsAsync(id, null)).ReturnsAsync(true);
            MockEvents.Setup(r => r.GetHistoryAsync(id, null)).ReturnsAsync(new[]
            {
                EventRow(2, ItemEventKindNames.Moved, fromLocationId: Shelf, fromLocationName: "Shelf", toLocationId: Garage, toLocationName: "Garage"),
                EventRow(1, ItemEventKindNames.TakenOut, note: "Lent to Bea"),
            });

            IReadOnlyList<ItemEvent> history = await Service.GetItemHistoryAsync(id);

            Assert.Equal(new[] { 2, 1 }, history.Select(itemEvent => itemEvent.Seq));
            Assert.Equal(ItemEventKind.Moved, history[0].Kind);
            Assert.Equal("Shelf", history[0].Move?.From.Name);
            Assert.Equal(Garage, history[0].Move?.To.Id);
            Assert.Equal(ItemEventKind.TakenOut, history[1].Kind);
            Assert.Equal("Lent to Bea", history[1].Note);
            Assert.Null(history[1].Move);
            Assert.Equal("Ada", history[1].UserName);
        }

        [Fact]
        public async Task GetItemHistoryAsync_WhenTheItemDoesNotExist_ThrowsItemNotFound()
        {
            Guid id = Guid.NewGuid();
            MockItems.Setup(r => r.ExistsAsync(id, null)).ReturnsAsync(false);

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.GetItemHistoryAsync(id));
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

        private static ItemDbModel Row(Guid id, string locationId, DateTimeOffset? takenOutAt = null, string? takeOutNote = null)
        {
            return new ItemDbModel
            {
                Id = id,
                Name = "Hammer",
                LocationId = locationId,
                PropertiesJson = "{}",
                CreatedAt = Created,
                UpdatedAt = Created,
                TakenOutAt = takenOutAt,
                TakeOutNote = takeOutNote,
            };
        }

        private static ItemForWriteDbModel WriteRow(string locationId, int lastSeq, DateTimeOffset? takenOutAt = null)
        {
            return new ItemForWriteDbModel
            {
                Id = Guid.NewGuid(),
                Name = "Hammer",
                LocationId = locationId,
                PropertiesJson = "{}",
                CreatedAt = Created,
                UpdatedAt = Created,
                TakenOutAt = takenOutAt,
                LastSeq = lastSeq,
            };
        }

        private static ItemEventDbModel EventRow(int seq, string kind, string? note = null, string? fromLocationId = null, string? fromLocationName = null, string? toLocationId = null, string? toLocationName = null)
        {
            return new ItemEventDbModel
            {
                Id = Guid.NewGuid(),
                Seq = seq,
                Kind = kind,
                Note = note,
                FromLocationId = fromLocationId,
                FromLocationName = fromLocationName,
                ToLocationId = toLocationId,
                ToLocationName = toLocationName,
                UserName = "Ada",
                OccurredAt = TakenOut,
            };
        }

        private void GivenLocation(string id, string name, bool hasChildren = false)
        {
            MockLocations.Setup(r => r.GetByIdAsync(id, MockSession.Object)).ReturnsAsync(new LocationDbModel { Id = id, Name = name });
            MockLocations.Setup(r => r.HasChildrenAsync(id, MockSession.Object)).ReturnsAsync(hasChildren);
        }

        private void GivenForWrite(params ItemForWriteDbModel[] rows)
        {
            MockItems.Setup(r => r.GetForWriteAsync(It.IsAny<IEnumerable<Guid>>(), MockSession.Object)).ReturnsAsync(rows);
        }

        private void GivenAppendsSucceed()
        {
            MockEvents.Setup(r => r.AppendTakenOutAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<User>(), MockSession.Object)).ReturnsAsync(true);
            MockEvents.Setup(r => r.AppendNoteAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<User>(), MockSession.Object)).ReturnsAsync(true);
            MockEvents.Setup(r => r.AppendPutBackAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<User>(), MockSession.Object)).ReturnsAsync(true);
            MockEvents.Setup(r => r.AppendMovedAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), MockSession.Object)).ReturnsAsync(true);
        }

        private void VerifyMovedEvent(Guid itemId, int seq)
        {
            MockEvents.Verify(r => r.AppendMovedAsync(
                itemId,
                seq,
                It.Is<ItemEventLocation>(from => from.Id == Shelf && from.Name == "Top shelf"),
                It.Is<ItemEventLocation>(to => to.Id == Garage && to.Name == "Garage"),
                Actor,
                MockSession.Object), Times.Once);
        }

        private void VerifyNothingCreated()
        {
            MockItems.Verify(r => r.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<Dictionary<string, string>?>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        private void VerifyNothingMoved()
        {
            MockItems.Verify(r => r.MoveItemsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
            VerifyNotCommitted();
        }

        private void VerifyNothingAppended()
        {
            MockEvents.Verify(r => r.AppendTakenOutAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<User>(), It.IsAny<IDbSession>()), Times.Never);
            MockEvents.Verify(r => r.AppendNoteAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<User>(), It.IsAny<IDbSession>()), Times.Never);
            MockEvents.Verify(r => r.AppendPutBackAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<User>(), It.IsAny<IDbSession>()), Times.Never);
        }

        private void VerifyCommitted()
        {
            MockSession.Verify(s => s.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        private void VerifyNotCommitted()
        {
            MockSession.Verify(s => s.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
