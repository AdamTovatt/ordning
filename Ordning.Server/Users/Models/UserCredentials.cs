namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// An account joined with its password hash, from its <c>local</c> login, used only to check a password.
    /// </summary>
    public class UserCredentials
    {
        /// <summary>Gets the account the password signs in to.</summary>
        public required User User { get; init; }

        /// <summary>Gets the account's password hash.</summary>
        public required string PasswordHash { get; init; }
    }
}
