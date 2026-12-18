using System.Security.Claims;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The one rule for whether a session still stands, run on every request with an access token
    /// (<see cref="CurrentUserTokenValidation"/>) and on every refresh (<see cref="UserSessionRefreshResolver"/>),
    /// so both refuse the same sessions. A session stands while its account exists and it started after the
    /// account's <c>sessions_ended_at</c>, which a password reset sets. A standing session gets the roles the
    /// account holds now, so a role change takes effect at the next request.
    /// </summary>
    public sealed class UserSessionCheck
    {
        private readonly IUserRepository _userRepository;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserSessionCheck"/> class.
        /// </summary>
        /// <param name="userRepository">The accounts.</param>
        public UserSessionCheck(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        /// <summary>
        /// The roles the session of <paramref name="subject"/> that carries <paramref name="claims"/> has now, or
        /// null when it no longer stands.
        /// </summary>
        /// <param name="subject">The session's subject, the account's id.</param>
        /// <param name="claims">The session's claims, from its access token or its stored refresh token.</param>
        /// <returns>The account's current roles, or null.</returns>
        public async Task<IReadOnlyList<string>?> CurrentRolesAsync(string? subject, IEnumerable<Claim> claims)
        {
            if (!Guid.TryParse(subject, out Guid userId) || UserSessions.StartedAtOf(claims) is not long startedAt)
            {
                return null;
            }

            UserSessionState? state = await _userRepository.GetSessionStateAsync(userId);
            if (state == null)
            {
                return null;
            }

            // Whole seconds, as the start is kept: a session started in the same second as a reset, before or
            // after it, is refused too, since the ones before it must all go.
            if (state.SessionsEndedAt is DateTimeOffset endedAt && startedAt <= endedAt.ToUnixTimeSeconds())
            {
                return null;
            }

            return state.Roles;
        }
    }
}
