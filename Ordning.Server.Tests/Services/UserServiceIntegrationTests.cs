using Dapper;
using EasyReasy.Auth;
using EasyReasy.Database;
using Microsoft.Extensions.DependencyInjection;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Commands;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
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
            // Another account's password login already names the email, so the new login breaks its unique index
            // after the account is written: one transaction takes the account back with it.
            User other = await UseUsersAsync(users => users.CreateUserAsync("other@example.com", "Other", Password, Array.Empty<string>()));
            await using (IDbSession session = await SessionFactory.CreateSessionAsync())
            {
                await session.Connection.ExecuteAsync(
                    "UPDATE user_login SET provider_user_id = 'ada@example.com' WHERE user_id = @id",
                    new { id = other.Id });
            }

            await Assert.ThrowsAsync<DuplicateEmailException>(
                () => UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, Array.Empty<string>())));

            Assert.Null(await UseUsersAsync(users => users.GetUserByEmailAsync("ada@example.com")));
        }

        [Fact]
        public async Task SetRolesAsync_WhenTwoChangesAtOnceEachDemoteOneOfTheLastTwoAdmins_OnlyOneSucceeds()
        {
            User ada = await UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, new[] { UserRole.Admin }));
            User bea = await UseUsersAsync(users => users.CreateUserAsync("bea@example.com", "Bea", Password, new[] { UserRole.Admin }));

            // Hold the admins' lock while both changes start, so each has read the admins only once both wait on
            // it: without the lock, both would count two admins and both would demote theirs.
            Task<bool> demoteAda;
            Task<bool> demoteBea;
            await using (IDbSession holder = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                await AccountRepository.LockAdminIdsAsync(holder);

                demoteAda = Task.Run(() => UseUsersAsync(users => users.SetRolesAsync(ada.Id, new[] { UserRole.Write })));
                demoteBea = Task.Run(() => UseUsersAsync(users => users.SetRolesAsync(bea.Id, new[] { UserRole.Write })));
                await Task.Delay(TimeSpan.FromMilliseconds(500));
                Assert.False(demoteAda.IsCompleted);
                Assert.False(demoteBea.IsCompleted);

                await holder.RollbackAsync();
            }

            Task<bool>[] demotions = { demoteAda, demoteBea };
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
            DateTimeOffset before = DateTimeOffset.UtcNow;

            bool reset = await UseUsersAsync(users => users.ResetPasswordAsync(ada.Id, "a brand new password"));

            DateTimeOffset after = DateTimeOffset.UtcNow;
            Assert.True(reset);
            Assert.Null(await UseUsersAsync(users => users.ValidateCredentialsAsync(ada.Email, Password)));
            Assert.NotNull(await UseUsersAsync(users => users.ValidateCredentialsAsync(ada.Email, "a brand new password")));
            UserSessionState? state = await AccountRepository.GetSessionStateAsync(ada.Id);
            Assert.NotNull(state);
            AssertEndedDuring(state.SessionsEndedAt, before, after);
            Assert.True((await TokenAsync("family-1"))!.IsInvalidated);
            Assert.True((await TokenAsync("family-2"))!.IsInvalidated);
        }

        [Fact]
        public async Task UpdatePasswordAsync_KeepsTheCallersSessionAndEndsTheOthers()
        {
            User ada = await UseUsersAsync(users => users.CreateUserAsync("ada@example.com", "Ada", Password, new[] { UserRole.Write }));
            await StoreSessionAsync(ada.Id, "family-1");
            await StoreSessionAsync(ada.Id, "family-2");

            await UseUsersAsync(async users =>
            {
                await users.UpdatePasswordAsync(ada.Id, "family-1", Password, "a brand new password");
                return true;
            });

            Assert.False((await TokenAsync("family-1"))!.IsInvalidated);
            Assert.True((await TokenAsync("family-2"))!.IsInvalidated);
            UserSessionState? state = await AccountRepository.GetSessionStateAsync(ada.Id);
            Assert.NotNull(state);
            Assert.Null(state.SessionsEndedAt);
        }

        private async Task<T> UseUsersAsync<T>(Func<IUserService, Task<T>> use)
        {
            return await UseUsersAsync(Services, use);
        }

        private async Task StoreSessionAsync(Guid userId, string familyId)
        {
            await using (AsyncServiceScope scope = Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<IRefreshTokenStore>().StoreAsync(new StoredRefreshToken
                {
                    TokenHash = familyId + "-hash",
                    Subject = UserSessions.SubjectOf(userId),
                    AuthType = EasyReasyAuthTypes.User,
                    FamilyId = familyId,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddDays(30),
                    ConsumedAt = null,
                    IsInvalidated = false,
                    SerializedClaims = null,
                    SerializedRoles = null,
                });
            }
        }

        private async Task<StoredRefreshToken?> TokenAsync(string familyId)
        {
            await using (AsyncServiceScope scope = Services.CreateAsyncScope())
            {
                return await scope.ServiceProvider.GetRequiredService<IRefreshTokenStore>().GetByTokenHashAsync(familyId + "-hash");
            }
        }
    }
}
