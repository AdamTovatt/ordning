namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// An account: its email is how it signs in, its display name is what the page shows, and its roles are
    /// what it may do (<see cref="Auth.UserRole"/>). Never carries credential material.
    /// </summary>
    public class User
    {
        /// <summary>Gets the unique identifier of the account.</summary>
        public required Guid Id { get; init; }

        /// <summary>Gets the email address the account signs in with, unique without regard to case.</summary>
        public required string Email { get; init; }

        /// <summary>Gets the name the page shows for the account.</summary>
        public required string DisplayName { get; init; }

        /// <summary>Gets the roles the account holds.</summary>
        [Auth.UserRoles]
        public required IReadOnlyList<string> Roles { get; init; }
    }
}
