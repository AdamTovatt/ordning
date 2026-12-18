namespace Ordning.Server.RateLimiting
{
    /// <summary>
    /// Marks an endpoint the global limiter leaves alone, so that only the endpoint's own policy limits it. For an endpoint
    /// whose requests come in bursts that would otherwise use up the limit every other request counts against, such as the
    /// photos a list of items loads.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class SkipGlobalRateLimitAttribute : Attribute
    {
        /// <summary>
        /// The key of the global limiter's partition for the endpoints marked to skip it, which limits nothing.
        /// </summary>
        public const string PartitionKey = "skipped";
    }
}
