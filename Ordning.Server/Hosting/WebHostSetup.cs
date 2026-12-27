using EasyReasy.Auth;
using Microsoft.AspNetCore.HttpOverrides;
using Ordning.Server.ByteShelf;
using Ordning.Server.Database;
using Ordning.Server.Items;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Locations.Services;
using Ordning.Server.Middleware;
using Ordning.Server.OpenApi;
using Ordning.Server.RateLimiting;
using Ordning.Server.Users;

namespace Ordning.Server.Hosting
{
    /// <summary>
    /// The web host's services and request pipeline, in one place for the server (<see cref="Program"/>) and for
    /// the tests that send it requests.
    /// </summary>
    public static class WebHostSetup
    {
        /// <summary>
        /// Registers everything the web host serves requests with.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="settings">What the host is configured with.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddServerServices(this IServiceCollection services, WebHostSettings settings)
        {
            services.AddControllers();
            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options =>
            {
                // Each property is nullable as its C# annotation says, so the client's generated types hold null only
                // where the server can send it. A property of a class type is wrapped in allOf, the one place
                // OpenAPI 3.0 lets a reference carry "nullable".
                options.SupportNonNullableReferenceTypes();
                options.UseAllOfToExtendReferenceSchemas();
                options.MapWebAuthnTypes();
                options.SchemaFilter<JsonPolymorphismSchemaFilter>();
                options.DocumentFilter<JsonPolymorphismDocumentFilter>();
                options.SchemaFilter<UserRoleSchemaFilter>();
            });

            services.Configure<ForwardedHeadersOptions>(options => TrustedProxies.Configure(options, settings.TrustedProxies));

            services.AddDatabaseServices(settings.DatabaseConnectionString);
            services.AddUserServices(settings.JwtSecret, settings.AppBaseUrl);
            services.AddScoped<ILocationRepository, LocationRepository>();
            services.AddScoped<ILocationService, LocationService>();
            services.AddByteShelf(settings.ByteShelf);
            services.AddItemServices(settings.PhotoUrlSigningKey);

            services.AddRateLimiting();
            return services;
        }

        /// <summary>
        /// Builds the request pipeline. Its order matters in three places, each said where it is.
        /// </summary>
        /// <param name="app">The built application.</param>
        /// <returns>The application for chaining.</returns>
        public static WebApplication UseServerPipeline(this WebApplication app)
        {
            // First, so everything after it sees the client's address rather than the last proxy's.
            app.UseForwardedHeaders();

            app.UseDefaultFiles();
            app.UseStaticFiles();

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();

            app.UseRouting();

            // Authentication, authorization and the sign-in delay, which counts the 401s answered inside it.
            app.UseEasyReasyAuth();

            // After authentication, so a signed-in caller counts against windows of their own.
            app.UseRateLimiter();

            // Inside the sign-in delay, so the delay sees the status an exception is answered with: a wrong
            // current password's 401 counts as a guess. A failure in the middleware before it (say, the database
            // down while a token is checked) is the host's plain 500.
            app.UseMiddleware<ExceptionHandlingMiddleware>();

            // Sign-in by email and password, refresh and sign-out; Ordning has no API keys.
            app.AddAuthEndpoints(
                allowUsernamePassword: true,
                allowApiKeys: false,
                allowRefresh: true,
                allowLogout: true);

            app.MapControllers();

            app.MapFallbackToFile("/index.html");
            return app;
        }
    }
}
