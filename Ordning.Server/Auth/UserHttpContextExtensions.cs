using EasyReasy.Auth;

namespace Ordning.Server.Auth
{
    /// <summary>
    /// Reads the signed-in user from a request.
    /// </summary>
    public static class UserHttpContextExtensions
    {
        /// <summary>
        /// The signed-in user's account id, from the access token's subject.
        /// </summary>
        /// <param name="httpContext">The request.</param>
        /// <returns>The account's id.</returns>
        /// <exception cref="AuthenticatedUserException">The token names no account (answered 401).</exception>
        public static Guid GetUserGuid(this HttpContext httpContext)
        {
            string? userId = httpContext.GetUserId();
            if (string.IsNullOrEmpty(userId))
            {
                throw new AuthenticatedUserException("Missing authenticated user id.");
            }

            if (!Guid.TryParse(userId, out Guid userGuid))
            {
                throw new AuthenticatedUserException("Invalid authenticated user id.");
            }

            return userGuid;
        }

        /// <summary>
        /// The refresh-token family of the signed-in user's session, from the access token. Every token the
        /// session check lets through names one.
        /// </summary>
        /// <param name="httpContext">The request.</param>
        /// <returns>The family's id.</returns>
        /// <exception cref="AuthenticatedUserException">The token names no family (answered 401).</exception>
        public static string GetSessionFamilyId(this HttpContext httpContext)
        {
            return SessionFamilyClaim.Of(httpContext.User.Claims) ?? throw new AuthenticatedUserException("Missing session family.");
        }
    }
}
