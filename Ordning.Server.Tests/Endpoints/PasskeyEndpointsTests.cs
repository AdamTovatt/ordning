using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EasyReasy.Auth;
using EasyReasy.Auth.Testing;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// Passkeys through the server's pipeline, made and used by EasyReasy.Auth.Testing's software authenticator at
    /// the web app's origin: adding one, signing in with one, and what renaming and removing one do.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class PasskeyEndpointsTests : WebHostTestBase
    {
        private static readonly string Origin = AppOrigin.GetLeftPart(UriPartial.Authority);

        [Fact]
        public async Task SignIn_WithAPasskeyTheAccountAdded_StartsASessionForTheAccount()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse passwordSession = await SignInAsync(ada.Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey added = await AddPasskeyAsync(passwordSession.Token, authenticator, "Laptop");

                HttpResponseMessage signedIn = await SignInWithPasskeyAsync(authenticator);

                Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
                AuthResponse passkeySession = (await signedIn.Content.ReadFromJsonAsync<AuthResponse>())!;
                HttpResponseMessage me = await SendAsync(HttpMethod.Get, "/api/User/me", passkeySession.Token);
                Assert.Equal(ada.Id, (await me.Content.ReadFromJsonAsync<User>())!.Id);
                Passkey listed = Assert.Single(await ListPasskeysAsync(passwordSession.Token));
                Assert.Equal(added.Id, listed.Id);
                Assert.Equal("Laptop", listed.Name);
                Assert.NotNull(listed.LastUsedAt);
            }
        }

        [Fact]
        public async Task BeginAdding_WithTheWrongPassword_Answers401WithoutABearerChallenge()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse session = await SignInAsync(ada.Email);

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, "/api/User/me/passkeys/ceremony", session.Token, new { currentPassword = "not the password" });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Empty(response.Headers.WwwAuthenticate);
        }

        [Fact]
        public async Task Add_WithAnotherAccountsCeremony_IsRefused()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            AuthResponse bea = await SignInAsync((await CreateAccountAsync("bea@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                JsonElement adasCeremony = await BeginAddingAsync(ada.Token);
                WebAuthnTestRegistration registration = authenticator.Register(adasCeremony.GetProperty("options").GetRawText(), Origin);

                HttpResponseMessage response = await SendAddingAsync(bea.Token, adasCeremony.GetProperty("ceremonyId").GetString()!, registration.Json, "Bea's");

                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                Assert.Empty(await ListPasskeysAsync(bea.Token));
            }
        }

        [Fact]
        public async Task Remove_EndsTheSessionsThePasskeyStartedAtOnce_AndNoOther()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse passwordSession = await SignInAsync(ada.Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey passkey = await AddPasskeyAsync(passwordSession.Token, authenticator, "Laptop");
                AuthResponse passkeySession = (await (await SignInWithPasskeyAsync(authenticator)).Content.ReadFromJsonAsync<AuthResponse>())!;
                Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/User/me", passkeySession.Token)).StatusCode);

                HttpResponseMessage removed = await SendAsync(HttpMethod.Delete, $"/api/User/me/passkeys/{passkey.Id}", passwordSession.Token);

                Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
                HttpResponseMessage refused = await SendAsync(HttpMethod.Get, "/api/User/me", passkeySession.Token);
                Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
                Assert.Equal("Bearer", Assert.Single(refused.Headers.WwwAuthenticate).Scheme);
                Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(passkeySession.RefreshToken!)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/User/me", passwordSession.Token)).StatusCode);
                Assert.Equal(HttpStatusCode.Unauthorized, (await SignInWithPasskeyAsync(authenticator)).StatusCode);
            }
        }

        [Fact]
        public async Task Refresh_OfAPasskeySession_StillNamesThePasskey()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse passwordSession = await SignInAsync(ada.Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey passkey = await AddPasskeyAsync(passwordSession.Token, authenticator, "Laptop");
                AuthResponse passkeySession = (await (await SignInWithPasskeyAsync(authenticator)).Content.ReadFromJsonAsync<AuthResponse>())!;
                HttpResponseMessage refreshResponse = await PostRefreshAsync(passkeySession.RefreshToken!);
                Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
                AuthResponse refreshed = (await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>())!;

                await SendAsync(HttpMethod.Delete, $"/api/User/me/passkeys/{passkey.Id}", passwordSession.Token);

                Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/User/me", refreshed.Token)).StatusCode);
            }
        }

        [Fact]
        public async Task SignIn_WhenTheSameAnswerIsSentAgain_IsRefused()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse passwordSession = await SignInAsync(ada.Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                await AddPasskeyAsync(passwordSession.Token, authenticator, "Laptop");
                JsonElement ceremony = await PostCeremonyAsync("/api/auth/passkey/ceremony", token: null, body: null);
                WebAuthnTestAssertion assertion = authenticator.Assert(ceremony.GetProperty("options").GetRawText(), Origin);
                string ceremonyId = ceremony.GetProperty("ceremonyId").GetString()!;

                Assert.Equal(HttpStatusCode.OK, (await SendSignInAsync(ceremonyId, assertion.Json)).StatusCode);
                HttpResponseMessage again = await SendSignInAsync(ceremonyId, assertion.Json);

                Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
                Assert.Empty(again.Headers.WwwAuthenticate);
            }
        }

        [Fact]
        public async Task SignIn_WithAPasskeyNoAccountHas_IsRefused()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator stranger = WebAuthnTestAuthenticator.Create())
            {
                // Made for a ceremony whose answer never reaches the server, so no account holds it.
                JsonElement ceremony = await BeginAddingAsync(ada.Token);
                stranger.Register(ceremony.GetProperty("options").GetRawText(), Origin);

                HttpResponseMessage response = await SignInWithPasskeyAsync(stranger);

                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                Assert.Empty(response.Headers.WwwAuthenticate);
            }
        }

        [Fact]
        public async Task SignIn_AnsweredFromAnOriginTheSitesDomainCoversButTheServerDoesNot_IsRefused()
        {
            // The authenticator answers any origin under the passkey's domain, as a browser would on a
            // subdomain; the server takes the web app's own origin alone.
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse passwordSession = await SignInAsync(ada.Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                await AddPasskeyAsync(passwordSession.Token, authenticator, "Laptop");
                JsonElement ceremony = await PostCeremonyAsync("/api/auth/passkey/ceremony", token: null, body: null);
                WebAuthnTestAssertion assertion = authenticator.Assert(ceremony.GetProperty("options").GetRawText(), "https://evil.ordning.example");

                HttpResponseMessage response = await SendSignInAsync(ceremony.GetProperty("ceremonyId").GetString()!, assertion.Json);

                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                Assert.Empty(response.Headers.WwwAuthenticate);
            }
        }

        [Fact]
        public async Task BeginAdding_ListsTheAccountsPasskeysForTheBrowserToSkip()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                await AddPasskeyAsync(ada.Token, authenticator, "Laptop");

                JsonElement ceremony = await BeginAddingAsync(ada.Token);

                string[] excluded = ceremony.GetProperty("options").GetProperty("excludeCredentials").EnumerateArray()
                    .Select(credential => credential.GetProperty("id").GetString()!)
                    .ToArray();
                Assert.Equal(new[] { Base64Url.EncodeToString(authenticator.CredentialId) }, excluded);
            }
        }

        [Fact]
        public async Task Add_WhenTheNameIsRefused_LeavesTheCeremonyOpenForTheSameAnswer()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                JsonElement ceremony = await BeginAddingAsync(ada.Token);
                string ceremonyId = ceremony.GetProperty("ceremonyId").GetString()!;
                WebAuthnTestRegistration registration = authenticator.Register(ceremony.GetProperty("options").GetRawText(), Origin);

                HttpResponseMessage blank = await SendAddingAsync(ada.Token, ceremonyId, registration.Json, "  ");
                HttpResponseMessage named = await SendAddingAsync(ada.Token, ceremonyId, registration.Json, "Laptop");

                Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
                Assert.Equal(HttpStatusCode.OK, named.StatusCode);
                Assert.Equal("Laptop", Assert.Single(await ListPasskeysAsync(ada.Token)).Name);
            }
        }

        [Fact]
        public async Task Add_WhenTheSameAnswerIsSentAgain_IsRefused()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                JsonElement ceremony = await BeginAddingAsync(ada.Token);
                string ceremonyId = ceremony.GetProperty("ceremonyId").GetString()!;
                WebAuthnTestRegistration registration = authenticator.Register(ceremony.GetProperty("options").GetRawText(), Origin);
                Assert.Equal(HttpStatusCode.OK, (await SendAddingAsync(ada.Token, ceremonyId, registration.Json, "Laptop")).StatusCode);

                HttpResponseMessage again = await SendAddingAsync(ada.Token, ceremonyId, registration.Json, "Laptop again");

                Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
                Assert.Equal("Laptop", Assert.Single(await ListPasskeysAsync(ada.Token)).Name);
            }
        }

        [Fact]
        public async Task List_NamesThePasskeyThisSessionSignedInWith_AndNoneForAPasswordSession()
        {
            User ada = await CreateAccountAsync("ada@example.com", new[] { UserRole.Write });
            AuthResponse passwordSession = await SignInAsync(ada.Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey passkey = await AddPasskeyAsync(passwordSession.Token, authenticator, "Laptop");
                AuthResponse passkeySession = (await (await SignInWithPasskeyAsync(authenticator)).Content.ReadFromJsonAsync<AuthResponse>())!;

                Assert.Equal(passkey.Id, (await GetPasskeyListAsync(passkeySession.Token)).SessionPasskeyId);
                Assert.Null((await GetPasskeyListAsync(passwordSession.Token)).SessionPasskeyId);
            }
        }

        [Fact]
        public async Task Rename_RenamesTheAccountsOwnPasskey()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey passkey = await AddPasskeyAsync(ada.Token, authenticator, "Laptop");

                HttpResponseMessage renamed = await SendAsync(HttpMethod.Put, $"/api/User/me/passkeys/{passkey.Id}/name", ada.Token, new { name = " Work laptop " });

                Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
                Assert.Equal("Work laptop", Assert.Single(await ListPasskeysAsync(ada.Token)).Name);
            }
        }

        [Fact]
        public async Task Rename_AnotherAccountsPasskey_Answers404AndRenamesNothing()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            AuthResponse bea = await SignInAsync((await CreateAccountAsync("bea@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey passkey = await AddPasskeyAsync(ada.Token, authenticator, "Laptop");

                HttpResponseMessage response = await SendAsync(HttpMethod.Put, $"/api/User/me/passkeys/{passkey.Id}/name", bea.Token, new { name = "Mine" });

                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                Assert.Equal("Laptop", Assert.Single(await ListPasskeysAsync(ada.Token)).Name);
            }
        }

        [Fact]
        public async Task Remove_AnotherAccountsPasskey_Answers404AndRemovesNothing()
        {
            AuthResponse ada = await SignInAsync((await CreateAccountAsync("ada@example.com", Array.Empty<string>())).Email);
            AuthResponse bea = await SignInAsync((await CreateAccountAsync("bea@example.com", Array.Empty<string>())).Email);
            using (WebAuthnTestAuthenticator authenticator = WebAuthnTestAuthenticator.Create())
            {
                Passkey passkey = await AddPasskeyAsync(ada.Token, authenticator, "Laptop");

                HttpResponseMessage response = await SendAsync(HttpMethod.Delete, $"/api/User/me/passkeys/{passkey.Id}", bea.Token);

                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                Assert.Single(await ListPasskeysAsync(ada.Token));
            }
        }

        private async Task<Passkey> AddPasskeyAsync(string token, WebAuthnTestAuthenticator authenticator, string name)
        {
            JsonElement ceremony = await BeginAddingAsync(token);
            WebAuthnTestRegistration registration = authenticator.Register(ceremony.GetProperty("options").GetRawText(), Origin);

            HttpResponseMessage response = await SendAddingAsync(token, ceremony.GetProperty("ceremonyId").GetString()!, registration.Json, name);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<Passkey>())!;
        }

        private async Task<JsonElement> BeginAddingAsync(string token)
        {
            return await PostCeremonyAsync("/api/User/me/passkeys/ceremony", token, new { currentPassword = Password });
        }

        private async Task<HttpResponseMessage> SendAddingAsync(string token, string ceremonyId, string credentialJson, string name)
        {
            using (JsonDocument credential = JsonDocument.Parse(credentialJson))
            {
                return await SendAsync(HttpMethod.Post, "/api/User/me/passkeys", token, new { ceremonyId, credential = credential.RootElement.Clone(), name });
            }
        }

        private async Task<HttpResponseMessage> SignInWithPasskeyAsync(WebAuthnTestAuthenticator authenticator)
        {
            JsonElement ceremony = await PostCeremonyAsync("/api/auth/passkey/ceremony", token: null, body: null);
            WebAuthnTestAssertion assertion = authenticator.Assert(ceremony.GetProperty("options").GetRawText(), Origin);
            return await SendSignInAsync(ceremony.GetProperty("ceremonyId").GetString()!, assertion.Json);
        }

        private async Task<HttpResponseMessage> SendSignInAsync(string ceremonyId, string credentialJson)
        {
            using (JsonDocument credential = JsonDocument.Parse(credentialJson))
            {
                return await Client.PostAsJsonAsync("/api/auth/passkey", new { ceremonyId, credential = credential.RootElement.Clone() });
            }
        }

        private async Task<JsonElement> PostCeremonyAsync(string path, string? token, object? body)
        {
            HttpResponseMessage response = token == null
                ? await Client.PostAsync(path, content: null)
                : await SendAsync(HttpMethod.Post, path, token, body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using (JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
            {
                return document.RootElement.Clone();
            }
        }

        private async Task<IReadOnlyList<Passkey>> ListPasskeysAsync(string token)
        {
            return (await GetPasskeyListAsync(token)).Passkeys;
        }

        private async Task<PasskeyList> GetPasskeyListAsync(string token)
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, "/api/User/me/passkeys", token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<PasskeyList>())!;
        }
    }
}
