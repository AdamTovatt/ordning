using System.Globalization;
using System.Security.Claims;
using EasyReasy.Database;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for UserSessionCheck, the one session rule.
    /// </summary>
    public class UserSessionCheckTests
    {
        private static readonly DateTimeOffset ResetAt = new DateTimeOffset(2026, 12, 18, 13, 37, 42, 500, TimeSpan.Zero);

        private Mock<IUserRepository> MockRepository { get; } = new Mock<IUserRepository>();
        private UserSessionCheck Check { get; }
        private Guid UserId { get; } = Guid.NewGuid();

        public UserSessionCheckTests()
        {
            Check = new UserSessionCheck(MockRepository.Object);
        }

        [Fact]
        public async Task CurrentRolesAsync_WhenNeverReset_ReturnsTheCurrentRoles()
        {
            GivenAccount(new[] { UserRole.Admin }, sessionsEndedAt: null);

            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(UserId.ToString(), StartedAt(ResetAt.AddDays(-1)));

            Assert.Equal(new[] { UserRole.Admin }, result);
        }

        [Fact]
        public async Task CurrentRolesAsync_WhenStartedInALaterSecondThanTheReset_ReturnsTheRoles()
        {
            GivenAccount(new[] { UserRole.Write }, ResetAt);

            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(UserId.ToString(), StartedAt(ResetAt.AddSeconds(1)));

            Assert.Equal(new[] { UserRole.Write }, result);
        }

        [Fact]
        public async Task CurrentRolesAsync_WhenStartedBeforeTheReset_ReturnsNull()
        {
            GivenAccount(new[] { UserRole.Write }, ResetAt);

            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(UserId.ToString(), StartedAt(ResetAt.AddMinutes(-5)));

            Assert.Null(result);
        }

        [Fact]
        public async Task CurrentRolesAsync_WhenStartedInTheSameSecondAsTheReset_ReturnsNull()
        {
            GivenAccount(new[] { UserRole.Write }, ResetAt);

            // Kept in whole seconds: half a second after the reset reads as the reset's own second.
            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(UserId.ToString(), StartedAt(ResetAt.AddMilliseconds(400)));

            Assert.Null(result);
        }

        [Fact]
        public async Task CurrentRolesAsync_WhenTheAccountIsGone_ReturnsNull()
        {
            MockRepository.Setup(r => r.GetSessionStateAsync(UserId, It.IsAny<IDbSession?>())).ReturnsAsync((UserSessionState?)null);

            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(UserId.ToString(), StartedAt(ResetAt));

            Assert.Null(result);
        }

        [Fact]
        public async Task CurrentRolesAsync_WhenTheSessionSaysNotWhenItStarted_ReturnsNullWithoutLookingItUp()
        {
            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(UserId.ToString(), Array.Empty<Claim>());

            Assert.Null(result);
            MockRepository.Verify(r => r.GetSessionStateAsync(It.IsAny<Guid>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("not-a-guid")]
        public async Task CurrentRolesAsync_WhenTheSubjectIsNoAccountId_ReturnsNull(string? subject)
        {
            // Any id read would find an account, so only the subject check can refuse.
            MockRepository
                .Setup(r => r.GetSessionStateAsync(It.IsAny<Guid>(), It.IsAny<IDbSession?>()))
                .ReturnsAsync(new UserSessionState { Roles = new[] { UserRole.Admin }, SessionsEndedAt = null });

            IReadOnlyList<string>? result = await Check.CurrentRolesAsync(subject, StartedAt(ResetAt));

            Assert.Null(result);
            MockRepository.Verify(r => r.GetSessionStateAsync(It.IsAny<Guid>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        private void GivenAccount(IReadOnlyList<string> roles, DateTimeOffset? sessionsEndedAt)
        {
            MockRepository
                .Setup(r => r.GetSessionStateAsync(UserId, It.IsAny<IDbSession?>()))
                .ReturnsAsync(new UserSessionState { Roles = roles, SessionsEndedAt = sessionsEndedAt });
        }

        private static Claim[] StartedAt(DateTimeOffset startedAt)
        {
            string value = startedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            return new[] { new Claim(UserSessions.StartedAtClaimType, value) };
        }
    }
}
