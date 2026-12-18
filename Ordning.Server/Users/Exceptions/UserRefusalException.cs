namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// Something the Users domain refuses to do, as its rules say: the caller's mistake or someone else's
    /// change, never a fault. Its message is for the person who asked. The web answers it by its
    /// <see cref="Kind"/> (<c>ExceptionHandlingMiddleware</c>), and the server's user commands print it and exit
    /// <c>Refused</c>; they catch this type alone, so any other exception is a fault to them.
    /// </summary>
    public abstract class UserRefusalException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="UserRefusalException"/> class.
        /// </summary>
        /// <param name="message">Why it was refused, for the person who asked.</param>
        protected UserRefusalException(string message)
            : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UserRefusalException"/> class.
        /// </summary>
        /// <param name="message">Why it was refused, for the person who asked.</param>
        /// <param name="innerException">What told the domain to refuse it.</param>
        protected UserRefusalException(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        /// <summary>Gets what is refused, which decides how the web answers it.</summary>
        public abstract UserRefusalKind Kind { get; }
    }
}
