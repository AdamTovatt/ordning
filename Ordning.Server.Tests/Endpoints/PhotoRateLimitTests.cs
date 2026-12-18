using System.Net;
using Ordning.Server.Items.Photos;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// The photos policy as the server runs behind the trusted proxies: a window per client address, and outside the
    /// global limit.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class PhotoRateLimitTests : WebHostTestBase
    {
        private const int PhotoPermitsPerMinute = 1000;
        private const int GlobalPermitsPerMinute = 100;

        // Signed with a key the server does not have: refused before any database read, though the limiter has counted it
        // by then.
        private static readonly string ForgedPhotoUrl = new PhotoUrlSigner("a-photo-url-signing-key-the-server-does-not-have", TimeProvider.System)
            .Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl;

        [Fact]
        public async Task GetItemPhoto_PastOneClientsPhotoLimit_RefusesOnlyThatClient()
        {
            using (HttpClient first = ClientBehindTheProxies(IPAddress.Parse("203.0.113.7")))
            using (HttpClient second = ClientBehindTheProxies(IPAddress.Parse("198.51.100.9")))
            {
                // Arrange
                for (int request = 0; request < PhotoPermitsPerMinute; request++)
                {
                    Assert.Equal(HttpStatusCode.Forbidden, (await first.GetAsync(ForgedPhotoUrl)).StatusCode);
                }

                // Act
                HttpResponseMessage firstOverTheLimit = await first.GetAsync(ForgedPhotoUrl);
                HttpResponseMessage secondsFirst = await second.GetAsync(ForgedPhotoUrl);

                // Assert
                Assert.Equal(HttpStatusCode.TooManyRequests, firstOverTheLimit.StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, secondsFirst.StatusCode);
            }
        }

        [Fact]
        public async Task GetItemPhoto_PastTheGlobalLimit_IsStillAnswered()
        {
            using (HttpClient client = ClientBehindTheProxies(IPAddress.Parse("203.0.113.7")))
            {
                // Act & Assert
                for (int request = 0; request <= GlobalPermitsPerMinute; request++)
                {
                    Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ForgedPhotoUrl)).StatusCode);
                }
            }
        }
    }
}
