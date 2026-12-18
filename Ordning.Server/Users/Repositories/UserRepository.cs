using System.Data.Common;
using System.Text.Json;
using Dapper;
using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// PostgreSQL implementation of <see cref="IUserRepository"/> for the <c>user_account</c> table.
    /// </summary>
    public class UserRepository : RepositoryBase, IUserRepository
    {
        private static readonly string SelectColumns = UserDbModel.ColumnsOf("user_account");

        /// <summary>
        /// Initializes a new instance of the <see cref="UserRepository"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public UserRepository(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <inheritdoc />
        public async Task<User?> GetByIdAsync(Guid id, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {SelectColumns}
                    FROM user_account
                    WHERE id = @{nameof(id)}";

                UserDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<UserDbModel>(
                    query,
                    new { id },
                    transaction: dbSession.Transaction);

                return row?.ToUser();
            }, session);
        }

        /// <inheritdoc />
        public async Task<User?> GetByEmailAsync(string email, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {SelectColumns}
                    FROM user_account
                    WHERE LOWER(email) = LOWER(@{nameof(email)})";

                UserDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<UserDbModel>(
                    query,
                    new { email },
                    transaction: dbSession.Transaction);

                return row?.ToUser();
            }, session);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<User>> GetAllAsync(IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {SelectColumns}
                    FROM user_account
                    ORDER BY display_name, email";

                IEnumerable<UserDbModel> rows = await dbSession.Connection.QueryAsync<UserDbModel>(
                    query,
                    transaction: dbSession.Transaction);

                return (IReadOnlyList<User>)rows.Select(row => row.ToUser()).ToList();
            }, session);
        }

        /// <inheritdoc />
        public async Task<int> GetCountAsync(IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = "SELECT COUNT(*)::int FROM user_account";

                return await dbSession.Connection.QuerySingleAsync<int>(
                    query,
                    transaction: dbSession.Transaction);
            }, session);
        }

        /// <inheritdoc />
        public async Task<User> CreateAsync(string email, string displayName, IReadOnlyList<string> roles, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string rolesJson = JsonSerializer.Serialize(roles);

                string query = $@"
                    INSERT INTO user_account (email, display_name, roles)
                    VALUES (@{nameof(email)}, @{nameof(displayName)}, @{nameof(rolesJson)}::jsonb)
                    RETURNING {SelectColumns}";

                UserDbModel row = await dbSession.Connection.QuerySingleAsync<UserDbModel>(
                    query,
                    new { email, displayName, rolesJson },
                    transaction: dbSession.Transaction);

                return row.ToUser();
            }, session);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<Guid>> LockAdminIdsAsync(IDbSession session)
        {
            if (session.Transaction == null)
            {
                throw new InvalidOperationException("Locking the admins needs a session with a transaction, which holds the locks.");
            }

            return await UseSessionAsync(async (dbSession) =>
            {
                string adminJson = JsonSerializer.Serialize(new[] { UserRole.Admin });

                // FOR UPDATE: a second transaction waits here until this one ends, then reads each row it waited
                // for as committed, so an account demoted meanwhile is no longer counted.
                string query = $@"
                    SELECT id
                    FROM user_account
                    WHERE roles @> @{nameof(adminJson)}::jsonb
                    FOR UPDATE";

                IEnumerable<Guid> ids = await dbSession.Connection.QueryAsync<Guid>(
                    query,
                    new { adminJson },
                    transaction: dbSession.Transaction);

                return (IReadOnlyList<Guid>)ids.ToList();
            }, session);
        }

        /// <inheritdoc />
        public async Task<bool> UpdateRolesAsync(Guid userId, IReadOnlyList<string> roles, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string rolesJson = JsonSerializer.Serialize(roles);

                string query = $@"
                    UPDATE user_account
                    SET roles = @{nameof(rolesJson)}::jsonb
                    WHERE id = @{nameof(userId)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, rolesJson },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }

        /// <inheritdoc />
        public async Task<UserSessionState?> GetSessionStateAsync(Guid userId, string? sessionFamilyId, Guid? sessionPasskeyId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                // A family stands while it has tokens and none is invalidated. Invalidation marks every token of
                // the family and is never undone, so a single invalidated one means it ended; one with no tokens
                // at all expired and was swept. The passkey must be this account's: one another account holds
                // names no session of this one.
                string query = $@"
                    SELECT
                        u.roles::text AS {nameof(UserSessionStateDbModel.RolesJson)},
                        (@{nameof(sessionFamilyId)}::text IS NOT NULL AND NOT COALESCE((
                            SELECT bool_and(NOT t.is_invalidated) FROM refresh_token t WHERE t.family_id = @{nameof(sessionFamilyId)}::text), FALSE))
                            AS {nameof(UserSessionStateDbModel.SessionFamilyEnded)},
                        (@{nameof(sessionPasskeyId)}::uuid IS NOT NULL AND NOT EXISTS (
                            SELECT 1 FROM passkey p WHERE p.id = @{nameof(sessionPasskeyId)}::uuid AND p.user_id = u.id))
                            AS {nameof(UserSessionStateDbModel.SessionPasskeyRemoved)}
                    FROM user_account u
                    WHERE u.id = @{nameof(userId)}";

                UserSessionStateDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<UserSessionStateDbModel>(
                    query,
                    new { userId, sessionFamilyId, sessionPasskeyId },
                    transaction: dbSession.Transaction);

                return row?.ToState();
            }, session);
        }
    }
}
