using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ordning.Server.RateLimiting;

namespace Ordning.Server.Tests.RateLimiting
{
    /// <summary>
    /// Unit tests for the global limiter <c>AddRateLimiting</c> configures.
    /// </summary>
    public class GlobalLimiterTests
    {
        private const int GlobalPermitLimit = 100;

        private PartitionedRateLimiter<HttpContext> GlobalLimiter { get; }

        public GlobalLimiterTests()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddRateLimiting();
            using ServiceProvider provider = services.BuildServiceProvider();
            GlobalLimiter = provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter
                ?? throw new InvalidOperationException("AddRateLimiting configures no global limiter.");
        }

        [Fact]
        public void AttemptAcquire_ForAnEndpointMarkedToSkipIt_NeverRunsOut()
        {
            // Arrange
            HttpContext photoRequest = RequestTo(skipsGlobalLimit: true, userId: null);

            // Act & Assert
            for (int request = 0; request < GlobalPermitLimit * 3; request++)
            {
                using RateLimitLease lease = GlobalLimiter.AttemptAcquire(photoRequest);
                Assert.True(lease.IsAcquired, $"Photo request {request + 1} was refused.");
            }
        }

        [Fact]
        public void AttemptAcquire_ForAnEndpointNotMarkedToSkipIt_RunsOutAtTheGlobalLimit()
        {
            // Arrange: under the photos policy too, so only the marker can be what spares a photo request.
            HttpContext request = RequestTo(skipsGlobalLimit: false, userId: null);

            // Act
            AcquireAll(request, GlobalPermitLimit);
            using RateLimitLease overTheLimit = GlobalLimiter.AttemptAcquire(request);

            // Assert
            Assert.False(overTheLimit.IsAcquired);
        }

        [Fact]
        public void AttemptAcquire_ForAUserWhoseIdIsTheSkippedPartitionsKey_StillRunsOutAtTheGlobalLimit()
        {
            // Arrange: a caller whose key was the skipped partition's would share its limiter, which limits nothing.
            using RateLimitLease skippedLease = GlobalLimiter.AttemptAcquire(RequestTo(skipsGlobalLimit: true, userId: null));
            HttpContext request = RequestTo(skipsGlobalLimit: false, userId: SkipGlobalRateLimitAttribute.PartitionKey);

            // Act
            AcquireAll(request, GlobalPermitLimit);
            using RateLimitLease overTheLimit = GlobalLimiter.AttemptAcquire(request);

            // Assert
            Assert.False(overTheLimit.IsAcquired);
        }

        [Fact]
        public void AttemptAcquire_ForTwoAccountsFromOneAddress_CountsEachSeparately()
        {
            // Arrange: both from the same address, so only their accounts tell them apart.
            HttpContext first = RequestTo(skipsGlobalLimit: false, userId: Guid.NewGuid().ToString());
            HttpContext second = RequestTo(skipsGlobalLimit: false, userId: Guid.NewGuid().ToString());

            // Act
            AcquireAll(first, GlobalPermitLimit);
            using RateLimitLease firstOverTheLimit = GlobalLimiter.AttemptAcquire(first);
            using RateLimitLease secondsFirst = GlobalLimiter.AttemptAcquire(second);

            // Assert
            Assert.False(firstOverTheLimit.IsAcquired);
            Assert.True(secondsFirst.IsAcquired);
        }

        private void AcquireAll(HttpContext request, int count)
        {
            for (int index = 0; index < count; index++)
            {
                using RateLimitLease lease = GlobalLimiter.AttemptAcquire(request);
                Assert.True(lease.IsAcquired, $"Request {index + 1} was refused before the limit.");
            }
        }

        private static DefaultHttpContext RequestTo(bool skipsGlobalLimit, string? userId)
        {
            List<object> metadata = new List<object> { new EnableRateLimitingAttribute(RateLimitPolicies.Photos) };
            if (skipsGlobalLimit)
            {
                metadata.Add(new SkipGlobalRateLimitAttribute());
            }

            DefaultHttpContext context = new DefaultHttpContext();
            context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), "photo"));
            context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.7");
            if (userId != null)
            {
                // Signed in as RateLimitCaller reads it: by the account's id.
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, authenticationType: "Bearer"));
            }

            return context;
        }
    }
}
