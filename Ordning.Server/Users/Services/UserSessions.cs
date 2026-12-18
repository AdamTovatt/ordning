using System.Globalization;
using System.Security.Claims;
using EasyReasy.Auth;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Where every session of an account starts, whichever way it signed in, and what a session carries: its
    /// subject (the account's id), the account's roles, and when it started, which every request and refresh
    /// checks against the account's <c>sessions_ended_at</c> (<see cref="UserSessionCheck"/>). EasyReasy.Auth
    /// starts it as a refresh issues the next token: a new refresh-token family and its first access token.
    /// </summary>
    public sealed class UserSessions
    {
        /// <summary>
        /// The claim holding when the session started, in whole Unix seconds. It rides on every access token
        /// and every refresh of the session unchanged.
        /// </summary>
        public const string StartedAtClaimType = "session_started_at";

        private readonly IRefreshTokenService _refreshTokens;
        private readonly IJwtTokenService _jwtTokens;
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserSessions"/> class.
        /// </summary>
        /// <param name="refreshTokens">EasyReasy.Auth's refresh-token service, which starts the session.</param>
        /// <param name="jwtTokens">EasyReasy.Auth's token service, which signs its first access token.</param>
        /// <param name="timeProvider">The clock the session's start is read from.</param>
        public UserSessions(IRefreshTokenService refreshTokens, IJwtTokenService jwtTokens, TimeProvider timeProvider)
        {
            _refreshTokens = refreshTokens;
            _jwtTokens = jwtTokens;
            _timeProvider = timeProvider;
        }

        /// <summary>
        /// Starts a session for <paramref name="user"/>, who has just proved who they are, and answers its
        /// tokens as the login answers them.
        /// </summary>
        /// <param name="user">The account signing in.</param>
        /// <returns>The session's first access token, its expiry and its refresh token.</returns>
        public async Task<AuthResponse> StartAsync(User user)
        {
            long startedAt = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
            Claim[] claims = { new Claim(StartedAtClaimType, startedAt.ToString(CultureInfo.InvariantCulture)) };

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
        /// When the session that carries <paramref name="claims"/> started, in whole Unix seconds; null when they
        /// do not say, which no session this server started lacks.
        /// </summary>
        /// <param name="claims">The claims of an access token, or those stored with a refresh token.</param>
        /// <returns>The session's start, or null.</returns>
        public static long? StartedAtOf(IEnumerable<Claim> claims)
        {
            Claim? claim = claims.FirstOrDefault(claim => claim.Type == StartedAtClaimType);
            return claim != null && long.TryParse(claim.Value, NumberStyles.None, CultureInfo.InvariantCulture, out long startedAt)
                ? startedAt
                : null;
        }
    }
}
