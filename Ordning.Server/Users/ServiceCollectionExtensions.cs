using EasyReasy.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Users
{
    /// <summary>
    /// Registers the Users domain: <see cref="AddUserAccountServices"/> for what the server's user commands
    /// need, and <see cref="AddUserServices"/> for the web host, built on the same registrations.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>The issuer every access token is signed as and checked against.</summary>
        public const string TokenIssuer = "ordning";

        // What the browser shows a passkey is for.
        private const string RelyingPartyName = "Ordning";

        /// <summary>
        /// The accounts, their logins, password hashing and the refresh tokens: everything
        /// <see cref="IUserService"/> needs, which the server's user commands compose on their own, with no web
        /// host and no token secret.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddUserAccountServices(this IServiceCollection services)
        {
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IPasswordHasher, SecurePasswordHasher>();
            services.AddSingleton<DecoyPasswordHash>();

            // EasyReasy.Auth's defaults on purpose: 30-day refresh tokens, 1-hour access tokens, and one token
            // family per device, so a phone and a laptop are signed in at once. A sign-out, a password change and a
            // reset end sessions by invalidating their families (UserSessionCheck): a sign-out through
            // EasyReasy.Auth's own endpoint, a password change or reset through IUserSessionStore.
            services.AddRefreshTokenService<RefreshTokenStore>();
            services.AddScoped<IUserSessionStore, RefreshTokenStore>();

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserLoginRepository, UserLoginRepository>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IPasskeyRepository, PasskeyRepository>();
            services.AddScoped<IPasskeyService, PasskeyService>();
            return services;
        }

        /// <summary>
        /// Sign-in for the web host: the accounts (<see cref="AddUserAccountServices"/>), access tokens signed
        /// with <paramref name="jwtSecret"/>, the one session rule on every request and every refresh
        /// (<see cref="UserSessionCheck"/>), the passkey ceremonies bound to <paramref name="appBaseUrl"/>'s host,
        /// and the hourly sweep of expired refresh tokens.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="jwtSecret">The secret access tokens are signed with.</param>
        /// <param name="appBaseUrl">The origin the web app is served at, already checked (<c>Hosting/AppBaseUrl</c>).</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddUserServices(this IServiceCollection services, string jwtSecret, Uri appBaseUrl)
        {
            services.AddEasyReasyAuth(jwtSecret, options => options.Issuer = TokenIssuer);

            // Configure, not PostConfigure: EasyReasy.Auth may wrap the scheme's events in a PostConfigure of its
            // own, after which a handler set on them would be dropped.
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Events ??= new JwtBearerEvents();
                CurrentUserTokenValidation.AddTo(options.Events);
            });

            // Before AddRefreshTokenService (in AddUserAccountServices), as EasyReasy.Auth asks of a resolver.
            services.AddScoped<UserSessionCheck>();
            services.AddScoped<IRefreshClaimsResolver, UserSessionRefreshResolver>();
            services.AddUserAccountServices();

            services.AddScoped<UserSessions>();
            services.AddScoped<IAuthRequestValidationService, AuthRequestValidationService>();
            services.AddHostedService<RefreshTokenSweep>();

            // The page's own origin alone: its host is the relying party's id, and every answer must come from it.
            WebAuthnRelyingParty relyingParty = new WebAuthnRelyingParty(
                appBaseUrl.IdnHost,
                RelyingPartyName,
                new[] { appBaseUrl.GetLeftPart(UriPartial.Authority) });
            services.AddSingleton(new WebAuthnOptionsGenerator(relyingParty));
            services.AddSingleton(new WebAuthnVerifier(relyingParty));
            services.AddSingleton<PasskeyChallenges>();
            services.AddScoped<IPasskeyCeremonyService, PasskeyCeremonyService>();
            return services;
        }
    }
}
