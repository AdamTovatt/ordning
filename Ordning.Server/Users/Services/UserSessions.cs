using System.Security.Claims;
using EasyReasy.Auth;
using Ordning.Server.Auth;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Where every session of an account starts, whichever way it signed in, and what a session carries: its
    /// subject (the account's id), the account's roles, its refresh-token family, and, for one a passkey started,
    /// that passkey (<see cref="SessionPasskeyClaim"/>). Every request checks the last two against the database
    /// (<see cref="UserSessionCheck"/>). EasyReasy.Auth starts it as a refresh issues the next token: a new
    /// refresh-token family and its first access token.
    /// </summary>
    public sealed class UserSessions
    {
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
                claims.Add(SessionPasskeyClaim.For(passkey));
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
    }
}
