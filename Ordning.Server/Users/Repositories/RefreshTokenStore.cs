using System.Data.Common;
using Dapper;
using EasyReasy.Auth;
using EasyReasy.Database;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// PostgreSQL implementation of EasyReasy.Auth's <see cref="IRefreshTokenStore"/>, and of
    /// <see cref="IUserSessionStore"/>, for the <c>refresh_token</c> table. Sessions are per device (one token
    /// family each), so nothing here ends other sessions at sign-in.
    /// </summary>
    public class RefreshTokenStore : RepositoryBase, IRefreshTokenStore, IUserSessionStore
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RefreshTokenStore"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public RefreshTokenStore(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <inheritdoc />
        public async Task StoreAsync(StoredRefreshToken refreshToken, CancellationToken cancellationToken = default)
        {
            await UseSessionAsync(async (dbSession) =>
            {
                string tokenHash = refreshToken.TokenHash;
                string subject = refreshToken.Subject;
                string authType = refreshToken.AuthType;
                string familyId = refreshToken.FamilyId;
                DateTime createdAt = refreshToken.CreatedAt.ToUniversalTime();
                DateTime expiresAt = refreshToken.ExpiresAt.ToUniversalTime();
                DateTime? consumedAt = refreshToken.ConsumedAt?.ToUniversalTime();
                bool isInvalidated = refreshToken.IsInvalidated;
                string? serializedClaims = refreshToken.SerializedClaims;
                string? serializedRoles = refreshToken.SerializedRoles;

                string query = $@"
                    INSERT INTO refresh_token (
                        token_hash, subject, auth_type, family_id,
                        created_at, expires_at, consumed_at, is_invalidated,
                        serialized_claims, serialized_roles
                    ) VALUES (
                        @{nameof(tokenHash)}, @{nameof(subject)}, @{nameof(authType)}, @{nameof(familyId)},
                        @{nameof(createdAt)}, @{nameof(expiresAt)}, @{nameof(consumedAt)}, @{nameof(isInvalidated)},
                        @{nameof(serializedClaims)}, @{nameof(serializedRoles)}
                    )";

                await dbSession.Connection.ExecuteAsync(
                    query,
                    new { tokenHash, subject, authType, familyId, createdAt, expiresAt, consumedAt, isInvalidated, serializedClaims, serializedRoles },
                    transaction: dbSession.Transaction);
            });
        }

        /// <inheritdoc />
        public async Task<StoredRefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT
                        token_hash AS {nameof(RefreshTokenDbModel.TokenHash)},
                        subject AS {nameof(RefreshTokenDbModel.Subject)},
                        auth_type AS {nameof(RefreshTokenDbModel.AuthType)},
                        family_id AS {nameof(RefreshTokenDbModel.FamilyId)},
                        created_at AS {nameof(RefreshTokenDbModel.CreatedAt)},
                        expires_at AS {nameof(RefreshTokenDbModel.ExpiresAt)},
                        consumed_at AS {nameof(RefreshTokenDbModel.ConsumedAt)},
                        is_invalidated AS {nameof(RefreshTokenDbModel.IsInvalidated)},
                        serialized_claims AS {nameof(RefreshTokenDbModel.SerializedClaims)},
                        serialized_roles AS {nameof(RefreshTokenDbModel.SerializedRoles)}
                    FROM refresh_token
                    WHERE token_hash = @{nameof(tokenHash)}";

                RefreshTokenDbModel? row = await dbSession.Connection.QuerySingleOrDefaultAsync<RefreshTokenDbModel>(
                    query,
                    new { tokenHash },
                    transaction: dbSession.Transaction);

                return row?.ToStoredToken();
            });
        }

        /// <inheritdoc />
        public async Task<bool> MarkAsConsumedAsync(string tokenHash, DateTime consumedAt, CancellationToken cancellationToken = default)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                DateTime consumedAtUtc = consumedAt.ToUniversalTime();

                // Only the first caller finds consumed_at unset, so only one consumes the token.
                string query = $@"
                    UPDATE refresh_token
                    SET consumed_at = @{nameof(consumedAtUtc)}
                    WHERE token_hash = @{nameof(tokenHash)} AND consumed_at IS NULL";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { tokenHash, consumedAtUtc },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            });
        }

        /// <inheritdoc />
        public async Task<bool> FamilyEndedAsync(string familyId)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                // This store invalidates only whole families and never undoes it, so a single invalidated token
                // means the family has ended: one a refresh stored after the invalidation does not revive it.
                // A family with no tokens at all reads as ended too.
                string query = $@"
                    SELECT NOT COALESCE(bool_and(NOT is_invalidated), FALSE)
                    FROM refresh_token
                    WHERE family_id = @{nameof(familyId)}";

                return await dbSession.Connection.QuerySingleAsync<bool>(
                    query,
                    new { familyId },
                    transaction: dbSession.Transaction);
            });
        }

        /// <inheritdoc />
        public async Task InvalidateFamilyAsync(string familyId, CancellationToken cancellationToken = default)
        {
            await UseSessionAsync(async (dbSession) =>
            {
                // Every token of the family, consumed ones included: a refresh racing this reads the token it
                // consumed again and gives its new one up when that one is invalidated.
                string query = $@"
                    UPDATE refresh_token
                    SET is_invalidated = TRUE
                    WHERE family_id = @{nameof(familyId)}";

                await dbSession.Connection.ExecuteAsync(
                    query,
                    new { familyId },
                    transaction: dbSession.Transaction);
            });
        }

        /// <inheritdoc />
        public async Task<int> InvalidateAllFamiliesForUserAsync(string subject, CancellationToken cancellationToken = default)
        {
            return await InvalidateOtherFamiliesAsync(subject, keepFamilyId: null);
        }

        /// <inheritdoc />
        public async Task<int> InvalidateOtherFamiliesAsync(string subject, string? keepFamilyId)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    WITH invalidated AS (
                        UPDATE refresh_token
                        SET is_invalidated = TRUE
                        WHERE subject = @{nameof(subject)}
                          AND family_id IS DISTINCT FROM @{nameof(keepFamilyId)}
                          AND is_invalidated = FALSE
                        RETURNING family_id
                    )
                    SELECT COUNT(DISTINCT family_id)::int FROM invalidated";

                return await dbSession.Connection.QuerySingleAsync<int>(
                    query,
                    new { subject, keepFamilyId },
                    transaction: dbSession.Transaction);
            });
        }

        /// <inheritdoc />
        public async Task<int> DeleteExpiredTokensAsync(DateTime expiredBefore)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                DateTime expiredBeforeUtc = expiredBefore.ToUniversalTime();

                string query = $@"
                    DELETE FROM refresh_token
                    WHERE expires_at < @{nameof(expiredBeforeUtc)}";

                return await dbSession.Connection.ExecuteAsync(
                    query,
                    new { expiredBeforeUtc },
                    transaction: dbSession.Transaction);
            });
        }
    }
}
