namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for an admin setting an account's roles, the whole set at once.
    /// </summary>
    public class UpdateRolesRequest
    {
        /// <summary>Gets the roles the account will hold (<see cref="Auth.UserRole"/>), replacing the ones it has.</summary>
        [Auth.UserRoles]
        public required IReadOnlyList<string> Roles { get; init; }
    }
}
