using System.Data.Common;
using Dapper;
using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// PostgreSQL implementation of <see cref="IPasskeyRepository"/> for the <c>passkey</c> table.
    /// </summary>
    public class PasskeyRepository : RepositoryBase, IPasskeyRepository
    {
        private const string CredentialIdIndex = "idx_passkey_credential_id";

        private const string SelectColumns = $@"
            id,
            user_id AS {nameof(PasskeyDbModel.UserId)},
            credential_id AS {nameof(PasskeyDbModel.CredentialId)},
            public_key AS {nameof(PasskeyDbModel.PublicKey)},
            sign_count AS {nameof(PasskeyDbModel.SignCount)},
            transports,
            name,
            created_at AS {nameof(PasskeyDbModel.CreatedAt)},
            last_used_at AS {nameof(PasskeyDbModel.LastUsedAt)}";

        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeyRepository"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public PasskeyRepository(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<StoredPasskey>> GetForUserAsync(Guid userId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {SelectColumns}
                    FROM passkey
                    WHERE user_id = @{nameof(userId)}
                    ORDER BY created_at, id";

                IEnumerable<PasskeyDbModel> rows = await dbSession.Connection.QueryAsync<PasskeyDbModel>(
                    query,
                    new { userId },
                    transaction: dbSession.Transaction);

                return (IReadOnlyList<StoredPasskey>)rows.Select(row => row.ToStoredPasskey()).ToList();
            }, session);
        }

        /// <inheritdoc />
        public async Task<StoredPasskey?> GetByCredentialIdAsync(string credentialId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {SelectColumns}
                    FROM passkey
                    WHERE credential_id = @{nameof(credentialId)}";

                PasskeyDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<PasskeyDbModel>(
                    query,
                    new { credentialId },
                    transaction: dbSession.Transaction);

                return row?.ToStoredPasskey();
            }, session);
        }

        /// <inheritdoc />
        public async Task InsertAsync(StoredPasskey passkey, IDbSession? session = null)
        {
            // The column is signed; every uint fits.
            long signCount = passkey.SignCount;
            string[]? transports = passkey.Transports?.ToArray();
            DateTime createdAt = passkey.CreatedAt.UtcDateTime;

            try
            {
                await UseSessionAsync(async (dbSession) =>
                {
                    string query = $@"
                        INSERT INTO passkey (id, user_id, credential_id, public_key, sign_count, transports, name, created_at)
                        VALUES (
                            @{nameof(passkey.Id)},
                            @{nameof(passkey.UserId)},
                            @{nameof(passkey.CredentialId)},
                            @{nameof(passkey.PublicKey)},
                            @{nameof(signCount)},
                            @{nameof(transports)},
                            @{nameof(passkey.Name)},
                            @{nameof(createdAt)})";

                    await dbSession.Connection.ExecuteAsync(
                        query,
                        new { passkey.Id, passkey.UserId, passkey.CredentialId, passkey.PublicKey, signCount, transports, passkey.Name, createdAt },
                        transaction: dbSession.Transaction);
                }, session);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation && exception.ConstraintName == CredentialIdIndex)
            {
                throw new DuplicatePasskeyException();
            }
        }

        /// <inheritdoc />
        public async Task<bool> RenameAsync(Guid userId, Guid passkeyId, string name, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    UPDATE passkey
                    SET name = @{nameof(name)}
                    WHERE id = @{nameof(passkeyId)} AND user_id = @{nameof(userId)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, passkeyId, name },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }

        /// <inheritdoc />
        public async Task<bool> DeleteAsync(Guid userId, Guid passkeyId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    DELETE FROM passkey
                    WHERE id = @{nameof(passkeyId)} AND user_id = @{nameof(userId)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId, passkeyId },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }

        /// <inheritdoc />
        public async Task<int> DeleteAllForUserAsync(Guid userId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"DELETE FROM passkey WHERE user_id = @{nameof(userId)}";

                return await dbSession.Connection.ExecuteAsync(
                    query,
                    new { userId },
                    transaction: dbSession.Transaction);
            }, session);
        }

        /// <inheritdoc />
        public async Task RecordSignInAsync(Guid passkeyId, uint signCount, DateTimeOffset at, IDbSession? session = null)
        {
            // The column is signed; every uint fits.
            long storedCount = signCount;
            DateTime atUtc = at.UtcDateTime;

            await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    UPDATE passkey
                    SET sign_count = GREATEST(sign_count, @{nameof(storedCount)}), last_used_at = @{nameof(atUtc)}
                    WHERE id = @{nameof(passkeyId)}";

                await dbSession.Connection.ExecuteAsync(
                    query,
                    new { passkeyId, storedCount, atUtc },
                    transaction: dbSession.Transaction);
            }, session);
        }
    }
}
