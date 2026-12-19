namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// A passkey of the signed-in account, as the Account page lists it. Never carries credential material.
    /// </summary>
    public class Passkey
    {
        /// <summary>Gets the passkey's id.</summary>
        public required Guid Id { get; init; }

        /// <summary>Gets what its owner calls it, such as the device it lives on.</summary>
        public required string Name { get; init; }

        /// <summary>Gets when it was added.</summary>
        public required DateTimeOffset CreatedAt { get; init; }

        /// <summary>Gets when it last signed in; null until it has.</summary>
        public required DateTimeOffset? LastUsedAt { get; init; }
    }
}
