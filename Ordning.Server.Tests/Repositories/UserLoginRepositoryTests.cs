using Dapper;
using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for UserLoginRepository.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class UserLoginRepositoryTests : UserAccountTestBase
    {
        private UserLoginRepository Repository { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Repository = new UserLoginRepository(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task GetCredentialsByEmailAsync_WhenCaseDiffers_ReturnsTheAccountAndItsHash()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await CreateAccountAsync("Ada@Example.com", "Ada", new[] { UserRole.Write }, session);
                await Repository.CreatePasswordLoginAsync(account.Id, "the-hash", session);

                UserCredentials? result = await Repository.GetCredentialsByEmailAsync("ada@example.COM", session);

                Assert.NotNull(result);
                Assert.Equal(account.Id, result.User.Id);
                Assert.Equal(new[] { UserRole.Write }, result.User.Roles);
                Assert.Equal("the-hash", result.PasswordHash);
            }
        }

        [Fact]
        public async Task CreatePasswordLoginAsync_KnowsTheAccountByItsId()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await CreateAccountAsync("ada@example.com", "Ada", Array.Empty<string>(), session);

                await Repository.CreatePasswordLoginAsync(account.Id, "the-hash", session);

                string providerUserId = await session.Connection.QuerySingleAsync<string>(
                    "SELECT provider_user_id FROM user_login WHERE user_id = @id AND provider = 'local'",
                    new { id = account.Id },
                    session.Transaction);
                Assert.Equal(account.Id.ToString(), providerUserId);
            }
        }

        [Fact]
        public async Task GetCredentialsByEmailAsync_WhenTheAccountsOnlyLoginIsAnotherProvider_ReturnsNull()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await CreateAccountAsync("ada@example.com", "Ada", Array.Empty<string>(), session);
                await session.Connection.ExecuteAsync(
                    "INSERT INTO user_login (user_id, provider, provider_user_id, credential) VALUES (@id, 'elsewhere', 'ada', 'the-hash')",
                    new { id = account.Id },
                    session.Transaction);

                UserCredentials? result = await Repository.GetCredentialsByEmailAsync(account.Email, session);

                Assert.Null(result);
            }
        }

        [Fact]
        public async Task UpdatePasswordHashAsync_ReplacesTheHash()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await CreateAccountAsync("ada@example.com", "Ada", Array.Empty<string>(), session);
                await Repository.CreatePasswordLoginAsync(account.Id, "old-hash", session);

                bool updated = await Repository.UpdatePasswordHashAsync(account.Id, "new-hash", session);

                Assert.True(updated);
                UserCredentials? result = await Repository.GetCredentialsByEmailAsync(account.Email, session);
                Assert.NotNull(result);
                Assert.Equal("new-hash", result.PasswordHash);
            }
        }

        [Fact]
        public async Task UpdatePasswordHashAsync_WhenNoSuchAccount_ReturnsFalse()
        {
            bool updated = await Repository.UpdatePasswordHashAsync(Guid.NewGuid(), "new-hash");

            Assert.False(updated);
        }

        [Fact]
        public async Task UpdatePasswordHashAsync_WhenTheAccountsOnlyLoginIsAnotherProvider_ReturnsFalseAndLeavesIt()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await CreateAccountAsync("ada@example.com", "Ada", Array.Empty<string>(), session);
                await session.Connection.ExecuteAsync(
                    "INSERT INTO user_login (user_id, provider, provider_user_id, credential) VALUES (@id, 'elsewhere', 'ada', 'their-credential')",
                    new { id = account.Id },
                    session.Transaction);

                bool updated = await Repository.UpdatePasswordHashAsync(account.Id, "new-hash", session);

                Assert.False(updated);
                string credential = await session.Connection.QuerySingleAsync<string>(
                    "SELECT credential FROM user_login WHERE user_id = @id",
                    new { id = account.Id },
                    session.Transaction);
                Assert.Equal("their-credential", credential);
            }
        }
    }
}
