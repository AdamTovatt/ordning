using EasyReasy.Auth;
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
    /// Accounts: the signed-in user's own, and, for admins, everyone's. Signing in is EasyReasy.Auth's
    /// <c>/api/auth</c> endpoints'; resetting a password is the server's <c>--reset-password</c> alone.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [EnableRateLimiting(RateLimitPolicies.Lenient)]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserController"/> class.
        /// </summary>
        /// <param name="userService">The user service.</param>
        public UserController(IUserService userService)
        {
            _userService = userService;
        }

        /// <summary>
        /// Gets every account, by display name.
        /// </summary>
        /// <returns>The accounts.</returns>
        [HttpGet]
        [Authorize(Roles = UserRole.Admin)]
        [ProducesResponseType(typeof(IReadOnlyList<User>), 200)]
        public async Task<ActionResult<IReadOnlyList<User>>> GetAllUsers()
        {
            return Ok(await _userService.GetAllUsersAsync());
        }

        /// <summary>
        /// Gets one account.
        /// </summary>
        /// <param name="id">The account's id.</param>
        /// <returns>The account; 404 for no such account.</returns>
        [HttpGet("{id:guid}")]
        [Authorize(Roles = UserRole.Admin)]
        [ProducesResponseType(typeof(User), 200)]
        [ProducesResponseType(404)]
        public async Task<ActionResult<User>> GetUser(Guid id)
        {
            User? user = await _userService.GetUserByIdAsync(id);
            if (user == null)
            {
                return NotFound($"User with ID '{id}' not found.");
            }

            return Ok(user);
        }

        /// <summary>
        /// Gets how many accounts there are.
        /// </summary>
        /// <returns>The number of accounts.</returns>
        [HttpGet("count")]
        [Authorize]
        [ProducesResponseType(typeof(int), 200)]
        public async Task<ActionResult<int>> GetUserCount()
        {
            return Ok(await _userService.GetUserCountAsync());
        }

        /// <summary>
        /// Checks whether the signed-in user is an admin now.
        /// </summary>
        /// <returns>True if the user is an admin; otherwise, false.</returns>
        [HttpGet("is-admin")]
        [Authorize]
        [ProducesResponseType(typeof(bool), 200)]
        public ActionResult<bool> IsAdmin()
        {
            // The request's roles are the account's current ones (CurrentUserTokenValidation).
            return Ok(HttpContext.GetRoles().Contains(UserRole.Admin, StringComparer.Ordinal));
        }

        /// <summary>
        /// Gets the signed-in user's account.
        /// </summary>
        /// <returns>The account.</returns>
        [HttpGet("me")]
        [Authorize]
        [ProducesResponseType(typeof(User), 200)]
        [ProducesResponseType(401)]
        public async Task<ActionResult<User>> GetMe()
        {
            User user = await _userService.GetUserByIdAsync(HttpContext.GetUserGuid()) ?? throw AuthenticatedUserException.AccountGone();
            return Ok(user);
        }

        /// <summary>
        /// Creates an account with a password login and no roles.
        /// </summary>
        /// <param name="request">The account to create.</param>
        /// <returns>The account created, with its address (<see cref="GetUser"/>).</returns>
        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.Strict)]
        [Authorize(Roles = UserRole.Admin)]
        [ProducesResponseType(typeof(User), 201)]
        [ProducesResponseType(400)]
        [ProducesResponseType(409)]
        public async Task<ActionResult<User>> CreateUser([FromBody] CreateUserRequest request)
        {
            User user = await _userService.CreateUserAsync(request.Email, request.DisplayName, request.Password, Array.Empty<string>());
            return CreatedAtAction(nameof(GetUser), new { id = user.Id }, user);
        }

        /// <summary>
        /// Changes the signed-in user's own password once the current one is checked, and ends their other
        /// sessions at their next refresh; this one carries on. A wrong current password is a 401 with no bearer
        /// challenge, so the sign-in delay counts it while the browser keeps its session.
        /// </summary>
        /// <param name="request">The current and the new password.</param>
        /// <returns>204 No Content when changed; 400 for a new password the policy refuses, 401 for a wrong current one.</returns>
        [HttpPut("me/password")]
        [EnableRateLimiting(RateLimitPolicies.Strict)]
        [Authorize]
        [ProducesResponseType(204)]
        [ProducesResponseType(400)]
        [ProducesResponseType(401)]
        public async Task<IActionResult> UpdateMyPassword([FromBody] UpdatePasswordRequest request)
        {
            await _userService.UpdatePasswordAsync(
                HttpContext.GetUserGuid(),
                HttpContext.GetRefreshFamilyId(),
                request.CurrentPassword,
                request.NewPassword);

            return NoContent();
        }

        /// <summary>
        /// Replaces an account's roles with the whole set given. The last admin keeps admin.
        /// </summary>
        /// <param name="id">The account's id.</param>
        /// <param name="request">The account's roles from now on.</param>
        /// <returns>204 No Content when set; 400 for an unknown role, 404 for no such account, 409 for the last admin.</returns>
        [HttpPut("{id:guid}/roles")]
        [Authorize(Roles = UserRole.Admin)]
        [ProducesResponseType(204)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        [ProducesResponseType(409)]
        public async Task<IActionResult> UpdateRoles(Guid id, [FromBody] UpdateRolesRequest request)
        {
            if (!await _userService.SetRolesAsync(id, request.Roles))
            {
                return NotFound($"User with ID '{id}' not found.");
            }

            return NoContent();
        }
    }
}
