using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Dapper;
using EasyReasy.Auth;
using EasyReasy.Database;
using Microsoft.IdentityModel.JsonWebTokens;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// The session rule through the server's pipeline: signing in by email, the account's current roles on every
    /// request and every refresh, and a reset or a deleted account ending its sessions at once.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class SessionEndpointsTests : WebHostTestBase
    {
        [Fact]
        public async Task SignIn_ByEmailInAnyCase_StartsASessionForTheAccount()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });

            AuthResponse session = await SignInAsync("ADA@example.com");

            HttpResponseMessage response = await SendAsync(HttpMethod.Get, "/api/User/me", session.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(ada.Id, (await response.Content.ReadFromJsonAsync<User>())!.Id);
        }

        [Fact]
        public async Task SignIn_WithTheWrongPassword_IsRefused()
        {
            await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });

            HttpResponseMessage response = await Client.PostAsJsonAsync("/api/auth/login", new { username = "ada@example.com", password = "not the password" });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task GetAllUsers_WhenAdminIsGivenMidSession_IsAllowedOnTheNextRequest()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, "/api/User", session.Token)).StatusCode);

            await UseUsersAsync(users => users.SetRolesAsync(ada.Id, new[] { UserRole.Admin, UserRole.Write }));

            Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/User", session.Token)).StatusCode);
        }

        [Fact]
        public async Task Refresh_AfterARoleChange_PutsTheCurrentRolesOnTheNewToken()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);
            await UseUsersAsync(users => users.SetRolesAsync(ada.Id, new[] { UserRole.Admin, UserRole.Write }));

            HttpResponseMessage response = await PostRefreshAsync(session.RefreshToken!);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AuthResponse refreshed = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;

            JsonWebToken token = new JsonWebTokenHandler().ReadJsonWebToken(refreshed.Token);
            string[] roles = token.Claims.Where(claim => claim.Type is "role" or ClaimTypes.Role).Select(claim => claim.Value).Order().ToArray();
            Assert.True(roles.Length > 0, $"The refreshed token carries no role claim; its claims: {string.Join(", ", token.Claims.Select(claim => claim.Type))}");
            Assert.Equal(new[] { UserRole.Admin, UserRole.Write }, roles);
        }

        [Fact]
        public async Task GetMe_AfterAReset_IsRefusedAndSoIsTheRefresh()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/User/me", session.Token)).StatusCode);

            await UseUsersAsync(users => users.ResetPasswordAsync(ada.Id, "a brand new password"));

            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/User/me", session.Token)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(session.RefreshToken!)).StatusCode);
        }

        [Fact]
        public async Task GetMe_AfterTheAccountIsDeleted_IsRefusedWithABearerChallenge()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);

            await using (IDbSession dbSession = await SessionFactory.CreateSessionAsync())
            {
                await dbSession.Connection.ExecuteAsync("DELETE FROM user_account WHERE id = @id", new { id = ada.Id });
            }

            HttpResponseMessage response = await SendAsync(HttpMethod.Get, "/api/User/me", session.Token);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            // The browser takes a 401 as its session's end only with this challenge (authFetch.ts).
            Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(session.RefreshToken!)).StatusCode);
        }
    }
}
