using EasyReasy.Database;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// Data access for how accounts prove who they are, the <c>user_login</c> table.
    /// </summary>
    public interface IUserLoginRepository : IRepository
    {
        /// <summary>
        /// Gets the account with <paramref name="email"/>, with the password hash of its password login.
        /// </summary>
        /// <param name="email">The account's email, compared without case.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The account and its password hash, or null when there is no such account or it has no password login.</returns>
        Task<UserCredentials?> GetCredentialsByEmailAsync(string email, IDbSession? session = null);

        /// <summary>
        /// Creates an account's password login, which knows the account by its id: the email lives on the account
        /// alone.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="passwordHash">The password's hash.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>A task that completes when the login is created.</returns>
        Task CreatePasswordLoginAsync(Guid userId, string passwordHash, IDbSession? session = null);

        /// <summary>
        /// Replaces the password hash of an account's password login.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="passwordHash">The new password's hash.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True when the account has a password login.</returns>
        Task<bool> UpdatePasswordHashAsync(Guid userId, string passwordHash, IDbSession? session = null);
    }
}
