namespace Ordning.Server.Auth
{
    /// <summary>
    /// The roles an account can hold, the one vocabulary for <c>[Authorize(Roles)]</c>, for checking a role set
    /// (<c>UserFields.NormalizeRoles</c>), for the server's <c>--set-roles</c> command and for the API's
    /// schema: <c>admin</c> manages users, <c>write</c> changes items and locations. Every account can read.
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

        /// <summary>Every role, in the order they are listed to people.</summary>
        public static readonly IReadOnlyList<string> All = new[] { Admin, Write };
    }
}
