using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// What a <c>user_account</c> row says about the account's sessions, as Dapper reads it.
    /// </summary>
    public class UserSessionStateDbModel
    {
        /// <summary>Gets or sets the account's roles, the JSONB array as text.</summary>
        public string RolesJson { get; set; } = "[]";

        /// <summary>Gets or sets when the account's sessions were last ended, in UTC; null if never.</summary>
        public DateTime? SessionsEndedAt { get; set; }

        /// <summary>
        /// The session state the row holds.
        /// </summary>
        /// <returns>The state.</returns>
        public UserSessionState ToState()
        {
            return new UserSessionState
            {
                Roles = UserDbModel.ParseRoles(RolesJson),
                SessionsEndedAt = SessionsEndedAt is DateTime endedAt ? new DateTimeOffset(DateTime.SpecifyKind(endedAt, DateTimeKind.Utc)) : null,
            };
        }
    }
}
