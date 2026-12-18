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
    /// Integration tests for ItemService against the database, whose transactions it commits: a write that loses
    /// the race for an item's history, and what the history makes of the item afterwards.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ItemServiceIntegrationTests : UserAccountTestBase
    {
        private ItemHistoryRows Rows { get; set; } = null!;
        private ItemService Service { get; set; } = null!;
        private User Ada { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Rows = new ItemHistoryRows(TestDatabaseManager.DataSource, SessionFactory);
            Service = new ItemService(
                Rows.Items,
                Rows.Events,
                new LocationRepository(TestDatabaseManager.DataSource, SessionFactory),
                new UserRepository(TestDatabaseManager.DataSource, SessionFactory),
                SessionFactory,
                // The items here have no photos, so nothing stores or signs one.
                new Mock<IItemPhotoStore>(MockBehavior.Strict).Object,
                new Mock<IPhotoUrlSigner>(MockBehavior.Strict).Object);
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
                Assert.True(await Rows.Events.AppendTakenOutAsync(itemId, 1, "the other one", Ada, other));

                // Reads the item as in, since the other take-out is not committed, then waits on it to append.
                Task<Item> takeOut = Service.TakeOutItemAsync(itemId, "this one", Ada.Id);
                await Rows.UntilAnotherWaitsOnAsync(other);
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
                Assert.True(await Rows.Events.AppendTakenOutAsync(itemId, 1, "the other one", Ada, other));

                Task<Item> takeOut = Service.TakeOutItemAsync(itemId, "this one", Ada.Id);
                await Rows.UntilAnotherWaitsOnAsync(other);
                await other.RollbackAsync();

                Assert.Equal("this one", (await takeOut).TakeOut?.Note);
            }

            ItemEventDbModel only = Assert.Single(await Rows.Events.GetHistoryAsync(itemId));
            Assert.Equal("this one", only.Note);
        }

        [Fact]
        public async Task MoveItemsAsync_BetweenATakeOutAndAPutBack_LeavesTheItemInItsNewPlace_WithEveryStepInItsHistory()
        {
            string shelf = await Rows.CommittedLocationAsync("Shelf");
            string garage = await Rows.CommittedLocationAsync("Garage");
            Guid itemId = await Rows.CommittedItemAsync(shelf);

            Item takenOut = await Service.TakeOutItemAsync(itemId, "Lent to Bea", Ada.Id);
            Item noted = await Service.AddNoteAsync(itemId, "Bea has it until Friday", Ada.Id);
            int moved = await Service.MoveItemsAsync(new[] { itemId }, garage, Ada.Id);
            Item afterMove = await Service.GetItemByIdAsync(itemId);
            Item putBack = await Service.PutBackItemAsync(itemId, Ada.Id);

            Assert.Equal("Lent to Bea", takenOut.TakeOut?.Note);
            Assert.Equal(shelf, takenOut.LocationId);
            Assert.Equal("Bea has it until Friday", noted.TakeOut?.Note);
            Assert.Equal(takenOut.TakeOut?.TakenOutAt, noted.TakeOut?.TakenOutAt);
            Assert.Equal(1, moved);
            Assert.Equal(garage, afterMove.LocationId);
            Assert.Equal("Bea has it until Friday", afterMove.TakeOut?.Note);
            Assert.Null(putBack.TakeOut);
            Assert.Equal(garage, putBack.LocationId);

            IReadOnlyList<ItemEvent> history = await Service.GetItemHistoryAsync(itemId);
            Assert.Equal(new[] { ItemEventKind.PutBack, ItemEventKind.Moved, ItemEventKind.Note, ItemEventKind.TakenOut }, history.Select(itemEvent => itemEvent.Kind));
            Assert.Equal(new[] { 4, 3, 2, 1 }, history.Select(itemEvent => itemEvent.Seq));
            Assert.All(history, itemEvent => Assert.Equal("Ada", itemEvent.UserName));
            Assert.Equal(shelf, history[1].Move?.From.Id);
            Assert.Equal("Shelf", history[1].Move?.From.Name);
            Assert.Equal(garage, history[1].Move?.To.Id);
            Assert.Equal("Garage", history[1].Move?.To.Name);
        }

        [Fact]
        public async Task MoveItemsAsync_WhenOneItemDoesNotExist_MovesNoneAndRecordsNothing()
        {
            string shelf = await Rows.CommittedLocationAsync("Shelf");
            string garage = await Rows.CommittedLocationAsync("Garage");
            Guid itemId = await Rows.CommittedItemAsync(shelf);

            await Assert.ThrowsAsync<ItemNotFoundException>(() => Service.MoveItemsAsync(new[] { itemId, Guid.NewGuid() }, garage, Ada.Id));

            Assert.Equal(shelf, (await Service.GetItemByIdAsync(itemId)).LocationId);
            Assert.Empty(await Rows.Events.GetHistoryAsync(itemId));
        }
    }
}
