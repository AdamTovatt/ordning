namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// The account's side of whether a session of it still stands, read on every request and every refresh
    /// (<see cref="Services.UserSessionCheck"/>).
    /// </summary>
    public class UserSessionState
    {
        /// <summary>Gets the roles the account holds now.</summary>
        public required IReadOnlyList<string> Roles { get; init; }

        /// <summary>
        /// Gets whether the passkey the session was started with is no longer the account's, when one was
        /// asked about.
        /// </summary>
        public required bool SessionPasskeyRemoved { get; init; }
    }
}
