using EasyReasy.Database;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// Repository for the <c>passkey</c> table: the passkeys each account signs in with.
    /// </summary>
    public interface IPasskeyRepository : IRepository
    {
        /// <summary>
        /// Gets the account's passkeys, oldest first.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The passkeys.</returns>
        Task<IReadOnlyList<StoredPasskey>> GetForUserAsync(Guid userId, IDbSession? session = null);

        /// <summary>
        /// Gets the passkey with <paramref name="credentialId"/>, whichever account it is of.
        /// </summary>
        /// <param name="credentialId">The credential id, canonical base64url.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The passkey, or null when no account has it.</returns>
        Task<StoredPasskey?> GetByCredentialIdAsync(string credentialId, IDbSession? session = null);

        /// <summary>
        /// Adds <paramref name="passkey"/>.
        /// </summary>
        /// <param name="passkey">The passkey.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <exception cref="Exceptions.DuplicatePasskeyException">
        /// A passkey with its credential id is there already, of any account; nothing is added.
        /// </exception>
        Task InsertAsync(StoredPasskey passkey, IDbSession? session = null);

        /// <summary>
        /// Renames the account's passkey <paramref name="passkeyId"/>.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <param name="name">The new name, already checked.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>False when the account has no passkey of that id.</returns>
        Task<bool> RenameAsync(Guid userId, Guid passkeyId, string name, IDbSession? session = null);

        /// <summary>
        /// Removes the account's passkey <paramref name="passkeyId"/>.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>False when the account has no passkey of that id.</returns>
        Task<bool> DeleteAsync(Guid userId, Guid passkeyId, IDbSession? session = null);

        /// <summary>
        /// Removes every passkey of the account.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>How many were removed.</returns>
        Task<int> DeleteAllForUserAsync(Guid userId, IDbSession? session = null);

        /// <summary>
        /// Records that the passkey signed in at <paramref name="at"/> with <paramref name="signCount"/>, a
        /// counter a sign-in that raced this one never moves back.
        /// </summary>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <param name="signCount">The counter the authenticator signed.</param>
        /// <param name="at">When it signed in.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>A task that completes when it is recorded.</returns>
        Task RecordSignInAsync(Guid passkeyId, uint signCount, DateTimeOffset at, IDbSession? session = null);
    }
}
