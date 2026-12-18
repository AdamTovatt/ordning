namespace Ordning.Server.Auth
{
    /// <summary>
    /// The signed-in user cannot be read from the request, or their account no longer exists. Answered 401 with
    /// a bearer challenge, so the browser takes its session as over.
    /// </summary>
    public sealed class AuthenticatedUserException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AuthenticatedUserException"/> class.
        /// </summary>
        /// <param name="message">What is wrong with the request's user.</param>
        public AuthenticatedUserException(string message)
            : base(message)
        {
        }

        /// <summary>The signed-in user's account was removed after their session began.</summary>
        /// <returns>The exception to throw.</returns>
        public static AuthenticatedUserException AccountGone()
        {
            return new AuthenticatedUserException("The signed-in account no longer exists.");
        }
    }
}
