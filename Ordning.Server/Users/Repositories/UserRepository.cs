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
        public async Task<bool> EndSessionsAsync(Guid userId, DateTimeOffset endedAt, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                // Npgsql writes only UTC to a timestamptz.
                DateTime endedAtUtc = endedAt.UtcDateTime;

                string query = $@"
                    UPDATE user_account
                    SET sessions_ended_at = @{nameof(endedAtUtc)}
                    WHERE id = @{nameof(userId)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, endedAtUtc },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }

        /// <inheritdoc />
        public async Task<UserSessionState?> GetSessionStateAsync(Guid userId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT
                        roles::text AS {nameof(UserSessionStateDbModel.RolesJson)},
                        sessions_ended_at AS {nameof(UserSessionStateDbModel.SessionsEndedAt)}
                    FROM user_account
                    WHERE id = @{nameof(userId)}";

                UserSessionStateDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<UserSessionStateDbModel>(
                    query,
                    new { userId },
                    transaction: dbSession.Transaction);

                return row?.ToState();
            }, session);
        }
    }
}
