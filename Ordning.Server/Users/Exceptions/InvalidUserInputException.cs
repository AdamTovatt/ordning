using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// A value the Users domain's rules do not allow: an email, a name, a password, a role, or a passkey the
    /// browser offered.
    /// </summary>
    public class InvalidUserInputException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="InvalidUserInputException"/> class.
        /// </summary>
        /// <param name="message">What is wrong with the value, for the person who gave it.</param>
        public InvalidUserInputException(string message)
            : base(message)
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Invalid;
    }
}
