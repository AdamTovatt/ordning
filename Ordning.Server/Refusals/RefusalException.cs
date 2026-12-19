namespace Ordning.Server.Refusals
{
    /// <summary>
    /// Something a domain's rules refuse to do: the caller's mistake or someone else's change, never a fault. Its
    /// message is for the person who asked. The web answers it by its <see cref="Kind"/>
    /// (<c>ExceptionHandlingMiddleware</c>). Each domain derives its own refusals from it.
    /// </summary>
    public abstract class RefusalException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RefusalException"/> class.
        /// </summary>
        /// <param name="message">Why it was refused, for the person who asked.</param>
        protected RefusalException(string message)
            : base(message)
        {
        }

        /// <summary>Gets what is refused, which decides how the web answers it.</summary>
        public abstract RefusalKind Kind { get; }
    }
}
