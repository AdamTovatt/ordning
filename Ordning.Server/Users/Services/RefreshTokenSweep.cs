using EasyReasy.Auth;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Deletes the refresh tokens that have expired every <see cref="SweepInterval"/>, the first one interval
    /// after the host starts, so the <c>refresh_token</c> table does not grow without bound. A failed sweep is
    /// logged and the rows wait for the next one; an expired token is refused whether or not it has been swept.
    /// </summary>
    public sealed class RefreshTokenSweep : StoreSweep
    {
        /// <summary>How often it sweeps, and how long after the host starts it first does.</summary>
        public static readonly TimeSpan SweepInterval = TimeSpan.FromHours(1);

        /// <summary>
        /// Initializes a new instance of the <see cref="RefreshTokenSweep"/> class.
        /// </summary>
        /// <param name="scopeFactory">Creates the scope each sweep runs in.</param>
        /// <param name="timeProvider">The clock the tokens' expiry is compared with.</param>
        /// <param name="logger">Where a failed sweep is logged.</param>
        public RefreshTokenSweep(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<RefreshTokenSweep> logger)
            : base(scopeFactory, SweepInterval, timeProvider, logger)
        {
        }

        /// <inheritdoc />
        protected override Task SweepAsync(IServiceProvider services, DateTime now, CancellationToken cancellationToken)
        {
            return services.GetRequiredService<IUserSessionStore>().DeleteExpiredTokensAsync(now);
        }
    }
}
