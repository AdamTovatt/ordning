using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// A <c>user_account</c> row with the password hash of its <c>local</c> login, as Dapper reads it.
    /// </summary>
    public class UserCredentialsDbModel : UserDbModel
    {
        /// <summary>Gets the password hash.</summary>
        public required string PasswordHash { get; init; }

        /// <summary>
        /// The account and password hash the row holds.
        /// </summary>
        /// <returns>The credentials.</returns>
        public UserCredentials ToCredentials()
        {
            return new UserCredentials
            {
                User = ToUser(),
                PasswordHash = PasswordHash,
            };
        }
    }
}
