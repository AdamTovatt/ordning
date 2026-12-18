using System.Security.Claims;
using Ordning.Server.Auth;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The one rule for whether a session still stands, run on every request with an access token
    /// (<see cref="CurrentUserTokenValidation"/>) and on every refresh (<see cref="UserSessionRefreshResolver"/>),
    /// so both refuse the same sessions. A session stands while its account exists, its refresh-token family has
    /// not been invalidated, and the passkey it was started with, if any, is still the account's. A sign-out, a
    /// password change and a reset end sessions by invalidating their families: the caller's, every other one of
    /// the account's, and all of them. Removing a passkey ends the sessions it started without touching a family.
    /// Each ends at its next request. A standing session gets the roles the account holds now, so a role change
    /// takes effect at the next request too.
    /// </summary>
    public sealed class UserSessionCheck
    {
        private readonly IUserRepository _userRepository;
        private readonly IUserSessionStore _sessionStore;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserSessionCheck"/> class.
        /// </summary>
        /// <param name="userRepository">The accounts, with their roles and passkeys.</param>
        /// <param name="sessionStore">The refresh-token families, which say whether a session has ended.</param>
        public UserSessionCheck(IUserRepository userRepository, IUserSessionStore sessionStore)
        {
            _userRepository = userRepository;
            _sessionStore = sessionStore;
        }

        /// <summary>
        /// The roles the session an access token belongs to has now, or null when it no longer stands. The
        /// token names the session's refresh-token family, which is checked with the rest.
        /// </summary>
        /// <param name="subject">The token's subject, the account's id.</param>
        /// <param name="tokenClaims">The token's claims.</param>
        /// <returns>The account's current roles, or null.</returns>
        public async Task<IReadOnlyList<string>?> RolesForRequestAsync(string? subject, IEnumerable<Claim> tokenClaims)
        {
            if (SessionFamilyClaim.Of(tokenClaims) is not string familyId)
            {
                return null;
            }

            return await CurrentRolesAsync(subject, familyId, tokenClaims);
        }

        /// <summary>
        /// The roles a refresh of the session gives its next tokens, or null when it no longer stands. The
        /// family is not read here: EasyReasy.Auth refuses an invalidated family's refresh token before it asks,
        /// and gives up the new token of one invalidated while it rotates.
        /// </summary>
        /// <param name="subject">The refresh token's subject, the account's id.</param>
        /// <param name="storedClaims">The claims stored with the refresh token.</param>
        /// <returns>The account's current roles, or null.</returns>
        public async Task<IReadOnlyList<string>?> RolesForRefreshAsync(string subject, IEnumerable<Claim> storedClaims)
        {
            return await CurrentRolesAsync(subject, familyId: null, storedClaims);
        }

        // familyId is the family to check, or null to leave it unread. The claims are read first, which takes
        // no query; then the family, then the account.
        private async Task<IReadOnlyList<string>?> CurrentRolesAsync(string? subject, string? familyId, IEnumerable<Claim> claims)
        {
            if (!Guid.TryParse(subject, out Guid userId))
            {
                return null;
            }

            SessionCredential credential = SessionPasskeyClaim.Of(claims);
            if (credential.Kind == SessionCredentialKind.Unreadable)
            {
                return null;
            }

            if (familyId != null && await _sessionStore.FamilyEndedAsync(familyId))
            {
                return null;
            }

            UserSessionState? state = await _userRepository.GetSessionStateAsync(userId, credential.PasskeyId);
            if (state == null || state.SessionPasskeyRemoved)
            {
                return null;
            }

            return state.Roles;
        }
    }
}
