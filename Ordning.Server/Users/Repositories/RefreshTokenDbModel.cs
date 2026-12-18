using EasyReasy.Auth;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// A <c>refresh_token</c> row as Dapper reads it.
    /// </summary>
    public class RefreshTokenDbModel
    {
        /// <summary>Gets or sets the hash the token is stored under.</summary>
        public string TokenHash { get; set; } = string.Empty;

        /// <summary>Gets or sets the subject of the session the token renews.</summary>
        public string Subject { get; set; } = string.Empty;

        /// <summary>Gets or sets the kind of authentication the session began with.</summary>
        public string AuthType { get; set; } = string.Empty;

        /// <summary>Gets or sets the token's family: one session, from sign-in on.</summary>
        public string FamilyId { get; set; } = string.Empty;

        /// <summary>Gets or sets when the token was issued, in UTC.</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>Gets or sets when the token expires, in UTC.</summary>
        public DateTime ExpiresAt { get; set; }

        /// <summary>Gets or sets when the token was spent, in UTC; null if not yet.</summary>
        public DateTime? ConsumedAt { get; set; }

        /// <summary>Gets or sets whether the token's family was ended.</summary>
        public bool IsInvalidated { get; set; }

        /// <summary>Gets or sets the claims a refresh carries into the next access token, serialised.</summary>
        public string? SerializedClaims { get; set; }

        /// <summary>Gets or sets the roles stored with the token, serialised.</summary>
        public string? SerializedRoles { get; set; }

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
