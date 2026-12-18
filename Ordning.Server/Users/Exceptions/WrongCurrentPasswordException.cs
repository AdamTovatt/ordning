using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// A signed-in user gave a password that is not their account's where a change asks for it: a wrong
    /// credential, which leaves their session standing.
    /// </summary>
    public class WrongCurrentPasswordException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WrongCurrentPasswordException"/> class.
        /// </summary>
        public WrongCurrentPasswordException()
            : base("The current password is not right.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.WrongCredential;
    }
}
