using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Ordning.Server.Hosting;

namespace Ordning.Server.Tests.Hosting
{
    /// <summary>
    /// Unit tests for TrustedProxies: the addresses it reads, and the client address ASP.NET's forwarded-headers
    /// middleware gives a request once configured with them, for a chain of a front proxy, then the host's own
    /// nginx on loopback, then Kestrel.
    /// </summary>
    public class TrustedProxiesTests
    {
        private static readonly IPAddress HostNginx = IPAddress.Loopback;
        private static readonly IPAddress FrontNginx = IPAddress.Parse("198.51.100.10");

        [Fact]
        public void Parse_ReadsEachAddressInOrder()
        {
            Assert.Equal(new[] { HostNginx, FrontNginx }, TrustedProxies.Parse("127.0.0.1, 198.51.100.10"));
        }

        [Theory]
        [InlineData("127.0.0.1,nginx")]
        [InlineData("127.0.0.1,,198.51.100.10")]
        [InlineData(" ")]
        public void Parse_WhenAnEntryIsNoAddress_ThrowsNamingIt(string addresses)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => TrustedProxies.Parse(addresses));

            Assert.EndsWith("in TRUSTED_PROXY_ADDRESSES is not an IP address.", exception.Message);
        }

        [Fact]
        public async Task Configure_ThroughBothProxies_GivesTheClientsAddress()
        {
            IPAddress? seen = await ClientAddressAsync(from: HostNginx, forwardedFor: "203.0.113.7, 198.51.100.10");

            Assert.Equal(IPAddress.Parse("203.0.113.7"), seen);
        }

        [Fact]
        public async Task Configure_WhenTheClientSendsAForwardedForOfItsOwn_IgnoresIt()
        {
            // The front nginx appends to what the client sent, so the made-up entry is left of the real client.
            IPAddress? seen = await ClientAddressAsync(from: HostNginx, forwardedFor: "203.0.113.99, 203.0.113.7, 198.51.100.10");

            Assert.Equal(IPAddress.Parse("203.0.113.7"), seen);
        }

        [Fact]
        public async Task Configure_WhenTheCallerIsNoTrustedProxy_KeepsTheCallersAddress()
        {
            IPAddress untrustedCaller = IPAddress.Parse("198.51.100.50");

            IPAddress? seen = await ClientAddressAsync(from: untrustedCaller, forwardedFor: "203.0.113.7");

            Assert.Equal(untrustedCaller, seen);
        }

        [Fact]
        public async Task Configure_TrustsNoLoopbackAddressItWasNotGiven()
        {
            // ASP.NET trusts loopback by default; with only the front nginx given, ::1 is a caller like any other.
            IPAddress? seen = await ClientAddressAsync(from: IPAddress.IPv6Loopback, forwardedFor: "203.0.113.7", proxies: new[] { FrontNginx });

            Assert.Equal(IPAddress.IPv6Loopback, seen);
        }

        private static async Task<IPAddress?> ClientAddressAsync(IPAddress from, string forwardedFor, IReadOnlyList<IPAddress>? proxies = null)
        {
            ForwardedHeadersOptions options = new ForwardedHeadersOptions();
            TrustedProxies.Configure(options, proxies ?? new[] { HostNginx, FrontNginx });

            IPAddress? seen = null;
            ForwardedHeadersMiddleware middleware = new ForwardedHeadersMiddleware(
                context =>
                {
                    seen = context.Connection.RemoteIpAddress;
                    return Task.CompletedTask;
                },
                NullLoggerFactory.Instance,
                Options.Create(options));

            DefaultHttpContext request = new DefaultHttpContext();
            request.Connection.RemoteIpAddress = from;
            request.Request.Headers["X-Forwarded-For"] = forwardedFor;
            await middleware.Invoke(request);
            return seen;
        }
    }
}
