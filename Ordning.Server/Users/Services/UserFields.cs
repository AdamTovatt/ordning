using Ordning.Server.Auth;
using Ordning.Server.Users.Exceptions;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The rules for an account's email, display name and roles, and its passkeys' names, in one place for the
    /// services and for the server's user commands, which check them before asking for a password. Each throws
    /// <see cref="InvalidUserInputException"/> for a value it refuses.
    /// </summary>
    public static class UserFields
    {
        /// <summary>The longest email an account takes: <c>user_account.email</c>'s width.</summary>
        public const int MaxEmailLength = 255;

        /// <summary>The longest display name an account takes: <c>user_account.display_name</c>'s width.</summary>
        public const int MaxDisplayNameLength = 100;

        /// <summary>The longest name a passkey takes: <c>passkey.name</c>'s width.</summary>
        public const int MaxPasskeyNameLength = 100;

        /// <summary>
        /// The email, trimmed, once it is one an account can sign in with.
        /// </summary>
        /// <param name="email">The email as given.</param>
        /// <returns>The email to store.</returns>
        /// <exception cref="InvalidUserInputException">It is empty, has no <c>@</c>, or is too long.</exception>
        public static string NormalizeEmail(string? email)
        {
            string trimmed = email?.Trim() ?? string.Empty;
            if (trimmed.Length == 0 || !trimmed.Contains('@', StringComparison.Ordinal))
            {
                throw new InvalidUserInputException("A valid email address is required.");
            }

            if (trimmed.Length > MaxEmailLength)
            {
                throw new InvalidUserInputException($"An email address is at most {MaxEmailLength} characters.");
            }

            return trimmed;
        }

        /// <summary>
        /// The display name, trimmed, once it is one the page can show.
        /// </summary>
        /// <param name="displayName">The display name as given.</param>
        /// <returns>The display name to store.</returns>
        /// <exception cref="InvalidUserInputException">It is empty, too long, or holds a control character.</exception>
        public static string NormalizeDisplayName(string? displayName)
        {
            return NormalizeName(displayName, "A display name", MaxDisplayNameLength);
        }

        /// <summary>
        /// A passkey's name, trimmed, once it is one the Account page can show.
        /// </summary>
        /// <param name="name">The name as given.</param>
        /// <returns>The name to store.</returns>
        /// <exception cref="InvalidUserInputException">It is empty, too long, or holds a control character.</exception>
        public static string NormalizePasskeyName(string? name)
        {
            return NormalizeName(name, "A passkey's name", MaxPasskeyNameLength);
        }

        private static string NormalizeName(string? name, string what, int maxLength)
        {
            string trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
            {
                throw new InvalidUserInputException($"{what} is required.");
            }

            if (trimmed.Length > maxLength)
            {
                throw new InvalidUserInputException($"{what} is at most {maxLength} characters.");
            }

            // PostgreSQL's text holds no NUL, and no other control character belongs in a name a person reads.
            if (trimmed.Any(char.IsControl))
            {
                throw new InvalidUserInputException($"{what} cannot hold control characters.");
            }

            return trimmed;
        }

        /// <summary>
        /// The roles as a set: each one of <see cref="UserRole.All"/>, each once, in a fixed order, so two sets
        /// with the same roles compare equal.
        /// </summary>
        /// <param name="roles">The roles as given.</param>
        /// <returns>The roles to store.</returns>
        /// <exception cref="InvalidUserInputException">A role is empty or not one of <see cref="UserRole.All"/>.</exception>
        public static IReadOnlyList<string> NormalizeRoles(IEnumerable<string> roles)
        {
            List<string> normalized = new List<string>();
            foreach (string role in roles)
            {
                if (string.IsNullOrWhiteSpace(role))
                {
                    throw new InvalidUserInputException("A role cannot be empty.");
                }

                if (!UserRole.All.Contains(role, StringComparer.Ordinal))
                {
                    throw new InvalidUserInputException($"Invalid role '{role}'. Allowed roles: {string.Join(", ", UserRole.All)}.");
                }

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
