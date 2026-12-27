using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// A <c>passkey</c> row as Dapper reads it.
    /// </summary>
    public class PasskeyDbModel
    {
        /// <summary>Gets the passkey's id.</summary>
        public required Guid Id { get; init; }

        /// <summary>Gets the id of the account it signs in.</summary>
        public required Guid UserId { get; init; }

        /// <summary>Gets the credential id, canonical base64url.</summary>
        public required string CredentialId { get; init; }

        /// <summary>Gets the COSE public key, canonical base64url.</summary>
        public required string PublicKey { get; init; }

        /// <summary>Gets the signature counter, an unsigned 32-bit number kept in a signed 64-bit column.</summary>
        public required long SignCount { get; init; }

        /// <summary>Gets the transports the browser reported; null when it reported none.</summary>
        public required IReadOnlyList<string>? Transports { get; init; }

        /// <summary>Gets what its owner calls it.</summary>
        public required string Name { get; init; }

        /// <summary>Gets when it was added, in UTC.</summary>
        public required DateTime CreatedAt { get; init; }

        /// <summary>Gets when it last signed in, in UTC; null until it has.</summary>
        public required DateTime? LastUsedAt { get; init; }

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
