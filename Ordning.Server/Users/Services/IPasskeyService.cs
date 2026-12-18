using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The passkeys an account holds: listing, renaming and removing them, for the signed-in account and for the
    /// server's user commands alike. Making one and signing in with one are ceremonies
    /// (<see cref="IPasskeyCeremonyService"/>), which need the relying party the commands have no origin for.
    /// </summary>
    public interface IPasskeyService
    {
        /// <summary>
        /// Gets the account's passkeys, oldest first.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <returns>The passkeys.</returns>
        Task<IReadOnlyList<Passkey>> ListAsync(Guid userId);

        /// <summary>
        /// Renames one of the account's passkeys.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <param name="name">The new name.</param>
        /// <returns>A task that completes when it is renamed.</returns>
        /// <exception cref="Exceptions.InvalidUserInputException">The name is refused (<see cref="UserFields.NormalizePasskeyName"/>).</exception>
        /// <exception cref="Exceptions.PasskeyNotFoundException">The account has no passkey of that id.</exception>
        Task RenameAsync(Guid userId, Guid passkeyId, string name);

        /// <summary>
        /// Removes one of the account's passkeys. It signs in no more, and every session it started ends at once.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <returns>A task that completes when it is removed.</returns>
        /// <exception cref="Exceptions.PasskeyNotFoundException">The account has no passkey of that id.</exception>
        Task RemoveAsync(Guid userId, Guid passkeyId);

        /// <summary>
        /// Removes every passkey of the account, ending every session one started.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <returns>How many were removed.</returns>
        Task<int> RemoveAllAsync(Guid userId);
    }
}
