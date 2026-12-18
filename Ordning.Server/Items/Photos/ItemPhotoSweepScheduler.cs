namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Runs <see cref="IItemPhotoSweep"/> once every <see cref="Interval"/>, each time in a scope of its own.
    /// </summary>
    public sealed class ItemPhotoSweepScheduler : BackgroundService
    {
        /// <summary>
        /// How long the scheduler waits before each sweep, the first one included.
        /// </summary>
        public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<ItemPhotoSweepScheduler> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemPhotoSweepScheduler"/> class.
        /// </summary>
        /// <param name="scopeFactory">Makes the scope each sweep runs in.</param>
        /// <param name="timeProvider">The clock the sweeps are timed by.</param>
        /// <param name="logger">The logger.</param>
        public ItemPhotoSweepScheduler(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<ItemPhotoSweepScheduler> logger)
        {
            _scopeFactory = scopeFactory;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        /// <inheritdoc />
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // The first sweep waits a whole interval too, so starting the server never calls ByteShelf.
            using PeriodicTimer timer = new PeriodicTimer(Interval, _timeProvider);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
                    IItemPhotoSweep sweep = scope.ServiceProvider.GetRequiredService<IItemPhotoSweep>();
                    await sweep.SweepAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // Caught, since a background service that ends in an exception stops the whole server.
                    _logger.LogError(exception, "Sweeping the photo files no item has failed; the next sweep tries again in {Interval}.", Interval);
                }
            }
        }
    }
}
