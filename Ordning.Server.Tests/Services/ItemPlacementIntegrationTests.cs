using EasyReasy.Database;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Integration tests for how ItemPlacement holds the location a write puts items in, against the database: a
    /// rename or a delete from another transaction waits for the write, so its history records the location its
    /// items went into. The tests commit their locations, which puts the class among the accounts' tests.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ItemPlacementIntegrationTests : UserAccountTestBase
    {
        private ItemHistoryRows Rows { get; set; } = null!;
        private LocationRepository Locations { get; set; } = null!;
        private ItemPlacement Placement { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Rows = new ItemHistoryRows(TestDatabaseManager.DataSource, SessionFactory);
            Locations = new LocationRepository(TestDatabaseManager.DataSource, SessionFactory);
            Placement = new ItemPlacement(Locations);
        }

        public override async Task DisposeAsync()
        {
            await Rows.DeleteCommittedAsync();
            await base.DisposeAsync();
        }

        [Fact]
        public async Task RequireCanHoldItemsAsync_WhenAnotherTransactionRenamesTheLocation_MakesItWaitForTheWrite()
        {
            string shelf = await Rows.CommittedLocationAsync("Shelf");

            await using (IDbSession write = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await Placement.RequireCanHoldItemsAsync(shelf, write);
                Task<bool> rename = Locations.UpdateAsync(shelf, "Garage");
                await LockWaits.UntilWaitingOnAsync(write, SessionFactory);
                Assert.False(rename.IsCompleted);
                await write.CommitAsync();

                Assert.True(await rename);
            }
        }

        [Fact]
        public async Task RequireCanHoldItemsAsync_WhenAnotherTransactionDeletesTheLocation_MakesItWaitForTheWrite()
        {
            // A delete that went through could have the id used again, for a location the write never read.
            string shelf = await Rows.CommittedLocationAsync("Shelf");

            await using (IDbSession write = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await Placement.RequireCanHoldItemsAsync(shelf, write);
                Task<bool> delete = Locations.DeleteAsync(shelf);
                await LockWaits.UntilWaitingOnAsync(write, SessionFactory);
                Assert.False(delete.IsCompleted);
                await write.CommitAsync();

                Assert.True(await delete);
            }
        }
    }
}
