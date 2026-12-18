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
        /// Gets the account whose password login is <paramref name="email"/>, with its password hash.
        /// </summary>
        /// <param name="email">The email, compared without case.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The account and its password hash, or null.</returns>
        Task<UserCredentials?> GetCredentialsByEmailAsync(string email, IDbSession? session = null);

        /// <summary>
        /// Creates a login for an account.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="provider">The login's provider, such as <see cref="UserLoginRepository.LocalProvider"/>.</param>
        /// <param name="providerUserId">Who the provider knows the account as: for a password login, its email.</param>
        /// <param name="credential">The credential, for a password login its hash.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>A task that completes when the login is created.</returns>
        Task CreateLoginAsync(Guid userId, string provider, string providerUserId, string? credential, IDbSession? session = null);

        /// <summary>
        /// Replaces the credential of an account's login.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="provider">The login's provider.</param>
        /// <param name="newCredential">The new credential.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True when the account has such a login.</returns>
        Task<bool> UpdateCredentialAsync(Guid userId, string provider, string newCredential, IDbSession? session = null);
    }
}
