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
            return await _accounts.CreateAsync($"{Guid.NewGuid()}@example.com", displayName, Array.Empty<string>(), session);
        }

        /// <summary>
        /// Creates and commits a location of its own, which <see cref="DeleteCommittedAsync"/> deletes.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <returns>Its id.</returns>
        public async Task<string> CommittedLocationAsync(string name)
        {
            string id = CommittedLocationId();
            await _locations.CreateAsync(id: id, name: name, description: null, parentLocationId: null);
            return id;
        }

        /// <summary>
        /// Names a location for a test to create through the server, which <see cref="DeleteCommittedAsync"/> deletes
        /// if it was created.
        /// </summary>
        /// <returns>The id to create it with.</returns>
        public string CommittedLocationId()
        {
            string id = $"test-location-{Guid.NewGuid()}";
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
        /// Deletes every row the <c>Committed…</c> methods wrote or named: the items first, those a test put in the
        /// locations through the server included, and their histories with them (ON DELETE CASCADE), then the locations.
        /// </summary>
        /// <returns>A task that completes when they are gone.</returns>
        public async Task DeleteCommittedAsync()
        {
            await using (IDbSession session = await _sessionFactory.CreateSessionAsync())
            {
                await session.Connection.ExecuteAsync("DELETE FROM items WHERE id = ANY(@Ids) OR location_id = ANY(@LocationIds)", new { Ids = _committedItemIds.ToArray(), LocationIds = _committedLocationIds.ToArray() });
                await session.Connection.ExecuteAsync("DELETE FROM locations WHERE id = ANY(@Ids)", new { Ids = _committedLocationIds.ToArray() });
            }
        }
    }
}
