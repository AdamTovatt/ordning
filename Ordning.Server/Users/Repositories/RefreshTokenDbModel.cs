using EasyReasy.Auth;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// A <c>refresh_token</c> row as Dapper reads it.
    /// </summary>
    public class RefreshTokenDbModel
    {
        /// <summary>Gets the hash the token is stored under.</summary>
        public required string TokenHash { get; init; }

        /// <summary>Gets the subject of the session the token renews.</summary>
        public required string Subject { get; init; }

        /// <summary>Gets the kind of authentication the session began with.</summary>
        public required string AuthType { get; init; }

        /// <summary>Gets the token's family: one session, from sign-in on.</summary>
        public required string FamilyId { get; init; }

        /// <summary>Gets when the token was issued, in UTC.</summary>
        public required DateTime CreatedAt { get; init; }

        /// <summary>Gets when the token expires, in UTC.</summary>
        public required DateTime ExpiresAt { get; init; }

        /// <summary>Gets when the token was spent, in UTC; null if not yet.</summary>
        public required DateTime? ConsumedAt { get; init; }

        /// <summary>Gets whether the token's family was ended.</summary>
        public required bool IsInvalidated { get; init; }

        /// <summary>Gets the claims a refresh carries into the next access token, serialised.</summary>
        public required string? SerializedClaims { get; init; }

        /// <summary>Gets the roles stored with the token, serialised.</summary>
        public required string? SerializedRoles { get; init; }

        /// <summary>
        /// The stored token the row holds.
        /// </summary>
        /// <returns>The token as EasyReasy.Auth reads it.</returns>
        public StoredRefreshToken ToStoredToken()
        {
            return new StoredRefreshToken
            {
                TokenHash = TokenHash,
                Subject = Subject,
                AuthType = AuthType,
                FamilyId = FamilyId,
                CreatedAt = CreatedAt,
                ExpiresAt = ExpiresAt,
                ConsumedAt = ConsumedAt,
                IsInvalidated = IsInvalidated,
                SerializedClaims = SerializedClaims,
                SerializedRoles = SerializedRoles,
            };
        }
    }
}
