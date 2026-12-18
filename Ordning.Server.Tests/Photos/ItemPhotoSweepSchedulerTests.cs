using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Ordning.Server.Items.Photos;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for ItemPhotoSweepScheduler, which runs the photo sweep on a timer, over a fake clock.
    /// </summary>
    public sealed class ItemPhotoSweepSchedulerTests : IAsyncLifetime
    {
        private static readonly TimeSpan WaitForSweep = TimeSpan.FromSeconds(5);

        private readonly TimerWatchingTimeProvider _time = new TimerWatchingTimeProvider();
        private readonly FakeLogger<ItemPhotoSweepScheduler> _logger = new FakeLogger<ItemPhotoSweepScheduler>();
        private readonly SemaphoreSlim _swept = new SemaphoreSlim(0);
        private readonly ServiceProvider _provider;
        private readonly ItemPhotoSweepScheduler _scheduler;

        private Mock<IItemPhotoSweep> MockSweep { get; } = new Mock<IItemPhotoSweep>(MockBehavior.Strict);

        public ItemPhotoSweepSchedulerTests()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddScoped(_ => MockSweep.Object);
            _provider = services.BuildServiceProvider();
            _scheduler = new ItemPhotoSweepScheduler(_provider.GetRequiredService<IServiceScopeFactory>(), _time, _logger);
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
            SweepsWith(() => Task.CompletedTask);
            await StartAsync();

            // Act
            _time.Advance(ItemPhotoSweepScheduler.Interval - TimeSpan.FromSeconds(1));

            // Assert: starting the server never calls ByteShelf.
            Assert.False(await _swept.WaitAsync(TimeSpan.FromMilliseconds(200)), "A sweep ran before a whole interval.");
            MockSweep.Verify(s => s.SweepAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task StartAsync_AfterEachInterval_Sweeps()
        {
            // Arrange
            SweepsWith(() => Task.CompletedTask);
            await StartAsync();

            // Act & Assert
            _time.Advance(ItemPhotoSweepScheduler.Interval);
            Assert.True(await _swept.WaitAsync(WaitForSweep), "No sweep after the first interval.");
            _time.Advance(ItemPhotoSweepScheduler.Interval);
            Assert.True(await _swept.WaitAsync(WaitForSweep), "No sweep after the second interval.");
        }

        [Fact]
        public async Task StartAsync_WhenASweepFails_LogsItAndKeepsSweeping()
        {
            // Arrange
            int sweeps = 0;
            SweepsWith(() => ++sweeps == 1 ? throw new InvalidOperationException("The sweep failed.") : Task.CompletedTask);
            await StartAsync();

            // Act
            _time.Advance(ItemPhotoSweepScheduler.Interval);
            Assert.True(await _swept.WaitAsync(WaitForSweep), "No sweep after the first interval.");
            _time.Advance(ItemPhotoSweepScheduler.Interval);

            // Assert
            Assert.True(await _swept.WaitAsync(WaitForSweep), "No sweep after the one that failed.");
            Assert.False(_scheduler.ExecuteTask!.IsCompleted);
            FakeLogRecord logged = Assert.Single(_logger.Collector.GetSnapshot());
            Assert.Equal(LogLevel.Error, logged.Level);
            Assert.Equal("The sweep failed.", logged.Exception?.Message);
        }

        [Fact]
        public async Task StopAsync_WhileWaitingForTheNextSweep_StopsWithoutFailing()
        {
            // Arrange
            await StartAsync();

            // Act
            await _scheduler.StopAsync(CancellationToken.None);

            // Assert
            Assert.True(_scheduler.ExecuteTask!.IsCompleted);
            Assert.False(_scheduler.ExecuteTask.IsFaulted);
        }

        [Fact]
        public async Task StopAsync_DuringASweep_StopsWithoutLoggingAFailure()
        {
            // Arrange: a sweep that runs until it is cancelled, as one waiting on ByteShelf does.
            TaskCompletionSource sweeping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            MockSweep
                .Setup(s => s.SweepAsync(It.IsAny<CancellationToken>()))
                .Returns(async (CancellationToken cancellationToken) =>
                {
                    sweeping.TrySetResult();
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                });
            await StartAsync();
            _time.Advance(ItemPhotoSweepScheduler.Interval);
            await sweeping.Task.WaitAsync(WaitForSweep);

            // Act
            await _scheduler.StopAsync(CancellationToken.None);

            // Assert
            Assert.True(_scheduler.ExecuteTask!.IsCompleted);
            Assert.False(_scheduler.ExecuteTask.IsFaulted);
            Assert.Empty(_logger.Collector.GetSnapshot());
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

        private void SweepsWith(Func<Task> sweep)
        {
            MockSweep
                .Setup(s => s.SweepAsync(It.IsAny<CancellationToken>()))
                .Returns(() =>
                {
                    try
                    {
                        return sweep();
                    }
                    finally
                    {
                        _swept.Release();
                    }
                });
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
