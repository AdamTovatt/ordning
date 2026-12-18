using System.Security.Claims;
using EasyReasy.Auth;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Where every session of an account starts, whichever way it signed in, and what a session carries: its
    /// subject (the account's id), the account's roles, its refresh-token family, and, for one a passkey started,
    /// that passkey. Every request checks the last two against the database (<see cref="UserSessionCheck"/>).
    /// EasyReasy.Auth starts it as a refresh issues the next token: a new refresh-token family and its first
    /// access token.
    /// </summary>
    public sealed class UserSessions
    {
        /// <summary>
        /// The claim naming, by its id, the passkey a session was started with. It rides on every access token
        /// and every refresh of the session unchanged; a session started with the password has none.
        /// </summary>
        public const string PasskeyClaimType = "passkey_id";

        private readonly IRefreshTokenService _refreshTokens;
        private readonly IJwtTokenService _jwtTokens;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserSessions"/> class.
        /// </summary>
        /// <param name="refreshTokens">EasyReasy.Auth's refresh-token service, which starts the session.</param>
        /// <param name="jwtTokens">EasyReasy.Auth's token service, which signs its first access token.</param>
        public UserSessions(IRefreshTokenService refreshTokens, IJwtTokenService jwtTokens)
        {
            _refreshTokens = refreshTokens;
            _jwtTokens = jwtTokens;
        }

        /// <summary>
        /// Starts a session for <paramref name="user"/>, who has just proved who they are, and answers its
        /// tokens as the login answers them.
        /// </summary>
        /// <param name="user">The account signing in.</param>
        /// <param name="passkeyId">The passkey they signed in with; null for their password.</param>
        /// <returns>The session's first access token, its expiry and its refresh token.</returns>
        public async Task<AuthResponse> StartAsync(User user, Guid? passkeyId)
        {
            List<Claim> claims = new List<Claim>();
            if (passkeyId is Guid passkey)
            {
                claims.Add(new Claim(PasskeyClaimType, passkey.ToString()));
            }

            SessionStartResult started = await _refreshTokens.StartSessionAsync(
                _jwtTokens,
                SubjectOf(user.Id),
                EasyReasyAuthTypes.User,
                claims,
                user.Roles);

            return started.AuthResponse;
        }

        /// <summary>
        /// The subject every session of <paramref name="userId"/> is issued for.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <returns>The subject.</returns>
        public static string SubjectOf(Guid userId)
        {
            return userId.ToString();
        }

        /// <summary>
        /// What the session that carries <paramref name="claims"/> was started with.
        /// </summary>
        /// <param name="claims">The claims of an access token, or those stored with a refresh token.</param>
        /// <returns>The password, a passkey by its id, or an unreadable passkey claim.</returns>
        public static SessionCredential CredentialOf(IEnumerable<Claim> claims)
        {
            Claim? claim = claims.FirstOrDefault(claim => claim.Type == PasskeyClaimType);
            if (claim == null)
            {
                return SessionCredential.Password;
            }

            return Guid.TryParse(claim.Value, out Guid passkeyId) ? SessionCredential.Passkey(passkeyId) : SessionCredential.Unreadable;
        }
    }
}
