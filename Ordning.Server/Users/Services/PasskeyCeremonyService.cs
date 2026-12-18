using EasyReasy.Auth;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Implementation of <see cref="IPasskeyCeremonyService"/>. Adding and signing in stay one service, not one
    /// per controller: they share the passkeys, the challenges and the WebAuthn wiring, and the controllers are
    /// split only by who may call them.
    /// </summary>
    public class PasskeyCeremonyService : IPasskeyCeremonyService
    {
        // The browser gives up when the server would: a ceremony is open as long as the options say.
        private static readonly int TimeoutMilliseconds = (int)PasskeyChallenges.Lifetime.TotalMilliseconds;

        private readonly IPasskeyRepository _passkeys;
        private readonly IUserService _users;
        private readonly PasskeyChallenges _challenges;
        private readonly WebAuthnOptionsGenerator _options;
        private readonly WebAuthnVerifier _verifier;
        private readonly UserSessions _sessions;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<PasskeyCeremonyService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeyCeremonyService"/> class.
        /// </summary>
        /// <param name="passkeys">The passkeys.</param>
        /// <param name="users">The accounts, whose password adding a passkey checks.</param>
        /// <param name="challenges">The challenges of the ceremonies under way.</param>
        /// <param name="options">Makes each ceremony's options, for the relying party.</param>
        /// <param name="verifier">Checks the browser's answers, for the relying party.</param>
        /// <param name="sessions">Starts the session a sign-in makes.</param>
        /// <param name="timeProvider">The clock a passkey's times are read from.</param>
        /// <param name="logger">Logs why a ceremony was refused.</param>
        public PasskeyCeremonyService(
            IPasskeyRepository passkeys,
            IUserService users,
            PasskeyChallenges challenges,
            WebAuthnOptionsGenerator options,
            WebAuthnVerifier verifier,
            UserSessions sessions,
            TimeProvider timeProvider,
            ILogger<PasskeyCeremonyService> logger)
        {
            _passkeys = passkeys;
            _users = users;
            _challenges = challenges;
            _options = options;
            _verifier = verifier;
            _sessions = sessions;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<PasskeyRegistrationCeremony> BeginAddingAsync(Guid userId, string currentPassword)
        {
            User user = await _users.CheckCurrentPasswordAsync(userId, currentPassword);

            // The account's passkeys are excluded, so an authenticator holding one says so instead of making a second.
            IReadOnlyList<StoredPasskey> existing = await _passkeys.GetForUserAsync(userId);
            PublicKeyCredentialCreationOptions options = _options.CreateDiscoverableRegistrationOptions(
                new PublicKeyCredentialUserEntity(PasskeyUserHandle.Of(userId), user.Email, user.DisplayName),
                existing.Select(passkey => new WebAuthnCredentialReference(passkey.CredentialId, passkey.Transports)),
                timeoutMilliseconds: TimeoutMilliseconds);

            return new PasskeyRegistrationCeremony
            {
                CeremonyId = _challenges.Open(options.Challenge, userId),
                Options = options,
            };
        }

        /// <inheritdoc />
        public async Task<Passkey> AddAsync(Guid userId, string ceremonyId, WebAuthnRegistrationResponse credential, string name)
        {
            // Checked before the ceremony is spent, so a name sent wrong can be sent again with the same answer.
            string normalizedName = UserFields.NormalizePasskeyName(name);

            string challenge = _challenges.ChallengeOf(ceremonyId, userId) ?? throw CeremonyOver();

            WebAuthnRegistrationResult result = _verifier.VerifyDiscoverableRegistration(credential, challenge);
            if (!result.Success || result.Credential == null)
            {
                _logger.LogWarning("A passkey was not added: {Reason} ({Detail})", result.FailureReason, result.FailureMessage);
                throw new InvalidUserInputException("The passkey could not be added: the browser's answer did not verify.");
            }

            if (!_challenges.TrySpend(ceremonyId))
            {
                throw CeremonyOver();
            }

            WebAuthnRegisteredCredential registered = result.Credential;
            StoredPasskey passkey = new StoredPasskey
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                CredentialId = registered.CredentialId,
                PublicKey = registered.PublicKey,
                SignCount = registered.SignCount,

                // As the browser sent them, names a site need not know included (WebAuthn), so none is filtered
                // out. Bounded already: EasyReasy.Auth refuses an answer reporting more than 16 of them or one
                // longer than 32 characters as it reads the answer, and takes back exactly what it let through.
                Transports = registered.Transports,
                Name = normalizedName,
                CreatedAt = _timeProvider.GetUtcNow(),
            };

            if (!await _passkeys.InsertAsync(passkey))
            {
                throw new DuplicatePasskeyException();
            }

            return passkey.ToPasskey();
        }

        /// <inheritdoc />
        public PasskeySignInCeremony BeginSignIn()
        {
            PublicKeyCredentialRequestOptions options = _options.CreateDiscoverableAuthenticationOptions(TimeoutMilliseconds);
            return new PasskeySignInCeremony
            {
                CeremonyId = _challenges.Open(options.Challenge, userId: null),
                Options = options,
            };
        }

        /// <inheritdoc />
        public async Task<AuthResponse> SignInAsync(string ceremonyId, WebAuthnAuthenticationResponse credential)
        {
            string? challenge = _challenges.ChallengeOf(ceremonyId, userId: null);
            if (challenge == null)
            {
                _logger.LogInformation("A passkey sign-in was refused: its ceremony was not open.");
                throw new PasskeySignInRefusedException();
            }

            // Whoever's it is: a sign-in names no account, and the handle the passkey answers with is checked
            // against its owner's, never taken from the request.
            StoredPasskey? passkey = await _passkeys.GetByCredentialIdAsync(credential.Id);
            if (passkey == null)
            {
                _logger.LogInformation("A passkey sign-in was refused: the passkey is no account's.");
                throw new PasskeySignInRefusedException();
            }

            WebAuthnAuthenticationResult result = _verifier.VerifyDiscoverableAuthentication(
                credential,
                challenge,
                new WebAuthnStoredCredential(passkey.CredentialId, passkey.PublicKey, passkey.SignCount),
                PasskeyUserHandle.Of(passkey.UserId));
            if (!result.Success)
            {
                _logger.LogWarning("A passkey sign-in was refused: {Reason} ({Detail})", result.FailureReason, result.FailureMessage);
                throw new PasskeySignInRefusedException();
            }

            if (!_challenges.TrySpend(ceremonyId))
            {
                _logger.LogWarning("A passkey sign-in was refused: its ceremony was answered already.");
                throw new PasskeySignInRefusedException();
            }

            // Read now, for the roles the session starts with; the passkey goes with its account (ON DELETE CASCADE).
            User? user = await _users.GetUserByIdAsync(passkey.UserId);
            if (user == null)
            {
                _logger.LogInformation("A passkey sign-in was refused: its account was removed meanwhile.");
                throw new PasskeySignInRefusedException();
            }

            await _passkeys.RecordSignInAsync(passkey.Id, result.SignCount, _timeProvider.GetUtcNow());
            return await _sessions.StartAsync(user, passkey.Id);
        }

        private static InvalidUserInputException CeremonyOver()
        {
            return new InvalidUserInputException("The passkey's ceremony is over. Add the passkey again.");
        }
    }
}
