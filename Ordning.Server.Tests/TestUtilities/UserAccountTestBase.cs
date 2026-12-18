using Dapper;
using EasyReasy.Auth;
using EasyReasy.Database;
using EasyReasy.EnvironmentVariables;
using Microsoft.Extensions.DependencyInjection;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Base class for tests that write accounts or refresh tokens, which belong in
    /// <see cref="UserAccountsCollection"/>. Each test starts and ends with no accounts, no refresh tokens and no
    /// item history committed, so a count of admins or of a subject's sessions is the test's own.
    /// </summary>
    public abstract class UserAccountTestBase : RepositoryTestBase
    {
        /// <summary>The time the refresh tokens a test stores are issued around.</summary>
        protected static readonly DateTime TokenTime = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Gets the database's connection string, for tests that compose the services as the server does.
        /// </summary>
        protected string ConnectionString => EnvironmentVariables.DatabaseConnectionString.GetValue();

        /// <summary>
        /// Gets a repository over the accounts, for reading what a test wrote.
        /// </summary>
        protected UserRepository AccountRepository => new UserRepository(TestDatabaseManager.DataSource, SessionFactory);

        /// <summary>
        /// Creates an account through <see cref="AccountRepository"/>, which the test expects to succeed.
        /// </summary>
        /// <param name="email">The account's email.</param>
        /// <param name="displayName">The account's display name.</param>
        /// <param name="roles">The account's roles.</param>
        /// <param name="session">Optional database session.</param>
        /// <returns>The account created.</returns>
        protected async Task<User> CreateAccountAsync(string email, string displayName, IReadOnlyList<string> roles, IDbSession? session = null)
        {
            User? created = await AccountRepository.CreateAsync(email, displayName, roles, session);
            Assert.NotNull(created);
            return created;
        }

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
        /// Runs <paramref name="use"/>, which answers nothing, with an <see cref="IUserService"/> from a scope of
        /// its own.
        /// </summary>
        /// <param name="services">The services the user service is composed from.</param>
        /// <param name="use">What to do with it.</param>
        /// <returns>A task that completes when <paramref name="use"/> has.</returns>
        protected static async Task UseUsersAsync(IServiceProvider services, Func<IUserService, Task> use)
        {
            await using (AsyncServiceScope scope = services.CreateAsyncScope())
            {
                await use(scope.ServiceProvider.GetRequiredService<IUserService>());
            }
        }

        /// <summary>
        /// Gets a store over the refresh tokens, as EasyReasy.Auth and the user service use it.
        /// </summary>
        protected RefreshTokenStore TokenStore => new RefreshTokenStore(TestDatabaseManager.DataSource, SessionFactory);

        /// <summary>
        /// A refresh token as EasyReasy.Auth stores one: issued a minute before <see cref="TokenTime"/>, unused
        /// and standing, expiring 30 days after it unless <paramref name="expiresAt"/> says otherwise, and
        /// carrying no claim unless <paramref name="serializedClaims"/> gives some: a password session's.
        /// </summary>
        /// <param name="tokenHash">The token's hash, its key.</param>
        /// <param name="subject">The account's subject.</param>
        /// <param name="familyId">The token's family.</param>
        /// <param name="expiresAt">When it expires.</param>
        /// <param name="serializedClaims">The claims a refresh carries into the next access token, serialised.</param>
        /// <returns>The token.</returns>
        protected static StoredRefreshToken RefreshToken(string tokenHash, string subject, string familyId, DateTime? expiresAt = null, string? serializedClaims = null)
        {
            return new StoredRefreshToken
            {
                TokenHash = tokenHash,
                Subject = subject,
                AuthType = "user",
                FamilyId = familyId,
                CreatedAt = TokenTime.AddMinutes(-1),
                ExpiresAt = expiresAt ?? TokenTime.AddDays(30),
                ConsumedAt = null,
                IsInvalidated = false,
                SerializedClaims = serializedClaims,
                SerializedRoles = "[\"write\"]",
            };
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
                // Logins and passkeys go with their accounts (ON DELETE CASCADE). Item history holds its accounts
                // (ON DELETE RESTRICT), so any a test left committed, such as one killed before its own cleanup, goes
                // first; the tests outside this collection commit none.
                await session.Connection.ExecuteAsync("DELETE FROM item_event; DELETE FROM refresh_token; DELETE FROM user_account;");
            }
        }
    }
}
