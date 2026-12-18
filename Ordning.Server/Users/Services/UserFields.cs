using Ordning.Server.Auth;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The rules for an account's email, display name and roles, in one place for <see cref="UserService"/>
    /// and for the server's user commands, which check them before asking for a password. Each throws
    /// <see cref="ArgumentException"/> (answered 400) for a value it refuses.
    /// </summary>
    public static class UserFields
    {
        /// <summary>The longest email an account takes: <c>user_account.email</c>'s width.</summary>
        public const int MaxEmailLength = 255;

        /// <summary>The longest display name an account takes: <c>user_account.display_name</c>'s width.</summary>
        public const int MaxDisplayNameLength = 100;

        /// <summary>
        /// The email, trimmed, once it is one an account can sign in with.
        /// </summary>
        /// <param name="email">The email as given.</param>
        /// <returns>The email to store.</returns>
        /// <exception cref="ArgumentException">It is empty, has no <c>@</c>, or is too long.</exception>
        public static string NormalizeEmail(string? email)
        {
            string trimmed = email?.Trim() ?? string.Empty;
            if (trimmed.Length == 0 || !trimmed.Contains('@', StringComparison.Ordinal))
            {
                throw new ArgumentException("A valid email address is required.");
            }

            if (trimmed.Length > MaxEmailLength)
            {
                throw new ArgumentException($"An email address is at most {MaxEmailLength} characters.");
            }

            return trimmed;
        }

        /// <summary>
        /// The display name, trimmed, once it is one the page can show.
        /// </summary>
        /// <param name="displayName">The display name as given.</param>
        /// <returns>The display name to store.</returns>
        /// <exception cref="ArgumentException">It is empty, too long, or holds a control character.</exception>
        public static string NormalizeDisplayName(string? displayName)
        {
            string trimmed = displayName?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
            {
                throw new ArgumentException("A display name is required.");
            }

            if (trimmed.Length > MaxDisplayNameLength)
            {
                throw new ArgumentException($"A display name is at most {MaxDisplayNameLength} characters.");
            }

            // PostgreSQL's text holds no NUL, and no other control character belongs in a name a person reads.
            if (trimmed.Any(char.IsControl))
            {
                throw new ArgumentException("A display name cannot hold control characters.");
            }

            return trimmed;
        }

        /// <summary>
        /// The roles as a set: each one checked (<see cref="UserRole.Validate"/>), each once, in a fixed order,
        /// so two sets with the same roles compare equal.
        /// </summary>
        /// <param name="roles">The roles as given.</param>
        /// <returns>The roles to store.</returns>
        /// <exception cref="ArgumentException">A role is not one of <see cref="UserRole"/>'s.</exception>
        public static IReadOnlyList<string> NormalizeRoles(IEnumerable<string> roles)
        {
            List<string> normalized = new List<string>();
            foreach (string role in roles)
            {
                UserRole.Validate(role);
                if (!normalized.Contains(role, StringComparer.Ordinal))
                {
                    normalized.Add(role);
                }
            }

            normalized.Sort(StringComparer.Ordinal);
            return normalized;
        }
    }
}
