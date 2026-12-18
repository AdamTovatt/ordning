using Dapper;
using EasyReasy.Database;
using EasyReasy.EnvironmentVariables;
using Microsoft.Extensions.DependencyInjection;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Base class for tests that write accounts or refresh tokens, which belong in
    /// <see cref="UserAccountsCollection"/>. Each test starts and ends with no accounts and no refresh tokens
    /// committed, so a count of admins or of a subject's sessions is the test's own.
    /// </summary>
    public abstract class UserAccountTestBase : RepositoryTestBase
    {
        /// <summary>
        /// Gets the database's connection string, for tests that compose the services as the server does.
        /// </summary>
        protected string ConnectionString => EnvironmentVariables.DatabaseConnectionString.GetValue();

        /// <summary>
        /// Gets a repository over the accounts, for reading what a test wrote.
        /// </summary>
        protected UserRepository AccountRepository => new UserRepository(TestDatabaseManager.DataSource, SessionFactory);

        /// <summary>
        /// Runs <paramref name="use"/> with an <see cref="IUserService"/> from a scope of its own, as a request or
        /// a user command has.
        /// </summary>
        /// <typeparam name="T">What <paramref name="use"/> returns.</typeparam>
        /// <param name="services">The services the user service is composed from.</param>
        /// <param name="use">What to do with it.</param>
        /// <returns>What <paramref name="use"/> returned.</returns>
        protected static async Task<T> UseUsersAsync<T>(IServiceProvider services, Func<IUserService, Task<T>> use)
        {
            await using (AsyncServiceScope scope = services.CreateAsyncScope())
            {
                return await use(scope.ServiceProvider.GetRequiredService<IUserService>());
            }
        }

        /// <summary>
        /// Asserts <paramref name="endedAt"/> is a time between <paramref name="before"/> and
        /// <paramref name="after"/>, give or take the microsecond PostgreSQL rounds it to.
        /// </summary>
        /// <param name="endedAt">When an account's sessions were ended, as stored.</param>
        /// <param name="before">A time read before the change that ended them.</param>
        /// <param name="after">A time read after it.</param>
        protected static void AssertEndedDuring(DateTimeOffset? endedAt, DateTimeOffset before, DateTimeOffset after)
        {
            Assert.NotNull(endedAt);
            Assert.InRange(endedAt.Value, before.AddTicks(-10), after.AddTicks(10));
        }

        /// <inheritdoc />
        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await DeleteAccountsAsync();
        }

        /// <inheritdoc />
        public override async Task DisposeAsync()
        {
            await DeleteAccountsAsync();
            await base.DisposeAsync();
        }

        private async Task DeleteAccountsAsync()
        {
            await using (IDbSession session = await SessionFactory.CreateSessionAsync())
            {
                // Logins and passkeys go with their accounts (ON DELETE CASCADE).
                await session.Connection.ExecuteAsync("DELETE FROM refresh_token; DELETE FROM user_account;");
            }
        }
    }
}
