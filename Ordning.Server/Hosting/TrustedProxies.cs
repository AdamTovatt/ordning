using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Ordning.Server.Hosting
{
    /// <summary>
    /// The reverse proxies the server believes about who a request came from. Every proxy appends the address it
    /// was reached from to <c>X-Forwarded-For</c>; read from the right, those entries name the client once one
    /// of them is not a trusted proxy. Everything that tells callers apart by address (the sign-in delay, the
    /// rate limits) then sees the client rather than the last proxy.
    /// </summary>
    public static class TrustedProxies
    {
        /// <summary>
        /// The addresses in a <c>TRUSTED_PROXY_ADDRESSES</c> value.
        /// </summary>
        /// <param name="addresses">Comma-separated IP addresses.</param>
        /// <returns>The addresses, in the order given.</returns>
        /// <exception cref="ArgumentException">An entry is not an IP address, or there is none.</exception>
        public static IReadOnlyList<IPAddress> Parse(string addresses)
        {
            List<IPAddress> parsed = new List<IPAddress>();
            foreach (string entry in addresses.Split(',', StringSplitOptions.TrimEntries))
            {
                if (!IPAddress.TryParse(entry, out IPAddress? address))
                {
                    throw new ArgumentException($"'{entry}' in TRUSTED_PROXY_ADDRESSES is not an IP address.");
                }

                parsed.Add(address);
            }

            return parsed;
        }

        /// <summary>
        /// Has <paramref name="options"/> read <c>X-Forwarded-For</c> from <paramref name="proxies"/> alone: a
        /// request from any other address keeps its own, so a client cannot name itself as someone else.
        /// </summary>
        /// <param name="options">The forwarded-headers middleware's options.</param>
        /// <param name="proxies">The trusted proxies, exactly; ASP.NET's own default of trusting loopback goes.</param>
        public static void Configure(ForwardedHeadersOptions options, IReadOnlyList<IPAddress> proxies)
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;

            // Each proxy appends one entry, so there are never more to read than proxies.
            options.ForwardLimit = proxies.Count;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (IPAddress proxy in proxies)
            {
                options.KnownProxies.Add(proxy);
            }
        }
    }
}
