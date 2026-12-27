using System.Security.Claims;
using EasyReasy.Auth;
using Microsoft.AspNetCore.Http;
using Ordning.Server.Auth;

namespace Ordning.Server.Tests.Auth
{
    /// <summary>
    /// Unit tests for reading the signed-in user's account id and session family from a request.
    /// </summary>
    public class UserHttpContextExtensionsTests
    {
        [Fact]
        public void GetUserGuid_WhenTheSubjectIsAnAccountId_ReturnsIt()
        {
            Guid userId = Guid.NewGuid();

            Assert.Equal(userId, RequestBy(userId.ToString()).GetUserGuid());
        }

        [Fact]
        public void GetUserGuid_WhenThereIsNoSubject_ThrowsAuthenticatedUserException()
        {
            AuthenticatedUserException exception = Assert.Throws<AuthenticatedUserException>(() => new DefaultHttpContext().GetUserGuid());

            Assert.Equal("Missing authenticated user id.", exception.Message);
        }

        [Fact]
        public void GetUserGuid_WhenTheSubjectIsNoAccountId_ThrowsAuthenticatedUserException()
        {
            AuthenticatedUserException exception = Assert.Throws<AuthenticatedUserException>(() => RequestBy("not-a-guid").GetUserGuid());

            Assert.Equal("Invalid authenticated user id.", exception.Message);
        }

        [Fact]
        public void GetSessionFamilyId_WhenTheTokenNamesAFamily_ReturnsIt()
        {
            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim(EasyReasyClaimTypes.RefreshFamilyId, "family-1") }, "Bearer");
            HttpContext request = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

            Assert.Equal("family-1", request.GetSessionFamilyId());
        }

        [Fact]
        public void GetSessionFamilyId_WhenTheTokenNamesNone_ThrowsAuthenticatedUserException()
        {
            AuthenticatedUserException exception = Assert.Throws<AuthenticatedUserException>(() => RequestBy(Guid.NewGuid().ToString()).GetSessionFamilyId());

            Assert.Equal("Missing session family.", exception.Message);
        }

        private static DefaultHttpContext RequestBy(string subject)
        {
            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, subject) }, "Bearer");
            return new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        }
    }
}
