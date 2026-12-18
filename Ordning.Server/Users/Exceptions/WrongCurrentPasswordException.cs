namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// A signed-in user gave a password that is not their account's where a change asks for it. Answered 401
    /// without a bearer challenge: EasyReasy.Auth's sign-in delay counts it as the guess it may be, and the
    /// browser, seeing no challenge, keeps its session.
    /// </summary>
    public class WrongCurrentPasswordException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WrongCurrentPasswordException"/> class.
        /// </summary>
        public WrongCurrentPasswordException()
            : base("The current password is not right.")
        {
        }
    }
}
