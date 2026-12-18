using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using EasyReasy.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// The three places the server's pipeline order matters (Hosting/WebHostSetup): the client's address read
    /// from the trusted proxies before anything counts by address, the rate limits after authentication, and
    /// the exception answers inside EasyReasy.Auth's sign-in delay.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class PipelineOrderTests : WebHostTestBase
    {
        private const int GlobalPermitsPerMinute = 100;
        private const int StrictPermitsPerMinute = 30;
        private const string AccountGonePath = "/test/account-gone";

        [Fact]
        public async Task GlobalLimit_CountsEachClientBehindTheProxiesSeparately()
        {
            using (HttpClient first = ClientBehindTheProxies(IPAddress.Parse("203.0.113.7")))
            using (HttpClient second = ClientBehindTheProxies(IPAddress.Parse("198.51.100.9")))
            {
                for (int request = 0; request < GlobalPermitsPerMinute; request++)
                {
                    Assert.Equal(HttpStatusCode.NoContent, (await SignOutAsync(first)).StatusCode);
                }

                Assert.Equal(HttpStatusCode.TooManyRequests, (await SignOutAsync(first)).StatusCode);
                Assert.Equal(HttpStatusCode.NoContent, (await SignOutAsync(second)).StatusCode);
            }
        }

        [Fact]
        public async Task StrictLimit_CountsEachSignedInAccountSeparately()
        {
            AuthResponse ada = await SignInAsAdminAsync("ada@example.com");
            AuthResponse bea = await SignInAsAdminAsync("bea@example.com");

            // Refused before anything is written (not an email), but each counts against the strict window.
            object refused = new { email = "not an email", displayName = "Cy", password = Password };
            for (int request = 0; request < StrictPermitsPerMinute; request++)
            {
                Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/api/User", ada.Token, refused)).StatusCode);
            }

            Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(HttpMethod.Post, "/api/User", ada.Token, refused)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/api/User", bea.Token, refused)).StatusCode);
        }

        [Fact]
        public async Task WrongCurrentPasswords_SlowTheCallersLaterRequests()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);
            object wrong = new { currentPassword = "not the password", newPassword = "a brand new password" };

            // EasyReasy.Auth's defaults: ten failures are free, and the eleventh delays the next request by half
            // a second.
            for (int guess = 0; guess < 11; guess++)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Put, "/api/User/me/password", session.Token, wrong)).StatusCode);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, "/api/User/me", session.Token);
            stopwatch.Stop();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(450), $"The request after eleven wrong passwords took {stopwatch.Elapsed.TotalMilliseconds} ms, so they went uncounted.");
        }

        [Fact]
        public async Task RefusalsOfAnAccountThatIsGone_DoNotSlowTheCallersLaterRequests()
        {
            // No guess: the caller proved who they were, and their account went while the request ran.
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);

            for (int refusal = 0; refusal < 11; refusal++)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, AccountGonePath, session.Token)).StatusCode);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, "/api/User/me", session.Token);
            stopwatch.Stop();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(stopwatch.Elapsed < TimeSpan.FromMilliseconds(450), $"The request after eleven refusals of a gone account took {stopwatch.Elapsed.TotalMilliseconds} ms, so they were counted as guesses.");
        }

        /// <inheritdoc />
        protected override void MapTestEndpoints(WebApplication app)
        {
            // The services throw this when the signed-in account goes between the session check and their write.
            app.MapGet(AccountGonePath, () => { throw AuthenticatedUserException.AccountGone(); }).RequireAuthorization();
        }

        private async Task<AuthResponse> SignInAsAdminAsync(string email)
        {
            await CreateAccountAsync(email, new[] { UserRole.Admin });
            return await SignInAsync(email);
        }

        private static async Task<HttpResponseMessage> SignOutAsync(HttpClient client)
        {
            // Anonymous and always 204: a request that reaches the limiter and nothing else.
            return await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = "no such token" });
        }
    }
}
