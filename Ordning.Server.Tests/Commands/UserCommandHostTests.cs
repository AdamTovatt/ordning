using Microsoft.Extensions.DependencyInjection;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Commands;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Commands
{
    /// <summary>
    /// The user commands run as the server's entry point runs them, against the database.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class UserCommandHostTests : UserAccountTestBase
    {
        private const string Password = "correct horse battery";
        private const string NewPassword = "a brand new password";

        [Fact]
        public async Task BuildServices_ValidatesEveryRegistrationAndComposesTheUserService()
        {
            await using (ServiceProvider services = UserCommandHost.BuildServices(ConnectionString))
            await using (AsyncServiceScope scope = services.CreateAsyncScope())
            {
                Assert.IsType<UserService>(scope.ServiceProvider.GetRequiredService<IUserService>());
            }
        }

        [Fact]
        public async Task RunAsync_CreatesAnAccountFromAPipedPassword_AndSignsInWithIt()
        {
            ScriptedConsole console = new ScriptedConsole(Password) { IsInputRedirected = true };

            int status = await UserCommandHost.RunAsync(new[] { "--create-user", "ada@example.com", "--name", "Ada", "--roles", "admin,write" }, console);

            Assert.Equal(UserCommand.Done, status);
            User? account = await AccountRepository.GetByEmailAsync("ada@example.com");
            Assert.NotNull(account);
            Assert.Equal("Ada", account.DisplayName);
            Assert.Equal(new[] { UserRole.Admin, UserRole.Write }, account.Roles);
            Assert.True(await SignsInWithAsync("ada@example.com", Password));
        }

        [Fact]
        public async Task RunAsync_RefusesToTakeAdminFromTheLastAdmin()
        {
            await UserCommandHost.RunAsync(new[] { "--create-user", "ada@example.com", "--name", "Ada", "--roles", "admin" }, new ScriptedConsole(Password) { IsInputRedirected = true });
            ScriptedConsole console = new ScriptedConsole();

            int status = await UserCommandHost.RunAsync(new[] { "--set-roles", "ada@example.com", string.Empty }, console);

            Assert.Equal(UserCommand.Refused, status);
            User? account = await AccountRepository.GetByEmailAsync("ada@example.com");
            Assert.NotNull(account);
            Assert.Equal(new[] { UserRole.Admin }, account.Roles);
        }

        [Fact]
        public async Task RunAsync_ResetsThePasswordAndEndsTheSessions()
        {
            await UserCommandHost.RunAsync(new[] { "--create-user", "ada@example.com", "--name", "Ada" }, new ScriptedConsole(Password) { IsInputRedirected = true });
            User? account = await AccountRepository.GetByEmailAsync("ada@example.com");
            Assert.NotNull(account);
            await TokenStore.StoreAsync(RefreshToken("hash-1", UserSessions.SubjectOf(account.Id), "family-1"));

            int status = await UserCommandHost.RunAsync(new[] { "--reset-password", "ada@example.com" }, new ScriptedConsole(NewPassword) { IsInputRedirected = true });

            Assert.Equal(UserCommand.Done, status);
            UserSessionState? state = await AccountRepository.GetSessionStateAsync(account.Id, "family-1", sessionPasskeyId: null);
            Assert.NotNull(state);
            Assert.True(state.SessionFamilyEnded);
            Assert.True(await SignsInWithAsync("ada@example.com", NewPassword));
            Assert.False(await SignsInWithAsync("ada@example.com", Password));
        }

        [Fact]
        public async Task RunAsync_WithWrongArguments_ShowsHowToRunItAndTriesNothing()
        {
            ScriptedConsole console = new ScriptedConsole();

            int status = await UserCommandHost.RunAsync(new[] { "--create-user", "ada@example.com" }, console);

            Assert.Equal(UserCommand.Usage, status);
            Assert.Equal(new[] { UserCommand.UsageText }, console.Errors);
            Assert.Equal(0, console.Questions);
        }

        private async Task<bool> SignsInWithAsync(string email, string password)
        {
            await using (ServiceProvider services = UserCommandHost.BuildServices(ConnectionString))
            {
                return await UseUsersAsync(services, users => users.ValidateCredentialsAsync(email, password)) != null;
            }
        }
    }
}
