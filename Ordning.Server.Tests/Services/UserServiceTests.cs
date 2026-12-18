using EasyReasy.Auth;
using EasyReasy.Database;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for UserService. Its transactions and the admins' lock are tested against the database in
    /// UserServiceIntegrationTests.
    /// </summary>
    public class UserServiceTests
    {
        private const string CurrentPassword = "the current one";
        private const string NewPassword = "the new password";

        private static readonly IPasswordHasher Hasher = new SecurePasswordHasher();
        private static readonly string CurrentHash = Hasher.HashPassword(CurrentPassword);

        private Mock<IUserRepository> MockUsers { get; } = new Mock<IUserRepository>();
        private Mock<IUserLoginRepository> MockLogins { get; } = new Mock<IUserLoginRepository>();
        private Mock<IUserSessionStore> MockSessions { get; } = new Mock<IUserSessionStore>();

        // The real hasher, watched, so a test can see what was checked against what.
        private Mock<IPasswordHasher> SpyHasher { get; } = new Mock<IPasswordHasher>();
        private DecoyPasswordHash Decoy { get; } = new DecoyPasswordHash(Hasher);
        private UserService Service { get; }
        private User Account { get; } = new User { Id = Guid.NewGuid(), Email = "ada@example.com", DisplayName = "Ada", Roles = new[] { UserRole.Admin } };

        public UserServiceTests()
        {
            SpyHasher.Setup(h => h.HashPassword(It.IsAny<string>())).Returns((string password) => Hasher.HashPassword(password));
            SpyHasher.Setup(h => h.ValidatePassword(It.IsAny<string>(), It.IsAny<string>())).Returns((string password, string hash) => Hasher.ValidatePassword(password, hash));
            MockUsers.Setup(r => r.CreateSessionWithTransactionAsync()).ReturnsAsync(new Mock<IDbSession>().Object);
            Service = new UserService(MockUsers.Object, MockLogins.Object, MockSessions.Object, SpyHasher.Object, Decoy, TimeProvider.System);
        }

        [Fact]
        public async Task ValidateCredentialsAsync_WhenThePasswordIsTheAccounts_ReturnsTheAccount()
        {
            GivenLogin();

            User? result = await Service.ValidateCredentialsAsync(Account.Email, CurrentPassword);

            Assert.Same(Account, result);
        }

        [Fact]
        public async Task ValidateCredentialsAsync_WhenThePasswordIsWrong_ReturnsNull()
        {
            GivenLogin();

            Assert.Null(await Service.ValidateCredentialsAsync(Account.Email, "not the password"));
        }

        [Fact]
        public async Task ValidateCredentialsAsync_WhenNoAccountHasTheEmail_ChecksTheDecoyHashAndReturnsNull()
        {
            Assert.Null(await Service.ValidateCredentialsAsync("nobody@example.com", CurrentPassword));

            // The hasher's time, as for a real account, so the timing tells no one the email has none.
            SpyHasher.Verify(h => h.ValidatePassword(CurrentPassword, Decoy.Value), Times.Once);
        }

        [Fact]
        public async Task ValidateCredentialsAsync_WhenLongerThanTheHasherTakes_ReturnsNullWithoutLookingItUp()
        {
            Assert.Null(await Service.ValidateCredentialsAsync(Account.Email, new string('a', PasswordPolicy.MaximumBytes + 1)));
            MockLogins.Verify(r => r.GetCredentialsByEmailAsync(It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task CreateUserAsync_StoresTheEmailAndNameTrimmedWithTheirLogin()
        {
            User created = new User { Id = Guid.NewGuid(), Email = "Ada@Example.com", DisplayName = "Ada", Roles = new[] { UserRole.Write } };
            MockUsers
                .Setup(r => r.CreateAsync("Ada@Example.com", "Ada", It.IsAny<IReadOnlyList<string>>(), It.IsAny<IDbSession?>()))
                .ReturnsAsync(created);

            User result = await Service.CreateUserAsync("  Ada@Example.com ", " Ada ", NewPassword, new[] { UserRole.Write });

            Assert.Same(created, result);
            MockUsers.Verify(r => r.CreateAsync("Ada@Example.com", "Ada", It.Is<IReadOnlyList<string>>(roles => roles.SequenceEqual(new[] { UserRole.Write })), It.IsNotNull<IDbSession>()), Times.Once);
            MockLogins.Verify(r => r.CreateLoginAsync(
                created.Id,
                UserLoginRepository.LocalProvider,
                "Ada@Example.com",
                It.Is<string>(hash => Hasher.ValidatePassword(NewPassword, hash)),
                It.IsNotNull<IDbSession>()), Times.Once);
        }

        public static TheoryData<string, string, string, string[]> RefusedAccounts => new TheoryData<string, string, string, string[]>
        {
            { "not an email", "Ada", NewPassword, Array.Empty<string>() },
            { "ada@example.com", "   ", NewPassword, Array.Empty<string>() },
            { "ada@example.com", "Ada", "short", Array.Empty<string>() },
            { "ada@example.com", "Ada", NewPassword, new[] { "owner" } },
        };

        [Theory]
        [MemberData(nameof(RefusedAccounts))]
        public async Task CreateUserAsync_WhenAFieldIsRefused_ThrowsBeforeOpeningATransaction(string email, string displayName, string password, string[] roles)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => Service.CreateUserAsync(email, displayName, password, roles));

            MockUsers.Verify(r => r.CreateSessionWithTransactionAsync(), Times.Never);
            SpyHasher.Verify(h => h.HashPassword(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task UpdatePasswordAsync_WhenTheCurrentPasswordIsWrong_ChangesNothing()
        {
            GivenLogin();

            await Assert.ThrowsAsync<WrongCurrentPasswordException>(
                () => Service.UpdatePasswordAsync(Account.Id, "family-1", "not the password", NewPassword));

            MockLogins.Verify(r => r.UpdateCredentialAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
            MockSessions.Verify(s => s.InvalidateOtherFamiliesAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
        }

        [Fact]
        public async Task UpdatePasswordAsync_WhenTheLoginGoesAfterTheCheck_ThrowsAuthenticatedUserExceptionAndEndsNothing()
        {
            GivenLogin();
            MockLogins
                .Setup(r => r.UpdateCredentialAsync(Account.Id, UserLoginRepository.LocalProvider, It.IsAny<string>(), null))
                .ReturnsAsync(false);

            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.UpdatePasswordAsync(Account.Id, "family-1", CurrentPassword, NewPassword));

            MockSessions.Verify(s => s.InvalidateOtherFamiliesAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
        }

        [Fact]
        public async Task UpdatePasswordAsync_WhenTheNewPasswordBreaksThePolicy_ChangesNothing()
        {
            GivenLogin();

            await Assert.ThrowsAsync<ArgumentException>(() => Service.UpdatePasswordAsync(Account.Id, "family-1", CurrentPassword, "short"));

            MockLogins.Verify(r => r.UpdateCredentialAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task UpdatePasswordAsync_StoresTheNewHashAndEndsEveryOtherSession()
        {
            GivenLogin();
            string? storedHash = null;
            MockLogins
                .Setup(r => r.UpdateCredentialAsync(Account.Id, UserLoginRepository.LocalProvider, It.IsAny<string>(), null))
                .Callback((Guid _, string _, string hash, IDbSession? _) => storedHash = hash)
                .ReturnsAsync(true);

            await Service.UpdatePasswordAsync(Account.Id, "family-1", CurrentPassword, NewPassword);

            Assert.NotNull(storedHash);
            Assert.True(Hasher.ValidatePassword(NewPassword, storedHash));
            MockSessions.Verify(s => s.InvalidateOtherFamiliesAsync(Account.Id.ToString(), "family-1"), Times.Once);
        }

        [Fact]
        public async Task CheckCurrentPasswordAsync_WhenTheAccountIsGone_ThrowsAuthenticatedUserException()
        {
            await Assert.ThrowsAsync<AuthenticatedUserException>(() => Service.CheckCurrentPasswordAsync(Guid.NewGuid(), CurrentPassword));
        }

        [Fact]
        public async Task ResetPasswordAsync_WhenTheAccountHasNoPasswordLogin_ReturnsFalseAndEndsNothing()
        {
            bool result = await Service.ResetPasswordAsync(Account.Id, NewPassword);

            Assert.False(result);
            MockUsers.Verify(r => r.EndSessionsAsync(It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<IDbSession?>()), Times.Never);
            MockSessions.Verify(s => s.InvalidateOtherFamiliesAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
        }

        [Fact]
        public async Task SetRolesAsync_WhenItTakesAdminFromTheLastAdmin_ThrowsAndWritesNothing()
        {
            GivenAccount(adminIds: new[] { Account.Id });

            await Assert.ThrowsAsync<LastAdminException>(() => Service.SetRolesAsync(Account.Id, new[] { UserRole.Write }));

            MockUsers.Verify(r => r.UpdateRolesAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task SetRolesAsync_WhenAnotherAdminRemains_TakesAdmin()
        {
            GivenAccount(adminIds: new[] { Account.Id, Guid.NewGuid() });
            MockUsers.Setup(r => r.UpdateRolesAsync(Account.Id, It.IsAny<IReadOnlyList<string>>(), It.IsAny<IDbSession?>())).ReturnsAsync(true);

            bool result = await Service.SetRolesAsync(Account.Id, new[] { UserRole.Write });

            Assert.True(result);
            MockUsers.Verify(r => r.UpdateRolesAsync(Account.Id, It.Is<IReadOnlyList<string>>(roles => roles.SequenceEqual(new[] { UserRole.Write })), It.IsAny<IDbSession?>()), Times.Once);
        }

        [Fact]
        public async Task SetRolesAsync_WhenTheLastAdminKeepsAdmin_SetsTheRoles()
        {
            GivenAccount(adminIds: new[] { Account.Id });
            MockUsers.Setup(r => r.UpdateRolesAsync(Account.Id, It.IsAny<IReadOnlyList<string>>(), It.IsAny<IDbSession?>())).ReturnsAsync(true);

            bool result = await Service.SetRolesAsync(Account.Id, new[] { UserRole.Write, UserRole.Admin });

            Assert.True(result);
            MockUsers.Verify(r => r.UpdateRolesAsync(Account.Id, It.Is<IReadOnlyList<string>>(roles => roles.SequenceEqual(new[] { UserRole.Admin, UserRole.Write })), It.IsAny<IDbSession?>()), Times.Once);
        }

        [Fact]
        public async Task SetRolesAsync_WhenTheAccountDoesNotExist_ReturnsFalseAndWritesNothing()
        {
            MockUsers.Setup(r => r.LockAdminIdsAsync(It.IsAny<IDbSession>())).ReturnsAsync(Array.Empty<Guid>());

            bool result = await Service.SetRolesAsync(Guid.NewGuid(), new[] { UserRole.Write });

            Assert.False(result);
            MockUsers.Verify(r => r.UpdateRolesAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task SetRolesAsync_WhenARoleIsUnknown_ThrowsBeforeTouchingTheDatabase()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => Service.SetRolesAsync(Account.Id, new[] { "owner" }));

            MockUsers.Verify(r => r.CreateSessionWithTransactionAsync(), Times.Never);
        }

        private void GivenLogin()
        {
            MockUsers.Setup(r => r.GetByIdAsync(Account.Id, It.IsAny<IDbSession?>())).ReturnsAsync(Account);
            MockLogins
                .Setup(r => r.GetCredentialsByEmailAsync(Account.Email, It.IsAny<IDbSession?>()))
                .ReturnsAsync(new UserCredentials { User = Account, PasswordHash = CurrentHash });
        }

        private void GivenAccount(IReadOnlyList<Guid> adminIds)
        {
            MockUsers.Setup(r => r.LockAdminIdsAsync(It.IsAny<IDbSession>())).ReturnsAsync(adminIds);
            MockUsers.Setup(r => r.GetByIdAsync(Account.Id, It.IsAny<IDbSession?>())).ReturnsAsync(Account);
        }
    }
}
