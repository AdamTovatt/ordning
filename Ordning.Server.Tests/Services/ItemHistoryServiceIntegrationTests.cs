using EasyReasy.Database;
using Moq;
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
    /// Integration tests for ItemHistoryService against the database, whose transactions it commits: a write that
    /// loses the race for an item's history, one from a caller that saw an older history, and what the history
    /// makes of the item afterwards.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ItemHistoryServiceIntegrationTests : UserAccountTestBase
    {
        private ItemHistoryRows Rows { get; set; } = null!;
        private ItemHistoryService Service { get; set; } = null!;
        private User Ada { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Rows = new ItemHistoryRows(TestDatabaseManager.DataSource, SessionFactory);
            LocationRepository locations = new LocationRepository(TestDatabaseManager.DataSource, SessionFactory);
            Service = new ItemHistoryService(
                Rows.Items,
                Rows.Events,
                new ItemHistoryWriterFactory(new UserRepository(TestDatabaseManager.DataSource, SessionFactory), Rows.Events),
                locations,
                new ItemPlacement(locations),
                // The items here have no photos, so nothing signs one.
                new ItemMapper(new Mock<IPhotoUrlSigner>(MockBehavior.Strict).Object),
                SessionFactory);
            Ada = await Rows.ActorAsync("Ada", session: null);
        }

        public override async Task DisposeAsync()
        {
            await Rows.DeleteCommittedAsync();
            await base.DisposeAsync();
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenAnotherTakeOutCommitsWhileItWaits_ThrowsChangedConcurrently()
        {
            Guid itemId = await Rows.CommittedItemAsync();

            await using (IDbSession other = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await Rows.Events.AppendTakenOutAsync(itemId, 1, "the other one", Ada, other);

                // Reads the item as in, since the other take-out is not committed, then waits on it to append.
                Task<Item> takeOut = Service.TakeOutItemAsync(itemId, "this one", expectedSeq: 0, Ada.Id);
                await LockWaits.UntilWaitingOnAsync(other, SessionFactory);
                Assert.False(takeOut.IsCompleted);
                await other.CommitAsync();

                await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => takeOut);
            }

            ItemEventDbModel only = Assert.Single(await Rows.Events.GetHistoryAsync(itemId));
            Assert.Equal("the other one", only.Note);
        }

        [Fact]
        public async Task TakeOutItemAsync_WhenAnotherTakeOutRollsBackWhileItWaits_TakesTheItemOut()
        {
            Guid itemId = await Rows.CommittedItemAsync();

            await using (IDbSession other = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await Rows.Events.AppendTakenOutAsync(itemId, 1, "the other one", Ada, other);

                Task<Item> takeOut = Service.TakeOutItemAsync(itemId, "this one", expectedSeq: 0, Ada.Id);
                await LockWaits.UntilWaitingOnAsync(other, SessionFactory);
                await other.RollbackAsync();

                Assert.Equal("this one", (await takeOut).TakeOut?.Note);
            }

            ItemEventDbModel only = Assert.Single(await Rows.Events.GetHistoryAsync(itemId));
            Assert.Equal("this one", only.Note);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenATakeOutCommitsWhileItWaits_ReadsTheItemAgainAndMovesItAfterTheTakeOut()
        {
            string shelf = await Rows.CommittedLocationAsync("Shelf");
            string garage = await Rows.CommittedLocationAsync("Garage");
            Guid itemId = await Rows.CommittedItemAsync(shelf);

            await using (IDbSession other = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await Rows.Events.AppendTakenOutAsync(itemId, 1, "Lent to Bea", Ada, other);

                // Reads the item with no history, since the take-out is not committed, then waits on it to append.
                Task<int> move = Service.MoveItemsAsync(new[] { itemId }, garage, Ada.Id);
                await LockWaits.UntilWaitingOnAsync(other, SessionFactory);
                await other.CommitAsync();

                Assert.Equal(1, await move);
            }

            IReadOnlyList<ItemEventDbModel> history = await Rows.Events.GetHistoryAsync(itemId);
            Assert.Equal(new[] { ItemEventKindNames.Moved, ItemEventKindNames.TakenOut }, history.Select(itemEvent => itemEvent.Kind));
            ItemDbModel moved = await Rows.Items.GetByIdAsync(itemId) ?? throw new InvalidOperationException("The item is gone.");
            Assert.Equal(garage, moved.LocationId);
            Assert.Equal("Lent to Bea", moved.TakeOutNote);
        }

        [Fact]
        public async Task MoveItemsAsync_BetweenATakeOutAndAPutBack_LeavesTheItemInItsNewPlace_WithEveryStepInItsHistory()
        {
            string shelf = await Rows.CommittedLocationAsync("Shelf");
            string garage = await Rows.CommittedLocationAsync("Garage");
            Guid itemId = await Rows.CommittedItemAsync(shelf);

            Item takenOut = await Service.TakeOutItemAsync(itemId, "Lent to Bea", expectedSeq: 0, Ada.Id);
            Item noted = await Service.AddNoteAsync(itemId, "Bea has it until Friday", takenOut.LastSeq, Ada.Id);
            int moved = await Service.MoveItemsAsync(new[] { itemId }, garage, Ada.Id);
            ItemDbModel afterMove = await Rows.Items.GetByIdAsync(itemId) ?? throw new InvalidOperationException("The item is gone.");
            Item putBack = await Service.PutBackItemAsync(itemId, afterMove.LastSeq, Ada.Id);

            Assert.Equal("Lent to Bea", takenOut.TakeOut?.Note);
            Assert.Equal(shelf, takenOut.LocationId);
            Assert.Equal("Bea has it until Friday", noted.TakeOut?.Note);
            Assert.Equal(takenOut.TakeOut?.TakenOutAt, noted.TakeOut?.TakenOutAt);
            Assert.Equal(1, moved);
            Assert.Equal(garage, afterMove.LocationId);
            Assert.Equal("Bea has it until Friday", afterMove.TakeOutNote);
            Assert.Null(putBack.TakeOut);
            Assert.Equal(garage, putBack.LocationId);
            Assert.Equal(4, putBack.LastSeq);

            IReadOnlyList<ItemEvent> history = await Service.GetItemHistoryAsync(itemId);
            Assert.Equal(new[] { typeof(ItemPutBackEvent), typeof(ItemMovedEvent), typeof(ItemNoteEvent), typeof(ItemTakenOutEvent) }, history.Select(itemEvent => itemEvent.GetType()));
            Assert.Equal(new[] { 4, 3, 2, 1 }, history.Select(itemEvent => itemEvent.Seq));
            Assert.All(history, itemEvent => Assert.Equal("Ada", itemEvent.UserName));
            ItemMovedEvent movedEvent = Assert.IsType<ItemMovedEvent>(history[1]);
            Assert.Equal(shelf, movedEvent.From.Id);
            Assert.Equal("Shelf", movedEvent.From.Name);
            Assert.Equal(garage, movedEvent.To.Id);
            Assert.Equal("Garage", movedEvent.To.Name);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenOneItemDoesNotExist_MovesNoneAndRecordsNothing()
        {
            string shelf = await Rows.CommittedLocationAsync("Shelf");
            string garage = await Rows.CommittedLocationAsync("Garage");
            Guid itemId = await Rows.CommittedItemAsync(shelf);

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.MoveItemsAsync(new[] { itemId, Guid.NewGuid() }, garage, Ada.Id));

            Assert.Equal(shelf, (await Rows.Items.GetByIdAsync(itemId))?.LocationId);
            Assert.Empty(await Rows.Events.GetHistoryAsync(itemId));
        }

        [Fact]
        public async Task PutBackItemAsync_FromAPageThatSawAnEarlierTakeOut_IsRefusedAndLeavesTheLaterOneOut()
        {
            Guid itemId = await Rows.CommittedItemAsync();
            User cy = await Rows.ActorAsync("Cy", session: null);
            Item seenByAda = await Service.TakeOutItemAsync(itemId, "Lent to Bea", expectedSeq: 0, Ada.Id);
            Item back = await Service.PutBackItemAsync(itemId, seenByAda.LastSeq, cy.Id);
            await Service.TakeOutItemAsync(itemId, "Cy took it camping", back.LastSeq, cy.Id);

            // Ada's page still shows Bea's take-out; the item is out again, so the put-back alone would go through.
            await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Service.PutBackItemAsync(itemId, seenByAda.LastSeq, Ada.Id));

            ItemDbModel item = await Rows.Items.GetByIdAsync(itemId) ?? throw new InvalidOperationException("The item is gone.");
            Assert.Equal("Cy took it camping", item.TakeOutNote);
            Assert.Equal(3, item.LastSeq);
        }
    }
}
