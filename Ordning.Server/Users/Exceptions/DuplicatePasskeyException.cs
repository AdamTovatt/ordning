using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// The passkey the browser made is stored already, by its credential id.
    /// </summary>
    public class DuplicatePasskeyException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DuplicatePasskeyException"/> class.
        /// </summary>
        public DuplicatePasskeyException()
            : base("That passkey is added already.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
