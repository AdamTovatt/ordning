namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// A passkey as the <c>passkey</c> table keeps it: what EasyReasy.Auth reported when it was added, exactly,
    /// and what its owner sees of it (<see cref="ToPasskey"/>).
    /// </summary>
    public sealed record StoredPasskey
    {
        /// <summary>Gets the passkey's id.</summary>
        public required Guid Id { get; init; }

        /// <summary>Gets the id of the account it signs in.</summary>
        public required Guid UserId { get; init; }

        /// <summary>Gets the credential id, canonical base64url, as the verifier reported it and expects it back.</summary>
        public required string CredentialId { get; init; }

        /// <summary>Gets the COSE public key, canonical base64url.</summary>
        public required string PublicKey { get; init; }

        /// <summary>Gets the authenticator's signature counter as last seen.</summary>
        public required uint SignCount { get; init; }

        /// <summary>Gets how the browser reaches the authenticator holding it, as it reported; null when it did not.</summary>
        public required IReadOnlyList<string>? Transports { get; init; }

        /// <summary>Gets what its owner calls it.</summary>
        public required string Name { get; init; }

        /// <summary>Gets when it was added.</summary>
        public required DateTimeOffset CreatedAt { get; init; }

        /// <summary>Gets when it last signed in; null until it has.</summary>
        public DateTimeOffset? LastUsedAt { get; init; }

        /// <summary>
        /// The passkey as its owner sees it.
        /// </summary>
        /// <returns>The passkey without its credential material.</returns>
        public Passkey ToPasskey()
        {
            return new Passkey
            {
                Id = Id,
                Name = Name,
                CreatedAt = CreatedAt,
                LastUsedAt = LastUsedAt,
            };
        }
    }
}
