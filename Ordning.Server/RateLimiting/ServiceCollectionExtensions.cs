using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.RateLimiting;

namespace Ordning.Server.RateLimiting
{
    /// <summary>
    /// Extension methods for configuring rate limiting services.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Adds and configures rate limiting services to the service collection: the default, strict, very
        /// strict, lenient and photos policies and a global limiter, each with a window per caller
        /// (<see cref="RateLimitCaller"/>). The global limiter skips endpoints marked
        /// <see cref="SkipGlobalRateLimitAttribute"/>. The pipeline runs the limiter after authentication, so a
        /// signed-in caller is known.
        /// </summary>
        /// <param name="services">The service collection to add rate limiting to.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddRateLimiting(this IServiceCollection services)
        {
            services.AddRateLimiter(options =>
            {
                AddPerCallerPolicy(options, RateLimitPolicies.Default, permitsPerMinute: 60);
                AddPerCallerPolicy(options, RateLimitPolicies.Strict, permitsPerMinute: 30);
                AddPerCallerPolicy(options, RateLimitPolicies.VeryStrict, permitsPerMinute: 10);
                AddPerCallerPolicy(options, RateLimitPolicies.Lenient, permitsPerMinute: 120);

                // A photo request carries no JWT, so it counts against its client address's window.
                AddPerCallerPolicy(options, RateLimitPolicies.Photos, permitsPerMinute: 1000);

                // Custom rejection handler
                options.OnRejected = async (context, cancellationToken) =>
                {
                    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    await context.HttpContext.Response.WriteAsync("Rate limit exceeded. Please try again later.", cancellationToken);
                };

                // Every request, whatever its endpoint's policy, except one to an endpoint marked [SkipGlobalRateLimit],
                // which only its own policy limits. Every caller's key has a prefix naming its kind, so none is the
                // skipped partition's.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                {
                    if (httpContext.GetEndpoint()?.Metadata.GetMetadata<SkipGlobalRateLimitAttribute>() != null)
                    {
                        return RateLimitPartition.GetNoLimiter(SkipGlobalRateLimitAttribute.PartitionKey);
                    }

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: RateLimitCaller.KeyOf(httpContext),
                        factory: _ => WindowOf(permitsPerMinute: 100));
                });
            });

            return services;
        }

        private static void AddPerCallerPolicy(RateLimiterOptions options, string policyName, int permitsPerMinute)
        {
            options.AddPolicy(policyName, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: RateLimitCaller.KeyOf(httpContext),
                    factory: _ => WindowOf(permitsPerMinute)));
        }

        private static FixedWindowRateLimiterOptions WindowOf(int permitsPerMinute)
        {
            return new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
            };
        }
    }
}
