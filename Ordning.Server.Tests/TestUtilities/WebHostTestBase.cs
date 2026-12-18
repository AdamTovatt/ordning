using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EasyReasy.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ordning.Server.Hosting;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Base class for tests that send requests to the server as it runs: its own services and request pipeline
    /// (<see cref="WebHostSetup"/>), on a test server, started fresh for each test so no count of failures or of
    /// requests carries over.
    /// </summary>
    public abstract class WebHostTestBase : UserAccountTestBase
    {
        /// <summary>The password every account a test creates has.</summary>
        protected const string Password = "correct horse battery";

        /// <summary>The proxy in front of the host's own nginx.</summary>
        protected static readonly IPAddress FrontProxy = IPAddress.Parse("192.0.2.10");

        /// <summary>The origin the web app is served at, which a test's passkeys are bound to.</summary>
        protected static readonly Uri AppOrigin = new Uri("https://ordning.example");

        private const string JwtSecret = "a-test-secret-long-enough-to-sign-tokens-with";

        /// <summary>Gets the running server.</summary>
        protected WebApplication App { get; private set; } = null!;

        /// <summary>Gets a client whose requests come straight to the server, with no address.</summary>
        protected HttpClient Client { get; private set; } = null!;

        /// <inheritdoc />
        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();

            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                // The controllers are found in the application's assembly: the server's, not the test runner's.
                ApplicationName = typeof(WebHostSetup).Assembly.GetName().Name,
            });
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders();
            builder.Services.AddServerServices(new WebHostSettings
            {
                DatabaseConnectionString = ConnectionString,
                JwtSecret = JwtSecret,
                TrustedProxies = new[] { IPAddress.Loopback, FrontProxy },
                AppBaseUrl = AppOrigin,
                ByteShelf = TestPhotoSettings.ByteShelf,
                PhotoUrlSigningKey = TestPhotoSettings.PhotoUrlSigningKey,
            });
            ConfigureTestServices(builder.Services);

            App = builder.Build();
            App.UseServerPipeline();
            MapTestEndpoints(App);
            await App.StartAsync();
            Client = App.GetTestClient();
        }

        /// <summary>
        /// Registers services of a test's own after the server's, which they replace: for a service outside the process,
        /// such as the ByteShelf shelf, that a test runs in memory instead.
        /// </summary>
        /// <param name="services">The server's services.</param>
        protected virtual void ConfigureTestServices(IServiceCollection services)
        {
        }

        /// <summary>
        /// Maps endpoints of a test's own behind the server's pipeline, before the server starts: for a path no
        /// request of the server's own can reach.
        /// </summary>
        /// <param name="app">The server.</param>
        protected virtual void MapTestEndpoints(WebApplication app)
        {
        }

        /// <inheritdoc />
        public override async Task DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
            await base.DisposeAsync();
        }

        /// <summary>
        /// A client whose requests reach the server as production's do: from the host's nginx on loopback, with
        /// <c>X-Forwarded-For</c> naming <paramref name="client"/> and then <see cref="FrontProxy"/>.
        /// </summary>
        /// <param name="client">The client's own address.</param>
        /// <returns>The client, which the caller disposes.</returns>
        protected HttpClient ClientBehindTheProxies(IPAddress client)
        {
            HttpMessageHandler handler = App.GetTestServer().CreateHandler(context =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Loopback;
                context.Request.Headers["X-Forwarded-For"] = $"{client}, {FrontProxy}";
            });

            return new HttpClient(handler) { BaseAddress = Client.BaseAddress };
        }

        /// <summary>
        /// Creates an account with <see cref="Password"/>, as <c>--create-user</c> does.
        /// </summary>
        /// <param name="email">The account's email.</param>
        /// <param name="roles">The account's roles.</param>
        /// <returns>The account.</returns>
        protected async Task<User> CreateAccountAsync(string email, IReadOnlyList<string> roles)
        {
            return await UseUsersAsync(users => users.CreateUserAsync(email, email.Split('@')[0], Password, roles));
        }

        /// <summary>
        /// Runs <paramref name="use"/> with the server's own <c>IUserService</c>.
        /// </summary>
        /// <typeparam name="T">What <paramref name="use"/> returns.</typeparam>
        /// <param name="use">What to do with it.</param>
        /// <returns>What <paramref name="use"/> returned.</returns>
        protected async Task<T> UseUsersAsync<T>(Func<IUserService, Task<T>> use)
        {
            return await UseUsersAsync(App.Services, use);
        }

        /// <summary>
        /// Runs <paramref name="use"/>, which answers nothing, with the server's own <c>IUserService</c>.
        /// </summary>
        /// <param name="use">What to do with it.</param>
        /// <returns>A task that completes when <paramref name="use"/> has.</returns>
        protected async Task UseUsersAsync(Func<IUserService, Task> use)
        {
            await UseUsersAsync(App.Services, use);
        }

        /// <summary>
        /// Signs in, which the test expects to succeed.
        /// </summary>
        /// <param name="email">The email to sign in with.</param>
        /// <param name="password">The password; <see cref="Password"/> when left out.</param>
        /// <returns>The session.</returns>
        protected async Task<AuthResponse> SignInAsync(string email, string password = Password)
        {
            HttpResponseMessage response = await Client.PostAsJsonAsync("/api/auth/login", new { username = email, password });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        }

        /// <summary>
        /// Asks for a refresh with <paramref name="refreshToken"/>.
        /// </summary>
        /// <param name="refreshToken">The refresh token to spend.</param>
        /// <returns>The server's answer.</returns>
        protected async Task<HttpResponseMessage> PostRefreshAsync(string refreshToken)
        {
            return await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });
        }

        /// <summary>
        /// Sends a request as the session whose access token is <paramref name="token"/>.
        /// </summary>
        /// <param name="method">The request's method.</param>
        /// <param name="path">The request's path.</param>
        /// <param name="token">The access token.</param>
        /// <param name="body">The JSON body, if any.</param>
        /// <returns>The server's answer.</returns>
        protected async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
        {
            using (HttpRequestMessage request = new HttpRequestMessage(method, path))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                if (body != null)
                {
                    request.Content = JsonContent.Create(body);
                }

                return await Client.SendAsync(request);
            }
        }
    }
}
