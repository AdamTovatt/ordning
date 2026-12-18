using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// Something the Users domain refuses to do, as its rules say. The web answers it as every
    /// <see cref="RefusalException"/>, and the server's user commands print it and exit <c>Refused</c>; they catch
    /// this type alone, so any other exception is a fault to them.
    /// </summary>
    public abstract class UserRefusalException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="UserRefusalException"/> class.
        /// </summary>
        /// <param name="message">Why it was refused, for the person who asked.</param>
        protected UserRefusalException(string message)
            : base(message)
        {
        }
    }
}
