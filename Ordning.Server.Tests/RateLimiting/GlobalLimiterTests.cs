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
        public void AttemptAcquire_UnderThePhotosPolicy_NeverRunsOut()
        {
            // Arrange
            HttpContext photoRequest = RequestUnder(RateLimitPolicies.Photos, userName: null);

            // Act & Assert
            for (int request = 0; request < GlobalPermitLimit * 3; request++)
            {
                using RateLimitLease lease = GlobalLimiter.AttemptAcquire(photoRequest);
                Assert.True(lease.IsAcquired, $"Photo request {request + 1} was refused.");
            }
        }

        [Fact]
        public void AttemptAcquire_UnderAnotherPolicy_RunsOutAtTheGlobalLimit()
        {
            // Arrange
            HttpContext request = RequestUnder(RateLimitPolicies.Lenient, userName: null);

            // Act
            AcquireAll(request, GlobalPermitLimit);
            using RateLimitLease overTheLimit = GlobalLimiter.AttemptAcquire(request);

            // Assert
            Assert.False(overTheLimit.IsAcquired);
        }

        [Fact]
        public void AttemptAcquire_WhenAUserIsNamedAsThePhotosPartition_StillRunsOutAtTheGlobalLimit()
        {
            // Arrange: the user's name is the photos partition's key, so without the user: prefix the two would share it.
            using RateLimitLease photoLease = GlobalLimiter.AttemptAcquire(RequestUnder(RateLimitPolicies.Photos, userName: null));
            HttpContext request = RequestUnder(RateLimitPolicies.Lenient, userName: $"policy:{RateLimitPolicies.Photos}");

            // Act
            AcquireAll(request, GlobalPermitLimit);
            using RateLimitLease overTheLimit = GlobalLimiter.AttemptAcquire(request);

            // Assert
            Assert.False(overTheLimit.IsAcquired);
        }

        private void AcquireAll(HttpContext request, int count)
        {
            for (int index = 0; index < count; index++)
            {
                using RateLimitLease lease = GlobalLimiter.AttemptAcquire(request);
                Assert.True(lease.IsAcquired, $"Request {index + 1} was refused before the limit.");
            }
        }

        private static HttpContext RequestUnder(string policyName, string? userName)
        {
            DefaultHttpContext context = new DefaultHttpContext();
            context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new EnableRateLimitingAttribute(policyName)), policyName));
            context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.7");
            if (userName != null)
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, userName) }, authenticationType: "test"));
            }

            return context;
        }
    }
}
