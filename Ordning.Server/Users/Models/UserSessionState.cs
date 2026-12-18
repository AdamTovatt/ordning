namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// What decides whether a session of an account still stands, read in one query on every request and every
    /// refresh (<see cref="Services.UserSessionCheck"/>).
    /// </summary>
    public class UserSessionState
    {
        /// <summary>Gets the roles the account holds now.</summary>
        public required IReadOnlyList<string> Roles { get; init; }

        /// <summary>Gets whether the session's refresh-token family has ended, when one was asked about.</summary>
        public required bool SessionFamilyEnded { get; init; }

        /// <summary>
        /// Gets whether the passkey the session was started with is no longer the account's, when one was
        /// asked about.
        /// </summary>
        public required bool SessionPasskeyRemoved { get; init; }
    }
}
