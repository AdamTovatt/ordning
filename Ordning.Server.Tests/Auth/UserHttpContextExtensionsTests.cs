using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Ordning.Server.Auth;

namespace Ordning.Server.Tests.Auth
{
    /// <summary>
    /// Unit tests for reading the signed-in user's account id from a request.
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

        private static HttpContext RequestBy(string subject)
        {
            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, subject) }, "Bearer");
            return new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        }
    }
}
