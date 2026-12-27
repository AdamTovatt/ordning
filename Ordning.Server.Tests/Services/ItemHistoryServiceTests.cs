using EasyReasy.Database;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for ItemHistoryService. The take-out state its writes are decided on, and the race they guard
    /// against, are tested against the database in ItemHistoryServiceIntegrationTests and ItemRepositoryTests.
    /// </summary>
    public class ItemHistoryServiceTests : ItemServiceTestBase
    {
        private const string Attic = "attic";

        private Mock<IItemEventRepository> MockEvents { get; } = new Mock<IItemEventRepository>();
        private Mock<IUserRepository> MockUsers { get; } = new Mock<IUserRepository>();
        private Mock<IPhotoUrlSigner> MockPhotoUrlSigner { get; } = new Mock<IPhotoUrlSigner>(MockBehavior.Strict);
        private ItemHistoryService Service { get; }
        private User Actor { get; } = new User { Id = Guid.NewGuid(), Email = "ada@example.com", DisplayName = "Ada", Roles = new[] { UserRole.Write } };

        public ItemHistoryServiceTests()
        {
            MockUsers.Setup(r => r.GetByIdAsync(Actor.Id, MockSession.Object)).ReturnsAsync(Actor);
            Service = new ItemHistoryService(
                MockItems.Object,
                MockEvents.Object,
                MockUsers.Object,
                MockLocations.Object,
                new ItemPlacement(MockLocations.Object),
                new ItemMapper(MockPhotoUrlSigner.Object),
                MockSessionFactory.Object);
        }

        /// <summary>
        /// Each write to a history, on an item in the state it needs, with the item's last seq as it then is.
        /// </summary>
        public static TheoryData<string, bool, Func<ItemHistoryService, Guid, int, Guid, Task<Item>>> StateDecidedWrites { get; } = new TheoryData<string, bool, Func<ItemHistoryService, Guid, int, Guid, Task<Item>>>
        {
            { "take-out", false, (service, id, expectedSeq, actorId) => service.TakeOutItemAsync(id, "Lent to Bea", expectedSeq, actorId) },
            { "note", true, (service, id, expectedSeq, actorId) => service.AddNoteAsync(id, "Bea has it", expectedSeq, actorId) },
            { "put-back", true, (service, id, expectedSeq, actorId) => service.PutBackItemAsync(id, expectedSeq, actorId) },
        };

        [Fact]
        public async Task MoveItemsAsync_WhenItemsMove_RecordsEachMoveWithBothLocationsAsNamedNowInOneTransaction()
        {
            GivenLocation(Shelf, "Top shelf");
            GivenLocation(Attic, "Attic");
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            ItemDbModel drill = WriteRow(Attic, lastSeq: 3, takenOutAt: TakenOut);
            GivenForWrite(hammer, drill);

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id, drill.Id }, Garage, Actor.Id);

            Assert.Equal(2, moved);
            VerifyMovedEvent(hammer.Id, seq: 1, fromId: Shelf, fromName: "Top shelf");
            VerifyMovedEvent(drill.Id, seq: 4, fromId: Attic, fromName: "Attic");
            MockItems.Verify(r => r.MoveItemsAsync(It.Is<IEnumerable<Guid>>(ids => ids.ToHashSet().SetEquals(new[] { hammer.Id, drill.Id })), Garage, MockSession.Object), Times.Once);
            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemIsAlreadyThere_LeavesItAsItIsAndDoesNotCountIt()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            ItemDbModel drill = WriteRow(Garage, lastSeq: 0);
            GivenForWrite(hammer, drill);

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id, drill.Id }, Garage, Actor.Id);

            Assert.Equal(1, moved);
            MockEvents.Verify(r => r.AppendMovedAsync(drill.Id, It.IsAny<int>(), It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), It.IsAny<IDbTransactionSession>()), Times.Never);
            MockItems.Verify(r => r.MoveItemsAsync(It.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { hammer.Id })), Garage, MockSession.Object), Times.Once);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenEveryItemIsAlreadyThere_MovesNothingAndAnswersZero()
        {
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Garage, lastSeq: 0);
            ItemDbModel drill = WriteRow(Garage, lastSeq: 2);
            GivenForWrite(hammer, drill);

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id, drill.Id }, Garage, Actor.Id);

            Assert.Equal(0, moved);
            MockEvents.Verify(r => r.AppendMovedAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), It.IsAny<IDbTransactionSession>()), Times.Never);
            MockItems.Verify(r => r.MoveItemsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
            VerifyCommitted();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemIsGivenTwice_MovesItOnce()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);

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
        public async Task MoveItemsAsync_WhenTheLocationCannotTakeItems_RefusesAndMovesNothing()
        {
            // Which locations take items is ItemPlacement's, tested in ItemPlacementTests.
            GivenLocation(Garage, "Garage", hasChildren: true);

            await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.MoveItemsAsync(new[] { Guid.NewGuid() }, Garage, Actor.Id));

            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnItemDoesNotExist_ThrowsItemNotFoundNamingItAndMovesNothing()
        {
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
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
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.MoveItemsAsync(new[] { hammer.Id }, Garage, Actor.Id));

            MockEvents.Verify(r => r.AppendMovedAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), It.IsAny<User>(), It.IsAny<IDbTransactionSession>()), Times.Never);
            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnotherWriteAppendsFirst_ReadsTheItemsAgainAndMovesThemInAFreshTransaction()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            MockItems
                .SetupSequence(r => r.GetForWriteAsync(It.IsAny<IEnumerable<Guid>>(), MockSession.Object))
                .ReturnsAsync(new[] { hammer })
                .ReturnsAsync(new[] { Row(hammer.Id, Shelf, takenOutAt: TakenOut, lastSeq: 1) });
            MockEvents
                .Setup(r => r.AppendMovedAsync(hammer.Id, 1, It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), Actor, MockSession.Object))
                .ThrowsAsync(new ItemChangedConcurrentlyException());

            int moved = await Service.MoveItemsAsync(new[] { hammer.Id }, Garage, Actor.Id);

            Assert.Equal(1, moved);
            MockEvents.Verify(r => r.AppendMovedAsync(hammer.Id, 2, It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), Actor, MockSession.Object), Times.Once);
            MockItems.Verify(r => r.MoveItemsAsync(It.IsAny<IEnumerable<Guid>>(), Garage, MockSession.Object), Times.Once);
            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Exactly(2));
            VerifyCommitted();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenAnotherWriteAppendsFirstTwice_ThrowsChangedConcurrentlyAndCommitsNothing()
        {
            GivenLocation(Shelf, "Shelf");
            GivenLocation(Garage, "Garage");
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            MockEvents
                .Setup(r => r.AppendMovedAsync(hammer.Id, 1, It.IsAny<ItemEventLocation>(), It.IsAny<ItemEventLocation>(), Actor, MockSession.Object))
                .ThrowsAsync(new ItemChangedConcurrentlyException());

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.MoveItemsAsync(new[] { hammer.Id }, Garage, Actor.Id));

            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Exactly(2));
            VerifyNothingMoved();
        }

        [Fact]
        public async Task MoveItemsAsync_WhenTheAccountIsGone_ThrowsAccountGone()
        {
            GivenLocation(Garage, "Garage");

            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.MoveItemsAsync(new[] { Guid.NewGuid() }, Garage, Guid.NewGuid()));

            VerifyNothingMoved();
        }

        [Theory]
        [MemberData(nameof(StateDecidedWrites))]
        public async Task HistoryWrites_WhenTheHistoryHasGoneOnSinceTheCallerSawIt_RefuseEvenInTheStateTheyNeed(string _, bool isOut, Func<ItemHistoryService, Guid, int, Guid, Task<Item>> writeTo)
        {
            // As a put-back from a page that still shows the take-out before last: the item is out again, but not
            // as the caller saw it.
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 3, takenOutAt: isOut ? TakenOut : null);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => writeTo(Service, hammer.Id, 1, Actor.Id));

            VerifyNothingAppended();
            VerifyNotCommitted();
        }

        [Theory]
        [MemberData(nameof(StateDecidedWrites))]
        public async Task HistoryWrites_WhenTheHistoryHasGoneOnSinceTheCallerSawIt_RefuseAsChangedRatherThanOverTheStateNow(string _, bool isOut, Func<ItemHistoryService, Guid, int, Guid, Task<Item>> writeTo)
        {
            // As a put-back from a page that still shows the item out, after someone else put it back: the caller is
            // told the item changed, not that it is not out, a state their page never showed.
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 2, takenOutAt: isOut ? null : TakenOut);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => writeTo(Service, hammer.Id, 1, Actor.Id));

            VerifyNothingAppended();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheItemIsIn_AppendsAtTheNextSeqWithTheNoteTrimmedAndAnswersTheItemAsStored()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 2);
            GivenForWrite(hammer);
            ItemDbModel stored = Row(hammer.Id, Shelf, takenOutAt: TakenOut, takeOutNote: "Lent to Bea", lastSeq: 3);
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(stored);

            Item result = await Service.TakeOutItemAsync(hammer.Id, "  Lent to Bea ", expectedSeq: 2, Actor.Id);

            Assert.Equal("Lent to Bea", result.TakeOut?.Note);
            Assert.Equal(3, result.LastSeq);
            MockEvents.Verify(r => r.AppendTakenOutAsync(hammer.Id, 3, "Lent to Bea", Actor, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task TakeOutItemAsync_ForAnItemWithAPhoto_AnswersItWithTheUrlsSignedForIt()
        {
            // The item's page shows the item each write answers, so an answer without the photo takes it off the page.
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            Guid photoFileId = Guid.NewGuid();
            ItemDbModel stored = Row(hammer.Id, Shelf, takenOutAt: TakenOut, lastSeq: 1, photoFileId: photoFileId);
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(stored);
            ItemPhoto signed = new ItemPhoto { ThumbnailUrl = "/thumbnail-signed-for-it", PreviewUrl = "/preview-signed-for-it" };
            MockPhotoUrlSigner.Setup(s => s.Issue(hammer.Id, photoFileId)).Returns(signed);

            Item result = await Service.TakeOutItemAsync(hammer.Id, null, expectedSeq: 0, Actor.Id);

            Assert.Same(signed, result.Photo);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task TakeOutItemAsync_WithNoNote_AppendsATakeOutWithoutOne(string? note)
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf, takenOutAt: TakenOut));

            await Service.TakeOutItemAsync(hammer.Id, note, expectedSeq: 0, Actor.Id);

            MockEvents.Verify(r => r.AppendTakenOutAsync(hammer.Id, 1, null, Actor, MockSession.Object), Times.Once);
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheItemIsOutAlready_RefusesAndAppendsNothing()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 1, takenOutAt: TakenOut);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemAlreadyTakenOutException>(() => Service.TakeOutItemAsync(hammer.Id, null, expectedSeq: 1, Actor.Id));

            VerifyNothingAppended();
            VerifyNotCommitted();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheNoteIsTooLong_RefusesWithoutOpeningATransaction()
        {
            await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.TakeOutItemAsync(Guid.NewGuid(), new string('a', ItemNote.MaxLength + 1), expectedSeq: 0, Actor.Id));

            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Never);
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheItemDoesNotExist_ThrowsItemNotFound()
        {
            GivenForWrite();

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.TakeOutItemAsync(Guid.NewGuid(), null, expectedSeq: 0, Actor.Id));

            VerifyNothingAppended();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenAnotherWriteAppendedFirst_ThrowsChangedConcurrentlyAndCommitsNothing()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);
            MockEvents.Setup(r => r.AppendTakenOutAsync(hammer.Id, 1, null, Actor, MockSession.Object)).ThrowsAsync(new ItemChangedConcurrentlyException());

            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.TakeOutItemAsync(hammer.Id, null, expectedSeq: 0, Actor.Id));

            VerifyNotCommitted();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenTheAccountIsGone_ThrowsAccountGone()
        {
            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.TakeOutItemAsync(Guid.NewGuid(), null, expectedSeq: 0, Guid.NewGuid()));

            VerifyNothingAppended();
        }

        [Fact]
        public async Task AddNoteAsync_WhenTheItemIsOut_AppendsTheNoteAtTheNextSeq()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 4, takenOutAt: TakenOut);
            GivenForWrite(hammer);
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf, takenOutAt: TakenOut, takeOutNote: "Bea has it"));

            Item result = await Service.AddNoteAsync(hammer.Id, "Bea has it", expectedSeq: 4, Actor.Id);

            Assert.Equal("Bea has it", result.TakeOut?.Note);
            MockEvents.Verify(r => r.AppendNoteAsync(hammer.Id, 5, "Bea has it", Actor, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task AddNoteAsync_WhenTheItemIsNotOut_RefusesAndAppendsNothing()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 2);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemNotTakenOutException>(() => Service.AddNoteAsync(hammer.Id, "Bea has it", expectedSeq: 2, Actor.Id));

            VerifyNothingAppended();
            VerifyNotCommitted();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("  ")]
        public async Task AddNoteAsync_WithNoNote_RefusesWithoutOpeningATransaction(string? note)
        {
            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Service.AddNoteAsync(Guid.NewGuid(), note, expectedSeq: 0, Actor.Id));

            Assert.Equal("A note is required.", refusal.Message);
            MockSessionFactory.Verify(f => f.CreateSessionWithTransactionAsync(), Times.Never);
        }

        [Fact]
        public async Task PutBackItemAsync_WhenTheItemIsOut_AppendsAPutBackAtTheNextSeq()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 2, takenOutAt: TakenOut);
            GivenForWrite(hammer);
            MockItems.Setup(r => r.GetByIdAsync(hammer.Id, MockSession.Object)).ReturnsAsync(Row(hammer.Id, Shelf));

            Item result = await Service.PutBackItemAsync(hammer.Id, expectedSeq: 2, Actor.Id);

            Assert.Null(result.TakeOut);
            MockEvents.Verify(r => r.AppendPutBackAsync(hammer.Id, 3, Actor, MockSession.Object), Times.Once);
            VerifyCommitted();
        }

        [Fact]
        public async Task PutBackItemAsync_WhenTheItemIsNotOut_RefusesAndAppendsNothing()
        {
            ItemDbModel hammer = WriteRow(Shelf, lastSeq: 0);
            GivenForWrite(hammer);

            await Assert.ThrowsAsync<ItemNotTakenOutException>(() => Service.PutBackItemAsync(hammer.Id, expectedSeq: 0, Actor.Id));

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

        private static ItemDbModel WriteRow(string locationId, int lastSeq, DateTimeOffset? takenOutAt = null)
        {
            return Row(Guid.NewGuid(), locationId, takenOutAt, lastSeq: lastSeq);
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

        private void GivenForWrite(params ItemDbModel[] rows)
        {
            MockItems.Setup(r => r.GetForWriteAsync(It.IsAny<IEnumerable<Guid>>(), MockSession.Object)).ReturnsAsync(rows);
        }

        private void VerifyMovedEvent(Guid itemId, int seq, string fromId, string fromName)
        {
            MockEvents.Verify(r => r.AppendMovedAsync(
                itemId,
                seq,
                It.Is<ItemEventLocation>(from => from.Id == fromId && from.Name == fromName),
                It.Is<ItemEventLocation>(to => to.Id == Garage && to.Name == "Garage"),
                Actor,
                MockSession.Object), Times.Once);
        }

        private void VerifyNothingMoved()
        {
            MockItems.Verify(r => r.MoveItemsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
            VerifyNotCommitted();
        }

        private void VerifyNothingAppended()
        {
            MockEvents.Verify(r => r.AppendTakenOutAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<User>(), It.IsAny<IDbTransactionSession>()), Times.Never);
            MockEvents.Verify(r => r.AppendNoteAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<User>(), It.IsAny<IDbTransactionSession>()), Times.Never);
            MockEvents.Verify(r => r.AppendPutBackAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<User>(), It.IsAny<IDbTransactionSession>()), Times.Never);
        }
    }
}
