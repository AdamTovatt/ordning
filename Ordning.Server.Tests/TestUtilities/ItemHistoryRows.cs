using System.Data.Common;
using Dapper;
using EasyReasy.Database;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Writes what an item's history needs: a location, an item in it, and the account that does things to it,
    /// each named afresh so no two tests share a row. Rows written in a test's own session go when it rolls back.
    /// Rows a test commits, for writes from two transactions or through the server, are written with the
    /// <c>Committed…</c> methods and deleted by <see cref="DeleteCommittedAsync"/>: such a test belongs in
    /// <see cref="UserAccountsCollection"/>, and deletes them before its accounts go, since an account with history
    /// cannot be deleted (ON DELETE RESTRICT).
    /// </summary>
    public class ItemHistoryRows
    {
        private readonly LocationRepository _locations;
        private readonly UserRepository _accounts;
        private readonly IDbSessionFactory _sessionFactory;
        private readonly List<Guid> _committedItemIds = new List<Guid>();
        private readonly List<string> _committedLocationIds = new List<string>();

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemHistoryRows"/> class.
        /// </summary>
        /// <param name="dataSource">The test database.</param>
        /// <param name="sessionFactory">Its session factory.</param>
        public ItemHistoryRows(DbDataSource dataSource, IDbSessionFactory sessionFactory)
        {
            _locations = new LocationRepository(dataSource, sessionFactory);
            _accounts = new UserRepository(dataSource, sessionFactory);
            _sessionFactory = sessionFactory;
            Items = new ItemRepository(dataSource, sessionFactory);
            Events = new ItemEventRepository(dataSource, sessionFactory);
        }

        /// <summary>Gets the items.</summary>
        public ItemRepository Items { get; }

        /// <summary>Gets the items' histories.</summary>
        public ItemEventRepository Events { get; }

        /// <summary>
        /// Creates a location of its own.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <param name="session">The test's session.</param>
        /// <returns>Its id.</returns>
        public async Task<string> LocationAsync(string name, IDbSession session)
        {
            string id = $"test-location-{Guid.NewGuid()}";
            await _locations.CreateAsync(id: id, name: name, description: null, parentLocationId: null, session: session);
            return id;
        }

        /// <summary>
        /// Creates an item in <paramref name="locationId"/>.
        /// </summary>
        /// <param name="locationId">Its location.</param>
        /// <param name="name">Its name.</param>
        /// <param name="session">The test's session.</param>
        /// <returns>The item as created.</returns>
        public async Task<ItemDbModel> ItemAsync(string locationId, string name, IDbSession session)
        {
            return await Items.CreateAsync(id: Guid.NewGuid(), name: name, description: null, locationId: locationId, properties: null, session: session);
        }

        /// <summary>
        /// Creates an account with no roles and an email of its own.
        /// </summary>
        /// <param name="displayName">Its display name.</param>
        /// <param name="session">The test's session; null to commit it, which <see cref="UserAccountTestBase"/> deletes.</param>
        /// <returns>The account.</returns>
        public async Task<User> ActorAsync(string displayName, IDbSession? session)
        {
            User? created = await _accounts.CreateAsync($"{Guid.NewGuid()}@example.com", displayName, Array.Empty<string>(), session);
            Assert.NotNull(created);
            return created;
        }

        /// <summary>
        /// Creates and commits a location of its own, which <see cref="DeleteCommittedAsync"/> deletes.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <returns>Its id.</returns>
        public async Task<string> CommittedLocationAsync(string name)
        {
            string id = $"test-location-{Guid.NewGuid()}";
            await _locations.CreateAsync(id: id, name: name, description: null, parentLocationId: null);
            _committedLocationIds.Add(id);
            return id;
        }

        /// <summary>
        /// Creates and commits an item, in <paramref name="locationId"/> or a committed location of its own, which
        /// <see cref="DeleteCommittedAsync"/> deletes with its history.
        /// </summary>
        /// <param name="locationId">Its location; a new one when left out.</param>
        /// <returns>Its id.</returns>
        public async Task<Guid> CommittedItemAsync(string? locationId = null)
        {
            ItemDbModel item = await Items.CreateAsync(id: Guid.NewGuid(), name: "Hammer", description: null, locationId: locationId ?? await CommittedLocationAsync("Shelf"));
            _committedItemIds.Add(item.Id);
            return item.Id;
        }

        /// <summary>
        /// Deletes every row the <c>Committed…</c> methods wrote: the items first, and their histories with them
        /// (ON DELETE CASCADE), then the locations.
        /// </summary>
        /// <returns>A task that completes when they are gone.</returns>
        public async Task DeleteCommittedAsync()
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionAsync())
            {
                await session.Connection.ExecuteAsync("DELETE FROM items WHERE id = ANY(@Ids)", new { Ids = _committedItemIds.ToArray() });
                await session.Connection.ExecuteAsync("DELETE FROM locations WHERE id = ANY(@Ids)", new { Ids = _committedLocationIds.ToArray() });
            }
        }

        /// <summary>
        /// Waits until another transaction is blocked on <paramref name="holder"/>'s, as a write that appends at a
        /// seq <paramref name="holder"/> appended at, uncommitted, is.
        /// </summary>
        /// <param name="holder">A session whose transaction has written.</param>
        /// <returns>A task that completes once another transaction waits on it.</returns>
        public async Task UntilAnotherWaitsOnAsync(IDbSession holder)
        {
            string transactionId = await holder.Connection.QuerySingleAsync<string>(
                "SELECT backend_xid::text FROM pg_stat_activity WHERE pid = pg_backend_pid()",
                transaction: holder.Transaction);

            DateTime giveUpAt = DateTime.UtcNow.AddSeconds(10);
            await using (IDbSession watcher = await _sessionFactory.CreateSessionAsync())
            {
                while (!await watcher.Connection.QuerySingleAsync<bool>(
                    "SELECT EXISTS (SELECT 1 FROM pg_locks WHERE locktype = 'transactionid' AND NOT granted AND transactionid::text = @TransactionId)",
                    new { TransactionId = transactionId }))
                {
                    Assert.True(DateTime.UtcNow < giveUpAt, "No transaction came to wait on the holder's.");
                    await Task.Delay(20);
                }
            }
        }
    }
}
