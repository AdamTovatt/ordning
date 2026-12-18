using EasyReasy.Database;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// Data access for accounts, the <c>user_account</c> table.
    /// </summary>
    public interface IUserRepository : IRepository
    {
        /// <summary>
        /// Gets an account by its id.
        /// </summary>
        /// <param name="id">The account's id.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The account, or null.</returns>
        Task<User?> GetByIdAsync(Guid id, IDbSession? session = null);

        /// <summary>
        /// Gets an account by its email, compared without case as the unique index is.
        /// </summary>
        /// <param name="email">The email.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The account, or null.</returns>
        Task<User?> GetByEmailAsync(string email, IDbSession? session = null);

        /// <summary>
        /// Gets every account, by display name.
        /// </summary>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The accounts.</returns>
        Task<IReadOnlyList<User>> GetAllAsync(IDbSession? session = null);

        /// <summary>
        /// Gets how many accounts there are.
        /// </summary>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The number of accounts.</returns>
        Task<int> GetCountAsync(IDbSession? session = null);

        /// <summary>
        /// Creates an account. Its login is the caller's to create in the same transaction.
        /// </summary>
        /// <param name="email">The email, checked already.</param>
        /// <param name="displayName">The display name, checked already.</param>
        /// <param name="roles">The roles, checked already.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The account created.</returns>
        Task<User> CreateAsync(string email, string displayName, IReadOnlyList<string> roles, IDbSession? session = null);

        /// <summary>
        /// Locks every account that holds the admin role until <paramref name="session"/>'s transaction ends, and
        /// answers their ids. A second transaction locking them waits, then reads them as the first left them,
        /// so two role changes cannot each see another admin and both remove theirs.
        /// </summary>
        /// <param name="session">A session with a transaction, which holds the locks.</param>
        /// <returns>The ids of the accounts that are admins.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="session"/> has no transaction.</exception>
        Task<IReadOnlyList<Guid>> LockAdminIdsAsync(IDbSession session);

        /// <summary>
        /// Replaces an account's roles.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="roles">The roles, checked already.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True when the account exists.</returns>
        Task<bool> UpdateRolesAsync(Guid userId, IReadOnlyList<string> roles, IDbSession? session = null);

        /// <summary>
        /// Ends every session of an account started before <paramref name="endedAt"/> (<c>sessions_ended_at</c>).
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="endedAt">When the sessions end.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True when the account exists.</returns>
        Task<bool> EndSessionsAsync(Guid userId, DateTimeOffset endedAt, IDbSession? session = null);

        /// <summary>
        /// Gets what decides whether a session of the account still stands, in one query.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The account's session state, or null when there is no such account.</returns>
        Task<UserSessionState?> GetSessionStateAsync(Guid userId, IDbSession? session = null);
    }
}
