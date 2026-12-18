namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for opening a ceremony that adds a passkey to the signed-in account.
    /// </summary>
    public class BeginAddingPasskeyRequest
    {
        /// <summary>Gets the account's password: a passkey outlives the session, so a signed-in browser alone cannot add one.</summary>
        public required string CurrentPassword { get; init; }
    }
}
