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
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await AccountRepository.CreateAsync("Ada@Example.com", "Ada", new[] { UserRole.Write }, session);
                await Repository.CreateLoginAsync(account.Id, UserLoginRepository.LocalProvider, account.Email, "the-hash", session);

                UserCredentials? result = await Repository.GetCredentialsByEmailAsync("ada@example.COM", session);

                Assert.NotNull(result);
                Assert.Equal(account.Id, result.User.Id);
                Assert.Equal(new[] { UserRole.Write }, result.User.Roles);
                Assert.Equal("the-hash", result.PasswordHash);
            }
        }

        [Fact]
        public async Task GetCredentialsByEmailAsync_WhenTheLoginIsAnotherProvider_ReturnsNull()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await AccountRepository.CreateAsync("ada@example.com", "Ada", Array.Empty<string>(), session);
                await Repository.CreateLoginAsync(account.Id, "elsewhere", account.Email, "the-hash", session);

                UserCredentials? result = await Repository.GetCredentialsByEmailAsync(account.Email, session);

                Assert.Null(result);
            }
        }

        [Fact]
        public async Task UpdateCredentialAsync_ReplacesTheHash()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User account = await AccountRepository.CreateAsync("ada@example.com", "Ada", Array.Empty<string>(), session);
                await Repository.CreateLoginAsync(account.Id, UserLoginRepository.LocalProvider, account.Email, "old-hash", session);

                bool updated = await Repository.UpdateCredentialAsync(account.Id, UserLoginRepository.LocalProvider, "new-hash", session);

                Assert.True(updated);
                UserCredentials? result = await Repository.GetCredentialsByEmailAsync(account.Email, session);
                Assert.NotNull(result);
                Assert.Equal("new-hash", result.PasswordHash);
            }
        }

        [Fact]
        public async Task UpdateCredentialAsync_WhenAccountHasNoSuchLogin_ReturnsFalse()
        {
            bool updated = await Repository.UpdateCredentialAsync(Guid.NewGuid(), UserLoginRepository.LocalProvider, "new-hash");

            Assert.False(updated);
        }
    }
}
