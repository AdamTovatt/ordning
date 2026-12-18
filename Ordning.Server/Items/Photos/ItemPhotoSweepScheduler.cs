using EasyReasy.Auth;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Runs <see cref="IItemPhotoSweep"/> every <see cref="SweepInterval"/>, the first one interval after the host starts,
    /// so starting the server never calls ByteShelf. A failed sweep is logged and its files wait for the next one.
    /// </summary>
    // The base is EasyReasy.Auth's, made for sweeping expired auth rows: it logs a failed photo sweep as "The sweep of expired rows failed".
    public sealed class ItemPhotoSweepScheduler : StoreSweep
    {
        /// <summary>How often it sweeps, and how long after the host starts it first does.</summary>
        public static readonly TimeSpan SweepInterval = TimeSpan.FromHours(1);

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemPhotoSweepScheduler"/> class.
        /// </summary>
        /// <param name="scopeFactory">Creates the scope each sweep runs in.</param>
        /// <param name="timeProvider">The clock the sweeps are timed by and the files' age is measured by.</param>
        /// <param name="logger">Where a failed sweep is logged.</param>
        public ItemPhotoSweepScheduler(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<ItemPhotoSweepScheduler> logger)
            : base(scopeFactory, SweepInterval, timeProvider, logger)
        {
        }

        /// <inheritdoc />
        protected override Task SweepAsync(IServiceProvider services, DateTime now, CancellationToken cancellationToken)
        {
            return services.GetRequiredService<IItemPhotoSweep>().SweepAsync(new DateTimeOffset(now, TimeSpan.Zero), cancellationToken);
        }
    }
}
