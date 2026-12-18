using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// An account with the email already exists, compared without case.
    /// </summary>
    public class DuplicateEmailException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DuplicateEmailException"/> class.
        /// </summary>
        /// <param name="email">The email that is taken.</param>
        public DuplicateEmailException(string email)
            : base($"An account with the email {email} already exists.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
