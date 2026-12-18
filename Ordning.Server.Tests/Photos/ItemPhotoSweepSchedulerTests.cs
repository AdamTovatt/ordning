using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Ordning.Server.Items.Photos;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for ItemPhotoSweepScheduler, over a fake clock: when it runs the photo sweep, and with what time. How a
    /// sweep that fails or is stopped ends is EasyReasy.Auth's StoreSweep's, which it is built on.
    /// </summary>
    public sealed class ItemPhotoSweepSchedulerTests : IAsyncLifetime
    {
        private static readonly TimeSpan WaitForSweep = TimeSpan.FromSeconds(5);

        private readonly TimerWatchingTimeProvider _time = new TimerWatchingTimeProvider();
        private readonly SemaphoreSlim _swept = new SemaphoreSlim(0);
        private readonly List<DateTimeOffset> _sweptAt = new List<DateTimeOffset>();
        private readonly ServiceProvider _provider;
        private readonly ItemPhotoSweepScheduler _scheduler;

        public ItemPhotoSweepSchedulerTests()
        {
            Mock<IItemPhotoSweep> sweep = new Mock<IItemPhotoSweep>(MockBehavior.Strict);
            sweep
                .Setup(s => s.SweepAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Callback((DateTimeOffset now, CancellationToken _) =>
                {
                    lock (_sweptAt)
                    {
                        _sweptAt.Add(now);
                    }

                    _swept.Release();
                })
                .Returns(Task.CompletedTask);

            ServiceCollection services = new ServiceCollection();
            services.AddScoped(_ => sweep.Object);
            _provider = services.BuildServiceProvider();
            _scheduler = new ItemPhotoSweepScheduler(_provider.GetRequiredService<IServiceScopeFactory>(), _time, NullLogger<ItemPhotoSweepScheduler>.Instance);
        }

        public Task InitializeAsync()
        {
            return Task.CompletedTask;
        }

        public async Task DisposeAsync()
        {
            await _scheduler.StopAsync(CancellationToken.None);
            _scheduler.Dispose();
            await _provider.DisposeAsync();
            _swept.Dispose();
        }

        [Fact]
        public async Task StartAsync_BeforeAWholeInterval_DoesNotSweep()
        {
            // Arrange
            await StartAsync();

            // Act
            _time.Advance(ItemPhotoSweepScheduler.SweepInterval - TimeSpan.FromSeconds(1));

            // Assert: starting the server never calls ByteShelf.
            Assert.False(await _swept.WaitAsync(TimeSpan.FromMilliseconds(200)), "A sweep ran before a whole interval.");
        }

        [Fact]
        public async Task StartAsync_AfterEachInterval_SweepsAtTheClocksTime()
        {
            // Arrange
            await StartAsync();

            // Act & Assert
            _time.Advance(ItemPhotoSweepScheduler.SweepInterval);
            Assert.True(await _swept.WaitAsync(WaitForSweep), "No sweep after the first interval.");
            DateTimeOffset firstSweep = _time.GetUtcNow();
            _time.Advance(ItemPhotoSweepScheduler.SweepInterval);
            Assert.True(await _swept.WaitAsync(WaitForSweep), "No sweep after the second interval.");

            lock (_sweptAt)
            {
                Assert.Equal(new[] { firstSweep, firstSweep + ItemPhotoSweepScheduler.SweepInterval }, _sweptAt);
            }
        }

        /// <summary>
        /// Starts the scheduler and waits until its timer exists. The scheduler starts on a thread of its own, so the clock
        /// is only moved on once the timer can see it move.
        /// </summary>
        private async Task StartAsync()
        {
            await _scheduler.StartAsync(CancellationToken.None);
            await _time.TimerCreated.Task.WaitAsync(WaitForSweep);
        }

        /// <summary>
        /// A fake clock that tells when a timer is first made on it.
        /// </summary>
        private sealed class TimerWatchingTimeProvider : FakeTimeProvider
        {
            public TimerWatchingTimeProvider()
                : base(new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.Zero))
            {
            }

            public TaskCompletionSource TimerCreated { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                TimerCreated.TrySetResult();
                return timer;
            }
        }
    }
}
