using EasyReasy.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ordning.Server.RateLimiting;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Users.Controllers
{
    /// <summary>
    /// Signing in with a passkey, naming no account: open, as the login is, and answered as the login answers, so
    /// the page keeps one session whichever way it signed in. Each caller gets the strict tier, on top of
    /// EasyReasy.Auth's delay after repeated failed sign-ins.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/auth/passkey")]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    public class PasskeySignInController : ControllerBase
    {
        private readonly IPasskeyCeremonyService _ceremonies;

        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeySignInController"/> class.
        /// </summary>
        /// <param name="ceremonies">The passkey ceremonies.</param>
        public PasskeySignInController(IPasskeyCeremonyService ceremonies)
        {
            _ceremonies = ceremonies;
        }

        /// <summary>
        /// Opens a ceremony that signs in with a passkey.
        /// </summary>
        /// <returns>The ceremony.</returns>
        [HttpPost("ceremony")]
        [ProducesResponseType(typeof(PasskeySignInCeremony), 200)]
        public ActionResult<PasskeySignInCeremony> Begin()
        {
            return Ok(_ceremonies.BeginSignIn());
        }

        /// <summary>
        /// Starts a session for the passkey's owner when its answer verifies; refused, 401, whatever the reason,
        /// which the delay after repeated failures counts.
        /// </summary>
        /// <param name="request">The ceremony and the browser's answer.</param>
        /// <returns>The session's tokens.</returns>
        [HttpPost]
        [ProducesResponseType(typeof(AuthResponse), 200)]
        [ProducesResponseType(401)]
        public async Task<ActionResult<AuthResponse>> SignIn([FromBody] PasskeySignInRequest request)
        {
            AuthResponse session = await _ceremonies.SignInAsync(request.CeremonyId, request.Credential);

            HttpContext.SetNoStoreCacheControl();
            // Only now: the delay clears its count of failures from this address for a request that signed in.
            HttpContext.MarkAuthenticationSucceeded();
            return Ok(session);
        }
    }
}
