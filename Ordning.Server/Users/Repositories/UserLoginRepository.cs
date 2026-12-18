using System.Data.Common;
using Dapper;
using EasyReasy.Database;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// PostgreSQL implementation of <see cref="IUserLoginRepository"/> for the <c>user_login</c> table. The
    /// password hash lives on the <c>provider = 'local'</c> row.
    /// </summary>
    public class UserLoginRepository : RepositoryBase, IUserLoginRepository
    {
        // The provider of password logins. Another sign-in provider later adds rows with a provider of its own.
        private const string LocalProvider = "local";

        /// <summary>
        /// Initializes a new instance of the <see cref="UserLoginRepository"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public UserLoginRepository(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <inheritdoc />
        public async Task<UserCredentials?> GetCredentialsByEmailAsync(string email, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT
                        {UserDbModel.ColumnsOf("u")},
                        ul.credential AS {nameof(UserCredentialsDbModel.PasswordHash)}
                    FROM user_account u
                    JOIN user_login ul ON ul.user_id = u.id AND ul.provider = '{LocalProvider}'
                    WHERE LOWER(u.email) = LOWER(@{nameof(email)})";

                UserCredentialsDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<UserCredentialsDbModel>(
                    query,
                    new { email },
                    transaction: dbSession.Transaction);

                return row?.ToCredentials();
            }, session);
        }

        /// <inheritdoc />
        public async Task CreatePasswordLoginAsync(Guid userId, string passwordHash, IDbSession? session = null)
        {
            await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    INSERT INTO user_login (user_id, provider, provider_user_id, credential)
                    VALUES (@{nameof(userId)}, '{LocalProvider}', @{nameof(userId)}::text, @{nameof(passwordHash)})";

                await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, passwordHash },
                    transaction: dbSession.Transaction);
            }, session);
        }

        /// <inheritdoc />
        public async Task<bool> UpdatePasswordHashAsync(Guid userId, string passwordHash, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    UPDATE user_login
                    SET credential = @{nameof(passwordHash)}
                    WHERE user_id = @{nameof(userId)} AND provider = '{LocalProvider}'";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, passwordHash },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }
    }
}
