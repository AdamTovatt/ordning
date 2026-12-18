namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// An account with the email already exists, compared without case. Answered 409; the server's
    /// <c>--create-user</c> says so and changes nothing.
    /// </summary>
    public class DuplicateEmailException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DuplicateEmailException"/> class.
        /// </summary>
        /// <param name="email">The email that is taken.</param>
        public DuplicateEmailException(string email)
            : base($"An account with the email {email} already exists.")
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="DuplicateEmailException"/> class.
        /// </summary>
        /// <param name="email">The email that is taken.</param>
        /// <param name="innerException">The database's refusal of the second account.</param>
        public DuplicateEmailException(string email, Exception innerException)
            : base($"An account with the email {email} already exists.", innerException)
        {
        }
    }
}
