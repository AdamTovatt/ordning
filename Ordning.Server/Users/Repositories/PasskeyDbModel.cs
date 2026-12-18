using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// A <c>passkey</c> row as Dapper reads it.
    /// </summary>
    public class PasskeyDbModel
    {
        /// <summary>Gets or sets the passkey's id.</summary>
        public Guid Id { get; set; }

        /// <summary>Gets or sets the id of the account it signs in.</summary>
        public Guid UserId { get; set; }

        /// <summary>Gets or sets the credential id, canonical base64url.</summary>
        public string CredentialId { get; set; } = string.Empty;

        /// <summary>Gets or sets the COSE public key, canonical base64url.</summary>
        public string PublicKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the signature counter, an unsigned 32-bit number kept in a signed 64-bit column.</summary>
        public long SignCount { get; set; }

        /// <summary>Gets or sets the transports the browser reported; null when it reported none.</summary>
        public string[]? Transports { get; set; }

        /// <summary>Gets or sets what its owner calls it.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Gets or sets when it was added, in UTC.</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>Gets or sets when it last signed in, in UTC; null until it has.</summary>
        public DateTime? LastUsedAt { get; set; }

        /// <summary>
        /// The passkey the row holds.
        /// </summary>
        /// <returns>The passkey.</returns>
        public StoredPasskey ToStoredPasskey()
        {
            return new StoredPasskey
            {
                Id = Id,
                UserId = UserId,
                CredentialId = CredentialId,
                PublicKey = PublicKey,
                SignCount = checked((uint)SignCount),
                Transports = Transports,
                Name = Name,
                CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(CreatedAt, DateTimeKind.Utc)),
                LastUsedAt = LastUsedAt is DateTime lastUsedAt ? new DateTimeOffset(DateTime.SpecifyKind(lastUsedAt, DateTimeKind.Utc)) : null,
            };
        }
    }
}
