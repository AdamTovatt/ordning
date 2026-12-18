using EasyReasy.Auth;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Runs <see cref="UserSessionCheck"/> on every refresh: a session that no longer stands is not refreshed,
    /// and one that does gets the roles its account has now on its new tokens. EasyReasy.Auth asks this before
    /// it consumes the refresh token, so a refusal leaves the token as it was.
    /// </summary>
    public sealed class UserSessionRefreshResolver : IRefreshClaimsResolver
    {
        private readonly UserSessionCheck _check;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserSessionRefreshResolver"/> class.
        /// </summary>
        /// <param name="check">The session rule.</param>
        public UserSessionRefreshResolver(UserSessionCheck check)
        {
            _check = check;
        }

        /// <inheritdoc />
        public async Task<RefreshClaimsDecision> ResolveAsync(RefreshClaimsContext context, CancellationToken cancellationToken)
        {
            IReadOnlyList<string>? roles = await _check.RolesForRefreshAsync(context.Subject, context.StoredClaims);

            // The stored claims carry what cannot be read again, such as the passkey the session started with.
            return roles == null ? RefreshClaimsDecision.Deny() : RefreshClaimsDecision.Allow(context.StoredClaims, roles);
        }
    }
}
