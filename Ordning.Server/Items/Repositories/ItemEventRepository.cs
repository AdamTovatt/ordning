using System.Data.Common;
using Dapper;
using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// Repository implementation of <see cref="IItemEventRepository"/> over the <c>item_event</c> table.
    /// </summary>
    public class ItemEventRepository : RepositoryBase, IItemEventRepository
    {
        private const string ItemSeqConstraint = "uq_item_event_item_seq";
        private const string ItemForeignKey = "fk_item_event_item";

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemEventRepository"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public ItemEventRepository(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<ItemEventDbModel>> GetHistoryAsync(Guid itemId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT
                        id AS Id,
                        seq AS Seq,
                        kind AS Kind,
                        note AS Note,
                        from_location_id AS FromLocationId,
                        from_location_name AS FromLocationName,
                        to_location_id AS ToLocationId,
                        to_location_name AS ToLocationName,
                        user_name AS UserName,
                        occurred_at AS OccurredAt
                    FROM item_event
                    WHERE item_id = @{nameof(itemId)}
                    ORDER BY seq DESC";

                IEnumerable<ItemEventDbModel> result = await dbSession.Connection.QueryAsync<ItemEventDbModel>(
                    query,
                    new { itemId },
                    transaction: dbSession.Transaction);

                return (IReadOnlyList<ItemEventDbModel>)result.ToList();
            }, session);
        }

        /// <inheritdoc />
        public async Task AppendAddedAsync(Guid itemId, ItemEventLocation to, User actor, IDbSession session)
        {
            // An item inserted in this transaction is seen by no other until it commits, so nothing can have
            // appended to its history or deleted it: the refusals AppendAsync throws cannot happen here.
            await AppendAsync(itemId, seq: 1, ItemEventKindNames.Added, note: null, from: null, to, actor, session);
        }

        /// <inheritdoc />
        public async Task AppendTakenOutAsync(Guid itemId, int seq, string? note, User actor, IDbSession session)
        {
            await AppendAsync(itemId, seq, ItemEventKindNames.TakenOut, note, from: null, to: null, actor, session);
        }

        /// <inheritdoc />
        public async Task AppendNoteAsync(Guid itemId, int seq, string note, User actor, IDbSession session)
        {
            await AppendAsync(itemId, seq, ItemEventKindNames.Note, note, from: null, to: null, actor, session);
        }

        /// <inheritdoc />
        public async Task AppendPutBackAsync(Guid itemId, int seq, User actor, IDbSession session)
        {
            await AppendAsync(itemId, seq, ItemEventKindNames.PutBack, note: null, from: null, to: null, actor, session);
        }

        /// <inheritdoc />
        public async Task AppendMovedAsync(Guid itemId, int seq, ItemEventLocation from, ItemEventLocation to, User actor, IDbSession session)
        {
            await AppendAsync(itemId, seq, ItemEventKindNames.Moved, note: null, from, to, actor, session);
        }

        private async Task AppendAsync(Guid itemId, int seq, string kind, string? note, ItemEventLocation? from, ItemEventLocation? to, User actor, IDbSession session)
        {
            try
            {
                await UseSessionAsync(async (dbSession) =>
                {
                    string? fromLocationId = from?.Id;
                    string? fromLocationName = from?.Name;
                    string? toLocationId = to?.Id;
                    string? toLocationName = to?.Name;
                    Guid userId = actor.Id;
                    string userName = actor.DisplayName;

                    string query = $@"
                        INSERT INTO item_event (item_id, seq, kind, note, from_location_id, from_location_name, to_location_id, to_location_name, user_id, user_name)
                        VALUES (@{nameof(itemId)}, @{nameof(seq)}, @{nameof(kind)}, @{nameof(note)}, @{nameof(fromLocationId)}, @{nameof(fromLocationName)}, @{nameof(toLocationId)}, @{nameof(toLocationName)}, @{nameof(userId)}, @{nameof(userName)})";

                    await dbSession.Connection.ExecuteAsync(
                        query,
                        new { itemId, seq, kind, note, fromLocationId, fromLocationName, toLocationId, toLocationName, userId, userName },
                        transaction: dbSession.Transaction);
                }, session);
            }
            catch (PostgresException exception) when (
                (exception.SqlState == PostgresErrorCodes.UniqueViolation && exception.ConstraintName == ItemSeqConstraint)
                || (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation && exception.ConstraintName == ItemForeignKey))
            {
                throw new ItemChangedConcurrentlyException();
            }
        }
    }
}
