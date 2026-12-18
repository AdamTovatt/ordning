using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// What the account says about a session of it, as Dapper reads it.
    /// </summary>
    public class UserSessionStateDbModel
    {
        /// <summary>Gets the account's roles, the JSONB array as text.</summary>
        public required string RolesJson { get; init; }

        /// <summary>Gets whether the session's passkey is no longer the account's, when one was asked about.</summary>
        public required bool SessionPasskeyRemoved { get; init; }

        /// <summary>
        /// The session state the row holds.
        /// </summary>
        /// <returns>The state.</returns>
        public UserSessionState ToState()
        {
            return new UserSessionState
            {
                Roles = UserDbModel.ParseRoles(RolesJson),
                SessionPasskeyRemoved = SessionPasskeyRemoved,
            };
        }
    }
}
