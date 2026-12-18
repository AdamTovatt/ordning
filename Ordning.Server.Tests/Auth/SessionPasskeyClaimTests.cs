using System.Security.Claims;
using Ordning.Server.Auth;

namespace Ordning.Server.Tests.Auth
{
    /// <summary>
    /// Unit tests for writing and reading the passkey a session was started with.
    /// </summary>
    public class SessionPasskeyClaimTests
    {
        [Fact]
        public void Of_WithNoPasskeyClaim_IsThePassword()
        {
            Assert.Equal(SessionCredential.Password, SessionPasskeyClaim.Of(Array.Empty<Claim>()));
        }

        [Fact]
        public void Of_TheClaimForAPasskey_IsThatPasskey()
        {
            Guid passkeyId = Guid.NewGuid();

            SessionCredential credential = SessionPasskeyClaim.Of(new[] { SessionPasskeyClaim.For(passkeyId) });

            Assert.Equal(SessionCredentialKind.Passkey, credential.Kind);
            Assert.Equal(passkeyId, credential.PasskeyId);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-a-guid")]
        public void Of_WithAPasskeyClaimThatIsNoId_IsUnreadable(string value)
        {
            Assert.Equal(SessionCredential.Unreadable, SessionPasskeyClaim.Of(new[] { new Claim(SessionPasskeyClaim.Type, value) }));
        }
    }
}
