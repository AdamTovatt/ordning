using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Commands;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Commands
{
    /// <summary>
    /// Unit tests for UserCommand: what its arguments parse to, and what each command does and answers.
    /// </summary>
    public class UserCommandTests
    {
        private const string Password = "correct horse battery";

        private Mock<IUserService> MockUsers { get; } = new Mock<IUserService>();
        private Mock<IPasskeyService> MockPasskeys { get; } = new Mock<IPasskeyService>();

        public UserCommandTests()
        {
            MockPasskeys.Setup(p => p.ListAsync(It.IsAny<Guid>())).ReturnsAsync(Array.Empty<Passkey>());
        }

        public static TheoryData<string[], UserCommandArguments> WellFormedArguments => new TheoryData<string[], UserCommandArguments>
        {
            { new[] { "--create-user", "ada@example.com", "--name", "Ada L" }, new CreateUserArguments("ada@example.com", "Ada L", string.Empty) },
            { new[] { "--name", "Ada", "--create-user", "ada@example.com", "--roles", "admin,write" }, new CreateUserArguments("ada@example.com", "Ada", "admin,write") },
            { new[] { "--reset-password", "ada@example.com" }, new ResetPasswordArguments("ada@example.com") },
            { new[] { "--set-roles", "ada@example.com", "write" }, new SetRolesArguments("ada@example.com", "write") },
            { new[] { "--set-roles", "ada@example.com", string.Empty }, new SetRolesArguments("ada@example.com", string.Empty) },
        };

        [Theory]
        [MemberData(nameof(WellFormedArguments))]
        public void Parse_WhenWellFormed_ReturnsTheCommand(string[] args, UserCommandArguments expected)
        {
            Assert.Equal(expected, UserCommand.Parse(args));
        }

        [Theory]
        [InlineData("--create-user", "ada@example.com")]
        [InlineData("--create-user", "--name", "Ada")]
        [InlineData("--create-user", "ada@example.com", "--name")]
        [InlineData("--reset-password")]
        [InlineData("--reset-password", "ada@example.com", "--name", "Ada")]
        [InlineData("--reset-password", "ada@example.com", "--roles", "write")]
        [InlineData("--set-roles", "ada@example.com")]
        [InlineData("--set-roles", "ada@example.com", "--roles")]
        [InlineData("--reset-password", "ada@example.com", "--set-roles", "bea@example.com", "write")]
        [InlineData("--reset-password", "ada@example.com", "leftover")]
        [InlineData("--reset-password", "ada@example.com", "--reset-password", "bea@example.com")]
        public void Parse_WhenAnythingElse_ReturnsNull(params string[] args)
        {
            Assert.Null(UserCommand.Parse(args));
        }

        [Fact]
        public async Task CreateUser_WhenThePasswordIsTypedTwiceTheSame_CreatesTheAccount()
        {
            ScriptedConsole console = new ScriptedConsole(Password, Password);
            MockUsers
                .Setup(u => u.CreateUserAsync("ada@example.com", "Ada", Password, It.IsAny<IReadOnlyList<string>>()))
                .ReturnsAsync(Account(new[] { UserRole.Admin, UserRole.Write }));

            int status = await Command(console).RunAsync(new CreateUserArguments(" ada@example.com ", "Ada", "write, admin"));

            Assert.Equal(UserCommand.Done, status);
            MockUsers.Verify(u => u.CreateUserAsync(
                "ada@example.com",
                "Ada",
                Password,
                It.Is<IReadOnlyList<string>>(roles => roles.SequenceEqual(new[] { UserRole.Admin, UserRole.Write }))), Times.Once);
            Assert.Contains("Created ada@example.com (Ada) with the roles admin, write.", console.Output);
            // Both typings kept off the screen, where anyone looking on could read them.
            Assert.Equal(2, console.HiddenQuestions);
            Assert.Equal(0, console.ShownQuestions);
        }

        [Fact]
        public async Task CreateUser_WhenTheTwoPasswordsDiffer_CreatesNothingAndIsRefused()
        {
            ScriptedConsole console = new ScriptedConsole(Password, "something else");

            int status = await Command(console).RunAsync(new CreateUserArguments("ada@example.com", "Ada", string.Empty));

            Assert.Equal(UserCommand.Refused, status);
            MockUsers.Verify(u => u.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>()), Times.Never);
            Assert.Contains("The two passwords typed differ. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task CreateUser_WhenInputIsRedirected_TakesOneLineAsThePassword()
        {
            ScriptedConsole console = new ScriptedConsole(Password) { IsInputRedirected = true };
            MockUsers
                .Setup(u => u.CreateUserAsync("ada@example.com", "Ada", Password, It.IsAny<IReadOnlyList<string>>()))
                .ReturnsAsync(Account(Array.Empty<string>()));

            int status = await Command(console).RunAsync(new CreateUserArguments("ada@example.com", "Ada", string.Empty));

            Assert.Equal(UserCommand.Done, status);
            Assert.Equal(1, console.HiddenQuestions);
            Assert.Equal(0, console.ShownQuestions);
        }

        [Fact]
        public async Task CreateUser_WhenTheEmailIsTaken_IsRefusedBeforeAskingForAPassword()
        {
            ScriptedConsole console = new ScriptedConsole(Password, Password);
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(Account(Array.Empty<string>()));

            int status = await Command(console).RunAsync(new CreateUserArguments("ada@example.com", "Ada", string.Empty));

            Assert.Equal(UserCommand.Refused, status);
            Assert.Equal(0, console.Questions);
            Assert.Contains("An account with the email ada@example.com already exists. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task CreateUser_WhenARoleIsUnknown_IsRefusedBeforeAskingForAPassword()
        {
            ScriptedConsole console = new ScriptedConsole(Password, Password);

            int status = await Command(console).RunAsync(new CreateUserArguments("ada@example.com", "Ada", "write,owner"));

            Assert.Equal(UserCommand.Refused, status);
            Assert.Equal(0, console.Questions);
            Assert.Contains("Invalid role 'owner'. Allowed roles: admin, write. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task CreateUser_WhenThePasswordIsRefused_SaysWhyAndIsRefused()
        {
            ScriptedConsole console = new ScriptedConsole("short", "short");
            MockUsers
                .Setup(u => u.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), "short", It.IsAny<IReadOnlyList<string>>()))
                .ThrowsAsync(new InvalidUserInputException("A password must be at least 8 characters long."));

            int status = await Command(console).RunAsync(new CreateUserArguments("ada@example.com", "Ada", string.Empty));

            Assert.Equal(UserCommand.Refused, status);
            Assert.Contains("A password must be at least 8 characters long. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task CreateUser_WhenTheServiceFaults_LetsTheFaultThrough()
        {
            // Only a refusal reads as one: anything else is a fault, which must not tell the operator that
            // nothing changed, since it may have.
            ScriptedConsole console = new ScriptedConsole(Password, Password);
            ArgumentException fault = new ArgumentException("A bug, not a refusal.");
            MockUsers
                .Setup(u => u.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), Password, It.IsAny<IReadOnlyList<string>>()))
                .ThrowsAsync(fault);

            ArgumentException thrown = await Assert.ThrowsAsync<ArgumentException>(
                () => Command(console).RunAsync(new CreateUserArguments("ada@example.com", "Ada", string.Empty)));

            Assert.Same(fault, thrown);
            Assert.DoesNotContain(console.Errors, error => error.Contains("Nothing changed.", StringComparison.Ordinal));
        }

        [Fact]
        public async Task ResetPassword_WhenNoAccountHasTheEmail_IsRefusedBeforeAskingForAPassword()
        {
            ScriptedConsole console = new ScriptedConsole(Password, Password);

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Refused, status);
            Assert.Equal(0, console.Questions);
            Assert.Contains("No account has the email ada@example.com. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task ResetPassword_WhenThePasswordIsRefused_SaysWhyAndIsRefused()
        {
            User account = Account(new[] { UserRole.Write });
            ScriptedConsole console = new ScriptedConsole("short", "short");
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);
            MockUsers
                .Setup(u => u.ResetPasswordAsync(account.Id, "short"))
                .ThrowsAsync(new InvalidUserInputException("A password must be at least 8 characters long."));

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Refused, status);
            Assert.Contains("A password must be at least 8 characters long. Nothing changed.", console.Errors);
            Assert.Empty(console.Output);
        }

        [Fact]
        public async Task ResetPassword_WhenTheAccountHasNoPasskeys_AsksOnlyForThePassword()
        {
            User account = GivenResettable();
            ScriptedConsole console = new ScriptedConsole(Password, Password, "y");

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Done, status);
            Assert.Equal(2, console.HiddenQuestions);
            Assert.Equal(0, console.ShownQuestions);
            MockPasskeys.Verify(p => p.RemoveAllAsync(account.Id), Times.Never);
        }

        [Fact]
        public async Task ResetPassword_WhenTheAccountHasPasskeys_ListsThemAndRemovesThemOnYes_AfterThePasswordIsSet()
        {
            User account = GivenResettable();
            GivenPasskeys(account.Id);
            List<string> writes = new List<string>();
            MockUsers.Setup(u => u.ResetPasswordAsync(account.Id, Password)).Callback(() => writes.Add("password")).Returns(Task.CompletedTask);
            MockPasskeys.Setup(p => p.RemoveAllAsync(account.Id)).Callback(() => writes.Add("passkeys")).ReturnsAsync(1);
            ScriptedConsole console = new ScriptedConsole(Password, Password, " Yes ");

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Done, status);
            // GivenPasskeys' last use is 19:05 at +01:00 on purpose: the listing shows every time in UTC.
            Assert.Contains("  Laptop: added 2026-12-01 09:30 UTC, last used 2026-12-17 18:05 UTC", console.Errors);
            // The password first: a reset the service refuses then leaves the passkeys as they were.
            Assert.Equal(new[] { "password", "passkeys" }, writes);
            Assert.Contains("Removed 1 passkey of ada@example.com.", console.Output);
            Assert.Equal(2, console.HiddenQuestions);
            Assert.Equal(1, console.ShownQuestions);
        }

        [Theory]
        [InlineData("n")]
        [InlineData("")]
        [InlineData(null)]
        public async Task ResetPassword_WhenTheAnswerIsNotYes_KeepsThePasskeys(string? answer)
        {
            User account = GivenResettable();
            GivenPasskeys(account.Id);
            ScriptedConsole console = answer == null ? new ScriptedConsole(Password, Password) : new ScriptedConsole(Password, Password, answer);

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Done, status);
            Assert.Equal(2, console.HiddenQuestions);
            Assert.Equal(1, console.ShownQuestions);
            MockUsers.Verify(u => u.ResetPasswordAsync(account.Id, Password), Times.Once);
            MockPasskeys.Verify(p => p.RemoveAllAsync(It.IsAny<Guid>()), Times.Never);
        }

        [Fact]
        public async Task ResetPassword_WhenThePasswordIsPipedAlone_ResetsAndKeepsThePasskeys()
        {
            User account = GivenResettable();
            GivenPasskeys(account.Id);
            ScriptedConsole console = new ScriptedConsole(Password) { IsInputRedirected = true };

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Done, status);
            MockUsers.Verify(u => u.ResetPasswordAsync(account.Id, Password), Times.Once);
            MockPasskeys.Verify(p => p.RemoveAllAsync(It.IsAny<Guid>()), Times.Never);
        }

        [Fact]
        public async Task ResetPassword_WhenTheResetIsRefused_RemovesNoPasskeys()
        {
            User account = Account(new[] { UserRole.Write });
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);
            MockUsers
                .Setup(u => u.ResetPasswordAsync(account.Id, "short"))
                .ThrowsAsync(new InvalidUserInputException("A password must be at least 8 characters long."));
            GivenPasskeys(account.Id);

            int status = await Command(new ScriptedConsole("short", "short", "y")).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Refused, status);
            MockPasskeys.Verify(p => p.RemoveAllAsync(It.IsAny<Guid>()), Times.Never);
        }

        [Fact]
        public async Task ResetPassword_WhenNoPasswordComes_IsRefused()
        {
            User account = Account(new[] { UserRole.Write });
            ScriptedConsole console = new ScriptedConsole() { IsInputRedirected = true };
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);

            int status = await Command(console).RunAsync(new ResetPasswordArguments("ada@example.com"));

            Assert.Equal(UserCommand.Refused, status);
            MockUsers.Verify(u => u.ResetPasswordAsync(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task SetRoles_ReplacesTheRolesThroughTheService()
        {
            User account = Account(new[] { UserRole.Write });
            ScriptedConsole console = new ScriptedConsole();
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);
            MockUsers.Setup(u => u.SetRolesAsync(account.Id, It.IsAny<IEnumerable<string>>())).Returns(Task.CompletedTask);

            int status = await Command(console).RunAsync(new SetRolesArguments("ada@example.com", "write,admin"));

            Assert.Equal(UserCommand.Done, status);
            MockUsers.Verify(u => u.SetRolesAsync(account.Id, It.Is<IEnumerable<string>>(roles => roles.SequenceEqual(new[] { UserRole.Admin, UserRole.Write }))), Times.Once);
            Assert.Contains("ada@example.com now has the roles admin, write.", console.Output);
        }

        [Fact]
        public async Task SetRoles_WhenEmpty_ClearsTheRoles()
        {
            User account = Account(new[] { UserRole.Write });
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);
            MockUsers.Setup(u => u.SetRolesAsync(account.Id, It.IsAny<IEnumerable<string>>())).Returns(Task.CompletedTask);

            int status = await Command(new ScriptedConsole()).RunAsync(new SetRolesArguments("ada@example.com", string.Empty));

            Assert.Equal(UserCommand.Done, status);
            MockUsers.Verify(u => u.SetRolesAsync(account.Id, It.Is<IEnumerable<string>>(roles => !roles.Any())), Times.Once);
        }

        [Fact]
        public async Task SetRoles_WhenTheAccountHasThoseRolesAlready_ChangesNothingAndIsDone()
        {
            User account = Account(new[] { UserRole.Admin, UserRole.Write });
            ScriptedConsole console = new ScriptedConsole();
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);

            int status = await Command(console).RunAsync(new SetRolesArguments("ada@example.com", "write,admin"));

            Assert.Equal(UserCommand.Done, status);
            MockUsers.Verify(u => u.SetRolesAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<string>>()), Times.Never);
            Assert.Contains("ada@example.com has the roles admin, write already; nothing to change.", console.Output);
        }

        [Fact]
        public async Task SetRoles_WhenItWouldRemoveTheLastAdmin_IsRefused()
        {
            User account = Account(new[] { UserRole.Admin });
            ScriptedConsole console = new ScriptedConsole();
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);
            MockUsers.Setup(u => u.SetRolesAsync(account.Id, It.IsAny<IEnumerable<string>>())).ThrowsAsync(new LastAdminException());

            int status = await Command(console).RunAsync(new SetRolesArguments("ada@example.com", "write"));

            Assert.Equal(UserCommand.Refused, status);
            Assert.Contains("This is the only admin; make someone else an admin first. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task SetRoles_WhenNoAccountHasTheEmail_IsRefused()
        {
            ScriptedConsole console = new ScriptedConsole();

            int status = await Command(console).RunAsync(new SetRolesArguments("ada@example.com", "write"));

            Assert.Equal(UserCommand.Refused, status);
            MockUsers.Verify(u => u.SetRolesAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<string>>()), Times.Never);
            Assert.Contains("No account has the email ada@example.com. Nothing changed.", console.Errors);
        }

        [Fact]
        public async Task SetRoles_WhenARoleIsUnknown_IsRefused()
        {
            User account = Account(new[] { UserRole.Write });
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);

            int status = await Command(new ScriptedConsole()).RunAsync(new SetRolesArguments("ada@example.com", "owner"));

            Assert.Equal(UserCommand.Refused, status);
            MockUsers.Verify(u => u.SetRolesAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<string>>()), Times.Never);
        }

        private UserCommand Command(ScriptedConsole console)
        {
            return new UserCommand(MockUsers.Object, MockPasskeys.Object, console);
        }

        private User GivenResettable()
        {
            User account = Account(new[] { UserRole.Write });
            MockUsers.Setup(u => u.GetUserByEmailAsync("ada@example.com")).ReturnsAsync(account);
            MockUsers.Setup(u => u.ResetPasswordAsync(account.Id, Password)).Returns(Task.CompletedTask);
            return account;
        }

        private void GivenPasskeys(Guid userId)
        {
            Passkey laptop = new Passkey
            {
                Id = Guid.NewGuid(),
                Name = "Laptop",
                CreatedAt = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero),
                LastUsedAt = new DateTimeOffset(2026, 12, 17, 19, 5, 0, TimeSpan.FromHours(1)),
            };
            MockPasskeys.Setup(p => p.ListAsync(userId)).ReturnsAsync(new[] { laptop });
        }

        private static User Account(IReadOnlyList<string> roles)
        {
            return new User { Id = Guid.NewGuid(), Email = "ada@example.com", DisplayName = "Ada", Roles = roles };
        }
    }
}
