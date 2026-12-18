using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// What the database says about a session of an account, as Dapper reads it.
    /// </summary>
    public class UserSessionStateDbModel
    {
        /// <summary>Gets or sets the account's roles, the JSONB array as text.</summary>
        public string RolesJson { get; set; } = "[]";

        /// <summary>Gets or sets whether the session's refresh-token family has ended, when one was asked about.</summary>
        public bool SessionFamilyEnded { get; set; }

        /// <summary>Gets or sets whether the session's passkey is no longer the account's, when one was asked about.</summary>
        public bool SessionPasskeyRemoved { get; set; }

        /// <summary>
        /// The session state the row holds.
        /// </summary>
        /// <returns>The state.</returns>
        public UserSessionState ToState()
        {
            return new UserSessionState
            {
                Roles = UserDbModel.ParseRoles(RolesJson),
                SessionFamilyEnded = SessionFamilyEnded,
                SessionPasskeyRemoved = SessionPasskeyRemoved,
            };
        }
    }
}
