using EasyReasy.Auth;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The passkey ceremonies: a signed-in account adds a passkey, and anyone signs in with one, naming no
    /// account. Each is EasyReasy.Auth's WebAuthn with discoverable credentials, the user verified every time.
    /// </summary>
    public interface IPasskeyCeremonyService
    {
        /// <summary>
        /// Opens a ceremony that adds a passkey to the account, once its password is checked.
        /// </summary>
        /// <param name="userId">The signed-in account's id.</param>
        /// <param name="currentPassword">The account's password.</param>
        /// <returns>The ceremony.</returns>
        /// <exception cref="Auth.AuthenticatedUserException">The account no longer exists.</exception>
        /// <exception cref="Exceptions.WrongCurrentPasswordException">The password is not the account's.</exception>
        Task<PasskeyRegistrationCeremony> BeginAddingAsync(Guid userId, string currentPassword);

        /// <summary>
        /// Adds the passkey the browser made in the account's ceremony <paramref name="ceremonyId"/>.
        /// </summary>
        /// <param name="userId">The signed-in account's id.</param>
        /// <param name="ceremonyId">The ceremony's id.</param>
        /// <param name="credential">The browser's answer.</param>
        /// <param name="name">What to call the passkey.</param>
        /// <returns>The passkey as the account lists it.</returns>
        /// <exception cref="Exceptions.InvalidUserInputException">
        /// The name is refused, the ceremony is not the account's open one, or the answer does not verify.
        /// </exception>
        /// <exception cref="Exceptions.DuplicatePasskeyException">The passkey is added already.</exception>
        Task<Passkey> AddAsync(Guid userId, string ceremonyId, WebAuthnRegistrationResponse credential, string name);

        /// <summary>
        /// Opens a ceremony that signs in with a passkey, bound to no account.
        /// </summary>
        /// <returns>The ceremony.</returns>
        PasskeySignInCeremony BeginSignIn();

        /// <summary>
        /// Starts a session for the passkey's owner, if its answer to ceremony <paramref name="ceremonyId"/> verifies.
        /// </summary>
        /// <param name="ceremonyId">The ceremony's id.</param>
        /// <param name="credential">The browser's answer.</param>
        /// <returns>The session's tokens, as the login answers them.</returns>
        /// <exception cref="Exceptions.PasskeySignInRefusedException">It did not sign anyone in.</exception>
        Task<AuthResponse> SignInAsync(string ceremonyId, WebAuthnAuthenticationResponse credential);
    }
}
