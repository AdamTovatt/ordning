using Dapper;
using EasyReasy.Database;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Waits, in a test of two transactions at once, until the second has come to wait on the first: the moment
    /// the test then lets the first commit or roll back.
    /// </summary>
    public static class LockWaits
    {
        private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Waits until <paramref name="waiters"/> other transactions are blocked on <paramref name="holder"/>'s,
        /// directly or behind one another: of two that want a row it has locked, the first waits on it and the
        /// second on the first.
        /// </summary>
        /// <param name="holder">A session whose transaction holds what the others want.</param>
        /// <param name="sessionFactory">Opens the session that watches them.</param>
        /// <param name="waiters">How many to wait for.</param>
        /// <returns>A task that completes once that many wait.</returns>
        public static async Task UntilWaitingOnAsync(IDbSession holder, IDbSessionFactory sessionFactory, int waiters = 1)
        {
            int holderPid = await holder.Connection.QuerySingleAsync<int>("SELECT pg_backend_pid()", transaction: holder.Transaction);

            DateTime giveUpAt = DateTime.UtcNow + GiveUpAfter;
            await using (IDbSession watcher = await sessionFactory.CreateSessionAsync())
            {
                while (await watcher.Connection.QuerySingleAsync<int>(
                    @"WITH RECURSIVE waiting AS (
                          SELECT pid FROM pg_stat_activity WHERE @HolderPid = ANY(pg_blocking_pids(pid))
                          UNION
                          SELECT activity.pid FROM pg_stat_activity activity
                          JOIN waiting ON waiting.pid = ANY(pg_blocking_pids(activity.pid))
                      )
                      SELECT COUNT(*)::int FROM waiting",
                    new { HolderPid = holderPid }) < waiters)
                {
                    Assert.True(DateTime.UtcNow < giveUpAt, $"Fewer than {waiters} transaction(s) came to wait on the holder's.");
                    await Task.Delay(20);
                }
            }
        }
    }
}
