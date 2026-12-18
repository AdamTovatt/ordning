namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// The signed-in account's passkeys, as the Account page lists them, and which of them signed in the
    /// session asking: removing that one signs this browser out too, which the page warns of.
    /// </summary>
    public class PasskeyList
    {
        /// <summary>Gets the account's passkeys, oldest first.</summary>
        public required IReadOnlyList<Passkey> Passkeys { get; init; }

        /// <summary>Gets the id of the passkey the asking session was signed in with; null for one signed in with the password.</summary>
        public required Guid? SessionPasskeyId { get; init; }
    }
}
