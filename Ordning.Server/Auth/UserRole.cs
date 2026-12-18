namespace Ordning.Server.Auth
{
    /// <summary>
    /// The roles an account can hold, the one vocabulary for <c>[Authorize(Roles)]</c>, for validating a role
    /// set and for the server's <c>--set-roles</c> command: <c>admin</c> manages users, <c>write</c> changes
    /// items and locations. Every account can read.
    /// </summary>
    public static class UserRole
    {
        /// <summary>Manages users: lists and creates them, and sets their roles.</summary>
        public const string Admin = "admin";

        /// <summary>Creates, changes and deletes items and locations.</summary>
        public const string Write = "write";

        /// <summary>
        /// Who may change items and locations, as <c>[Authorize(Roles)]</c> takes it: an account with either
        /// role.
        /// </summary>
        public const string WriteOrAdmin = Write + "," + Admin;

        private static readonly string[] ValidRoles = { Admin, Write };

        /// <summary>
        /// Throws when <paramref name="role"/> is not one of the roles.
        /// </summary>
        /// <param name="role">The role to check.</param>
        /// <exception cref="ArgumentException">The role is empty or not one of the roles.</exception>
        public static void Validate(string? role)
        {
            if (string.IsNullOrWhiteSpace(role))
            {
                throw new ArgumentException("A role cannot be empty.");
            }

            if (!ValidRoles.Contains(role))
            {
                throw new ArgumentException($"Invalid role '{role}'. Allowed roles: {string.Join(", ", ValidRoles)}.");
            }
        }
    }
}
