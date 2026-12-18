using System.Diagnostics;
using Dapper;
using EasyReasy.Auth;
using EasyReasy.Database;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Commands;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Integration tests for UserService, composed as the server's user commands compose it, against the
    /// database: its transactions, the admins' lock, and what a password change or reset does to sessions.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class UserServiceIntegrationTests : UserAccountTestBase
    {
        private const string Password = "correct horse battery";

        private ServiceProvider Services { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Services = UserCommandHost.BuildServices(ConnectionString);
        }

        public override async Task DisposeAsync()
        {
            await Services.DisposeAsync();
            await base.DisposeAsync();
        }

        [Fact]
        public async Task CreateUserAsync_WritesTheAccountAndItsPasswordLogin()
        {
            User created = await UseUsersAsync(users => users.CreateUserAsync("Ada@Example.com", "Ada", Password, new[] { UserRole.Write }));

            User? signedIn = await UseUsersAsync(users => users.ValidateCredentialsAsync("ada@example.com", Password));

            Assert.NotNull(signedIn);
            Assert.Equal(created.Id, signedIn.Id);
            Assert.Equal(new[] { UserRole.Write }, signedIn.Roles);
        }

        [Fact]
        public async Task CreateUserAsync_WhenTheEmailIsTakenInAnotherCase_ThrowsDuplicateEmail()
        {
            await UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, Array.Empty<string>()));

            await Assert.ThrowsAsync<DuplicateEmailException>(
                () => UseUsersAsync(users => users.CreateUserAsync("ADA@example.com", "Another Ada", Password, Array.Empty<string>())));

            Assert.Equal(1, await UseUsersAsync(users => users.GetUserCountAsync()));
        }

        [Fact]
        public async Task CreateUserAsync_WhenTheLoginCannotBeWritten_LeavesNoAccount()
        {
            // The login fails after the account is written: one transaction takes the account back with it.
            Guid? writtenId = null;
            Mock<IUserLoginRepository> failingLogins = new Mock<IUserLoginRepository>();
            failingLogins
                .Setup(r => r.CreatePasswordLoginAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IDbSession?>()))
                .Callback((Guid userId, string _, IDbSession? _) => writtenId = userId)
                .ThrowsAsync(new InvalidOperationException("The login could not be written."));

            await using (AsyncServiceScope scope = Services.CreateAsyncScope())
            {
                IServiceProvider provider = scope.ServiceProvider;
                UserService users = new UserService(
                    provider.GetRequiredService<IUserRepository>(),
                    failingLogins.Object,
                    provider.GetRequiredService<IUserSessionStore>(),
                    provider.GetRequiredService<IPasswordHasher>(),
                    provider.GetRequiredService<DecoyPasswordHash>());

                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => users.CreateUserAsync("ada@example.com", "Ada", Password, Array.Empty<string>()));
            }

            // The account was written, since its login was asked for by its id, and the rollback took it back.
            Assert.NotNull(writtenId);
            Assert.Null(await UseUsersAsync(users => users.GetUserByIdAsync(writtenId.Value)));
        }

        [Fact]
        public async Task SetRolesAsync_WhenTwoChangesAtOnceEachDemoteOneOfTheLastTwoAdmins_OnlyOneSucceeds()
        {
            User ada = await UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, new[] { UserRole.Admin }));
            User bea = await UseUsersAsync(users => users.CreateUserAsync("bea@example.com", "Bea", Password, new[] { UserRole.Admin }));

            // Hold the admins' lock while both changes start, so each has read the admins only once both wait on
            // it: without the lock, both would count two admins and both would demote theirs.
            Task demoteAda;
            Task demoteBea;
            await using (IDbSession holder = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await AccountRepository.LockAdminIdsAsync(holder);

                demoteAda = Task.Run(() => UseUsersAsync(users => users.SetRolesAsync(ada.Id, new[] { UserRole.Write })));
                demoteBea = Task.Run(() => UseUsersAsync(users => users.SetRolesAsync(bea.Id, new[] { UserRole.Write })));

                Stopwatch waited = Stopwatch.StartNew();
                while (await BackendsWaitingOnALockAsync() < 2)
                {
                    Assert.False(demoteAda.IsCompleted || demoteBea.IsCompleted, "A change finished while the admins' lock was held.");
                    Assert.True(waited.Elapsed < TimeSpan.FromSeconds(10), "The two changes never both waited on the admins' lock.");
                    await Task.Delay(TimeSpan.FromMilliseconds(20));
                }

                Assert.False(demoteAda.IsCompleted);
                Assert.False(demoteBea.IsCompleted);

                await holder.RollbackAsync();
            }

            Task[] demotions = { demoteAda, demoteBea };
            await Task.WhenAll(demotions.Select(demotion => demotion.ContinueWith(_ => { }, TaskScheduler.Default)));

            Assert.Equal(1, demotions.Count(demotion => demotion.IsCompletedSuccessfully));
            Exception?[] refusals = demotions.Where(demotion => demotion.IsFaulted).Select(demotion => demotion.Exception!.InnerException).ToArray();
            Assert.IsType<LastAdminException>(Assert.Single(refusals));
            IReadOnlyList<User> accounts = await UseUsersAsync(users => users.GetAllUsersAsync());
            Assert.Single(accounts, account => account.Roles.Contains(UserRole.Admin));
        }

        [Fact]
        public async Task ResetPasswordAsync_SetsThePasswordAndEndsEverySessionAtOnce()
        {
            User ada = await UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, new[] { UserRole.Write }));
            await StoreSessionAsync(ada.Id, "family-1");
            await StoreSessionAsync(ada.Id, "family-2");

            await UseUsersAsync(users => users.ResetPasswordAsync(ada.Id, "a brand new password"));

            Assert.Null(await UseUsersAsync(users => users.ValidateCredentialsAsync(ada.Email, Password)));
            Assert.NotNull(await UseUsersAsync(users => users.ValidateCredentialsAsync(ada.Email, "a brand new password")));
            Assert.True(await TokenStore.FamilyEndedAsync("family-1"));
            Assert.True(await TokenStore.FamilyEndedAsync("family-2"));
        }

        [Fact]
        public async Task UpdatePasswordAsync_KeepsTheCallersSessionAndEndsTheOthers()
        {
            User ada = await UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, new[] { UserRole.Write }));
            await StoreSessionAsync(ada.Id, "family-1");
            await StoreSessionAsync(ada.Id, "family-2");

            await UseUsersAsync(users => users.UpdatePasswordAsync(ada.Id, "family-1", Password, "a brand new password"));

            Assert.False(await TokenStore.FamilyEndedAsync("family-1"));
            Assert.True(await TokenStore.FamilyEndedAsync("family-2"));
        }

        private async Task<T> UseUsersAsync<T>(Func<IUserService, Task<T>> use)
        {
            return await UseUsersAsync(Services, use);
        }

        private async Task UseUsersAsync(Func<IUserService, Task> use)
        {
            await UseUsersAsync(Services, use);
        }

        private async Task StoreSessionAsync(Guid userId, string familyId)
        {
            await TokenStore.StoreAsync(RefreshToken(familyId + "-hash", UserSessions.SubjectOf(userId), familyId));
        }

        // Of this test database's connections only, since other databases on the server have their own.
        private async Task<int> BackendsWaitingOnALockAsync()
        {
            await using (IDbSession session = await SessionFactory.CreateSessionAsync())
            {
                return await session.Connection.QuerySingleAsync<int>(
                    "SELECT COUNT(*)::int FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            }
        }
    }
}
