using EasyReasy.Auth;

namespace Ordning.Server.RateLimiting
{
    /// <summary>
    /// Whose window a request counts against: the signed-in account's, else the client address's. Behind the
    /// trusted proxies that address is the client's own (<c>Hosting/TrustedProxies</c>).
    /// </summary>
    public static class RateLimitCaller
    {
        /// <summary>
        /// The partition key of the caller of <paramref name="httpContext"/>.
        /// </summary>
        /// <param name="httpContext">The request, after authentication.</param>
        /// <returns>The key: <c>user:</c> and the account's id, or <c>address:</c> and the client's address.</returns>
        public static string KeyOf(HttpContext httpContext)
        {
            string? userId = httpContext.GetUserId();
            if (userId != null)
            {
                return "user:" + userId;
            }

            return "address:" + (httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        }
    }
}
