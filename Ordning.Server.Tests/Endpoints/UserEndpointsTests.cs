using System.Net;
using System.Net.Http.Json;
using EasyReasy.Auth;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// The account endpoints through the server's pipeline, its error answers included.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class UserEndpointsTests : WebHostTestBase
    {
        private const string NewPassword = "a brand new password";

        [Fact]
        public async Task UpdateMyPassword_KeepsThisSessionAndEndsTheOthersAtTheirNextRequest()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse laptop = await SignInAsync(ada.Email);
            AuthResponse phone = await SignInAsync(ada.Email);

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, "/api/User/me/password", laptop.Token, new { currentPassword = Password, newPassword = NewPassword });

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/User/me", laptop.Token)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/User/me", phone.Token)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await PostRefreshAsync(laptop.RefreshToken!)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(phone.RefreshToken!)).StatusCode);
            await SignInAsync(ada.Email, NewPassword);
        }

        [Fact]
        public async Task UpdateMyPassword_WhenTheCurrentPasswordIsWrong_Answers401WithoutABearerChallengeAndChangesNothing()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, "/api/User/me/password", session.Token, new { currentPassword = "not the password", newPassword = NewPassword });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            // No challenge, so the browser keeps its session (authFetch.ts).
            Assert.Empty(response.Headers.WwwAuthenticate);
            Assert.Equal("The current password is not right.", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Message);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/User/me", session.Token)).StatusCode);
            await SignInAsync(ada.Email);
        }

        [Fact]
        public async Task UpdateMyPassword_WhenTheNewPasswordBreaksThePolicy_Answers400()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, "/api/User/me/password", session.Token, new { currentPassword = Password, newPassword = "short" });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("A password must be at least 8 characters long.", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Message);
        }

        [Fact]
        public async Task CreateUser_AnswersWithTheAddressTheAccountIsReadAt_AndGivesItNoRoles()
        {
            AuthResponse admin = await SignInAsAdminAsync();

            HttpResponseMessage created = await SendAsync(HttpMethod.Post, "/api/User", admin.Token, new { email = "bea@example.com", displayName = "Bea", password = NewPassword });

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            User account = (await created.Content.ReadFromJsonAsync<User>())!;
            Assert.Empty(account.Roles);
            HttpResponseMessage read = await SendAsync(HttpMethod.Get, created.Headers.Location!.ToString(), admin.Token);
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(account.Id, (await read.Content.ReadFromJsonAsync<User>())!.Id);
        }

        [Fact]
        public async Task CreateUser_WhenTheEmailIsTakenInAnotherCase_Answers409()
        {
            AuthResponse admin = await SignInAsAdminAsync();

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, "/api/User", admin.Token, new { email = "ADMIN@example.com", displayName = "Another", password = NewPassword });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task CreateUser_ByAnAccountThatIsNotAdmin_Answers403()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, "/api/User", session.Token, new { email = "bea@example.com", displayName = "Bea", password = NewPassword });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Null(await UseUsersAsync(users => users.GetUserByEmailAsync("bea@example.com")));
        }

        [Fact]
        public async Task GetUser_WhenNoSuchAccount_Answers404()
        {
            AuthResponse admin = await SignInAsAdminAsync();

            HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"/api/User/{Guid.NewGuid()}", admin.Token);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task UpdateRoles_WhenNoSuchAccount_Answers404()
        {
            AuthResponse admin = await SignInAsAdminAsync();

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, $"/api/User/{Guid.NewGuid()}/roles", admin.Token, new { roles = new[] { UserRole.Write } });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task UpdateRoles_WhenItTakesAdminFromTheLastAdmin_Answers409AndChangesNothing()
        {
            AuthResponse admin = await SignInAsAdminAsync();
            User account = (await UseUsersAsync(users => users.GetUserByEmailAsync("admin@example.com")))!;

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, $"/api/User/{account.Id}/roles", admin.Token, new { roles = new[] { UserRole.Write } });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("This is the only admin; make someone else an admin first.", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Message);
            Assert.Equal(new[] { UserRole.Admin }, (await UseUsersAsync(users => users.GetUserByIdAsync(account.Id)))!.Roles);
        }

        [Fact]
        public async Task UpdateRoles_WhenARoleIsUnknown_Answers400()
        {
            AuthResponse admin = await SignInAsAdminAsync();
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, $"/api/User/{ada.Id}/roles", admin.Token, new { roles = new[] { "owner" } });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateLocation_ByAnAccountWithNoRoles_Answers403()
        {
            User ada = await CreateAccountAsync("ada@example.com", Array.Empty<string>());
            AuthResponse session = await SignInAsync(ada.Email);

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, "/api/Location", session.Token, new { id = "shelf", name = "Shelf" });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        private async Task<AuthResponse> SignInAsAdminAsync()
        {
            await CreateAccountAsync("admin@example.com", new[] { UserRole.Admin });
            return await SignInAsync("admin@example.com");
        }

        /// <summary>The body the server's error answers carry.</summary>
        private sealed class ErrorBody
        {
            public required string Message { get; init; }
        }
    }
}
