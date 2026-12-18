using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Runs <see cref="UserSessionCheck"/> on every request's access token as it is validated: a token whose
    /// session no longer stands fails to authenticate (401), and one that stands gets the roles its account
    /// has now in place of the ones it was issued with, so <c>[Authorize(Roles)]</c> sees the database.
    /// </summary>
    /// <remarks>
    /// Done while the token is validated rather than in an <c>IClaimsTransformation</c>, which cannot fail
    /// authentication: a deleted account's token would authenticate with no roles instead of answering 401.
    /// </remarks>
    public static class CurrentUserTokenValidation
    {
        /// <summary>
        /// Wraps <paramref name="events"/>' own <c>OnTokenValidated</c>, which still runs first.
        /// </summary>
        /// <param name="events">The session scheme's bearer events.</param>
        public static void AddTo(JwtBearerEvents events)
        {
            Func<TokenValidatedContext, Task> earlier = events.OnTokenValidated;
            events.OnTokenValidated = async context =>
            {
                await earlier(context);
                if (context.Result == null)
                {
                    await ApplyAsync(context);
                }
            };
        }

        private static async Task ApplyAsync(TokenValidatedContext context)
        {
            if (context.Principal?.Identity is not ClaimsIdentity identity)
            {
                context.Fail("The token names no user.");
                return;
            }

            // Where the token's subject lands depends on inbound claim mapping; EasyReasy.Auth reads both.
            string? subject = identity.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? identity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            UserSessionCheck check = context.HttpContext.RequestServices.GetRequiredService<UserSessionCheck>();
            IReadOnlyList<string>? roles = await check.RolesForRequestAsync(subject, identity.Claims);
            if (roles == null)
            {
                context.Fail("The session no longer stands.");
                return;
            }

            foreach (Claim role in identity.FindAll(identity.RoleClaimType).ToList())
            {
                identity.RemoveClaim(role);
            }

            foreach (string role in roles)
            {
                identity.AddClaim(new Claim(identity.RoleClaimType, role));
            }
        }
    }
}
