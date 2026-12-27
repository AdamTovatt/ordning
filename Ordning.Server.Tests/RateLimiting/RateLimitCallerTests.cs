using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Ordning.Server.RateLimiting;

namespace Ordning.Server.Tests.RateLimiting
{
    /// <summary>
    /// Unit tests for RateLimitCaller, whose window a request counts against.
    /// </summary>
    public class RateLimitCallerTests
    {
        [Fact]
        public void KeyOf_WhenSignedIn_IsTheAccountsWhateverTheAddress()
        {
            Guid userId = Guid.NewGuid();
            HttpContext fromHome = SignedIn(userId, IPAddress.Parse("203.0.113.7"));
            HttpContext fromWork = SignedIn(userId, IPAddress.Parse("198.51.100.9"));

            Assert.Equal("user:" + userId, RateLimitCaller.KeyOf(fromHome));
            Assert.Equal(RateLimitCaller.KeyOf(fromHome), RateLimitCaller.KeyOf(fromWork));
        }

        [Fact]
        public void KeyOf_WhenAnonymous_IsTheClientAddress()
        {
            DefaultHttpContext context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");

            Assert.Equal("address:203.0.113.7", RateLimitCaller.KeyOf(context));
        }

        [Fact]
        public void KeyOf_NeverMistakesAnAddressForAnAccount()
        {
            DefaultHttpContext anonymous = new DefaultHttpContext();
            anonymous.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
            Guid userId = Guid.NewGuid();

            Assert.NotEqual(RateLimitCaller.KeyOf(anonymous), RateLimitCaller.KeyOf(SignedIn(userId, IPAddress.Parse("203.0.113.7"))));
        }

        private static DefaultHttpContext SignedIn(Guid userId, IPAddress address)
        {
            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "Bearer");
            DefaultHttpContext context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
            context.Connection.RemoteIpAddress = address;
            return context;
        }
    }
}
