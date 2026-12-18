using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Implementation of <see cref="IPasskeyService"/> over the <c>passkey</c> table.
    /// </summary>
    public class PasskeyService : IPasskeyService
    {
        private readonly IPasskeyRepository _passkeys;

        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeyService"/> class.
        /// </summary>
        /// <param name="passkeys">The passkeys.</param>
        public PasskeyService(IPasskeyRepository passkeys)
        {
            _passkeys = passkeys;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<Passkey>> ListAsync(Guid userId)
        {
            IReadOnlyList<StoredPasskey> stored = await _passkeys.GetForUserAsync(userId);
            return stored.Select(passkey => passkey.ToPasskey()).ToList();
        }

        /// <inheritdoc />
        public async Task RenameAsync(Guid userId, Guid passkeyId, string name)
        {
            string normalizedName = UserFields.NormalizePasskeyName(name);
            if (!await _passkeys.RenameAsync(userId, passkeyId, normalizedName))
            {
                throw new PasskeyNotFoundException();
            }
        }

        /// <inheritdoc />
        public async Task RemoveAsync(Guid userId, Guid passkeyId)
        {
            if (!await _passkeys.DeleteAsync(userId, passkeyId))
            {
                throw new PasskeyNotFoundException();
            }
        }

        /// <inheritdoc />
        public async Task<int> RemoveAllAsync(Guid userId)
        {
            return await _passkeys.DeleteAllForUserAsync(userId);
        }
    }
}
