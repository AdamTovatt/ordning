using System.Text.Json;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// A <c>user_account</c> row as Dapper reads it.
    /// </summary>
    public class UserDbModel
    {
        /// <summary>Gets or sets the account's id.</summary>
        public Guid Id { get; set; }

        /// <summary>Gets or sets the account's email.</summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>Gets or sets the account's display name.</summary>
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>Gets or sets the account's roles, the JSONB array as text.</summary>
        public string RolesJson { get; set; } = "[]";

        /// <summary>
        /// The columns a row is read from, named as its properties, for a query that reads <c>user_account</c>
        /// as <paramref name="table"/>.
        /// </summary>
        /// <param name="table">The table's name or alias in the query.</param>
        /// <returns>The select list.</returns>
        public static string ColumnsOf(string table)
        {
            return $@"
                {table}.id,
                {table}.email,
                {table}.display_name AS {nameof(DisplayName)},
                {table}.roles::text AS {nameof(RolesJson)}";
        }

        /// <summary>
        /// The account the row holds.
        /// </summary>
        /// <returns>The account.</returns>
        public User ToUser()
        {
            return new User
            {
                Id = Id,
                Email = Email,
                DisplayName = DisplayName,
                Roles = ParseRoles(RolesJson),
            };
        }

        /// <summary>
        /// The roles in a <c>user_account.roles</c> value. Only this app writes the column, always a JSON array of
        /// strings, so anything else throws rather than reading as no roles.
        /// </summary>
        /// <param name="rolesJson">The column's value as text.</param>
        /// <returns>The roles.</returns>
        public static IReadOnlyList<string> ParseRoles(string rolesJson)
        {
            return JsonSerializer.Deserialize<string[]>(rolesJson)
                ?? throw new JsonException("user_account.roles holds null rather than an array.");
        }
    }
}
