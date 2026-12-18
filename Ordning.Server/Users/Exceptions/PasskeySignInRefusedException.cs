using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// A passkey did not sign anyone in: its ceremony was not open, it is no account's, or its answer did not
    /// verify. One answer for all of these, a wrong credential, as a wrong password at sign-in is.
    /// </summary>
    public class PasskeySignInRefusedException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeySignInRefusedException"/> class.
        /// </summary>
        public PasskeySignInRefusedException()
            : base("That passkey did not sign you in.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.WrongCredential;
    }
}
