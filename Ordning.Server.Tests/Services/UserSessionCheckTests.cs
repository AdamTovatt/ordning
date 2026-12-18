using System.Security.Claims;
using EasyReasy.Auth;
using EasyReasy.Database;
using Moq;
using Ordning.Server.Auth;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for UserSessionCheck, the one session rule. Its queries are tested against the database in
    /// RefreshTokenStoreTests and UserRepositoryTests, and the rule end to end in SessionEndpointsTests and
    /// PasskeyEndpointsTests.
    /// </summary>
    public class UserSessionCheckTests
    {
        private const string FamilyId = "family-1";

        private Mock<IUserRepository> MockRepository { get; } = new Mock<IUserRepository>();
        private Mock<IUserSessionStore> MockSessions { get; } = new Mock<IUserSessionStore>();
        private UserSessionCheck Check { get; }
        private Guid UserId { get; } = Guid.NewGuid();

        public UserSessionCheckTests()
        {
            Check = new UserSessionCheck(MockRepository.Object, MockSessions.Object);
        }

        [Fact]
        public async Task RolesForRequestAsync_WhenTheFamilyStands_ReturnsTheCurrentRoles()
        {
            GivenSession(FamilyId, passkeyId: null, new[] { UserRole.Admin });

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), InFamily(FamilyId));

            Assert.Equal(new[] { UserRole.Admin }, result);
        }

        [Fact]
        public async Task RolesForRequestAsync_WhenTheFamilyIsInvalidated_ReturnsNull()
        {
            GivenSession(FamilyId, passkeyId: null, new[] { UserRole.Admin }, familyEnded: true);

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), InFamily(FamilyId));

            Assert.Null(result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(" ")]
        public async Task RolesForRequestAsync_WhenTheTokenNamesNoFamily_ReturnsNullWithoutLookingItUp(string? familyId)
        {
            // Any read would find the session standing, so only the claim check can refuse.
            GivenAnySessionStands();
            Claim[] claims = familyId == null ? Array.Empty<Claim>() : InFamily(familyId);

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), claims);

            Assert.Null(result);
            VerifyNeverLookedUp();
        }

        [Fact]
        public async Task RolesForRefreshAsync_LeavesTheFamilyToTheRotation_AndReturnsTheCurrentRoles()
        {
            GivenSession(familyId: null, passkeyId: null, new[] { UserRole.Write });

            IReadOnlyList<string>? result = await Check.RolesForRefreshAsync(UserId.ToString(), Array.Empty<Claim>());

            Assert.Equal(new[] { UserRole.Write }, result);
            MockSessions.Verify(s => s.FamilyEndedAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task RolesForRequestAsync_WhenTheAccountIsGone_ReturnsNull()
        {
            MockSessions.Setup(s => s.FamilyEndedAsync(FamilyId)).ReturnsAsync(false);
            MockRepository.Setup(r => r.GetSessionStateAsync(UserId, null, It.IsAny<IDbSession?>())).ReturnsAsync((UserSessionState?)null);

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), InFamily(FamilyId));

            Assert.Null(result);
        }

        [Fact]
        public async Task RolesForRequestAsync_WhenItsPasskeyIsStillTheAccounts_ReturnsTheRoles()
        {
            Guid passkeyId = Guid.NewGuid();
            GivenSession(FamilyId, passkeyId, new[] { UserRole.Write });

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), StartedWithPasskey(passkeyId));

            Assert.Equal(new[] { UserRole.Write }, result);
        }

        [Fact]
        public async Task RolesForRequestAsync_WhenItsPasskeyIsGone_ReturnsNull()
        {
            Guid passkeyId = Guid.NewGuid();
            GivenSession(FamilyId, passkeyId, new[] { UserRole.Write }, passkeyRemoved: true);

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), StartedWithPasskey(passkeyId));

            Assert.Null(result);
        }

        [Fact]
        public async Task RolesForRefreshAsync_WhenItsPasskeyIsGone_ReturnsNull()
        {
            Guid passkeyId = Guid.NewGuid();
            GivenSession(familyId: null, passkeyId, new[] { UserRole.Write }, passkeyRemoved: true);
            Claim[] storedClaims = { new Claim(UserSessions.PasskeyClaimType, passkeyId.ToString()) };

            IReadOnlyList<string>? result = await Check.RolesForRefreshAsync(UserId.ToString(), storedClaims);

            Assert.Null(result);
        }

        [Fact]
        public async Task RolesForRequestAsync_WhenItsPasskeyClaimIsUnreadable_ReturnsNullWithoutLookingItUp()
        {
            // Any read would find the session standing, so only the claim check can refuse.
            GivenAnySessionStands();
            Claim[] claims = InFamily(FamilyId).Append(new Claim(UserSessions.PasskeyClaimType, "not-a-guid")).ToArray();

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(UserId.ToString(), claims);

            Assert.Null(result);
            VerifyNeverLookedUp();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("not-a-guid")]
        public async Task RolesForRequestAsync_WhenTheSubjectIsNoAccountId_ReturnsNull(string? subject)
        {
            // Any read would find the session standing, so only the subject check can refuse.
            GivenAnySessionStands();

            IReadOnlyList<string>? result = await Check.RolesForRequestAsync(subject, InFamily(FamilyId));

            Assert.Null(result);
            VerifyNeverLookedUp();
        }

        // familyId null: the refresh path, which asks about no family.
        private void GivenSession(string? familyId, Guid? passkeyId, IReadOnlyList<string> roles, bool familyEnded = false, bool passkeyRemoved = false)
        {
            if (familyId != null)
            {
                MockSessions.Setup(s => s.FamilyEndedAsync(familyId)).ReturnsAsync(familyEnded);
            }

            MockRepository
                .Setup(r => r.GetSessionStateAsync(UserId, passkeyId, It.IsAny<IDbSession?>()))
                .ReturnsAsync(new UserSessionState { Roles = roles, SessionPasskeyRemoved = passkeyRemoved });
        }

        private void GivenAnySessionStands()
        {
            MockSessions.Setup(s => s.FamilyEndedAsync(It.IsAny<string>())).ReturnsAsync(false);
            MockRepository
                .Setup(r => r.GetSessionStateAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<IDbSession?>()))
                .ReturnsAsync(new UserSessionState { Roles = new[] { UserRole.Admin }, SessionPasskeyRemoved = false });
        }

        private void VerifyNeverLookedUp()
        {
            MockSessions.Verify(s => s.FamilyEndedAsync(It.IsAny<string>()), Times.Never);
            MockRepository.Verify(r => r.GetSessionStateAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        private static Claim[] StartedWithPasskey(Guid passkeyId)
        {
            return InFamily(FamilyId).Append(new Claim(UserSessions.PasskeyClaimType, passkeyId.ToString())).ToArray();
        }

        private static Claim[] InFamily(string familyId)
        {
            return new[] { new Claim(EasyReasyClaimTypes.RefreshFamilyId, familyId) };
        }
    }
}
