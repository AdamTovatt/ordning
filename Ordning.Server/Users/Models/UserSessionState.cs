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

        /// <summary>
        /// Gets when the account's password was last reset with <c>--reset-password</c>, which ends every
        /// session started before it; null when it never was.
        /// </summary>
        public required DateTimeOffset? SessionsEndedAt { get; init; }
    }
}
