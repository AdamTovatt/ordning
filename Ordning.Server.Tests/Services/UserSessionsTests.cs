using System.Security.Claims;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for what UserSessions reads back from a session's claims.
    /// </summary>
    public class UserSessionsTests
    {
        [Fact]
        public void CredentialOf_WithNoPasskeyClaim_IsThePassword()
        {
            Assert.Equal(SessionCredential.Password, UserSessions.CredentialOf(Array.Empty<Claim>()));
        }

        [Fact]
        public void CredentialOf_WithAPasskeyClaim_IsThatPasskey()
        {
            Guid passkeyId = Guid.NewGuid();

            SessionCredential credential = UserSessions.CredentialOf(new[] { new Claim(UserSessions.PasskeyClaimType, passkeyId.ToString()) });

            Assert.Equal(SessionCredentialKind.Passkey, credential.Kind);
            Assert.Equal(passkeyId, credential.PasskeyId);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-a-guid")]
        public void CredentialOf_WithAPasskeyClaimThatIsNoId_IsUnreadable(string value)
        {
            Assert.Equal(SessionCredential.Unreadable, UserSessions.CredentialOf(new[] { new Claim(UserSessions.PasskeyClaimType, value) }));
        }
    }
}
