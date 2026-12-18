using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for UserRepository.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class UserRepositoryTests : UserAccountTestBase
    {
        private UserRepository Repository { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Repository = new UserRepository(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task CreateAsync_ThenGetByIdAsync_ReturnsTheAccountWithItsRoles()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User created = await Repository.CreateAsync("ada@example.com", "Ada", new[] { UserRole.Admin, UserRole.Write }, session);

                User? result = await Repository.GetByIdAsync(created.Id, session);

                Assert.NotNull(result);
                Assert.Equal("ada@example.com", result.Email);
                Assert.Equal("Ada", result.DisplayName);
                Assert.Equal(new[] { UserRole.Admin, UserRole.Write }, result.Roles);
            }
        }

        [Fact]
        public async Task GetByIdAsync_WhenAccountDoesNotExist_ReturnsNull()
        {
            User? result = await Repository.GetByIdAsync(Guid.NewGuid());

            Assert.Null(result);
        }

        [Fact]
        public async Task GetByEmailAsync_WhenCaseDiffers_ReturnsTheAccount()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User created = await Repository.CreateAsync("Ada@Example.com", "Ada", Array.Empty<string>(), session);

                User? result = await Repository.GetByEmailAsync("ada@EXAMPLE.com", session);

                Assert.NotNull(result);
                Assert.Equal(created.Id, result.Id);
            }
        }

        [Fact]
        public async Task CreateAsync_WhenEmailIsTakenInAnotherCase_ThrowsUniqueViolation()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                await Repository.CreateAsync("ada@example.com", "Ada", Array.Empty<string>(), session);

                PostgresException exception = await Assert.ThrowsAsync<PostgresException>(
                    () => Repository.CreateAsync("ADA@example.com", "Another Ada", Array.Empty<string>(), session));

                Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
            }
        }

        [Fact]
        public async Task GetAllAsync_ReturnsEveryAccountByDisplayName()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                await Repository.CreateAsync("bea@example.com", "Bea", Array.Empty<string>(), session);
                await Repository.CreateAsync("ada@example.com", "Ada", Array.Empty<string>(), session);

                IReadOnlyList<User> result = await Repository.GetAllAsync(session);

                Assert.Equal(new[] { "Ada", "Bea" }, result.Select(user => user.DisplayName));
                Assert.Equal(2, await Repository.GetCountAsync(session));
            }
        }

        [Fact]
        public async Task UpdateRolesAsync_ReplacesTheWholeSet()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User created = await Repository.CreateAsync("ada@example.com", "Ada", new[] { UserRole.Admin, UserRole.Write }, session);

                bool updated = await Repository.UpdateRolesAsync(created.Id, new[] { UserRole.Write }, session);

                Assert.True(updated);
                User? result = await Repository.GetByIdAsync(created.Id, session);
                Assert.NotNull(result);
                Assert.Equal(new[] { UserRole.Write }, result.Roles);
            }
        }

        [Fact]
        public async Task UpdateRolesAsync_WhenAccountDoesNotExist_ReturnsFalse()
        {
            bool updated = await Repository.UpdateRolesAsync(Guid.NewGuid(), new[] { UserRole.Write });

            Assert.False(updated);
        }

        [Fact]
        public async Task GetSessionStateAsync_ReadsTheRolesAndWhenSessionsEnded()
        {
            User created = await Repository.CreateAsync("ada@example.com", "Ada", new[] { UserRole.Write });
            DateTimeOffset endedAt = new DateTimeOffset(2026, 12, 18, 13, 37, 42, TimeSpan.Zero);

            UserSessionState? before = await Repository.GetSessionStateAsync(created.Id);
            bool ended = await Repository.EndSessionsAsync(created.Id, endedAt);
            UserSessionState? after = await Repository.GetSessionStateAsync(created.Id);

            Assert.NotNull(before);
            Assert.Null(before.SessionsEndedAt);
            Assert.True(ended);
            Assert.NotNull(after);
            Assert.Equal(endedAt, after.SessionsEndedAt);
            Assert.Equal(new[] { UserRole.Write }, after.Roles);
        }

        [Fact]
        public async Task GetSessionStateAsync_WhenAccountDoesNotExist_ReturnsNull()
        {
            UserSessionState? result = await Repository.GetSessionStateAsync(Guid.NewGuid());

            Assert.Null(result);
        }

        [Fact]
        public async Task LockAdminIdsAsync_ReturnsOnlyTheAdmins()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User admin = await Repository.CreateAsync("ada@example.com", "Ada", new[] { UserRole.Admin }, session);
                await Repository.CreateAsync("bea@example.com", "Bea", new[] { UserRole.Write }, session);

                IReadOnlyList<Guid> result = await Repository.LockAdminIdsAsync(session);

                Assert.Equal(new[] { admin.Id }, result);
            }
        }

        [Fact]
        public async Task LockAdminIdsAsync_WithoutTransaction_Throws()
        {
            await using (IDbSession session = await SessionFactory.CreateSessionAsync())
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => Repository.LockAdminIdsAsync(session));
            }
        }
    }
}
