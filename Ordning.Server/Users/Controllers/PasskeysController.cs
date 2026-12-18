using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ordning.Server.Auth;
using Ordning.Server.RateLimiting;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Users.Controllers
{
    /// <summary>
    /// The signed-in account's own passkeys: listing, adding, renaming and removing them. Signing in with one is
    /// <see cref="PasskeySignInController"/>'s.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/User/me/passkeys")]
    [EnableRateLimiting(RateLimitPolicies.Lenient)]
    public class PasskeysController : ControllerBase
    {
        private readonly IPasskeyService _passkeys;
        private readonly IPasskeyCeremonyService _ceremonies;

        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeysController"/> class.
        /// </summary>
        /// <param name="passkeys">The account's passkeys.</param>
        /// <param name="ceremonies">The ceremony that adds one.</param>
        public PasskeysController(IPasskeyService passkeys, IPasskeyCeremonyService ceremonies)
        {
            _passkeys = passkeys;
            _ceremonies = ceremonies;
        }

        /// <summary>
        /// Gets the account's passkeys, oldest first, and which of them this session was signed in with.
        /// </summary>
        /// <returns>The passkeys.</returns>
        [HttpGet]
        [ProducesResponseType(typeof(PasskeyList), 200)]
        public async Task<ActionResult<PasskeyList>> List()
        {
            return Ok(new PasskeyList
            {
                Passkeys = await _passkeys.ListAsync(HttpContext.GetUserGuid()),

                // The session check let this request through, so a passkey claim names a passkey of the account.
                SessionPasskeyId = UserSessions.CredentialOf(User.Claims).PasskeyId,
            });
        }

        /// <summary>
        /// Opens a ceremony that adds a passkey, once the account's password is checked. A wrong password is a
        /// 401 with no bearer challenge, which the sign-in delay counts while the browser keeps its session.
        /// </summary>
        /// <param name="request">The account's password.</param>
        /// <returns>The ceremony.</returns>
        [HttpPost("ceremony")]
        [EnableRateLimiting(RateLimitPolicies.Strict)]
        [ProducesResponseType(typeof(PasskeyRegistrationCeremony), 200)]
        [ProducesResponseType(401)]
        public async Task<ActionResult<PasskeyRegistrationCeremony>> BeginAdding([FromBody] BeginAddingPasskeyRequest request)
        {
            return Ok(await _ceremonies.BeginAddingAsync(HttpContext.GetUserGuid(), request.CurrentPassword));
        }

        /// <summary>
        /// Adds the passkey the browser made in the account's open ceremony.
        /// </summary>
        /// <param name="request">The ceremony, the browser's answer and the passkey's name.</param>
        /// <returns>The passkey added; 400 when it was not, 409 when it is added already.</returns>
        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.Strict)]
        [ProducesResponseType(typeof(Passkey), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(409)]
        public async Task<ActionResult<Passkey>> Add([FromBody] AddPasskeyRequest request)
        {
            return Ok(await _ceremonies.AddAsync(HttpContext.GetUserGuid(), request.CeremonyId, request.Credential, request.Name));
        }

        /// <summary>
        /// Renames one of the account's passkeys.
        /// </summary>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <param name="request">The new name.</param>
        /// <returns>204 No Content when renamed; 400 for a name refused, 404 for no such passkey.</returns>
        [HttpPut("{passkeyId:guid}/name")]
        [ProducesResponseType(204)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> Rename(Guid passkeyId, [FromBody] RenamePasskeyRequest request)
        {
            await _passkeys.RenameAsync(HttpContext.GetUserGuid(), passkeyId, request.Name);
            return NoContent();
        }

        /// <summary>
        /// Removes one of the account's passkeys. It signs in no more, and every session it started ends at once,
        /// this one included when it is the one this session was signed in with.
        /// </summary>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <returns>204 No Content when removed; 404 for no such passkey.</returns>
        [HttpDelete("{passkeyId:guid}")]
        [ProducesResponseType(204)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> Remove(Guid passkeyId)
        {
            await _passkeys.RemoveAsync(HttpContext.GetUserGuid(), passkeyId);
            return NoContent();
        }
    }
}
