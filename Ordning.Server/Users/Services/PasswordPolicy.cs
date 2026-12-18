using System.Text;
using Ordning.Server.Users.Exceptions;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The single definition of an acceptable password, for every path that sets one: an account made from
    /// the Account page or with <c>--create-user</c>, the signed-in user's own change, and
    /// <c>--reset-password</c>. The client mirrors it in <c>lib/passwordValidation.ts</c>.
    /// </summary>
    public static class PasswordPolicy
    {
        /// <summary>The fewest characters a password may have.</summary>
        public const int MinimumLength = 8;

        /// <summary>
        /// The most a password may take in UTF-8: the most EasyReasy.Auth's password hasher hashes, which throws
        /// past it, so a longer one is refused here as any other unacceptable password is.
        /// </summary>
        public const int MaximumBytes = 1024;

        /// <summary>
        /// Throws when <paramref name="password"/> is not acceptable.
        /// </summary>
        /// <param name="password">The password to check.</param>
        /// <exception cref="InvalidUserInputException">The password is too short or too long.</exception>
        public static void Validate(string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < MinimumLength)
            {
                throw new InvalidUserInputException($"A password must be at least {MinimumLength} characters long.");
            }

            if (!FitsTheHasher(password))
            {
                throw new InvalidUserInputException($"A password must be at most {MaximumBytes} bytes long in UTF-8.");
            }
        }

        /// <summary>
        /// Whether the hasher takes <paramref name="password"/>: no more than <see cref="MaximumBytes"/> in UTF-8.
        /// </summary>
        /// <param name="password">The password to check.</param>
        /// <returns>True when it fits.</returns>
        public static bool FitsTheHasher(string password)
        {
            return Encoding.UTF8.GetByteCount(password) <= MaximumBytes;
        }
    }
}
