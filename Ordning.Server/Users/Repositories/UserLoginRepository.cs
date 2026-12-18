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
        /// <summary>
        /// The provider of email and password logins. Another sign-in provider later adds rows with a provider
        /// of its own.
        /// </summary>
        public const string LocalProvider = "local";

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
                    FROM user_login ul
                    JOIN user_account u ON u.id = ul.user_id
                    WHERE ul.provider = '{LocalProvider}' AND LOWER(ul.provider_user_id) = LOWER(@{nameof(email)})";

                UserCredentialsDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<UserCredentialsDbModel>(
                    query,
                    new { email },
                    transaction: dbSession.Transaction);

                return row?.ToCredentials();
            }, session);
        }

        /// <inheritdoc />
        public async Task CreateLoginAsync(Guid userId, string provider, string providerUserId, string? credential, IDbSession? session = null)
        {
            await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    INSERT INTO user_login (user_id, provider, provider_user_id, credential)
                    VALUES (@{nameof(userId)}, @{nameof(provider)}, @{nameof(providerUserId)}, @{nameof(credential)})";

                await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, provider, providerUserId, credential },
                    transaction: dbSession.Transaction);
            }, session);
        }

        /// <inheritdoc />
        public async Task<bool> UpdateCredentialAsync(Guid userId, string provider, string newCredential, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    UPDATE user_login
                    SET credential = @{nameof(newCredential)}
                    WHERE user_id = @{nameof(userId)} AND provider = @{nameof(provider)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, provider, newCredential },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }
    }
}
