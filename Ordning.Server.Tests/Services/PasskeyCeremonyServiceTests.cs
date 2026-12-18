using EasyReasy.Auth;
using EasyReasy.Auth.Testing;
using EasyReasy.Database;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for what PasskeyCeremonyService does when its repository refuses, with EasyReasy.Auth's real
    /// options and verification. The ceremonies end to end are tested in PasskeyEndpointsTests.
    /// </summary>
    public class PasskeyCeremonyServiceTests
    {
        private const string Origin = "https://ordning.example";
        private const string Password = "correct horse battery";

        private static readonly User Account = new User { Id = Guid.NewGuid(), Email = "ada@example.com", DisplayName = "Ada", Roles = Array.Empty<string>() };

        private Mock<IPasskeyRepository> MockPasskeys { get; } = new Mock<IPasskeyRepository>();
        private Mock<IUserService> MockUsers { get; } = new Mock<IUserService>();
        private PasskeyCeremonyService Service { get; }

        public PasskeyCeremonyServiceTests()
        {
            WebAuthnRelyingParty relyingParty = new WebAuthnRelyingParty("ordning.example", "Ordning", new[] { Origin });
            MockUsers.Setup(u => u.CheckCurrentPasswordAsync(Account.Id, Password)).ReturnsAsync(Account);
            MockPasskeys.Setup(r => r.GetForUserAsync(Account.Id, It.IsAny<IDbSession?>())).ReturnsAsync(Array.Empty<StoredPasskey>());
            Service = new PasskeyCeremonyService(
                MockPasskeys.Object,
                MockUsers.Object,
                new PasskeyChallenges(TimeProvider.System),
                new WebAuthnOptionsGenerator(relyingParty),
                new WebAuthnVerifier(relyingParty),
                new UserSessions(Mock.Of<IRefreshTokenService>(), Mock.Of<IJwtTokenService>()),
                TimeProvider.System,
                NullLogger<PasskeyCeremonyService>.Instance);
        }

        [Fact]
        public async Task AddAsync_WhenThePasskeyIsStoredAlready_ThrowsDuplicatePasskeyException()
        {
            // The software authenticator makes one passkey and will not make it twice, so the clash is the
            // repository's to report, as its unique index does.
            MockPasskeys.Setup(r => r.InsertAsync(It.IsAny<StoredPasskey>(), It.IsAny<IDbSession?>())).ReturnsAsync(false);
            PasskeyRegistrationCeremony ceremony = await Service.BeginAddingAsync(Account.Id, Password);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                WebAuthnTestRegistration registration = authenticator.Register(ceremony.Options, Origin);

                await Assert.ThrowsAsync<DuplicatePasskeyException>(
                    () => Service.AddAsync(Account.Id, ceremony.CeremonyId, registration.Response, "Laptop"));
            }
        }

        [Fact]
        public async Task AddAsync_WhenTheAnswerDoesNotVerify_IsRefusedAndStoresNothing()
        {
            // Answered at a host the site's domain covers, as a browser allows, but not the origin the server takes.
            PasskeyRegistrationCeremony ceremony = await Service.BeginAddingAsync(Account.Id, Password);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                WebAuthnTestRegistration registration = authenticator.Register(ceremony.Options, "https://other.ordning.example");

                InvalidUserInputException refused = await Assert.ThrowsAsync<InvalidUserInputException>(
                    () => Service.AddAsync(Account.Id, ceremony.CeremonyId, registration.Response, "Laptop"));

                Assert.Equal("The passkey could not be added: the browser's answer did not verify.", refused.Message);
                MockPasskeys.Verify(r => r.InsertAsync(It.IsAny<StoredPasskey>(), It.IsAny<IDbSession?>()), Times.Never);
            }
        }
    }
}
