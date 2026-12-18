using EasyReasy.Auth;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Checks a sign-in's email and password and starts the account's session (<see cref="UserSessions"/>).
    /// The login request's field is named <c>Username</c> by EasyReasy.Auth; what it carries is the email.
    /// </summary>
    public class AuthRequestValidationService : IAuthRequestValidationService
    {
        private readonly IUserService _userService;
        private readonly UserSessions _sessions;

        /// <summary>
        /// Initializes a new instance of the <see cref="AuthRequestValidationService"/> class.
        /// </summary>
        /// <param name="userService">Checks the password.</param>
        /// <param name="sessions">Starts the session.</param>
        public AuthRequestValidationService(IUserService userService, UserSessions sessions)
        {
            _userService = userService;
            _sessions = sessions;
        }

        /// <summary>
        /// Always refused: Ordning has no API keys, and maps no endpoint for them.
        /// </summary>
        /// <param name="request">The API key request.</param>
        /// <param name="jwtTokenService">EasyReasy.Auth's token service.</param>
        /// <param name="httpContext">The request, if any.</param>
        /// <returns>A refusal.</returns>
        public Task<ApiKeyAuthResult> ValidateApiKeyRequestAsync(
            ApiKeyAuthRequest request,
            IJwtTokenService jwtTokenService,
            HttpContext? httpContext = null)
        {
            return Task.FromResult(ApiKeyAuthResult.Failed(ApiKeyAuthFailureReason.UnknownKey, attemptedClientId: null));
        }

        /// <inheritdoc />
        public async Task<LoginResult> ValidateLoginRequestAsync(
            LoginAuthRequest request,
            IJwtTokenService jwtTokenService,
            HttpContext? httpContext = null)
        {
            User? user = await _userService.ValidateCredentialsAsync(request.Username, request.Password);
            if (user == null)
            {
                return LoginResult.Failed(LoginFailureReason.InvalidCredentials, attemptedSubject: request.Username);
            }

            AuthResponse session = await _sessions.StartAsync(user, passkeyId: null);
            return LoginResult.Succeeded(session, subject: UserSessions.SubjectOf(user.Id));
        }
    }
}
